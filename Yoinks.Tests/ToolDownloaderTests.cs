namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Diagnostics;
using Yoinks.Core.Tools;

/// <summary>
/// Tool bootstrap tests. The parser tests are pure and always run; the download tests are
/// opt-in because they fetch real release assets.
/// </summary>
public sealed class ToolDownloaderTests
{
    private static bool IntegrationEnabled =>
        Environment.GetEnvironmentVariable("YOINKS_INTEGRATION_TESTS") == "1";

    // Real header line from the yt-dlp SHA2-256SUMS asset (verified against the download).
    private const string RealYtDlpSums = """
    72dc239eb5d7706361f166198753981d5353ef2d44672d0a5034a57ce595b26d  yt-dlp
    ac8abef21e2c2a6a341cff7969b05497aad40390b22beb5ab1bd1cdcf8792df5  yt-dlp.exe
    cab73de8438ec1e56bd7bc50d7924e56cce46a75927cd58c5ea9ca8ad0676e4f  yt-dlp.tar.gz
    c573b573e0a12d6889ab9c39a96377026cfb31b50503499f9793cca69c0f6c82  yt-dlp_arm64.exe
    """;

    [Fact]
    public void Parses_the_bsd_checksum_for_yt_dlp_exe()
    {
        Assert.Equal(
            "ac8abef21e2c2a6a341cff7969b05497aad40390b22beb5ab1bd1cdcf8792df5",
            ToolDownloader.ParseBsdChecksum(RealYtDlpSums, "yt-dlp.exe"));
    }

    [Fact]
    public void Does_not_confuse_similarly_named_assets()
    {
        // "yt-dlp" must not match the "yt-dlp.exe" entry and vice versa.
        Assert.Equal(
            "72dc239eb5d7706361f166198753981d5353ef2d44672d0a5034a57ce595b26d",
            ToolDownloader.ParseBsdChecksum(RealYtDlpSums, "yt-dlp"));
    }

    [Fact]
    public void Returns_null_for_a_missing_asset()
    {
        Assert.Null(ToolDownloader.ParseBsdChecksum(RealYtDlpSums, "yt-dlp_linux"));
    }

    [Fact]
    public void Returns_null_for_empty_input()
    {
        Assert.Null(ToolDownloader.ParseBsdChecksum("", "yt-dlp.exe"));
        Assert.Null(ToolDownloader.ParseBsdChecksum("   \r\n ", "yt-dlp.exe"));
    }

    [Fact]
    public void Rejects_malformed_checksum_lines()
    {
        Assert.Null(ToolDownloader.ParseBsdChecksum("notahash  yt-dlp.exe", "yt-dlp.exe"));
        Assert.Null(ToolDownloader.ParseBsdChecksum("abc  yt-dlp.exe", "yt-dlp.exe"));
    }

    [Fact]
    public void Tolerates_extra_whitespace_and_crlf()
    {
        var text = "ac8abef21e2c2a6a341cff7969b05497aad40390b22beb5ab1bd1cdcf8792df5\tyt-dlp.exe\r\n";
        Assert.NotNull(ToolDownloader.ParseBsdChecksum(text, "yt-dlp.exe"));
    }

    [Fact]
    public void ParseAnyChecksum_reads_certutil_style()
    {
        // Deno publishes its .zip.sha256sum in this shape.
        const string certutil = """
        Hash      : EFDEB5D78214CF2B0D54E7E0F1F5D2C5B7E2E3E1F4A6B8C9D0E1F2A3B4C5D6E7
        Path      : C:\deno-x86_64-pc-windows-msvc.zip
        """;

        Assert.Equal(
            "efdeb5d78214cf2b0d54e7e0f1f5d2c5b7e2e3e1f4a6b8c9d0e1f2a3b4c5d6e7",
            ToolDownloader.ParseAnyChecksum(certutil));
    }

    [Fact]
    public void ParseAnyChecksum_reads_bare_hash()
    {
        const string bare = "AC8ABEF21E2C2A6A341CFF7969B05497AAD40390B22BEB5AB1BD1CDCF8792DF5";
        Assert.Equal(
            "ac8abef21e2c2a6a341cff7969b05497aad40390b22beb5ab1bd1cdcf8792df5",
            ToolDownloader.ParseAnyChecksum(bare));
    }

    [Fact]
    public void ParseAnyChecksum_returns_null_when_no_hash_present()
    {
        Assert.Null(ToolDownloader.ParseAnyChecksum("no hash here"));
        Assert.Null(ToolDownloader.ParseAnyChecksum(""));
    }

    [Fact]
    public void ToolsDirectory_is_under_local_app_data_and_not_program_files()
    {
        var dir = ToolDownloader.ResolveToolsDirectory();

        Assert.Contains("Yoinks", dir);
        Assert.True(Path.IsPathRooted(dir));
        Assert.DoesNotContain("Program Files", dir, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Downloads_and_verifies_yt_dlp_when_integration_is_enabled()
    {
        if (!IntegrationEnabled)
        {
            return;
        }

        var downloader = new ToolDownloader();
        var before = File.Exists(Path.Combine(downloader.ToolsDirectory, "yt-dlp.exe"));

        var result = await downloader.DownloadAsync(ToolKind.YtDlp);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Path);
        Assert.True(File.Exists(result.Path));
        Assert.True(new FileInfo(result.Path!).Length > 1_000_000, "yt-dlp.exe should be multi-megabyte");
        Assert.True(result.ChecksumMatched, $"checksum mismatch: {result.ExpectedSha256} vs {result.ActualSha256}");
        Assert.False(string.IsNullOrWhiteSpace(result.Version));

        // A leftover ".download" temp file must never remain after a successful install.
        Assert.False(File.Exists(result.Path + ".download"));

        GC.KeepAlive(before);
    }

    [Fact]
    public async Task Ffmpeg_is_not_downloaded_automatically_and_says_so()
    {
        var downloader = new ToolDownloader();
        var result = await downloader.DownloadAsync(ToolKind.Ffmpeg);

        Assert.False(result.Success);
        Assert.Contains("FFmpeg", result.Error);
        Assert.Contains("настройк", result.Error);
    }
}
