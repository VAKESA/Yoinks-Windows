namespace Yoinks.Core.Models;

public enum FormatKind
{
    /// <summary>A video option; may require merging a video-only and an audio-only stream.</summary>
    Video = 0,

    /// <summary>Audio-only extraction to a real .mp3 file.</summary>
    AudioMp3 = 1,
}

/// <summary>
/// A user-facing choice in the format list. Built from real <see cref="RawFormat"/>
/// data only — no fabricated resolutions, no invented sizes.
/// </summary>
public sealed record FormatOption
{
    public required FormatKind Kind { get; init; }

    /// <summary>Height in pixels, when the option has a known resolution.</summary>
    public int? Height { get; init; }

    /// <summary>Container the user will end up with (e.g. <c>mp4</c>, <c>webm</c>, <c>mp3</c>).</summary>
    public string? OutputExtension { get; init; }

    public string? VideoCodec { get; init; }

    public string? AudioCodec { get; init; }

    /// <summary>Expected total size in bytes, or null when genuinely unknown.</summary>
    public long? SizeBytes { get; init; }

    public bool SizeIsApproximate { get; init; }

    /// <summary>
    /// The exact <c>-f</c> selector handed to yt-dlp. Built from concrete ids so the
    /// engine never has to guess again at download time.
    /// </summary>
    public required string FormatSelector { get; init; }

    public string? VideoFormatId { get; init; }

    public string? AudioFormatId { get; init; }

    /// <summary>True when FFmpeg must mux two separate streams for this option.</summary>
    public bool RequiresMux { get; init; }

    /// <summary>
    /// True when this option cannot complete without FFmpeg: either two streams must be
    /// muxed, or audio must be extracted/re-encoded to MP3.
    /// </summary>
    public bool RequiresFfmpeg => RequiresMux || Kind == FormatKind.AudioMp3;

    /// <summary>Lower sorts first.</summary>
    public int SortRank { get; init; }

    public double? TotalBitrate { get; init; }

    public int? Fps { get; init; }

    public string? Note { get; init; }

    /// <summary>Stable key used by the UI (e.g. for number-key shortcuts 1-9).</summary>
    public string Key => Kind == FormatKind.AudioMp3
        ? "mp3"
        : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"v{Height ?? 0}-{ExtTag}");

    private string ExtTag => string.IsNullOrEmpty(OutputExtension) ? "?" : OutputExtension;
}
