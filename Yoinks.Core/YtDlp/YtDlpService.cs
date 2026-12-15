using System.Diagnostics;
using System.Text;
using Yoinks.Core.Files;
using Yoinks.Core.Models;
using Yoinks.Core.Processes;
using Yoinks.Core.Progress;

namespace Yoinks.Core.YtDlp;

/// <summary>
/// Real yt-dlp integration. All process work happens off the UI thread, stdout and stderr
/// are read concurrently, and cancellation kills the whole process tree (yt-dlp + FFmpeg).
/// </summary>
public sealed class YtDlpService : IYtDlpService
{
    private readonly IProcessRunner _runner;

    /// <summary>UTF-8 without BOM: required for files yt-dlp reads back (--load-info-json).</summary>
    private static readonly UTF8Encoding NoBomUtf8 = new(encoderShouldEmitUTF8Identifier: false);

    public YtDlpService(IProcessRunner? runner = null)
    {
        _runner = runner ?? new ProcessRunner();
    }

    public async Task<ProbeOutcome> ProbeAsync(
        YtDlpPaths paths,
        string url,
        string jobTempDirectory,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(jobTempDirectory);

        Directory.CreateDirectory(jobTempDirectory);
        var invocation = YtDlpArguments.BuildMetadataProbe(url);
        var startInfo = BuildStartInfo(paths, invocation.Arguments, jobTempDirectory);

        ProcessResult result;
        try
        {
            result = await _runner.RunAsync(startInfo, null, null, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new ProbeOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.UserCancelled,
                ErrorMessage = "Операция отменена.",
            };
        }

        if (result.Cancelled || ct.IsCancellationRequested)
        {
            return new ProbeOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.UserCancelled,
                ErrorMessage = "Операция отменена.",
            };
        }

        // A non-zero exit does not automatically mean "no data": yt-dlp can report a
        // per-entry error yet still emit complete JSON for the item we asked for.
        var json = ExtractJsonPayload(result.StandardOutput);

        if (result.ExitCode != 0 && json is null)
        {
            var classification = YtDlpErrorClassifier.Classify(
                result.ExitCode, result.StandardError, result.StandardOutput);

            return new ProbeOutcome
            {
                Success = false,
                ErrorKind = classification.Kind,
                ErrorMessage = classification.UserMessage,
                Diagnostic = classification.CleanTechnicalDetail,
                IsTransient = classification.IsTransient,
            };
        }

        if (json is null)
        {
            return new ProbeOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.YtDlpFailed,
                ErrorMessage = "Движок не вернул данные о материале.",
                Diagnostic = YtDlpErrorClassifier.Truncate(result.StandardError, 500),
            };
        }

        var info = YtDlpJsonParser.TryParse(json, out var parseError);
        if (info is null)
        {
            return new ProbeOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.YtDlpFailed,
                ErrorMessage = "Не удалось разобрать ответ движка.",
                Diagnostic = parseError,
            };
        }

        // Persist the JSON so the download step can skip re-extraction.
        // IMPORTANT: write WITHOUT a BOM — yt-dlp's --load-info-json fails on a BOM.
        string? jsonPath = null;
        try
        {
            jsonPath = Path.Combine(jobTempDirectory, "metadata.json");
            await File.WriteAllTextAsync(jsonPath, NormalizeJsonForLoad(json), NoBomUtf8, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Not fatal: the download can re-extract by URL.
            jsonPath = null;
        }

        return new ProbeOutcome
        {
            Success = true,
            Info = info,
            InfoJsonPath = jsonPath,
            RawJson = json,
        };
    }

    public async Task<DownloadOutcome> DownloadAsync(
        YtDlpPaths paths,
        DownloadRequest request,
        IProgress<DownloadProgress> progress,
        IProgress<DownloadPhase>? phase = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);

        Directory.CreateDirectory(request.JobTempDirectory);

        var url = request.Url;
        var isMp3 = request.Option.Kind == FormatKind.AudioMp3;

        // Require FFmpeg *before* starting when the operation cannot work without it.
        if (isMp3 && string.IsNullOrWhiteSpace(paths.FfmpegExe))
        {
            return new DownloadOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.FfmpegMissing,
                ErrorMessage = "Для создания MP3 требуется FFmpeg. Укажите путь к ffmpeg.exe в настройках.",
            };
        }

        if (request.Option.RequiresMux && string.IsNullOrWhiteSpace(paths.FfmpegExe))
        {
            return new DownloadOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.FfmpegMissing,
                ErrorMessage = "Для объединения видео и аудио требуется FFmpeg. Укажите путь к ffmpeg.exe в настройках.",
            };
        }
        var invocation = YtDlpArguments.BuildDownload(
            url,
            YtDlpArguments.BuildOutputTemplate(),
            request.Option.FormatSelector,
            request.InfoJsonPath,
            isMp3,
            request.Option.RequiresMux || isMp3 ? "mp4" : request.Option.OutputExtension,
            paths.FfmpegLocation);

        var startInfo = BuildStartInfo(paths, invocation.Arguments, request.JobTempDirectory);

        var aggregator = new ProgressAggregator();
        var parserBuffer = new StringBuilder();
        var stderr = new StringBuilder();
        string? printedPath = null;
        var destinations = new List<string>();
        var sawPostProcessing = false;
        var stdoutLock = new object();

        // Throttle progress to at most ~10 UI updates per second.
        using var throttle = new ProgressThrottle(TimeSpan.FromMilliseconds(100));

        phase?.Report(DownloadPhase.Starting);

        void OnStdoutLine(string line)
        {
            lock (stdoutLock)
            {
                if (ProgressParser.TryParse(line, out var sample))
                {
                    var aggregated = aggregator.Observe(sample);
                    if (aggregated is not null && throttle.ShouldEmit())
                    {
                        phase?.Report(DownloadPhase.Transferring);
                        progress.Report(aggregated);
                    }

                    return;
                }

                if (YtDlpArguments.TryParseFormatIds(line, out var ids))
                {
                    aggregator.ExpectParts(ids.Length);
                    return;
                }

                if (YtDlpArguments.TryParseDestination(line, out var destination))
                {
                    destinations.Add(destination);
                    return;
                }

                if (YtDlpArguments.IsMergeLine(line))
                {
                    sawPostProcessing = true;
                    aggregator.MarkPostProcessing();
                    phase?.Report(DownloadPhase.Merging);
                    return;
                }

                if (YtDlpArguments.IsExtractAudioLine(line))
                {
                    sawPostProcessing = true;
                    aggregator.MarkPostProcessing();
                    phase?.Report(DownloadPhase.ExtractingAudio);
                    return;
                }

                var parsed = YtDlpArguments.TryParseFinalPath(line);
                if (parsed is not null)
                {
                    printedPath = parsed;
                }
            }
        }

        var result = await _runner.RunAsync(
            startInfo,
            (line, _) =>
            {
                OnStdoutLine(line);
                return Task.CompletedTask;
            },
            (line, _) =>
            {
                lock (stdoutLock)
                {
                    stderr.AppendLine(line);
                }

                return Task.CompletedTask;
            },
            ct).ConfigureAwait(false);

        var stderrText = stderr.ToString();

        if (result.Cancelled || ct.IsCancellationRequested)
        {
            return new DownloadOutcome
            {
                Success = false,
                Cancelled = true,
                ErrorKind = DownloadErrorKind.UserCancelled,
                ErrorMessage = "Загрузка отменена.",
            };
        }

        if (result.ExitCode != 0)
        {
            var classification = YtDlpErrorClassifier.Classify(
                result.ExitCode, stderrText, result.StandardOutput, sawPostProcessing);

            return new DownloadOutcome
            {
                Success = false,
                ErrorKind = classification.Kind,
                ErrorMessage = classification.UserMessage,
                Diagnostic = classification.CleanTechnicalDetail,
            };
        }

        // Prefer the file yt-dlp printed; otherwise find the artifact in our own temp folder.
        var producedPath = printedPath;
        if (producedPath is null || !File.Exists(producedPath))
        {
            producedPath = FindProducedFile(request.JobTempDirectory, request.Option, printedPath);
        }

        if (producedPath is null || !File.Exists(producedPath))
        {
            return new DownloadOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.VerificationFailed,
                ErrorMessage = "Загрузка завершилась, но итоговый файл не найден.",
                Diagnostic = $"destinations={string.Join(';', destinations)}; printed={printedPath}",
            };
        }

        var size = new FileInfo(producedPath).Length;
        if (size <= 0)
        {
            return new DownloadOutcome
            {
                Success = false,
                ErrorKind = DownloadErrorKind.VerificationFailed,
                ErrorMessage = "Итоговый файл пустой.",
                Diagnostic = producedPath,
            };
        }

        var expectedExtension = isMp3 ? "mp3" : request.Option.OutputExtension;
        if (!string.IsNullOrEmpty(expectedExtension))
        {
            var actual = Path.GetExtension(producedPath).TrimStart('.');
            if (!string.Equals(actual, expectedExtension, StringComparison.OrdinalIgnoreCase))
            {
                // A different container is only a failure when the user asked for mp3.
                if (isMp3)
                {
                    return new DownloadOutcome
                    {
                        Success = false,
                        ErrorKind = DownloadErrorKind.AudioExtractionFailed,
                        ErrorMessage = "Не удалось получить MP3: движок создал файл другого формата.",
                        Diagnostic = producedPath,
                    };
                }
            }
        }

        // Final 100% tick so the UI never parks below 100 on success.
        progress.Report(new DownloadProgress
        {
            Fraction = 1d,
            DownloadedBytes = size,
            TotalBytes = size,
        });

        phase?.Report(DownloadPhase.Finishing);

        return new DownloadOutcome
        {
            Success = true,
            ProducedFilePath = producedPath,
            ProducedFileSize = size,
        };
    }

    /// <summary>
    /// Finds the artifact produced inside the job temp folder. Prefers the printed path,
    /// then the newest file with the expected extension.
    /// </summary>
    internal static string? FindProducedFile(string jobTempDirectory, FormatOption option, string? printedPath)
    {
        if (!Directory.Exists(jobTempDirectory))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(printedPath) && File.Exists(printedPath)
            && FileNaming.IsInside(jobTempDirectory, printedPath))
        {
            return printedPath;
        }

        var expectedExt = option.Kind == FormatKind.AudioMp3 ? "mp3" : option.OutputExtension;

        var candidates = Directory
            .EnumerateFiles(jobTempDirectory, "*", SearchOption.TopDirectoryOnly)
            .Where(static f =>
            {
                var ext = Path.GetExtension(f);
                return !ext.Equals(".part", StringComparison.OrdinalIgnoreCase)
                       && !ext.Equals(".ytdl", StringComparison.OrdinalIgnoreCase)
                       && !ext.Equals(".json", StringComparison.OrdinalIgnoreCase)
                       && !ext.Equals(".tmp", StringComparison.OrdinalIgnoreCase);
            })
            .Select(f => new FileInfo(f))
            .Where(static f => f.Length > 0)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(expectedExt))
        {
            var matching = candidates
                .Where(f => f.Extension.TrimStart('.').Equals(expectedExt, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(static f => f.LastWriteTimeUtc)
                .FirstOrDefault();

            if (matching is not null)
            {
                return matching.FullName;
            }
        }

        return candidates.OrderByDescending(static f => f.LastWriteTimeUtc).First().FullName;
    }

    /// <summary>
    /// Strips a leading BOM from JSON text. yt-dlp's <c>--load-info-json</c> opens the file
    /// with plain <c>json.loads</c>, which raises "Unexpected UTF-8 BOM".
    /// </summary>
    internal static string NormalizeJsonForLoad(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return json ?? string.Empty;
        }

        return json[0] == '\uFEFF' ? json[1..] : json;
    }

    /// <summary>
    /// Extracts the JSON object from stdout. yt-dlp writes only the JSON, but a warning or
    /// a stray line can precede it, so we bound the object's start/end braces.
    /// </summary>
    internal static string? ExtractJsonPayload(string? stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return null;
        }

        var text = stdout.Trim();
        if (text.StartsWith('{') && text.EndsWith('}'))
        {
            return text;
        }

        var start = text.IndexOf('{');
        if (start < 0)
        {
            return null;
        }

        var end = text.LastIndexOf('}');
        if (end <= start)
        {
            return null;
        }

        return text[start..(end + 1)];
    }

    /// <summary>
    /// Builds a fully isolated <see cref="ProcessStartInfo"/>: no shell, no window,
    /// separate argument entries, and a child PATH that includes our tool folders so
    /// yt-dlp can find FFmpeg and Deno without a system PATH change.
    /// </summary>
    internal static ProcessStartInfo BuildStartInfo(
        YtDlpPaths paths,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = paths.YtDlpExe,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = workingDirectory,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var toolDirs = paths.ToolDirectories();
        if (toolDirs.Count > 0)
        {
            // Prepend our own tool folders; keep the inherited PATH intact afterwards.
            var inherited = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var prefix = string.Join(Path.PathSeparator, toolDirs);
            startInfo.Environment["PATH"] = inherited.Length == 0
                ? prefix
                : prefix + Path.PathSeparator + inherited;
        }

        return startInfo;
    }
}

/// <summary>
/// Emits at most one progress update per interval so the UI thread is not flooded.
/// </summary>
internal sealed class ProgressThrottle : IDisposable
{
    private readonly long _intervalTicks;
    private long _lastEmitTicks = -1;

    public ProgressThrottle(TimeSpan interval)
    {
        _intervalTicks = interval.Ticks;
    }

    public bool ShouldEmit()
    {
        var now = Stopwatch.GetTimestamp();
        if (_lastEmitTicks < 0)
        {
            _lastEmitTicks = now;
            return true;
        }

        var elapsed = (now - _lastEmitTicks) * (TimeSpan.TicksPerSecond / (double)Stopwatch.Frequency);
        if (elapsed < _intervalTicks)
        {
            return false;
        }

        _lastEmitTicks = now;
        return true;
    }

    public void Dispose()
    {
    }
}
