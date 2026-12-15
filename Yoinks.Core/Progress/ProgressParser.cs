using System.Globalization;
using Yoinks.Core.Models;

namespace Yoinks.Core.Progress;

/// <summary>
/// Decodes yt-dlp's structured progress stream. The template is emitted as
/// <c>YOINK|id|format_id|status|downloaded|total|total_estimate|speed|eta</c>.
/// Parsing is total: anything unparseable is ignored, never guessed.
/// </summary>
public static class ProgressParser
{
    /// <summary>Marker written by <c>--progress-template</c>; must match the engine's template.</summary>
    public const string Prefix = "YOINK|";

    /// <summary>
    /// Fields after the prefix, verified against real yt-dlp output:
    /// info.id | format_id | status | downloaded | total | total_estimate | speed | eta.
    /// </summary>
    public const int ExpectedFieldCount = 8;

    /// <summary>Splits a stream buffer into complete lines, returning the leftover tail.</summary>
    public static string[] DrainLines(ref string buffer, string chunk)
    {
        if (string.IsNullOrEmpty(chunk))
        {
            return [];
        }

        buffer += chunk;
        var parts = buffer.Split('\n');
        buffer = parts[^1];
        return parts.Length <= 1 ? [] : parts[..^1];
    }

    /// <summary>
    /// Attempts to parse one progress line. Returns false for any line that is not a
    /// well-formed progress record (including partial lines and unrelated stdout).
    /// </summary>
    public static bool TryParse(string? line, out ProgressSample sample)
    {
        sample = default;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var text = line.Trim();
        if (!text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var fields = text[Prefix.Length..].Split('|');
        if (fields.Length != ExpectedFieldCount)
        {
            return false;
        }

        // fields: 0=id 1=format_id 2=status 3=downloaded 4=total 5=total_estimate 6=speed 7=eta
        var status = fields[2];
        var downloaded = ParseLong(fields[3]);
        var total = ParseLong(fields[4]) ?? ParseLong(fields[5]);
        var speed = ParseDouble(fields[6]);
        var eta = ParseLong(fields[7]);

        sample = new ProgressSample(
            FormatId: NullIfPlaceholder(fields[1]),
            Status: NullIfPlaceholder(status),
            DownloadedBytes: downloaded,
            TotalBytes: total,
            SpeedBytesPerSecond: speed,
            EtaSeconds: eta);

        return true;
    }

    /// <summary>Converts one sample into a plain, single-stream progress record.</summary>
    public static DownloadProgress ToProgress(ProgressSample sample, int part = 1, int totalParts = 1)
    {
        double? fraction = null;
        if (sample.DownloadedBytes is { } downloaded && sample.TotalBytes is { } total && total > 0)
        {
            fraction = Math.Clamp(downloaded / (double)total, 0d, 1d);
        }

        return new DownloadProgress
        {
            Fraction = fraction,
            DownloadedBytes = sample.DownloadedBytes,
            TotalBytes = sample.TotalBytes,
            SpeedBytesPerSecond = sample.SpeedBytesPerSecond,
            EtaSeconds = sample.EtaSeconds,
            CurrentPart = part,
            TotalParts = totalParts,
            CurrentFormatId = sample.FormatId,
        };
    }

    internal static string? NullIfPlaceholder(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var v = value.Trim();
        return v is "NA" or "None" or "__NA__" or "null" or "N/A" ? null : v;
    }

    internal static long? ParseLong(string? value)
    {
        if (NullIfPlaceholder(value) is not { } v)
        {
            return null;
        }

        if (long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var direct))
        {
            return direct;
        }

        // yt-dlp may render very large byte counts in scientific notation.
        if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var asDouble)
            && double.IsFinite(asDouble) && asDouble >= 0)
        {
            return (long)Math.Round(asDouble);
        }

        return null;
    }

    internal static double? ParseDouble(string? value)
    {
        if (NullIfPlaceholder(value) is not { } v)
        {
            return null;
        }

        if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && double.IsFinite(parsed) && parsed > 0)
        {
            return parsed;
        }

        return null;
    }
}
