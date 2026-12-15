namespace Yoinks.Core.Models;

/// <summary>The terminal outcome of a download job.</summary>
public sealed record DownloadResult
{
    public required bool Success { get; init; }

    /// <summary>Absolute path of the finished file; only set when it was verified to exist.</summary>
    public string? FilePath { get; init; }

    public long? FileSizeBytes { get; init; }

    public bool Cancelled { get; init; }

    public string? ErrorMessage { get; init; }

    public DownloadErrorKind ErrorKind { get; init; } = DownloadErrorKind.None;

    /// <summary>Technical detail for the local log (never shown raw to the user).</summary>
    public string? Diagnostic { get; init; }

    public static DownloadResult Ok(string path, long size) => new()
    {
        Success = true,
        FilePath = path,
        FileSizeBytes = size,
    };

    public static DownloadResult CancelledByUser() => new()
    {
        Success = false,
        Cancelled = true,
        ErrorKind = DownloadErrorKind.UserCancelled,
    };

    public static DownloadResult Fail(DownloadErrorKind kind, string message, string? diagnostic = null) => new()
    {
        Success = false,
        ErrorKind = kind,
        ErrorMessage = message,
        Diagnostic = diagnostic,
    };
}
