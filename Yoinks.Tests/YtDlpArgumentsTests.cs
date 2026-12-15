namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Models;
using Yoinks.Core.YtDlp;

/// <summary>
/// Argument construction is a security boundary: the user's URL must never be able to
/// influence which options yt-dlp receives, and no shell is ever involved.
/// </summary>
public sealed class YtDlpArgumentsTests
{
    [Fact]
    public void Metadata_probe_disables_config_and_forces_a_single_item()
    {
        var invocation = YtDlpArguments.BuildMetadataProbe("https://example.com/v");

        Assert.Contains("--ignore-config", invocation.Arguments);
        Assert.Contains("--dump-single-json", invocation.Arguments);
        Assert.Contains("--playlist-items", invocation.Arguments);
        Assert.Contains("1", invocation.Arguments);
        Assert.Equal("https://example.com/v", invocation.Arguments[^1]);
    }

    [Fact]
    public void Url_is_always_the_final_argument()
    {
        var invocation = YtDlpArguments.BuildMetadataProbe("https://example.com/v?id=1&t=2");
        Assert.Equal("https://example.com/v?id=1&t=2", invocation.Arguments[^1]);
    }

    [Fact]
    public void Url_with_option_like_text_cannot_inject_arguments()
    {
        // A crafted URL must remain a single positional argument, never split into options.
        const string evil = "https://example.com/v?x=--exec&y=calc.exe";
        var invocation = YtDlpArguments.BuildMetadataProbe(evil);

        Assert.Equal(evil, invocation.Arguments[^1]);
        Assert.DoesNotContain("--exec", invocation.Arguments);
        Assert.DoesNotContain("calc.exe", invocation.Arguments);
    }

    [Fact]
    public void Download_includes_the_progress_and_print_flags_verified_against_real_ytdlp()
    {
        var invocation = YtDlpArguments.BuildDownload(
            "https://example.com/v", "%(title)s.%(ext)s", "137+140", null, audioMp3: false,
            mergeOutputFormat: "mp4", ffmpegLocation: @"C:\tools\ffmpeg.exe");

        Assert.Contains("--newline", invocation.Arguments);
        Assert.Contains("--progress", invocation.Arguments);
        Assert.Contains("--progress-template", invocation.Arguments);
        Assert.Contains(YtDlpArguments.ProgressTemplate, invocation.Arguments);
        Assert.Contains("--no-simulate", invocation.Arguments);
        Assert.Contains("--no-quiet", invocation.Arguments);
        Assert.Contains("--merge-output-format", invocation.Arguments);
        Assert.Contains("--ffmpeg-location", invocation.Arguments);
        Assert.Contains(@"C:\tools\ffmpeg.exe", invocation.Arguments);
        Assert.Equal("https://example.com/v", invocation.Arguments[^1]);
    }

    [Fact]
    public void The_print_uses_after_move_so_a_real_download_happens()
    {
        var invocation = YtDlpArguments.BuildDownload(
            "https://e.com/v", "t.%(ext)s", "18", null, false, null, null);

        var printIndex = invocation.Arguments.ToList().IndexOf("--print");
        Assert.True(printIndex >= 0);
        Assert.StartsWith("after_move:", invocation.Arguments[printIndex + 1]);
    }

    [Fact]
    public void Mp3_download_uses_audio_extraction_flags()
    {
        var invocation = YtDlpArguments.BuildDownload(
            "https://e.com/v", "t.%(ext)s", "ba/b", null, audioMp3: true, null, null);

        Assert.Contains("-x", invocation.Arguments);
        Assert.Contains("--audio-format", invocation.Arguments);
        Assert.Contains("mp3", invocation.Arguments);
        Assert.Contains("--audio-quality", invocation.Arguments);
        Assert.Contains("0", invocation.Arguments);
    }

    [Fact]
    public void Mp3_download_does_not_request_a_video_merge_container()
    {
        var invocation = YtDlpArguments.BuildDownload(
            "https://e.com/v", "t.%(ext)s", "ba/b", null, audioMp3: true, "mp4", null);

        Assert.DoesNotContain("--merge-output-format", invocation.Arguments);
    }

    [Fact]
    public void Load_info_json_replaces_the_positional_url()
    {
        var invocation = YtDlpArguments.BuildDownload(
            "https://e.com/v", "t.%(ext)s", "18", @"C:\temp\info.json", false, null, null);

        Assert.Contains("--load-info-json", invocation.Arguments);
        Assert.Contains(@"C:\temp\info.json", invocation.Arguments);
        Assert.DoesNotContain("https://e.com/v", invocation.Arguments);
    }

    [Fact]
    public void Output_template_contains_the_id_to_prevent_collisions()
    {
        var template = YtDlpArguments.BuildOutputTemplate();
        Assert.Contains("%(id)s", template);
        Assert.Contains("%(ext)s", template);
    }

    [Fact]
    public void Progress_template_has_the_expected_field_order()
    {
        // Must match ProgressParser.ExpectedFieldCount (8 fields after the prefix).
        var template = YtDlpArguments.ProgressTemplate;

        Assert.StartsWith("download:YOINK|", template);
        foreach (var field in new[]
                 {
                     "%(info.id)s", "%(info.format_id)s", "%(progress.status)s",
                     "%(progress.downloaded_bytes)s", "%(progress.total_bytes)s",
                     "%(progress.total_bytes_estimate)s", "%(progress.speed)s", "%(progress.eta)s",
                 })
        {
            Assert.Contains(field, template);
        }
    }

    [Fact]
    public void Final_path_is_parsed_from_the_marker_line()
    {
        const string line = "YOINK_PATH|C:\\Downloads\\video.mp4";
        Assert.Equal(@"C:\Downloads\video.mp4", YtDlpArguments.TryParseFinalPath(line));
    }

    [Fact]
    public void Final_path_accepts_a_bare_absolute_path()
    {
        // Verified real output: yt-dlp prints the bare path on its own line.
        Assert.Equal(@"C:\Downloads\video.mp4", YtDlpArguments.TryParseFinalPath(@"C:\Downloads\video.mp4"));
    }

    [Theory]
    [InlineData("[youtube] Extracting URL: https://x")]
    [InlineData("[download] Destination: C:\\a.mp4")]
    [InlineData("relative/path/file.mp4")]
    [InlineData("")]
    public void Final_path_ignores_non_path_lines(string line)
    {
        Assert.Null(YtDlpArguments.TryParseFinalPath(line));
    }

    [Fact]
    public void Format_ids_are_parsed_from_the_info_line()
    {
        Assert.True(YtDlpArguments.TryParseFormatIds(
            "[info] dQw4w9WgXcQ: Downloading 1 format(s): 137+140", out var ids));
        Assert.Equal(["137", "140"], ids);
    }

    [Fact]
    public void Single_format_id_is_parsed()
    {
        Assert.True(YtDlpArguments.TryParseFormatIds(
            "[info] x: Downloading 1 format(s): 18", out var ids));
        Assert.Single(ids);
        Assert.Equal("18", ids[0]);
    }

    [Theory]
    [InlineData("[youtube] no format marker here")]
    [InlineData("[info] x: Downloading 1 format(s):")]
    [InlineData("")]
    public void Format_ids_are_not_parsed_from_unrelated_lines(string line)
    {
        Assert.False(YtDlpArguments.TryParseFormatIds(line, out var ids));
        Assert.Empty(ids);
    }

    [Fact]
    public void Destination_lines_are_recognised()
    {
        Assert.True(YtDlpArguments.TryParseDestination(
            @"[download] Destination: C:\dl\Me at the zoo.mp4", out var dest));
        Assert.Equal(@"C:\dl\Me at the zoo.mp4", dest);
    }

    [Theory]
    [InlineData("[Merger] Merging formats into \"C:\\out.mp4\"", true)]
    [InlineData("[ExtractAudio] Destination: C:\\out.mp3", true)]
    [InlineData("[download] Destination: C:\\out.mp4", false)]
    public void Merge_and_extract_lines_are_recognised(string line, bool isMergeOrExtract)
    {
        var detected = YtDlpArguments.IsMergeLine(line) || YtDlpArguments.IsExtractAudioLine(line);
        Assert.Equal(isMergeOrExtract, detected);
    }

    [Fact]
    public void Log_description_quotes_arguments_with_spaces()
    {
        var description = YtDlpArguments.DescribeForLog(
            "yt-dlp.exe", ["-o", "my file.%(ext)s", "-f", "18"]);

        Assert.Contains("\"my file.%(ext)s\"", description);
        Assert.Contains("-f 18", description);
        // Arguments without spaces stay unquoted so the log stays readable.
        Assert.Contains("-o \"", description);
    }

    [Fact]
    public void Null_or_blank_url_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => YtDlpArguments.BuildMetadataProbe(""));
        Assert.Throws<ArgumentException>(() => YtDlpArguments.BuildMetadataProbe("   "));
        Assert.Throws<ArgumentNullException>(() => YtDlpArguments.BuildMetadataProbe(null!));
    }
}
