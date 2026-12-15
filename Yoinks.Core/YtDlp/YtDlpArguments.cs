using System.Text;
using Yoinks.Core.Models;

namespace Yoinks.Core.YtDlp;

/// <summary>
/// Arguments handed to yt-dlp. Kept as a value type so argument construction is pure,
/// testable, and can never be built by string concatenation from user input.
/// </summary>
public sealed record YtDlpInvocation(IReadOnlyList<string> Arguments, string? Description = null);

/// <summary>
/// Builds yt-dlp command lines. Every argument is a separate list entry (never a single
/// concatenated string), and the user URL is always the final positional argument so it
/// cannot influence the option list.
/// </summary>
public static class YtDlpArguments
{
    /// <summary>Marker that starts a structured progress line.</summary>
    public const string ProgressPrefix = "YOINK|";

    /// <summary>The exact progress template; field order is asserted by unit tests.</summary>
    public const string ProgressTemplate =
        "download:YOINK|%(info.id)s|%(info.format_id)s|%(progress.status)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s";

    /// <summary>Marker used when printing the final file path after the move step.</summary>
    public const string FilePathMarker = "YOINK_PATH|";

    /// <summary>
    /// Metadata probe: dump one JSON object for a single item. <c>--playlist-items 1</c> is
    /// what actually collapses a playlist to its first entry (verified behaviour);
    /// <c>--no-playlist</c> alone is not sufficient for every URL shape.
    /// </summary>
    public static YtDlpInvocation BuildMetadataProbe(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        return new YtDlpInvocation(
            [
                "--ignore-config",
                "--no-playlist",
                "--playlist-items", "1",
                "--no-warnings",
                "--no-progress",
                "--newline",
                "--dump-single-json",
                url,
            ],
            "metadata");
    }

    /// <summary>
    /// Download invocation.
    /// </summary>
    /// <param name="url">Page URL (used when no metadata JSON is supplied).</param>
    /// <param name="outputTemplate">yt-dlp output template (already a single argument).</param>
    /// <param name="formatSelector">Concrete <c>-f</c> selector built from real format ids.</param>
    /// <param name="loadInfoJsonPath">Reuse the probe's JSON instead of re-extracting.</param>
    /// <param name="audioMp3">True to extract MP3 instead of downloading video.</param>
    /// <param name="mergeOutputFormat">Container to mux into, e.g. <c>mp4</c>.</param>
    /// <param name="ffmpegLocation">Directory containing ffmpeg.exe (yt-dlp accepts a dir or a file).</param>
    public static YtDlpInvocation BuildDownload(
        string url,
        string outputTemplate,
        string formatSelector,
        string? loadInfoJsonPath,
        bool audioMp3,
        string? mergeOutputFormat,
        string? ffmpegLocation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputTemplate);
        ArgumentException.ThrowIfNullOrWhiteSpace(formatSelector);

        var args = new List<string>
        {
            "--ignore-config",
            "--no-playlist",
            "--no-warnings",
            "--newline",
            // --print implies --quiet, which would suppress the progress stream;
            // --progress + --no-quiet keeps the structured progress lines alive.
            "--no-quiet",
            "--progress",
            "--progress-template", ProgressTemplate,
            "--no-simulate",
            "--print", "after_move:" + FilePathMarker + "%(filepath)s",
            "-o", outputTemplate,
            "-f", formatSelector,
        };

        if (audioMp3)
        {
            // Standard audio extraction: -x --audio-format mp3 --audio-quality 0.
            args.Add("-x");
            args.Add("--audio-format");
            args.Add("mp3");
            args.Add("--audio-quality");
            args.Add("0");
        }
        else if (!string.IsNullOrWhiteSpace(mergeOutputFormat))
        {
            args.Add("--merge-output-format");
            args.Add(mergeOutputFormat);
        }

        if (!string.IsNullOrWhiteSpace(loadInfoJsonPath))
        {
            args.Add("--load-info-json");
            args.Add(loadInfoJsonPath);
        }

        if (!string.IsNullOrWhiteSpace(ffmpegLocation))
        {
            args.Add("--ffmpeg-location");
            args.Add(ffmpegLocation);
        }

        // The page URL is only needed when we are not replaying saved metadata.
        if (string.IsNullOrWhiteSpace(loadInfoJsonPath))
        {
            args.Add(url);
        }

        return new YtDlpInvocation(args, audioMp3 ? "download-mp3" : "download-video");
    }

    /// <summary>
    /// Output template: keep the title readable but bound its length, and always append
    /// the id so two different videos with the same title cannot collide.
    /// </summary>
    public static string BuildOutputTemplate() => "%(title).80s [%(id)s].%(ext)s";

    /// <summary>Reads a version argument list (used by ToolLocator / settings validation).</summary>
    public static YtDlpInvocation BuildVersion() => new(["--version"], "version");

    /// <summary>
    /// Extracts the final path from a <c>after_move</c> print line.
    /// Returns null for any other output.
    /// </summary>
    public static string? TryParseFinalPath(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var text = line.Trim();
        if (text.StartsWith(FilePathMarker, StringComparison.Ordinal))
        {
            text = text[FilePathMarker.Length..].Trim();
        }
        else if (!Path.IsPathRooted(text))
        {
            return null;
        }

        text = text.Trim('"').Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>
    /// Detects a "Downloading N format(s): a+b" line so the aggregator knows how many
    /// streams to expect. Parsing ids (not the English wording) keeps this robust.
    /// </summary>
    public static bool TryParseFormatIds(string? line, out string[] formatIds)
    {
        formatIds = [];
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        const string marker = "format(s):";
        var index = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return false;
        }

        var tail = line[(index + marker.Length)..].Trim();
        if (tail.Length == 0)
        {
            return false;
        }

        var ids = tail.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (ids.Length == 0)
        {
            return false;
        }

        formatIds = ids;
        return true;
    }

    /// <summary>True for lines announcing a merge step.</summary>
    public static bool IsMergeLine(string? line) =>
        line is not null && line.Contains("[Merger]", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for lines announcing audio extraction.</summary>
    public static bool IsExtractAudioLine(string? line) =>
        line is not null && line.Contains("[ExtractAudio]", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for <c>[download] Destination:</c> lines.</summary>
    public static bool TryParseDestination(string? line, out string destination)
    {
        destination = string.Empty;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        const string marker = "[download] Destination:";
        var text = line.Trim();
        if (!text.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        destination = text[marker.Length..].Trim();
        return destination.Length > 0;
    }

    /// <summary>Builds a human-readable command line for the log (arguments are quoted).</summary>
    public static string DescribeForLog(string executable, IReadOnlyList<string> arguments)
    {
        var builder = new StringBuilder(executable);
        foreach (var arg in arguments)
        {
            builder.Append(' ');
            var needsQuotes = arg.Length == 0 || arg.Any(char.IsWhiteSpace);
            if (needsQuotes)
            {
                builder.Append('"').Append(arg).Append('"');
            }
            else
            {
                builder.Append(arg);
            }
        }

        return builder.ToString();
    }
}
