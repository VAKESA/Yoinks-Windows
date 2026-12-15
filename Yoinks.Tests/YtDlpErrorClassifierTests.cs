namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Models;
using Yoinks.Core.YtDlp;

/// <summary>
/// Error classification turns raw stderr into a cause the user can act on. The inputs here
/// are the real strings captured in the probe logs, not invented ones.
/// </summary>
public sealed class YtDlpErrorClassifierTests
{
    [Fact]
    public void Classifies_missing_ffmpeg()
    {
        const string stderr =
            "ERROR: Postprocessing: ffmpeg not found. Please install or provide the path using --ffmpeg-location";

        var result = YtDlpErrorClassifier.Classify(1, stderr);

        Assert.Equal(DownloadErrorKind.FfmpegMissing, result.Kind);
        Assert.Contains("FFmpeg", result.UserMessage);
    }

    [Fact]
    public void Classifies_dns_failure()
    {
        const string stderr =
            "ERROR: [generic] Unable to download webpage: <urlopen error [Errno 11001] getaddrinfo failed>";

        var result = YtDlpErrorClassifier.Classify(1, stderr);

        Assert.Equal(DownloadErrorKind.NetworkUnavailable, result.Kind);
        Assert.True(result.IsTransient);
    }

    [Fact]
    public void Classifies_connection_refused()
    {
        const string stderr = "ERROR: Unable to download video data: <urlopen error [Errno 111] Connection refused>";
        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.ConnectionFailed, result.Kind);
    }

    [Fact]
    public void Classifies_stream_url_expiry()
    {
        // Reproduced by the probe: a stale expire parameter yields HTTP 403.
        const string stderr = "ERROR: unable to download video data: HTTP Error 403: Forbidden";
        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.AccessRestricted, result.Kind);
    }

    [Fact]
    public void Classifies_geo_restriction_as_access_restricted()
    {
        const string stderr =
            "ERROR: [youtube] 8c7KOGxeY3w: The uploader has not made this video available in your country";

        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.AccessRestricted, result.Kind);
    }

    [Fact]
    public void Classifies_missing_javascript_runtime()
    {
        const string stderr = "WARNING: No supported JavaScript runtime could be found for signature extraction";

        var result = YtDlpErrorClassifier.Classify(1, stderr);

        Assert.Equal(DownloadErrorKind.JavaScriptRuntimeMissing, result.Kind);
        Assert.Contains("Deno", result.UserMessage);
    }

    [Fact]
    public void Classifies_unsupported_url()
    {
        const string stderr = "ERROR: Unsupported URL: https://example.com/page";
        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.UnsupportedUrl, result.Kind);
    }

    [Fact]
    public void Classifies_unavailable_video()
    {
        const string stderr = "ERROR: [youtube] x: Video unavailable";
        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.Unavailable, result.Kind);
    }

    [Fact]
    public void Classifies_disk_full()
    {
        const string stderr = "ERROR: unable to write data: [Errno 28] No space left on device";
        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.DiskFull, result.Kind);
    }

    [Fact]
    public void Classifies_permission_denied()
    {
        const string stderr = "ERROR: unable to open for writing: [Errno 13] Permission denied";
        var result = YtDlpErrorClassifier.Classify(1, stderr);
        Assert.Equal(DownloadErrorKind.AccessDenied, result.Kind);
    }

    [Fact]
    public void Classifies_cancellation_separately_from_failure()
    {
        var result = YtDlpErrorClassifier.Classify(-1, "some stderr", cancelled: true);
        Assert.Equal(DownloadErrorKind.UserCancelled, result.Kind);
    }

    [Fact]
    public void Unclassified_failure_is_reported_as_ytdlp_failed()
    {
        var result = YtDlpErrorClassifier.Classify(1, "ERROR: something entirely unexpected happened");
        Assert.Equal(DownloadErrorKind.YtDlpFailed, result.Kind);
    }

    [Fact]
    public void Post_processing_failure_is_classified_as_merge_failure()
    {
        var result = YtDlpErrorClassifier.Classify(
            1, "ERROR: something failed", duringPostProcessing: true);

        Assert.Equal(DownloadErrorKind.MergeFailed, result.Kind);
    }

    [Fact]
    public void Extracts_only_error_lines_and_strips_the_extractor_prefix()
    {
        const string stderr = """
        [youtube] Extracting URL: https://example.com/v
        [youtube] x: Downloading webpage
        ERROR: [youtube] x: Video unavailable
        WARNING: something harmless
        """;

        var lines = YtDlpErrorClassifier.ExtractErrorLines(stderr);

        Assert.Single(lines);
        Assert.Equal("x: Video unavailable", lines[0]);
    }

    [Fact]
    public void ExtractErrorLines_handles_empty_input()
    {
        Assert.Empty(YtDlpErrorClassifier.ExtractErrorLines(null));
        Assert.Empty(YtDlpErrorClassifier.ExtractErrorLines(""));
        Assert.Empty(YtDlpErrorClassifier.ExtractErrorLines("[youtube] no errors here"));
    }

    [Fact]
    public void Truncate_shortens_without_throwing()
    {
        Assert.Equal("abc", YtDlpErrorClassifier.Truncate("abc", 10));
        Assert.Equal("", YtDlpErrorClassifier.Truncate(null, 10));
        Assert.EndsWith("…", YtDlpErrorClassifier.Truncate(new string('a', 100), 10));
    }

    [Fact]
    public void Tool_problems_are_flagged()
    {
        var ffmpeg = YtDlpErrorClassifier.Classify(1, "ERROR: ffmpeg not found");
        Assert.True(ffmpeg.IsToolProblem);

        var generic = YtDlpErrorClassifier.Classify(1, "ERROR: video unavailable");
        Assert.False(generic.IsToolProblem);
    }

    [Fact]
    public void Every_classification_has_a_user_message()
    {
        var inputs = new[]
        {
            "ERROR: ffmpeg not found",
            "ERROR: getaddrinfo failed",
            "ERROR: Connection refused",
            "ERROR: Video unavailable",
            "ERROR: Unsupported URL",
            "ERROR: No space left on device",
            "ERROR: Permission denied",
            "ERROR: unclassified",
            "",
        };

        foreach (var input in inputs)
        {
            var result = YtDlpErrorClassifier.Classify(1, input);
            Assert.False(string.IsNullOrWhiteSpace(result.UserMessage), $"no message for: {input}");
        }
    }
}
