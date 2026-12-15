namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Progress;

/// <summary>
/// Progress parsing must be total: real yt-dlp lines have a fixed field count and use "NA"
/// for unknown values. Anything malformed must be ignored rather than guessed.
/// </summary>
public sealed class ProgressParserTests
{
    // Real line captured from yt-dlp 2026.12.06 (see docs/probe/3.3-progress-single.stdout.txt).
    private const string RealLine =
        "YOINK|jNQXAC9IVRw|18|downloading|629172|629172|NA|306829.10712278745|0";

    [Fact]
    public void Parses_a_real_progress_line()
    {
        Assert.True(ProgressParser.TryParse(RealLine, out var sample));

        Assert.Equal("18", sample.FormatId);
        Assert.Equal("downloading", sample.Status);
        Assert.Equal(629172, sample.DownloadedBytes);
        Assert.Equal(629172, sample.TotalBytes);
        Assert.Equal(306829.10712278745, sample.SpeedBytesPerSecond!.Value, 3);
        Assert.Equal(0, sample.EtaSeconds);
        Assert.False(sample.IsFinished);
    }

    [Fact]
    public void Falls_back_to_total_estimate_when_total_is_na()
    {
        const string line = "YOINK|id|137|downloading|1024|NA|2048|1000.5|42";
        Assert.True(ProgressParser.TryParse(line, out var sample));

        Assert.Equal(1024, sample.DownloadedBytes);
        Assert.Equal(2048, sample.TotalBytes);
        Assert.Equal(42, sample.EtaSeconds);
    }

    [Fact]
    public void Detects_finished_status()
    {
        const string line = "YOINK|id|18|finished|629172|629172|NA|1940661.47|NA";
        Assert.True(ProgressParser.TryParse(line, out var sample));
        Assert.True(sample.IsFinished);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[download] Destination: C:\\file.mp4")]
    [InlineData("YOINK|")]
    [InlineData("YOINK|too|few|fields")]
    [InlineData("YOINK|a|b|c|d|e|f|g|h|i")]
    [InlineData("not a progress line at all")]
    public void Rejects_non_progress_lines(string? line)
    {
        Assert.False(ProgressParser.TryParse(line, out _));
    }

    [Fact]
    public void Accepts_extremely_long_real_progress_line()
    {
        // The 100-line capture contains lines with full float precision.
        const string line = "YOINK|dQw4w9WgXcQ|18|downloading|11829048|11829048|NA|307107.99931482365|0";
        Assert.True(ProgressParser.TryParse(line, out var sample));
        Assert.Equal(11829048, sample.DownloadedBytes);
    }

    [Theory]
    [InlineData("NA")]
    [InlineData("None")]
    [InlineData("null")]
    [InlineData("")]
    public void Treats_placeholders_as_unknown(string placeholder)
    {
        var line = $"YOINK|id|18|downloading|{placeholder}|{placeholder}|{placeholder}|{placeholder}|{placeholder}";
        Assert.True(ProgressParser.TryParse(line, out var sample));
        Assert.Null(sample.DownloadedBytes);
        Assert.Null(sample.TotalBytes);
        Assert.Null(sample.SpeedBytesPerSecond);
        Assert.Null(sample.EtaSeconds);
    }

    [Fact]
    public void ToProgress_computes_fraction_from_real_totals()
    {
        const string line = "YOINK|id|18|downloading|500|1000|NA|100|5";
        Assert.True(ProgressParser.TryParse(line, out var sample));

        var progress = ProgressParser.ToProgress(sample);
        Assert.Equal(0.5, progress.Fraction!.Value, 6);
        Assert.False(progress.IsIndeterminate);
    }

    [Fact]
    public void ToProgress_is_indeterminate_without_a_total()
    {
        const string line = "YOINK|id|18|downloading|500|NA|NA|100|5";
        Assert.True(ProgressParser.TryParse(line, out var sample));

        var progress = ProgressParser.ToProgress(sample);
        Assert.Null(progress.Fraction);
        Assert.True(progress.IsIndeterminate);
    }

    [Fact]
    public void ToProgress_clamps_fraction_when_downloaded_exceeds_total()
    {
        const string line = "YOINK|id|18|downloading|2000|1000|NA|100|5";
        Assert.True(ProgressParser.TryParse(line, out var sample));

        var progress = ProgressParser.ToProgress(sample);
        Assert.Equal(1d, progress.Fraction!.Value, 6);
    }

    [Fact]
    public void DrainLines_keeps_partial_tail()
    {
        var buffer = string.Empty;

        var first = ProgressParser.DrainLines(ref buffer, "YOINK|a\nYOINK|b\npart");
        Assert.Equal(2, first.Length);
        Assert.Equal("part", buffer);

        var second = ProgressParser.DrainLines(ref buffer, "ial\n");
        Assert.Single(second);
        Assert.Equal("partial", second[0]);
        Assert.Equal(string.Empty, buffer);
    }

    [Fact]
    public void DrainLines_returns_nothing_for_incomplete_line()
    {
        var buffer = string.Empty;
        var lines = ProgressParser.DrainLines(ref buffer, "YOINK|half");
        Assert.Empty(lines);
        Assert.Equal("YOINK|half", buffer);
    }
}
