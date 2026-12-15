using Yoinks.Core.Models;

namespace Yoinks.Core.Formats;

/// <summary>
/// Builds user-facing <see cref="FormatOption"/>s from the real format list yt-dlp
/// reported. Rules that matter:
/// <list type="bullet">
/// <item>Only resolutions the engine actually returned are offered.</item>
/// <item>Progressive (muxed) streams are preferred when they exist, because they need no FFmpeg.</item>
/// <item>Otherwise the best video-only stream is paired with the best representative audio stream.</item>
/// <item>Sizes are sums of the real component sizes; unknown stays unknown.</item>
/// <item>MP3 is always offered, using real audio-stream size data for the estimate.</item>
/// </list>
/// </summary>
public static class FormatSelector
{
    /// <summary>Upper bound on how many video rows we show, so the list stays usable.</summary>
    public const int MaxVideoOptions = 12;

    /// <summary>Codec preference for the same resolution: compatibility first, then efficiency.</summary>
    private static readonly string[] CodecPreference =
    [
        "avc1", "avc3", "h264", "hev1", "hvc1", "h265", "hevc", "av01", "vp09", "vp9", "vp08", "vp8",
    ];

    /// <summary>Containers we prefer to end up with, in order.</summary>
    private static readonly string[] ContainerPreference = ["mp4", "webm", "mkv"];

    /// <summary>
    /// Protocol buckets, most preferred first. Direct HTTPS transfers are preferred over
    /// HLS/DASH manifests because they resume reliably and usually report a real filesize,
    /// while manifest variants frequently report no size at all.
    /// </summary>
    private static int ProtocolRank(string? protocol)
    {
        if (string.IsNullOrWhiteSpace(protocol))
        {
            return 2;
        }

        var p = protocol.Trim();

        // Manifest-based transfers: they stream in fragments and often have no total size.
        if (p.StartsWith("m3u8", StringComparison.OrdinalIgnoreCase)
            || p.Contains("dash", StringComparison.OrdinalIgnoreCase)
            || p.StartsWith("ism", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        // Plain progressive HTTP(S) download.
        return 0;
    }

    public sealed record BuildResult(
        IReadOnlyList<FormatOption> Options,
        bool AnyRequiresMux,
        long? BestAudioSizeBytes);

    /// <summary>
    /// Produces the ordered option list for a resolved <see cref="VideoInfo"/>.
    /// The result is empty only when the engine reported no usable video or audio stream.
    /// </summary>
    public static BuildResult Build(VideoInfo info, int preferredHeight = 1080)
    {
        ArgumentNullException.ThrowIfNull(info);

        var formats = info.Formats;
        var videoStreams = formats.Where(static f => f.HasVideo && f.Height is > 0).ToList();
        var audioStreams = formats.Where(static f => f.IsAudioOnly).ToList();

        var bestAudio = SelectBestAudio(audioStreams);
        var options = new List<FormatOption>();

        // One row per real resolution, best candidate first.
        var heights = videoStreams
            .Select(static f => f.Height!.Value)
            .Distinct()
            .OrderByDescending(static h => h)
            .ToList();

        if (heights.Count == 0)
        {
            // No resolution info at all: fall back to a single "best" row if there is any video.
            var anyVideo = videoStreams.FirstOrDefault(static f => f.HasVideo);
            if (anyVideo is not null)
            {
                options.Add(BuildVideoOption(anyVideo, null, bestAudio, sortRank: 0));
            }
        }
        else
        {
            var rank = 0;
            foreach (var height in heights.Take(MaxVideoOptions))
            {
                var candidates = videoStreams.Where(f => f.Height!.Value == height).ToList();
                var chosen = SelectBestVideo(candidates);

                // Same resolution may come as progressive or as separate streams; the
                // progressive variant wins when its codec/container is not clearly worse.
                var progressive = candidates.FirstOrDefault(static c => c.IsMuxed);
                var useProgressive = progressive is not null && (chosen.IsVideoOnly || !IsBetterProgressive(chosen, progressive));

                options.Add(BuildVideoOption(useProgressive ? progressive! : chosen, height, bestAudio, rank++));
            }
        }

        // MP3 row: always offered. The size shown is the source audio stream's size, but
        // re-encoding to MP3 changes the output size, so it is NEVER presented as exact.
        options.Add(new FormatOption
        {
            Kind = FormatKind.AudioMp3,
            OutputExtension = "mp3",
            AudioCodec = bestAudio?.ACodec,
            SizeBytes = bestAudio?.KnownSize,
            SizeIsApproximate = true,
            FormatSelector = "ba/b",
            AudioFormatId = bestAudio?.FormatId,
            RequiresMux = false,
            SortRank = 10_000,
            TotalBitrate = bestAudio?.Abr,
            Note = bestAudio?.FormatNote,
        });

        var ordered = Order(options, preferredHeight);
        var anyMux = ordered.Any(static o => o.RequiresMux);
        return new BuildResult(ordered, anyMux, bestAudio?.KnownSize);
    }

    /// <summary>
    /// Sorts options: the preferred resolution first (the "obvious" default), then every
    /// remaining resolution in plain descending order, with MP3 always last. This keeps the
    /// list readable instead of interleaving 1080/1440/720/2160 by distance.
    /// </summary>
    public static IReadOnlyList<FormatOption> Order(IEnumerable<FormatOption> options, int preferredHeight)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options
            .OrderBy(static o => o.Kind == FormatKind.AudioMp3 ? 1 : 0)
            .ThenBy(o => IsPreferred(o, preferredHeight) ? 0 : 1)
            .ThenByDescending(static o => o.Height ?? 0)
            .ThenBy(static o => o.SortRank)
            .ToList();
    }

    private static bool IsPreferred(FormatOption option, int preferredHeight)
    {
        if (option.Kind == FormatKind.AudioMp3 || option.Height is null || preferredHeight <= 0)
        {
            return false;
        }

        return option.Height.Value == preferredHeight;
    }

    private static FormatOption BuildVideoOption(RawFormat video, int? height, RawFormat? audio, int sortRank)
    {
        var muxed = video.IsMuxed;
        var needsMux = !muxed && audio is not null;

        long? totalSize = null;
        var approximate = false;

        if (video.KnownSize is { } videoSize)
        {
            if (muxed || audio is null)
            {
                totalSize = videoSize;
                approximate = video.KnownSizeIsApproximate;
            }
            else if (audio.KnownSize is { } audioSize)
            {
                totalSize = videoSize + audioSize;
                approximate = video.KnownSizeIsApproximate || audio.KnownSizeIsApproximate;
            }
            else
            {
                // Video size known but companion audio size unknown: report unknown rather
                // than understate the download size.
                totalSize = null;
            }
        }
        else if (muxed)
        {
            totalSize = video.KnownSize;
            approximate = true;
        }

        var ext = PickOutputExtension(video, muxed);
        var selector = BuildSelector(video, audio, muxed);

        return new FormatOption
        {
            Kind = FormatKind.Video,
            Height = height ?? video.Height,
            OutputExtension = ext,
            VideoCodec = video.VCodec,
            AudioCodec = muxed ? video.ACodec : audio?.ACodec,
            SizeBytes = totalSize,
            SizeIsApproximate = approximate || !muxed,
            FormatSelector = selector,
            VideoFormatId = video.FormatId,
            AudioFormatId = muxed ? null : audio?.FormatId,
            RequiresMux = needsMux,
            SortRank = sortRank,
            TotalBitrate = SumBitrate(video, audio, muxed),
            Fps = video.Fps is { } fps && fps > 0 ? (int)Math.Round(fps) : null,
            Note = video.FormatNote,
        };
    }

    /// <summary>
    /// Builds a concrete <c>-f</c> selector from real format ids, so the download step
    /// never re-guesses what the user picked.
    /// </summary>
    internal static string BuildSelector(RawFormat video, RawFormat? audio, bool muxed)
    {
        if (muxed || audio is null)
        {
            return video.FormatId;
        }

        return $"{video.FormatId}+{audio.FormatId}";
    }

    private static string? PickOutputExtension(RawFormat video, bool muxed)
    {
        if (muxed)
        {
            return string.IsNullOrEmpty(video.Ext) ? null : video.Ext;
        }

        // When muxing, the user ends up with the video container unless we ask for mp4.
        return string.IsNullOrEmpty(video.Ext) ? "mp4" : video.Ext;
    }

    private static double? SumBitrate(RawFormat video, RawFormat? audio, bool muxed)
    {
        if (muxed)
        {
            return video.Tbr;
        }

        if (video.Tbr is null && audio is null)
        {
            return null;
        }

        return (video.Tbr ?? 0) + (audio?.Abr ?? audio?.Tbr ?? 0);
    }

    private static bool IsBetterProgressive(RawFormat chosen, RawFormat progressive)
    {
        // A progressive stream avoids a merge step entirely, so it wins unless the
        // muxed variant is visibly worse in codec/container compatibility.
        var chosenRank = ContainerRank(chosen.Ext);
        var progressRank = ContainerRank(progressive.Ext);
        return progressRank <= chosenRank;
    }

    private static int ContainerRank(string? ext)
    {
        if (string.IsNullOrEmpty(ext))
        {
            return ContainerPreference.Length;
        }

        var index = Array.FindIndex(ContainerPreference, c => c.Equals(ext, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? ContainerPreference.Length : index;
    }

    /// <summary>Picks the "best" video stream within one resolution bucket.</summary>
    internal static RawFormat SelectBestVideo(IReadOnlyList<RawFormat> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if (candidates.Count == 0)
        {
            throw new ArgumentException("At least one candidate is required.", nameof(candidates));
        }

        return candidates
            .OrderBy(static f => f.IsMuxed ? 0 : 1)
            .ThenBy(static f => ProtocolRank(f.Protocol))
            .ThenBy(static f => ContainerRank(f.Ext))
            .ThenBy(static f => CodecRank(f.VCodec))
            .ThenByDescending(static f => f.KnownSize is not null ? 1 : 0)
            .ThenByDescending(static f => f.Fps ?? 0)
            .ThenByDescending(static f => f.Tbr ?? 0)
            .ThenByDescending(static f => f.KnownSize ?? 0)
            .ThenBy(static f => f.FormatId, StringComparer.Ordinal)
            .First();
    }

    /// <summary>
    /// Picks the audio stream used to fill in for video-only formats.
    /// Prefers the highest-reported audio bitrate, not a synthetic score.
    /// </summary>
    internal static RawFormat? SelectBestAudio(IReadOnlyList<RawFormat> audioStreams)
    {
        if (audioStreams.Count == 0)
        {
            return null;
        }

        return audioStreams
            .OrderBy(static f => IsOriginalAudio(f) ? 0 : 1)
            .ThenBy(static f => ProtocolRank(f.Protocol))
            .ThenBy(static f => CodecRank(f.ACodec))
            .ThenByDescending(static f => f.KnownSize is not null ? 1 : 0)
            .ThenByDescending(static f => f.Abr ?? f.Tbr ?? 0)
            .ThenByDescending(static f => f.KnownSize ?? 0)
            .ThenBy(static f => f.FormatId, StringComparer.Ordinal)
            .First();
    }

    /// <summary>
    /// True for streams that are not DRC (dynamic range compressed) variants and do not
    /// carry an obvious commentary/language marker. Those are the "normal" audio track.
    /// </summary>
    private static bool IsOriginalAudio(RawFormat format)
    {
        var note = format.FormatNote ?? string.Empty;
        var id = format.FormatId ?? string.Empty;

        if (note.Contains("drc", StringComparison.OrdinalIgnoreCase)
            || id.Contains("drc", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (note.Contains("commentary", StringComparison.OrdinalIgnoreCase)
            || note.Contains("descriptive", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Non-original languages are less desirable as the default companion track.
        return string.IsNullOrEmpty(format.Language)
               || format.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
    }

    private static int CodecRank(string? codec)
    {
        if (string.IsNullOrWhiteSpace(codec) || codec.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return CodecPreference.Length;
        }

        var value = codec.Trim();
        for (var i = 0; i < CodecPreference.Length; i++)
        {
            if (value.StartsWith(CodecPreference[i], StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return CodecPreference.Length;
    }

    /// <summary>
    /// Chooses which option should be pre-selected when formats arrive.
    /// Returns null for an empty list.
    /// </summary>
    public static FormatOption? PickDefault(IReadOnlyList<FormatOption> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Count == 0 ? null : options[0];
    }
}
