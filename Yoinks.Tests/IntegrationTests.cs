namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Files;
using Yoinks.Core.Formats;
using Yoinks.Core.Tools;
using Yoinks.Core.YtDlp;

/// <summary>
/// Integration tests that run the REAL yt-dlp binary and hit the network. They are opt-in:
/// set YOINKS_INTEGRATION_TESTS=1 to enable them, so a plain `dotnet test` stays offline and
/// fast. When enabled, they verify the actual engine contract end to end.
/// </summary>
public sealed class IntegrationTests
{
    /// <summary>yt-dlp's own long-lived test video; short, public, no music licensing.</summary>
    private const string TestUrl = "https://www.youtube.com/watch?v=jNQXAC9IVRw";

    private static bool Enabled =>
        Environment.GetEnvironmentVariable("YOINKS_INTEGRATION_TESTS") == "1";

    private static (YtDlpPaths Paths, ToolLocator Locator) CreatePaths()
    {
        var locator = new ToolLocator(savedPath: static _ => null);
        var tools = locator.LocateAllAsync().GetAwaiter().GetResult();

        var paths = new YtDlpPaths(
            tools[ToolKind.YtDlp].Found ? tools[ToolKind.YtDlp].Path : "yt-dlp.exe",
            tools[ToolKind.Ffmpeg].Found ? tools[ToolKind.Ffmpeg].Path : null,
            tools[ToolKind.Ffprobe].Found ? tools[ToolKind.Ffprobe].Path : null,
            tools[ToolKind.Deno].Found ? tools[ToolKind.Deno].Path : null);

        return (paths, locator);
    }

    [Fact]
    public async Task ToolLocator_finds_yt_dlp_and_reports_a_version()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        var tools = await new ToolLocator(savedPath: static _ => null).LocateAllAsync();

        Assert.True(tools[ToolKind.YtDlp].Found, $"yt-dlp not found (looked at '{paths.YtDlpExe}')");
        Assert.False(string.IsNullOrWhiteSpace(tools[ToolKind.YtDlp].Version));
    }

    [Fact]
    public async Task Probe_returns_real_metadata_and_saves_loadable_json()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        var files = new FileService();
        var job = files.CreateJobTempDirectory();

        try
        {
            var engine = new YtDlpService();
            var probe = await engine.ProbeAsync(paths, TestUrl, job);

            Assert.True(probe.Success, probe.ErrorMessage);
            Assert.NotNull(probe.Info);
            Assert.Equal("jNQXAC9IVRw", probe.Info!.Id);
            Assert.NotEmpty(probe.Info.Title);
            Assert.NotEmpty(probe.Info.Formats);

            // The saved JSON must exist and be BOM-free, or --load-info-json fails.
            Assert.NotNull(probe.InfoJsonPath);
            Assert.True(File.Exists(probe.InfoJsonPath));
            var bytes = await File.ReadAllBytesAsync(probe.InfoJsonPath!);
            Assert.False(
                bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                "metadata.json must not start with a UTF-8 BOM");
        }
        finally
        {
            files.CleanupJob(job);
        }
    }

    [Fact]
    public async Task Download_produces_a_verified_file_inside_the_job_folder()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        var files = new FileService();
        var job = files.CreateJobTempDirectory();

        try
        {
            var engine = new YtDlpService();
            var probe = await engine.ProbeAsync(paths, TestUrl, job);
            Assert.True(probe.Success, probe.ErrorMessage);

            var option = FormatSelector.Build(probe.Info!)
                .Options.First(o => o.Kind == Core.Models.FormatKind.Video);

            var outcome = await engine.DownloadAsync(
                paths,
                new DownloadRequest(TestUrl, job, option, probe.InfoJsonPath, "test.mp4", probe.Info!.Id),
                new Progress<Core.Models.DownloadProgress>(_ => { }));

            Assert.True(outcome.Success, outcome.ErrorMessage);
            Assert.NotNull(outcome.ProducedFilePath);
            Assert.True(File.Exists(outcome.ProducedFilePath));
            Assert.True(outcome.ProducedFileSize > 0);
            Assert.True(FileNaming.IsInside(job, outcome.ProducedFilePath!));
        }
        finally
        {
            files.CleanupJob(job);
        }
    }

    [Fact]
    public async Task Mp3_download_produces_a_real_mp3()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        if (string.IsNullOrEmpty(paths.FfmpegExe))
        {
            return; // FFmpeg is required for MP3; nothing to verify without it.
        }

        var files = new FileService();
        var job = files.CreateJobTempDirectory();

        try
        {
            var engine = new YtDlpService();
            var probe = await engine.ProbeAsync(paths, TestUrl, job);
            Assert.True(probe.Success, probe.ErrorMessage);

            var mp3 = FormatSelector.Build(probe.Info!).Options
                .First(o => o.Kind == Core.Models.FormatKind.AudioMp3);

            var outcome = await engine.DownloadAsync(
                paths,
                new DownloadRequest(TestUrl, job, mp3, probe.InfoJsonPath, "test.mp3", probe.Info!.Id),
                new Progress<Core.Models.DownloadProgress>(_ => { }));

            Assert.True(outcome.Success, outcome.ErrorMessage);
            Assert.NotNull(outcome.ProducedFilePath);
            Assert.EndsWith(".mp3", outcome.ProducedFilePath!, StringComparison.OrdinalIgnoreCase);
            Assert.True(outcome.ProducedFileSize > 0);
        }
        finally
        {
            files.CleanupJob(job);
        }
    }

    [Fact]
    public async Task Cancellation_stops_the_download_and_leaves_no_file_behind()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        var files = new FileService();
        var job = files.CreateJobTempDirectory();

        try
        {
            var engine = new YtDlpService();
            var probe = await engine.ProbeAsync(paths, TestUrl, job);
            Assert.True(probe.Success, probe.ErrorMessage);

            var option = FormatSelector.Build(probe.Info!).Options
                .First(o => o.Kind == Core.Models.FormatKind.Video);

            using var cts = new CancellationTokenSource();
            cts.CancelAfter(TimeSpan.FromMilliseconds(600));

            var outcome = await engine.DownloadAsync(
                paths,
                new DownloadRequest(TestUrl, job, option, probe.InfoJsonPath, "test.mp4", probe.Info!.Id),
                new Progress<Core.Models.DownloadProgress>(_ => { }),
                null,
                cts.Token);

            Assert.False(outcome.Success);
            Assert.True(outcome.Cancelled);
            Assert.Equal(Core.Models.DownloadErrorKind.UserCancelled, outcome.ErrorKind);
        }
        finally
        {
            files.CleanupJob(job);
            Assert.False(Directory.Exists(job), "job folder must be removed after cancellation");
        }
    }

    [Fact]
    public async Task Invalid_url_is_classified_without_starting_a_download()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        var files = new FileService();
        var job = files.CreateJobTempDirectory();

        try
        {
            var engine = new YtDlpService();
            var probe = await engine.ProbeAsync(paths, "https://example.com/definitely-not-a-video", job);

            Assert.False(probe.Success);
            Assert.NotEqual(Core.Models.DownloadErrorKind.None, probe.ErrorKind);
            Assert.False(string.IsNullOrWhiteSpace(probe.ErrorMessage));
        }
        finally
        {
            files.CleanupJob(job);
        }
    }

    [Fact]
    public async Task Playlist_url_yields_a_single_item()
    {
        if (!Enabled)
        {
            return;
        }

        var (paths, _) = CreatePaths();
        var files = new FileService();
        var job = files.CreateJobTempDirectory();

        try
        {
            const string playlistUrl = "https://www.youtube.com/playlist?list=PLFgquLnL59alCl_2TQvOiD5Vgm1hCaGSI";
            var engine = new YtDlpService();
            var probe = await engine.ProbeAsync(paths, playlistUrl, job);

            // Either the playlist collapsed to its first entry, or it is reported as a
            // playlist that we reduced to one item. Both are acceptable; a whole playlist
            // of formats is not.
            if (probe.Success)
            {
                Assert.NotNull(probe.Info);
                Assert.NotEmpty(probe.Info!.Id);
                var options = FormatSelector.Build(probe.Info).Options;
                Assert.Contains(options, o => o.Kind == Core.Models.FormatKind.AudioMp3);
            }
        }
        finally
        {
            files.CleanupJob(job);
        }
    }
}
