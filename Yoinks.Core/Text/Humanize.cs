using System.Globalization;
using System.Text;

namespace Yoinks.Core.Text;

/// <summary>
/// Human-facing formatting helpers. Everything here is pure and unit-tested.
/// </summary>
public static class Humanize
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Formats a byte count the way a person reads it: "1.4 GB", "680 MB", "320 MB".
    /// Uses "~" only when the caller has flagged the value as approximate.
    /// </summary>
    public static string Bytes(long? bytes, bool approximate = false)
    {
        if (bytes is null || bytes <= 0)
        {
            return string.Empty;
        }

        var value = (double)bytes.Value;
        var unit = 0;
        ReadOnlySpan<string> units = ["B", "KB", "MB", "GB", "TB"];
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        // yt-dlp's own approximations are not precise; one decimal below 10 is enough.
        var text = value >= 10 || unit == 0
            ? Math.Round(value, 0, MidpointRounding.AwayFromZero).ToString("0", Inv)
            : value.ToString("0.0", Inv);

        var prefix = approximate ? "~" : string.Empty;
        return $"{prefix}{text} {units[unit]}";
    }

    /// <summary>Bytes-per-second as "1.2 MB/s".</summary>
    public static string Speed(double? bytesPerSecond)
    {
        if (bytesPerSecond is null || bytesPerSecond <= 0)
        {
            return string.Empty;
        }

        var whole = (long)Math.Round(bytesPerSecond.Value, MidpointRounding.AwayFromZero);
        return $"{Bytes(whole)}/s";
    }

    /// <summary>Duration as "1:02:03" or "2:07".</summary>
    public static string Duration(TimeSpan? duration)
    {
        if (duration is null || duration.Value <= TimeSpan.Zero)
        {
            return string.Empty;
        }

        var t = duration.Value;
        return t.TotalHours >= 1
            ? string.Create(Inv, $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}")
            : string.Create(Inv, $"{t.Minutes}:{t.Seconds:00}");
    }

    /// <summary>ETA as "1:02:03" or "2:07"; returns empty when unknown or non-positive.</summary>
    public static string Eta(long? seconds)
    {
        if (seconds is null || seconds <= 0)
        {
            return string.Empty;
        }

        return Duration(TimeSpan.FromSeconds(seconds.Value));
    }

    /// <summary>A 0..1 fraction as "43%".</summary>
    public static string Percent(double fraction)
    {
        var clamped = Math.Clamp(fraction, 0d, 1d);
        return (clamped * 100).ToString("0", Inv) + "%";
    }

    /// <summary>
    /// Formats the primary line for a format option:
    /// <c>1080p · ~1.4 GB · MP4 · H.264</c>.
    /// </summary>
    public static string FormatOptionLine(int? height, long? sizeBytes, bool approximate, string? ext, string? videoCodec)
    {
        var parts = new List<string>(4);

        if (height is > 0)
        {
            parts.Add(height.Value.ToString(Inv) + "p");
        }

        var size = Bytes(sizeBytes, approximate);
        parts.Add(size.Length > 0 ? size : "Размер неизвестен");

        if (!string.IsNullOrEmpty(ext))
        {
            parts.Add(ext.ToUpperInvariant());
        }

        var codec = FriendlyVideoCodec(videoCodec);
        if (codec.Length > 0)
        {
            parts.Add(codec);
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Maps yt-dlp vcodec strings to short, recognisable names.</summary>
    public static string FriendlyVideoCodec(string? vcodec)
    {
        if (string.IsNullOrWhiteSpace(vcodec) || vcodec.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var v = vcodec.Trim();
        if (v.StartsWith("avc1", StringComparison.OrdinalIgnoreCase) || v.StartsWith("avc3", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("h264", StringComparison.OrdinalIgnoreCase))
        {
            return "H.264";
        }

        if (v.StartsWith("hvc1", StringComparison.OrdinalIgnoreCase) || v.StartsWith("hev1", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("h265", StringComparison.OrdinalIgnoreCase) || v.StartsWith("hevc", StringComparison.OrdinalIgnoreCase))
        {
            return "HEVC";
        }

        if (v.StartsWith("av01", StringComparison.OrdinalIgnoreCase))
        {
            return "AV1";
        }

        if (v.StartsWith("vp09", StringComparison.OrdinalIgnoreCase) || v.StartsWith("vp9", StringComparison.OrdinalIgnoreCase))
        {
            return "VP9";
        }

        if (v.StartsWith("vp08", StringComparison.OrdinalIgnoreCase) || v.StartsWith("vp8", StringComparison.OrdinalIgnoreCase))
        {
            return "VP8";
        }

        return v;
    }

    /// <summary>Maps audio codec strings to short names for the details line.</summary>
    public static string FriendlyAudioCodec(string? acodec, string? language = null)
    {
        var codec = string.IsNullOrWhiteSpace(acodec) || acodec.Equals("none", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : acodec.Trim() switch
            {
                var a when a.StartsWith("mp4a", StringComparison.OrdinalIgnoreCase) => "AAC",
                var a when a.StartsWith("opus", StringComparison.OrdinalIgnoreCase) => "Opus",
                var a when a.StartsWith("vorbis", StringComparison.OrdinalIgnoreCase) => "Vorbis",
                var a when a.StartsWith("mp3", StringComparison.OrdinalIgnoreCase) => "MP3",
                var a when a.StartsWith("ec-3", StringComparison.OrdinalIgnoreCase) => "E-AC3",
                var a when a.StartsWith("ac-3", StringComparison.OrdinalIgnoreCase) => "AC3",
                var a => a,
            };

        return string.IsNullOrEmpty(language) ? codec : $"{codec} ({language})";
    }

    /// <summary>
    /// Truncates with an ellipsis, keeping the extension visible (used for long file names).
    /// </summary>
    public static string ShortenPath(string path, int maxLength = 64)
    {
        if (string.IsNullOrEmpty(path) || path.Length <= maxLength)
        {
            return path;
        }

        var ext = Path.GetExtension(path);
        if (ext.Length >= maxLength / 2)
        {
            return "…" + path[^(maxLength - 1)..];
        }

        var keep = maxLength - ext.Length - 1;
        return path[..Math.Max(1, keep)] + "…" + ext;
    }

    /// <summary>Compact "1,234" style counters used for view counts.</summary>
    public static string Count(long? value)
    {
        if (value is null || value < 0)
        {
            return string.Empty;
        }

        var n = value.Value;
        if (n < 1_000)
        {
            return n.ToString(Inv);
        }

        if (n < 1_000_000)
        {
            return (n / 1_000d).ToString("0.#", Inv) + " тыс.";
        }

        if (n < 1_000_000_000)
        {
            return (n / 1_000_000d).ToString("0.#", Inv) + " млн";
        }

        return (n / 1_000_000_000d).ToString("0.#", Inv) + " млрд";
    }

    /// <summary>Builds the "1080p · ~1.4 GB · MP4 · H.264" line for an option.</summary>
    public static string FormatOptionLine(Models.FormatOption option)
    {
        ArgumentNullException.ThrowIfNull(option);

        if (option.Kind == Models.FormatKind.AudioMp3)
        {
            var audioSize = Bytes(option.SizeBytes, option.SizeIsApproximate);
            var bits = new List<string> { "MP3" };
            if (audioSize.Length > 0)
            {
                bits.Add(audioSize);
            }

            var codec = FriendlyAudioCodec(option.AudioCodec);
            if (codec.Length > 0)
            {
                bits.Add(codec);
            }

            return string.Join(" · ", bits);
        }

        return FormatOptionLine(option.Height, option.SizeBytes, option.SizeIsApproximate, option.OutputExtension, option.VideoCodec);
    }

    /// <summary>Sanitises a string for the local diagnostic log (strips query/fragment).</summary>
    public static string RedactUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return "<unparseable-url>";
        }

        var builder = new StringBuilder();
        builder.Append(uri.Scheme).Append("://").Append(uri.Host);
        if (!uri.IsDefaultPort)
        {
            builder.Append(':').Append(uri.Port);
        }

        builder.Append(uri.AbsolutePath);
        return builder.ToString();
    }
}
