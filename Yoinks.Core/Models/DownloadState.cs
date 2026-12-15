namespace Yoinks.Core.Models;

/// <summary>
/// Explicit UI state machine for the download screen. Deliberately not a set of
/// loose booleans: every visual state in the app maps to exactly one of these.
/// </summary>
public enum DownloadState
{
    /// <summary>No link yet. "Вставьте ссылку, чтобы увидеть доступные форматы".</summary>
    Empty = 0,

    /// <summary>A single valid link was found in the clipboard but is not applied yet.</summary>
    ClipboardSuggestion = 1,

    /// <summary>Fetching metadata / available formats from yt-dlp.</summary>
    Resolving = 2,

    /// <summary>Formats are listed and a choice can be made.</summary>
    FormatsReady = 3,

    /// <summary>Bytes are being transferred.</summary>
    Downloading = 4,

    /// <summary>FFmpeg merge or MP3 extraction is running.</summary>
    PostProcessing = 5,

    /// <summary>Final file verified and moved into place.</summary>
    Completed = 6,

    /// <summary>User cancelled; temporary artifacts cleaned up.</summary>
    Cancelled = 7,

    /// <summary>A classified, human-readable failure.</summary>
    Failed = 8,
}
