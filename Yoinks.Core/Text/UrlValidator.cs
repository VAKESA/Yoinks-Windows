using System.Diagnostics.CodeAnalysis;

namespace Yoinks.Core.Text;

/// <summary>
/// Strict, side-effect-free URL validation for pasted input.
/// </summary>
public static class UrlValidator
{
    // yt-dlp accepts a huge host list; we do not try to re-implement it.
    // We only require a syntactically valid absolute http(s) URL with a plausible host,
    // then let yt-dlp decide support. This avoids a fragile, stale host allowlist.
    public static bool IsValidHttpUrl([NotNullWhen(true)] string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        var text = candidate.Trim();

        // Reject embedded whitespace/newlines outright: a pasted block of text is not a link.
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch))
            {
                return false;
            }
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        // Require a dot in the host (or localhost) so "http://foo" is rejected as a typo,
        // while IP addresses and real domains pass.
        if (!uri.Host.Contains('.', StringComparison.Ordinal)
            && !uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            && !uri.Host.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Extracts exactly one usable link from arbitrary clipboard text.
    /// Returns false when there are zero links, several links, or the text is not clean.
    /// A single surrounding line still counts: people copy links with trailing newlines.
    /// </summary>
    public static bool TryExtractSingleUrl(string? clipboardText, out string url)
    {
        url = string.Empty;
        if (string.IsNullOrWhiteSpace(clipboardText))
        {
            return false;
        }

        var lines = clipboardText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static l => l.Length > 0)
            .ToArray();

        // More than one non-empty line: refuse rather than guess which one the user meant.
        if (lines.Length != 1)
        {
            return false;
        }

        var candidate = lines[0];

        // A line carrying extra words around the link is not a clean single link.
        if (candidate.Contains(' ', StringComparison.Ordinal))
        {
            return false;
        }

        if (!IsValidHttpUrl(candidate))
        {
            return false;
        }

        url = candidate;
        return true;
    }

    /// <summary>Normalised form used for de-duplication (lower-case scheme+host, trimmed).</summary>
    public static string Normalize(string url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri))
        {
            return string.Empty;
        }

        var builder = new UriBuilder(uri)
        {
            Scheme = uri.Scheme.ToLowerInvariant(),
            Host = uri.Host.ToLowerInvariant(),
        };

        return builder.Uri.AbsoluteUri;
    }

    /// <summary>Short host label for the UI ("YouTube", "TikTok", ...); null when unknown.</summary>
    public static string? PlatformLabel(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        return host switch
        {
            "youtube.com" or "youtu.be" or "m.youtube.com" or "music.youtube.com" => "YouTube",
            "x.com" or "twitter.com" or "mobile.twitter.com" => "X",
            "instagram.com" => "Instagram",
            "threads.net" or "threads.com" => "Threads",
            "tiktok.com" or "vm.tiktok.com" => "TikTok",
            "vimeo.com" => "Vimeo",
            "facebook.com" or "fb.watch" => "Facebook",
            "reddit.com" or "redd.it" => "Reddit",
            _ => host,
        };
    }
}
