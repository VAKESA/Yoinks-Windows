namespace Yoinks.Core.Tools;

using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Yoinks.Core.Diagnostics;

/// <summary>
/// Downloads the external tools from their official release pages, verifying the vendor
/// checksum before the file is put in place.
///
/// Safety rules implemented here (and verified against the real release assets):
///  - only official GitHub release URLs are used;
///  - the vendor checksum file is fetched and parsed with the correct format per tool
///    (yt-dlp uses BSD "hash  name", Deno uses certutil "Hash : HASH");
///  - the payload is written to a temp file inside the managed tools folder first;
///  - the SHA-256 is computed over the downloaded bytes and compared;
///  - only after the check passes is the temp file moved onto the live path;
///  - a failed or partial download can never replace a working binary.
/// </summary>
public interface IToolDownloader
{
    /// <summary>Target directory for managed binaries (never Program Files).</summary>
    string ToolsDirectory { get; }

    /// <summary>
    /// Downloads a tool into <see cref="ToolsDirectory"/>, verifying its checksum.
    /// </summary>
    Task<ToolDownloadResult> DownloadAsync(
        ToolKind kind,
        IProgress<double>? progress = null,
        CancellationToken ct = default);
}

public sealed record ToolDownloadResult(
    bool Success,
    string? Path,
    string? Version,
    string? Error,
    string? ExpectedSha256 = null,
    string? ActualSha256 = null)
{
    public bool ChecksumMatched =>
        ExpectedSha256 is not null
        && ActualSha256 is not null
        && ExpectedSha256.Equals(ActualSha256, StringComparison.OrdinalIgnoreCase);
}

public sealed class ToolDownloader : IToolDownloader
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = true,
        AutomaticDecompression = System.Net.DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = TimeSpan.FromMinutes(10),
    };

    /// <summary>yt-dlp release base: the "-latest" URLs always serve the current stable build.</summary>
    private const string YtDlpReleaseBase = "https://github.com/yt-dlp/yt-dlp/releases/latest/download";

    /// <summary>Deno release base, pinned to the latest stable tag is resolved at runtime.</summary>
    private const string DenoReleaseApi = "https://api.github.com/repos/denoland/deno/releases/latest";

    private readonly ILog _log;

    public ToolDownloader(ILog? log = null)
    {
        _log = log ?? NullLog.Instance;
        ToolsDirectory = ResolveToolsDirectory();
    }

    public string ToolsDirectory { get; }

    public static string ResolveToolsDirectory()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local))
        {
            local = Path.GetTempPath();
        }

        return Path.Combine(local, "Yoinks", "tools");
    }

    public async Task<ToolDownloadResult> DownloadAsync(
        ToolKind kind,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        try
        {
            Directory.CreateDirectory(ToolsDirectory);

            return kind switch
            {
                ToolKind.YtDlp => await DownloadYtDlpAsync(progress, ct).ConfigureAwait(false),
                ToolKind.Deno => await DownloadDenoAsync(progress, ct).ConfigureAwait(false),
                ToolKind.Ffmpeg => new ToolDownloadResult(
                    false, null, null,
                    "FFmpeg не загружается автоматически: выберите ffmpeg.exe в настройках."),
                ToolKind.Ffprobe => new ToolDownloadResult(
                    false, null, null,
                    "ffprobe входит в пакет FFmpeg: выберите его в настройках."),
                _ => new ToolDownloadResult(false, null, null, "Неизвестный инструмент."),
            };
        }
        catch (OperationCanceledException)
        {
            return new ToolDownloadResult(false, null, null, "Загрузка отменена.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            _log.Error($"Tool download failed for {kind}.", ex);
            return new ToolDownloadResult(false, null, null, "Не удалось скачать компонент: " + ex.Message);
        }
    }

    private async Task<ToolDownloadResult> DownloadYtDlpAsync(IProgress<double>? progress, CancellationToken ct)
    {
        const string assetName = "yt-dlp.exe";
        var payloadUrl = $"{YtDlpReleaseBase}/{assetName}";
        var sumsUrl = $"{YtDlpReleaseBase}/SHA2-256SUMS";

        // 1. Vendor checksum list (BSD format: "<hash>  <name>").
        var sumsText = await Http.GetStringAsync(sumsUrl, ct).ConfigureAwait(false);
        var expected = ParseBsdChecksum(sumsText, assetName);
        if (expected is null)
        {
            return new ToolDownloadResult(false, null, null,
                "Не удалось проверить контрольную сумму загружаемого файла.");
        }

        // 2. Payload into a temp file next to the final location.
        var finalPath = Path.Combine(ToolsDirectory, assetName);
        var tempPath = finalPath + ".download";

        var actual = await DownloadAndHashAsync(payloadUrl, tempPath, progress, ct).ConfigureAwait(false);

        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(tempPath);
            _log.Error($"yt-dlp checksum mismatch: expected {expected}, got {actual}");
            return new ToolDownloadResult(false, null, null,
                "Контрольная сумма скачанного файла не совпала. Загрузка отменена.",
                expected, actual);
        }

        // 3. Verified: move into place.
        CommitTempFile(tempPath, finalPath);

        var version = await ProbeVersionAsync(finalPath, ["--version"], ct).ConfigureAwait(false);
        _log.Info($"yt-dlp downloaded and verified (sha256={actual}, version={version}).");

        return new ToolDownloadResult(true, finalPath, version, null, expected, actual);
    }

    private async Task<ToolDownloadResult> DownloadDenoAsync(IProgress<double>? progress, CancellationToken ct)
    {
        // Deno publishes a zipped binary; resolve the latest tag first so the asset URL is real.
        using var request = new HttpRequestMessage(HttpMethod.Get, DenoReleaseApi);
        request.Headers.UserAgent.ParseAdd("Yoinks/1.0");
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            return new ToolDownloadResult(false, null, null,
                "Не удалось определить последнюю версию Deno.");
        }

        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var tag = ParseJsonString(json, "tag_name");
        if (string.IsNullOrWhiteSpace(tag))
        {
            return new ToolDownloadResult(false, null, null, "Не удалось определить версию Deno.");
        }

        const string assetName = "deno-x86_64-pc-windows-msvc.zip";
        var payloadUrl = $"https://github.com/denoland/deno/releases/download/{tag}/{assetName}";
        var sumsUrl = payloadUrl + ".sha256sum";

        var sumsText = await Http.GetStringAsync(sumsUrl, ct).ConfigureAwait(false);
        var expected = ParseAnyChecksum(sumsText);
        if (expected is null)
        {
            return new ToolDownloadResult(false, null, null,
                "Не удалось проверить контрольную сумму Deno.");
        }

        var finalPath = Path.Combine(ToolsDirectory, "deno.exe");
        var zipPath = finalPath + ".download.zip";

        var actual = await DownloadAndHashAsync(payloadUrl, zipPath, progress, ct).ConfigureAwait(false);

        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(zipPath);
            _log.Error($"Deno checksum mismatch: expected {expected}, got {actual}");
            return new ToolDownloadResult(false, null, null,
                "Контрольная сумма Deno не совпала. Загрузка отменена.", expected, actual);
        }

        // Extract the executable out of the verified archive.
        try
        {
            var extractDir = Path.Combine(ToolsDirectory, "deno-extract");
            if (Directory.Exists(extractDir))
            {
                Directory.Delete(extractDir, recursive: true);
            }

            System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);
            var extracted = Path.Combine(extractDir, "deno.exe");
            if (!File.Exists(extracted))
            {
                return new ToolDownloadResult(false, null, null,
                    "В архиве Deno не найден исполняемый файл.", expected, actual);
            }

            CommitTempFile(extracted, finalPath);
            TryDelete(zipPath);
            try
            {
                Directory.Delete(extractDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            TryDelete(zipPath);
            return new ToolDownloadResult(false, null, null,
                "Не удалось распаковать Deno: " + ex.Message, expected, actual);
        }

        var version = await ProbeVersionAsync(finalPath, ["--version"], ct).ConfigureAwait(false);
        _log.Info($"Deno downloaded and verified (sha256={actual}, version={version}).");

        return new ToolDownloadResult(true, finalPath, version, null, expected, actual);
    }

    /// <summary>Streams a URL to disk while computing SHA-256 and reporting progress.</summary>
    private static async Task<string> DownloadAndHashAsync(
        string url, string destination, IProgress<double>? progress, CancellationToken ct)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength;
        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var file = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

        using var sha = SHA256.Create();
        var buffer = new byte[81920];
        long read = 0;
        int chunk;

        while ((chunk = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            await file.WriteAsync(buffer.AsMemory(0, chunk), ct).ConfigureAwait(false);
            sha.TransformBlock(buffer, 0, chunk, null, 0);
            read += chunk;

            if (total is > 0)
            {
                progress?.Report(Math.Clamp(read / (double)total.Value, 0d, 1d));
            }
        }

        sha.TransformFinalBlock([], 0, 0);
        await file.FlushAsync(ct).ConfigureAwait(false);

        return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
    }

    /// <summary>Parses a BSD-style checksum file ("&lt;hash&gt;  &lt;filename&gt;").</summary>
    internal static string? ParseBsdChecksum(string sumsText, string fileName)
    {
        if (string.IsNullOrWhiteSpace(sumsText))
        {
            return null;
        }

        foreach (var line in sumsText.Split('\n'))
        {
            var trimmed = line.Trim().TrimEnd('\r');
            if (trimmed.Length == 0)
            {
                continue;
            }

            // "<64 hex>  <name>" — two spaces, but tolerate any run of whitespace.
            var match = Regex.Match(trimmed, @"^(?<hash>[0-9a-fA-F]{64})\s+\*?(?<name>.+)$");
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            if (name.Equals(fileName, StringComparison.OrdinalIgnoreCase))
            {
                return match.Groups["hash"].Value.ToLowerInvariant();
            }
        }

        return null;
    }

    /// <summary>
    /// Parses any checksum text that contains a 64-hex SHA-256 value, covering both the BSD
    /// ("hash  name") and certutil ("Hash : HASH") formats Deno/yt-dlp publish.
    /// </summary>
    internal static string? ParseAnyChecksum(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var match = Regex.Match(text, @"[0-9a-fA-F]{64}");
        return match.Success ? match.Value.ToLowerInvariant() : null;
    }

    /// <summary>Moves a verified temp file onto the live path, tolerating a locked old file.</summary>
    private static void CommitTempFile(string tempPath, string finalPath)
    {
        if (File.Exists(finalPath))
        {
            // The old binary may still be in use; move it aside rather than failing.
            var backup = finalPath + ".old";
            TryDelete(backup);
            try
            {
                File.Move(finalPath, backup);
            }
            catch (IOException)
            {
                // If it cannot be moved, the replace below will surface the real problem.
            }
        }

        File.Move(tempPath, finalPath, overwrite: true);
    }

    private static async Task<string?> ProbeVersionAsync(string path, string[] args, CancellationToken ct)
    {
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var a in args)
            {
                info.ArgumentList.Add(a);
            }

            using var process = new System.Diagnostics.Process { StartInfo = info };
            if (!process.Start())
            {
                return null;
            }

            var output = await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);

            var first = output.Split('\n').FirstOrDefault()?.Trim();
            return string.IsNullOrWhiteSpace(first) ? "ok" : first;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? ParseJsonString(string json, string property)
    {
        var match = Regex.Match(json, $"\"{Regex.Escape(property)}\"\\s*:\\s*\"(?<v>[^\"]+)\"");
        return match.Success ? match.Groups["v"].Value : null;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
