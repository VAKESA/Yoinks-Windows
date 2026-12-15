using System.Globalization;
using System.Text.Json;
using Yoinks.Core.Models;

namespace Yoinks.Core.YtDlp;

/// <summary>
/// Parses <c>yt-dlp --dump-single-json</c> output into <see cref="VideoInfo"/>.
/// Handles the playlist case explicitly: when the root object is a playlist, the first
/// entry that is actually downloadable becomes the result.
/// </summary>
public static class YtDlpJsonParser
{
    /// <summary>
    /// Parses raw JSON text. Returns null when the payload cannot be parsed at all;
    /// <paramref name="error"/> then carries a short reason.
    /// </summary>
    public static VideoInfo? TryParse(string json, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Пустой ответ движка.";
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
                MaxDepth = 64,
            });
        }
        catch (JsonException ex)
        {
            error = "Не удалось разобрать JSON от yt-dlp: " + ex.Message;
            return null;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "Ответ движка не является объектом JSON.";
                return null;
            }

            return ParseRoot(root, out error);
        }
    }

    private static VideoInfo? ParseRoot(JsonElement root, out string? error)
    {
        error = null;

        var type = GetString(root, "_type");
        var isPlaylist = string.Equals(type, "playlist", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(type, "multi_video", StringComparison.OrdinalIgnoreCase);

        JsonElement entry = root;
        var wasPlaylist = false;
        int? entryCount = null;

        if (isPlaylist)
        {
            wasPlaylist = true;
            if (root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                entryCount = entries.GetArrayLength();
                if (!TrySelectFirstUsableEntry(entries, out entry))
                {
                    error = "В плейлисте не оказалось доступных элементов.";
                    return null;
                }
            }
            else
            {
                error = "Плейлист не содержит элементов.";
                return null;
            }
        }

        var formats = ParseFormats(entry);
        var id = GetString(entry, "id") ?? GetString(root, "id");
        var title = GetString(entry, "title") ?? GetString(root, "title");

        if (string.IsNullOrWhiteSpace(id) && formats.Count == 0)
        {
            error = "В ответе движка нет ни идентификатора, ни форматов.";
            return null;
        }

        var duration = GetDouble(entry, "duration");
        var webpage = GetString(entry, "webpage_url") ?? GetString(root, "webpage_url");
        var resolvedUrl = GetString(entry, "webpage_url") ?? GetString(entry, "url") ?? webpage;

        return new VideoInfo
        {
            Id = id ?? "unknown",
            Title = string.IsNullOrWhiteSpace(title) ? "Без названия" : title,
            Uploader = GetString(entry, "uploader") ?? GetString(entry, "channel") ?? GetString(entry, "creator"),
            Duration = duration is { } d && d > 0 ? TimeSpan.FromSeconds(d) : null,
            WebpageUrl = webpage,
            ExtractorKey = GetString(entry, "extractor_key") ?? GetString(entry, "extractor"),
            ThumbnailUrl = GetString(entry, "thumbnail"),
            ViewCount = GetLong(entry, "view_count"),
            IsLive = GetBool(entry, "is_live"),
            Formats = formats,
            WasPlaylist = wasPlaylist,
            PlaylistEntryCount = entryCount,
            ResolvedUrl = resolvedUrl,
        };
    }

    /// <summary>
    /// Walks the playlist entries and returns the first one that has usable formats.
    /// Entry objects may be null, or may themselves be nested playlists; both are skipped.
    /// </summary>
    private static bool TrySelectFirstUsableEntry(JsonElement entries, out JsonElement selected)
    {
        selected = default;

        foreach (var candidate in entries.EnumerateArray())
        {
            if (candidate.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var entryType = GetString(candidate, "_type");
            if (string.Equals(entryType, "playlist", StringComparison.OrdinalIgnoreCase))
            {
                if (candidate.TryGetProperty("entries", out var nested) && nested.ValueKind == JsonValueKind.Array
                    && TrySelectFirstUsableEntry(nested, out var nestedSelected))
                {
                    selected = nestedSelected;
                    return true;
                }

                continue;
            }

            // Prefer entries that actually carry formats; fall back to the first object.
            if (candidate.TryGetProperty("formats", out var formats) && formats.ValueKind == JsonValueKind.Array
                && formats.GetArrayLength() > 0)
            {
                selected = candidate;
                return true;
            }

            if (selected.ValueKind != JsonValueKind.Object)
            {
                selected = candidate;
            }
        }

        return selected.ValueKind == JsonValueKind.Object;
    }

    private static List<RawFormat> ParseFormats(JsonElement entry)
    {
        var result = new List<RawFormat>();

        if (!entry.TryGetProperty("formats", out var formats) || formats.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var f in formats.EnumerateArray())
        {
            if (f.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var formatId = GetString(f, "format_id");
            if (string.IsNullOrWhiteSpace(formatId))
            {
                continue;
            }

            result.Add(new RawFormat
            {
                FormatId = formatId,
                FormatNote = GetString(f, "format_note"),
                Ext = GetString(f, "ext"),
                VCodec = GetString(f, "vcodec"),
                ACodec = GetString(f, "acodec"),
                VideoExt = GetString(f, "video_ext"),
                AudioExt = GetString(f, "audio_ext"),
                Width = GetInt(f, "width"),
                Height = GetInt(f, "height"),
                Fps = GetDouble(f, "fps"),
                Tbr = GetDouble(f, "tbr"),
                Abr = GetDouble(f, "abr"),
                Vbr = GetDouble(f, "vbr"),
                Filesize = GetLong(f, "filesize"),
                FilesizeApprox = GetLong(f, "filesize_approx"),
                Protocol = GetString(f, "protocol"),
                Language = GetString(f, "language"),
                DynamicRange = GetString(f, "dynamic_range"),
                AudioChannels = GetInt(f, "audio_channels"),
                Asr = GetDouble(f, "asr"),
                Resolution = GetString(f, "resolution"),
            });
        }

        return result;
    }

    // ---- tolerant primitive readers -------------------------------------------------

    internal static string? GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    internal static int? GetInt(JsonElement element, string name)
    {
        var d = GetDouble(element, name);
        if (d is null || !double.IsFinite(d.Value))
        {
            return null;
        }

        return (int)Math.Round(d.Value, MidpointRounding.AwayFromZero);
    }

    internal static long? GetLong(JsonElement element, string name)
    {
        var d = GetDouble(element, name);
        if (d is null || !double.IsFinite(d.Value) || d.Value < 0)
        {
            return null;
        }

        return (long)Math.Round(d.Value, MidpointRounding.AwayFromZero);
    }

    internal static double? GetDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Number when value.TryGetDouble(out var number):
                return number;
            case JsonValueKind.String:
                var raw = value.GetString();
                if (!string.IsNullOrWhiteSpace(raw)
                    && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }

                return null;
            default:
                return null;
        }
    }

    internal static bool GetBool(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.String => bool.TryParse(value.GetString(), out var parsed) && parsed,
            _ => false,
        };
    }
}
