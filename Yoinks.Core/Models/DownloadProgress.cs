namespace Yoinks.Core.Models;

/// <summary>
/// One structured progress event decoded from yt-dlp's <c>--progress-template</c>.
/// All numeric values are nullable on purpose: yt-dlp writes blanks / NA when a value
/// is genuinely unavailable, and the UI must show an indeterminate bar instead of
/// inventing a percentage.
/// </summary>
public readonly record struct ProgressSample(
    string? FormatId,
    string? Status,
    long? DownloadedBytes,
    long? TotalBytes,
    double? SpeedBytesPerSecond,
    long? EtaSeconds)
{
    public bool IsFinished => string.Equals(Status, "finished", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Aggregated, UI-ready download progress across every stream involved in the job.
/// </summary>
public sealed record DownloadProgress
{
    public static DownloadProgress Empty { get; } = new();

    /// <summary>0..1 when a truthful total is known, otherwise null (indeterminate).</summary>
    public double? Fraction { get; init; }

    public long? DownloadedBytes { get; init; }

    public long? TotalBytes { get; init; }

    public double? SpeedBytesPerSecond { get; init; }

    public long? EtaSeconds { get; init; }

    /// <summary>1-based index of the stream currently downloading.</summary>
    public int CurrentPart { get; init; } = 1;

    /// <summary>How many streams this job is expected to transfer.</summary>
    public int TotalParts { get; init; } = 1;

    /// <summary>The format id yt-dlp is currently writing, when reported.</summary>
    public string? CurrentFormatId { get; init; }

    public bool IsIndeterminate => Fraction is null;
}
