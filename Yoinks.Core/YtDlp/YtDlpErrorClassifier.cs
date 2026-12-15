using Yoinks.Core.Models;

namespace Yoinks.Core.YtDlp;

/// <summary>
/// Classifies yt-dlp/FFmpeg failures into a <see cref="DownloadErrorKind"/> plus a
/// user-facing Russian message. Classification uses observed stderr markers, not just
/// the exit code, because a non-zero exit means very different things.
/// </summary>
public static class YtDlpErrorClassifier
{
    /// <summary>Result of classifying one failure.</summary>
    public readonly record struct Classification(
        DownloadErrorKind Kind,
        string UserMessage,
        string CleanTechnicalDetail,
        bool IsTransient)
    {
        public bool IsToolProblem => Kind is DownloadErrorKind.FfmpegMissing
            or DownloadErrorKind.ToolMissing
            or DownloadErrorKind.JavaScriptRuntimeMissing;
    }

    /// <summary>
    /// The "ERROR:" lines from yt-dlp stderr only, with the noisy prefix stripped.
    /// Keeps technical detail short enough for a log file and free of stream URLs.
    /// </summary>
    public static IReadOnlyList<string> ExtractErrorLines(string? stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr))
        {
            return [];
        }

        var lines = new List<string>();
        foreach (var raw in stderr.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var index = line.IndexOf("ERROR:", StringComparison.Ordinal);
            if (index < 0)
            {
                continue;
            }

            var text = line[(index + "ERROR:".Length)..].Trim();
            text = StripExtractorPrefix(text);
            if (text.Length > 0)
            {
                lines.Add(text);
            }
        }

        return lines;
    }

    /// <summary>Removes a leading "[extractor] " tag so messages read naturally.</summary>
    private static string StripExtractorPrefix(string text)
    {
        if (!text.StartsWith('['))
        {
            return text;
        }

        var close = text.IndexOf(']');
        if (close <= 1)
        {
            return text;
        }

        return text[(close + 1)..].Trim();
    }

    /// <summary>
    /// Classifies a failed run.
    /// </summary>
    /// <param name="exitCode">Process exit code.</param>
    /// <param name="stderr">Captured stderr.</param>
    /// <param name="stdout">Captured stdout (sometimes carries the meaningful error).</param>
    /// <param name="duringPostProcessing">True when the failure happened after transfer finished.</param>
    /// <param name="cancelled">True when the user cancelled.</param>
    public static Classification Classify(
        int exitCode,
        string? stderr,
        string? stdout = null,
        bool duringPostProcessing = false,
        bool cancelled = false)
    {
        if (cancelled)
        {
            return new Classification(DownloadErrorKind.UserCancelled, "Загрузка отменена.", string.Empty, false);
        }

        var errorLines = ExtractErrorLines(stderr);
        var haystack = string.Join('\n', errorLines).ToLowerInvariant();
        if (haystack.Length == 0)
        {
            haystack = (stderr ?? string.Empty).ToLowerInvariant();
        }

        var combined = haystack + "\n" + (stdout ?? string.Empty).ToLowerInvariant();
        var technical = errorLines.Count > 0 ? string.Join(" | ", errorLines.Take(3)) : Truncate(stderr, 400);

        // --- missing tools -----------------------------------------------------------
        if (Contains(combined, "ffmpeg") && (Contains(combined, "not found") || Contains(combined, "not installed")
            || Contains(combined, "не найден") || Contains(combined, "is not recognized")))
        {
            return new Classification(
                DownloadErrorKind.FfmpegMissing,
                "Для объединения видео и аудио требуется FFmpeg. Укажите путь к ffmpeg.exe в настройках.",
                technical,
                false);
        }

        if (Contains(combined, "ffprobe") && (Contains(combined, "not found") || Contains(combined, "not installed")))
        {
            return new Classification(
                DownloadErrorKind.FfmpegMissing,
                "Не найден ffprobe.exe. Он входит в тот же пакет, что и FFmpeg.",
                technical,
                false);
        }

        if (Contains(combined, "ffmpeg") && Contains(combined, "postprocessing"))
        {
            return new Classification(
                duringPostProcessing ? DownloadErrorKind.AudioExtractionFailed : DownloadErrorKind.MergeFailed,
                "Не удалось обработать файл (FFmpeg). Проверьте установку FFmpeg.",
                technical,
                false);
        }

        // --- JavaScript runtime ------------------------------------------------------
        if (Contains(combined, "js runtime") || Contains(combined, "javascript runtime")
            || Contains(combined, "deno") || Contains(combined, "ejs")
            || Contains(combined, "signature extraction") || Contains(combined, "nsig"))
        {
            return new Classification(
                DownloadErrorKind.JavaScriptRuntimeMissing,
                "Для полноценной поддержки YouTube нужен JavaScript runtime (Deno). Установите его и укажите путь в настройках.",
                technical,
                false);
        }

        // --- network -----------------------------------------------------------------
        if (Contains(combined, "getaddrinfo") || Contains(combined, "name or service not known")
            || Contains(combined, "temporary failure in name resolution") || Contains(combined, "no address associated")
            || Contains(combined, "nodename nor servname") || Contains(combined, "failed to resolve"))
        {
            return new Classification(
                DownloadErrorKind.NetworkUnavailable,
                "Не удалось получить данные. Проверьте подключение к интернету.",
                technical,
                true);
        }

        if (Contains(combined, "timed out") || Contains(combined, "timeout")
            || Contains(combined, "connection reset") || Contains(combined, "connection refused")
            || Contains(combined, "connection aborted") || Contains(combined, "network is unreachable")
            || Contains(combined, "ssl") || Contains(combined, "handshake")
            || Contains(combined, "unable to connect"))
        {
            return new Classification(
                DownloadErrorKind.ConnectionFailed,
                "Не удалось подключиться к серверу. Проверьте подключение и повторите попытку.",
                technical,
                true);
        }

        // --- access restrictions -----------------------------------------------------
        if (Contains(combined, "sign in to confirm") || Contains(combined, "confirm your age")
            || Contains(combined, "age-restricted") || Contains(combined, "login required")
            || Contains(combined, "authentication") || Contains(combined, "private video")
            || Contains(combined, "members-only") || Contains(combined, "this video is private")
            || Contains(combined, "available in your country") || Contains(combined, "geo restriction")
            || Contains(combined, "blocked in your country") || Contains(combined, "bot")
            || Contains(combined, "cookies") || Contains(combined, "rate-limit") || Contains(combined, "429")
            || Contains(combined, "http error 403") || Contains(combined, "403: forbidden")
            || Contains(combined, "unable to download video data"))
        {
            return new Classification(
                DownloadErrorKind.AccessRestricted,
                "Платформа ограничила доступ к этому материалу либо срок действия ссылки на поток истёк. Попробуйте получить форматы заново.",
                technical,
                true);
        }

        // --- unavailable / unsupported ----------------------------------------------
        if (Contains(combined, "unsupported url") || Contains(combined, "no suitable extractor")
            || Contains(combined, "is not a valid url"))
        {
            return new Classification(
                DownloadErrorKind.UnsupportedUrl,
                "Этот адрес не поддерживается. Вставьте ссылку на видео или публикацию.",
                technical,
                false);
        }

        if (Contains(combined, "video unavailable") || Contains(combined, "this video is unavailable")
            || Contains(combined, "does not exist") || Contains(combined, "has been removed")
            || Contains(combined, "http error 404") || Contains(combined, "not found")
            || Contains(combined, "unable to download webpage") || Contains(combined, "no video formats"))
        {
            return new Classification(
                DownloadErrorKind.Unavailable,
                "Материал недоступен: возможно, он удалён или скрыт автором.",
                technical,
                false);
        }

        // --- disk / permissions ------------------------------------------------------
        if (Contains(combined, "no space left") || Contains(combined, "disk full")
            || Contains(combined, "not enough space"))
        {
            return new Classification(
                DownloadErrorKind.DiskFull,
                "Недостаточно свободного места на диске.",
                technical,
                false);
        }

        if (Contains(combined, "permission denied") || Contains(combined, "access is denied")
            || Contains(combined, "unauthorizedaccess") || Contains(combined, "errno 13"))
        {
            return new Classification(
                DownloadErrorKind.AccessDenied,
                "Нет доступа к папке. Выберите другую папку для сохранения в настройках.",
                technical,
                false);
        }

        // --- post-processing specific ------------------------------------------------
        if (duringPostProcessing)
        {
            return new Classification(
                DownloadErrorKind.MergeFailed,
                "Не удалось завершить обработку файла.",
                technical,
                false);
        }

        if (exitCode != 0)
        {
            return new Classification(
                DownloadErrorKind.YtDlpFailed,
                "Не удалось выполнить загрузку. Подробности сохранены в журнале.",
                technical,
                false);
        }

        return new Classification(DownloadErrorKind.Unknown, "Не удалось выполнить операцию.", technical, false);
    }

    private static bool Contains(string haystack, string needle) => haystack.Contains(needle, StringComparison.Ordinal);

    /// <summary>Shortens text for logs without cutting mid-word where avoidable.</summary>
    public static string Truncate(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var trimmed = text.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength] + "…";
    }
}
