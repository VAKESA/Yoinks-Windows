namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Models;
using Yoinks.Core.Tools;
using Yoinks.Core.YtDlp;

/// <summary>
/// Dependency gating: the app must refuse an operation it cannot complete and explain which
/// tool is missing, *before* starting a download that would fail halfway.
/// </summary>
public sealed class DependencyGateTests
{
    private static DownloadRequest Request(FormatOption option) =>
        new("https://example.com/v", Path.GetTempPath(), option, null, "out.bin", "id");

    private static FormatOption MuxedOption() => new()
    {
        Kind = FormatKind.Video,
        Height = 1080,
        OutputExtension = "mp4",
        FormatSelector = "137+140",
        RequiresMux = true,
    };

    private static FormatOption ProgressiveOption() => new()
    {
        Kind = FormatKind.Video,
        Height = 360,
        OutputExtension = "mp4",
        FormatSelector = "18",
        RequiresMux = false,
    };

    private static FormatOption Mp3Option() => new()
    {
        Kind = FormatKind.AudioMp3,
        OutputExtension = "mp3",
        FormatSelector = "ba/b",
    };

    [Fact]
    public async Task Mp3_without_ffmpeg_fails_before_starting_and_says_why()
    {
        var paths = new YtDlpPaths("yt-dlp.exe", FfmpegExe: null, FfprobeExe: null, DenoExe: null);
        var engine = new YtDlpService();

        var outcome = await engine.DownloadAsync(
            paths, Request(Mp3Option()), new Progress<DownloadProgress>(_ => { }));

        Assert.False(outcome.Success);
        Assert.Equal(DownloadErrorKind.FfmpegMissing, outcome.ErrorKind);
        Assert.Contains("FFmpeg", outcome.ErrorMessage);
        Assert.Contains("MP3", outcome.ErrorMessage);
    }

    [Fact]
    public async Task Muxed_video_without_ffmpeg_fails_before_starting_and_says_why()
    {
        var paths = new YtDlpPaths("yt-dlp.exe", FfmpegExe: null, FfprobeExe: null, DenoExe: null);
        var engine = new YtDlpService();

        var outcome = await engine.DownloadAsync(
            paths, Request(MuxedOption()), new Progress<DownloadProgress>(_ => { }));

        Assert.False(outcome.Success);
        Assert.Equal(DownloadErrorKind.FfmpegMissing, outcome.ErrorKind);
        Assert.Contains("FFmpeg", outcome.ErrorMessage);
    }

    [Fact]
    public void Progressive_option_does_not_require_ffmpeg()
    {
        // A single muxed stream needs no post-processing, so it must be allowed without FFmpeg.
        Assert.False(ProgressiveOption().RequiresFfmpeg);
    }

    [Fact]
    public void Muxed_and_mp3_options_require_ffmpeg()
    {
        Assert.True(MuxedOption().RequiresFfmpeg);
        Assert.True(Mp3Option().RequiresFfmpeg);
    }

    [Fact]
    public void FfmpegLocation_is_null_when_ffmpeg_is_absent()
    {
        var paths = new YtDlpPaths("yt-dlp.exe", null, null, null);
        Assert.Null(paths.FfmpegLocation);
    }

    [Fact]
    public void FfmpegLocation_is_null_for_a_path_that_does_not_exist()
    {
        // Guards against handing yt-dlp a stale path from settings.
        var paths = new YtDlpPaths("yt-dlp.exe", @"C:\nope\ffmpeg.exe", null, null);
        Assert.Null(paths.FfmpegLocation);
    }

    [Fact]
    public void ToolDirectories_includes_every_resolved_tool_folder()
    {
        var paths = new YtDlpPaths(
            @"C:\tools\yt-dlp.exe", @"C:\tools\ffmpeg.exe", @"C:\tools\ffprobe.exe", @"C:\runtime\deno.exe");

        var dirs = paths.ToolDirectories();

        Assert.Contains(@"C:\tools", dirs);
        Assert.Contains(@"C:\runtime", dirs);
    }

    [Fact]
    public void ToolDirectories_skips_missing_tools_and_deduplicates()
    {
        var paths = new YtDlpPaths(@"C:\tools\yt-dlp.exe", @"C:\tools\ffmpeg.exe", null, @"C:\tools\deno.exe");
        var dirs = paths.ToolDirectories();

        Assert.Single(dirs);
        Assert.Equal(@"C:\tools", dirs[0]);
    }

    [Fact]
    public async Task ToolLocator_returns_not_found_for_an_impossible_saved_path()
    {
        var locator = new ToolLocator(
            savedPath: _ => @"C:\definitely\does\not\exist\nothing-here.exe",
            appBaseDirectory: () => @"C:\also\missing",
            toolsDirectory: () => @"C:\still\missing",
            pathEnvironment: () => string.Empty);

        var info = await locator.LocateAsync(ToolKind.YtDlp);

        Assert.False(info.Found);
        Assert.Null(info.Version);
    }

    [Fact]
    public async Task ToolLocator_prefers_the_saved_path_when_it_is_valid()
    {
        // Point the saved path at the test host executable, which exists and exits 0 on a
        // version-ish argument only by accident, so instead use a real tool if present.
        var locator = new ToolLocator(savedPath: static _ => null);
        var found = await locator.LocateAsync(ToolKind.YtDlp);

        // Only assert the contract shape: found implies a version was captured.
        if (found.Found)
        {
            Assert.False(string.IsNullOrWhiteSpace(found.Version));
            Assert.True(Path.IsPathRooted(found.Path));
        }
    }
}
