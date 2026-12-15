using System.Globalization;
using System.Text;

namespace Yoinks.Core.Files;

/// <summary>
/// Produces safe output file names and resolves collisions without ever overwriting
/// an existing user file.
/// </summary>
public static class FileNaming
{
    /// <summary>Characters Windows forbids in file names, plus control characters.</summary>
    private static readonly char[] InvalidChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Windows path component limit (MAX_PATH-compatible, conservative).</summary>
    public const int MaxFileNameLength = 180;

    /// <summary>
    /// Sanitises a title into a valid Windows file name stem (no extension).
    /// Never returns an empty string.
    /// </summary>
    public static string SanitizeStem(string? title)
    {
        var fallback = "video";

        if (string.IsNullOrWhiteSpace(title))
        {
            return fallback;
        }

        var builder = new StringBuilder(title.Length);
        foreach (var ch in title.Trim())
        {
            if (char.IsControl(ch) || Array.IndexOf(InvalidChars, ch) >= 0)
            {
                builder.Append(' ');
            }
            else
            {
                builder.Append(ch);
            }
        }

        var text = builder.ToString();

        // Collapse runs of whitespace produced by the substitutions above.
        text = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        // Windows strips trailing dots and spaces from file names; do it ourselves so the
        // name we report matches what the OS creates.
        text = text.TrimEnd('.', ' ');

        if (text.Length == 0)
        {
            return fallback;
        }

        if (text.Length > MaxFileNameLength)
        {
            text = text[..MaxFileNameLength].TrimEnd('.', ' ');
        }

        if (text.Length == 0)
        {
            return fallback;
        }

        // Reserved device names are illegal even with an extension.
        return ReservedNames.Contains(text) ? "_" + text : text;
    }

    /// <summary>Builds "Title [id].ext" — the id keeps different videos from colliding.</summary>
    public static string BuildFileName(string? title, string? videoId, string extension)
    {
        var stem = SanitizeStem(title);
        var ext = NormalizeExtension(extension);

        var id = string.IsNullOrWhiteSpace(videoId) ? string.Empty : SanitizeStem(videoId);
        var name = string.IsNullOrEmpty(id) || string.Equals(id, "unknown", StringComparison.OrdinalIgnoreCase)
            ? stem
            : $"{stem} [{id}]";

        if (name.Length + ext.Length + 1 > MaxFileNameLength)
        {
            var keep = Math.Max(1, MaxFileNameLength - ext.Length - 1 - (id.Length + 3));
            name = string.IsNullOrEmpty(id) || string.Equals(id, "unknown", StringComparison.OrdinalIgnoreCase)
                ? name[..Math.Min(name.Length, MaxFileNameLength - ext.Length - 1)].TrimEnd('.', ' ')
                : $"{stem[..Math.Min(stem.Length, keep)].TrimEnd('.', ' ')} [{id}]";
        }

        return $"{name}.{ext}";
    }

    /// <summary>
    /// Returns a path inside <paramref name="directory"/> that does not exist yet,
    /// appending " (2)", " (3)" … as needed. Never returns an existing path.
    /// </summary>
    public static string ResolveCollision(string directory, string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);

        var candidate = Path.Combine(directory, fileName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
        {
            return candidate;
        }

        for (var index = 2; index < 10_000; index++)
        {
            var numbered = string.Create(CultureInfo.InvariantCulture, $"{stem} ({index}){ext}");
            candidate = Path.Combine(directory, numbered);
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        // Practically unreachable; a GUID guarantees a non-colliding name.
        return Path.Combine(directory, $"{stem} ({Guid.NewGuid():N}){ext}");
    }

    /// <summary>Normalises an extension to lower-case without a leading dot.</summary>
    public static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return "bin";
        }

        var ext = extension.Trim().TrimStart('.');
        return ext.Length == 0 ? "bin" : ext.ToLowerInvariant();
    }

    /// <summary>
    /// Verifies that <paramref name="path"/> is safely inside <paramref name="root"/>.
    /// Used before any delete/move so we never touch files outside our own temp folder.
    /// </summary>
    public static bool IsInside(string root, string path)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var rootFull = Path.GetFullPath(root);
            var pathFull = Path.GetFullPath(path);

            if (string.Equals(rootFull, pathFull, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!rootFull.EndsWith(Path.DirectorySeparatorChar))
            {
                rootFull += Path.DirectorySeparatorChar;
            }

            return pathFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
