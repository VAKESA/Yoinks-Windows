namespace Yoinks.Core.Models;

/// <summary>
/// One entry of yt-dlp's <c>formats</c> array, mapped to the fields the app actually
/// consumes. Values are kept exactly as reported by the engine; nothing is invented.
/// </summary>
public sealed record RawFormat
{
    public required string FormatId { get; init; }

    public string? FormatNote { get; init; }

    public string? Ext { get; init; }

    /// <summary>Video codec name, or <c>"none"</c> when the stream is audio-only.</summary>
    public string? VCodec { get; init; }

    /// <summary>Audio codec name, or <c>"none"</c> when the stream is video-only.</summary>
    public string? ACodec { get; init; }

    /// <summary>yt-dlp's <c>video_ext</c>: <c>"none"</c> means no video track at all.</summary>
    public string? VideoExt { get; init; }

    /// <summary>yt-dlp's <c>audio_ext</c>: <c>"none"</c> means no audio track at all.</summary>
    public string? AudioExt { get; init; }

    public int? Width { get; init; }

    public int? Height { get; init; }

    public double? Fps { get; init; }

    /// <summary>Total bitrate in kbit/s as reported by yt-dlp.</summary>
    public double? Tbr { get; init; }

    /// <summary>Audio bitrate in kbit/s.</summary>
    public double? Abr { get; init; }

    /// <summary>Video bitrate in kbit/s.</summary>
    public double? Vbr { get; init; }

    public long? Filesize { get; init; }

    public long? FilesizeApprox { get; init; }

    public string? Protocol { get; init; }

    public string? Language { get; init; }

    public string? DynamicRange { get; init; }

    public int? AudioChannels { get; init; }

    public double? Asr { get; init; }

    public string? Resolution { get; init; }

    /// <summary>
    /// True when the stream carries a video track. A video codec of "none" means no video.
    /// The <c>video_ext</c> signal is only used when the codec fields are entirely absent,
    /// because yt-dlp sometimes reports an empty codec alongside a real one.
    /// </summary>
    public bool HasVideo => HasCodec(VCodec)
        || (!HasCodec(ACodec) && !IsNone(VideoExt) && !IsExplicitlyNone(VCodec));

    /// <summary>
    /// True when the stream carries an audio track. A codec of "none" means no audio; an
    /// empty acodec only implies audio when yt-dlp says <c>video_ext:none</c> with a real
    /// <c>audio_ext</c> (the audio-only m3u8 manifests).
    /// </summary>
    public bool HasAudio => HasCodec(ACodec)
        || (!HasCodec(VCodec) && IsNone(VideoExt) && !IsNone(AudioExt));

    public bool IsVideoOnly => HasVideo && !HasAudio;

    public bool IsAudioOnly => HasAudio && !HasVideo;

    public bool IsMuxed => HasVideo && HasAudio;

    private static bool HasCodec(string? codec) =>
        !string.IsNullOrWhiteSpace(codec) && !codec.Equals("none", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the value is explicitly the string "none" (not merely absent).</summary>
    private static bool IsExplicitlyNone(string? value) =>
        value is not null && value.Equals("none", StringComparison.OrdinalIgnoreCase);

    private static bool IsNone(string? ext) =>
        string.IsNullOrWhiteSpace(ext) || ext.Equals("none", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Best known byte count: an exact <c>filesize</c> wins, otherwise the engine's
    /// own approximation. Null means the size is genuinely unknown.
    /// </summary>
    public long? KnownSize => Filesize ?? FilesizeApprox;

    /// <summary>True when <see cref="KnownSize"/> is only an approximation.</summary>
    public bool KnownSizeIsApproximate => Filesize is null && FilesizeApprox is not null;
}
