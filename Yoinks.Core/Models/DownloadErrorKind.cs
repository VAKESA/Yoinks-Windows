namespace Yoinks.Core.Models;

/// <summary>
/// Classified failure categories. Deliberately granular so the UI can explain the
/// real cause instead of collapsing everything into "something went wrong".
/// </summary>
public enum DownloadErrorKind
{
    None = 0,

    /// <summary>Input is not a single well-formed absolute http(s) URL.</summary>
    InvalidUrl = 1,

    /// <summary>URL is well-formed but the extractor list does not cover it.</summary>
    UnsupportedUrl = 2,

    /// <summary>No network connectivity / DNS failure.</summary>
    NetworkUnavailable = 3,

    /// <summary>Connection established then dropped, or timeout.</summary>
    ConnectionFailed = 4,

    /// <summary>The platform blocked access (login, bot check, geo restriction).</summary>
    AccessRestricted = 5,

    /// <summary>The media is gone, private or otherwise unavailable.</summary>
    Unavailable = 6,

    /// <summary>Metadata arrived but contained no usable formats.</summary>
    NoFormats = 7,

    /// <summary>yt-dlp exited non-zero for an unclassified reason.</summary>
    YtDlpFailed = 8,

    /// <summary>FFmpeg is required for this operation but was not found.</summary>
    FfmpegMissing = 9,

    /// <summary>Deno (or another JS runtime) is required for full YouTube support.</summary>
    JavaScriptRuntimeMissing = 10,

    /// <summary>Merging the separate video/audio streams failed.</summary>
    MergeFailed = 11,

    /// <summary>Audio extraction / MP3 encoding failed.</summary>
    AudioExtractionFailed = 12,

    /// <summary>Not enough free disk space.</summary>
    DiskFull = 13,

    /// <summary>Permission denied reading/writing the target folder.</summary>
    AccessDenied = 14,

    /// <summary>Final file could not be verified or moved into place.</summary>
    SaveFailed = 15,

    /// <summary>User pressed Cancel.</summary>
    UserCancelled = 16,

    /// <summary>Produced artifact failed verification (missing, zero bytes, wrong ext).</summary>
    VerificationFailed = 17,

    /// <summary>Tool files are missing or broken.</summary>
    ToolMissing = 18,

    /// <summary>Anything unanticipated.</summary>
    Unknown = 99,
}
