using Yoinks.Core.Models;

namespace Yoinks.Core.YtDlp;

/// <summary>Outcome of a metadata probe.</summary>
public sealed record ProbeOutcome
{
    public required bool Success { get; init; }

    public VideoInfo? Info { get; init; }

    /// <summary>Path of the saved JSON used for <c>--load-info-json</c> on the download step.</summary>
    public string? InfoJsonPath { get; init; }

    public DownloadErrorKind ErrorKind { get; init; } = DownloadErrorKind.None;

    public string? ErrorMessage { get; init; }

    public string? Diagnostic { get; init; }

    /// <summary>True when the failure is likely transient (network) and a retry may help.</summary>
    public bool IsTransient { get; init; }

    /// <summary>The raw JSON text, kept for diagnostics.</summary>
    public string? RawJson { get; init; }
}

/// <summary>
/// The yt-dlp engine. Both operations are cancellation-safe and leave no processes behind.
/// </summary>
public interface IYtDlpService
{
    /// <summary>
    /// Fetches metadata and saves the JSON into the job's temp folder.
    /// <paramref name="jobTempDirectory"/> must be a directory this job owns.
    /// </summary>
    Task<ProbeOutcome> ProbeAsync(
        YtDlpPaths paths,
        string url,
        string jobTempDirectory,
        CancellationToken ct = default);

    /// <summary>
    /// Downloads the chosen option into the job's temp folder.
    /// Returns a result whose FilePath is inside <paramref name="jobTempDirectory"/>.
    /// </summary>
    Task<DownloadOutcome> DownloadAsync(
        YtDlpPaths paths,
        DownloadRequest request,
        IProgress<DownloadProgress> progress,
        IProgress<DownloadPhase>? phase = null,
        CancellationToken ct = default);
}

/// <summary>Resolved executable locations plus the directories needed on the child PATH.</summary>
public sealed record YtDlpPaths(
    string YtDlpExe,
    string? FfmpegExe,
    string? FfprobeExe,
    string? DenoExe)
{
    /// <summary>
    /// Directories that must be visible to the child process so yt-dlp can find FFmpeg
    /// and its JavaScript runtime without touching the system PATH.
    /// </summary>
    public IReadOnlyList<string> ToolDirectories()
    {
        var dirs = new List<string>(3);
        foreach (var path in new[] { YtDlpExe, FfmpegExe, FfprobeExe, DenoExe })
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            string? dir;
            try
            {
                dir = Path.IsPathRooted(path) ? Path.GetDirectoryName(path) : null;
            }
            catch (ArgumentException)
            {
                dir = null;
            }

            if (!string.IsNullOrEmpty(dir) && !dirs.Contains(dir, StringComparer.OrdinalIgnoreCase))
            {
                dirs.Add(dir);
            }
        }

        return dirs;
    }

    /// <summary>
    /// Value for <c>--ffmpeg-location</c>: the ffmpeg executable itself (yt-dlp accepts a
    /// file or a directory; the file is unambiguous). Null when FFmpeg is absent.
    /// </summary>
    public string? FfmpegLocation
    {
        get
        {
            if (string.IsNullOrWhiteSpace(FfmpegExe))
            {
                return null;
            }

            // Only a real, existing file is worth handing over.
            try
            {
                return File.Exists(FfmpegExe) ? FfmpegExe : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}

/// <summary>Everything needed to start one download.</summary>
public sealed record DownloadRequest(
    string Url,
    string JobTempDirectory,
    FormatOption Option,
    string? InfoJsonPath,
    string DesiredFileName,
    string? VideoId);

/// <summary>Coarse phase reported to the UI so it can label the operation truthfully.</summary>
public enum DownloadPhase
{
    Starting = 0,
    Transferring = 1,
    Merging = 2,
    ExtractingAudio = 3,
    Finishing = 4,
}

/// <summary>Outcome of a download step (path still points at the job temp folder).</summary>
public sealed record DownloadOutcome
{
    public required bool Success { get; init; }

    public string? ProducedFilePath { get; init; }

    public long? ProducedFileSize { get; init; }

    public bool Cancelled { get; init; }

    public DownloadErrorKind ErrorKind { get; init; } = DownloadErrorKind.None;

    public string? ErrorMessage { get; init; }

    public string? Diagnostic { get; init; }
}
