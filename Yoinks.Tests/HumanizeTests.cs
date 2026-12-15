namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Models;
using Yoinks.Core.Text;

/// <summary>
/// Formatting rules the UI depends on. The key requirement from the product brief: an
/// approximate size must never be presented as exact, and an unknown size must say so
/// instead of showing a made-up number.
/// </summary>
public sealed class HumanizeTests
{
    [Theory]
    [InlineData(0, "")]
    [InlineData(-1, "")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(10_240, "10 KB")]
    [InlineData(1_048_576, "1.0 MB")]
    [InlineData(1_500_000, "1.4 MB")]
    [InlineData(1_073_741_824, "1.0 GB")]
    public void Formats_bytes(long bytes, string expected)
    {
        Assert.Equal(expected, Humanize.Bytes(bytes));
    }

    [Fact]
    public void Null_bytes_are_empty()
    {
        Assert.Equal("", Humanize.Bytes(null));
    }

    [Fact]
    public void Approximate_bytes_are_prefixed_with_a_tilde()
    {
        Assert.Equal("~1.5 KB", Humanize.Bytes(1536, approximate: true));
    }

    [Theory]
    [InlineData(1000, "1000 B/s")]
    [InlineData(1_048_576, "1.0 MB/s")]
    public void Formats_speed(double bytesPerSecond, string expected)
    {
        Assert.Equal(expected, Humanize.Speed(bytesPerSecond));
    }

    [Fact]
    public void Speed_of_unknown_is_empty()
    {
        Assert.Equal("", Humanize.Speed(null));
        Assert.Equal("", Humanize.Speed(0));
        Assert.Equal("", Humanize.Speed(-5));
    }

    [Theory]
    [InlineData(19, "0:19")]
    [InlineData(65, "1:05")]
    [InlineData(3661, "1:01:01")]
    public void Formats_duration(int seconds, string expected)
    {
        Assert.Equal(expected, Humanize.Duration(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Duration_of_zero_or_unknown_is_empty()
    {
        Assert.Equal("", Humanize.Duration(null));
        Assert.Equal("", Humanize.Duration(TimeSpan.Zero));
        Assert.Equal("", Humanize.Duration(TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void Formats_eta()
    {
        Assert.Equal("1:05", Humanize.Eta(65));
        Assert.Equal("", Humanize.Eta(null));
        Assert.Equal("", Humanize.Eta(0));
        Assert.Equal("", Humanize.Eta(-3));
    }

    [Theory]
    [InlineData(0d, "0%")]
    [InlineData(0.5d, "50%")]
    [InlineData(1d, "100%")]
    [InlineData(1.5d, "100%")]
    [InlineData(-0.2d, "0%")]
    public void Formats_percent_clamped(double fraction, string expected)
    {
        Assert.Equal(expected, Humanize.Percent(fraction));
    }

    [Theory]
    [InlineData("avc1.42001E", "H.264")]
    [InlineData("avc3.640028", "H.264")]
    [InlineData("h264", "H.264")]
    [InlineData("hev1.1.6.L93.B0", "HEVC")]
    [InlineData("hvc1", "HEVC")]
    [InlineData("av01.0.00M.08", "AV1")]
    [InlineData("vp09.00.10.08", "VP9")]
    [InlineData("vp8", "VP8")]
    [InlineData("none", "")]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("weirdcodec", "weirdcodec")]
    public void Maps_video_codecs(string? codec, string expected)
    {
        Assert.Equal(expected, Humanize.FriendlyVideoCodec(codec));
    }

    [Theory]
    [InlineData("mp4a.40.2", "AAC")]
    [InlineData("opus", "Opus")]
    [InlineData("vorbis", "Vorbis")]
    [InlineData("mp3", "MP3")]
    [InlineData("ec-3", "E-AC3")]
    [InlineData("ac-3", "AC3")]
    [InlineData("none", "")]
    [InlineData(null, "")]
    public void Maps_audio_codecs(string? codec, string expected)
    {
        Assert.Equal(expected, Humanize.FriendlyAudioCodec(codec));
    }

    [Fact]
    public void Audio_codec_includes_language_when_present()
    {
        Assert.Equal("AAC (ru)", Humanize.FriendlyAudioCodec("mp4a.40.2", "ru"));
    }

    [Fact]
    public void Format_option_line_matches_the_product_example()
    {
        var line = Humanize.FormatOptionLine(
            height: 1080, sizeBytes: 1_500_000_000, approximate: true, ext: "mp4", videoCodec: "avc1.640028");

        Assert.Equal("1080p · ~1.4 GB · MP4 · H.264", line);
    }

    [Fact]
    public void Format_option_line_says_size_unknown_rather_than_guessing()
    {
        var line = Humanize.FormatOptionLine(height: 480, sizeBytes: null, approximate: false, ext: "mp4", videoCodec: null);

        Assert.Contains("Размер неизвестен", line);
        Assert.StartsWith("480p", line);
    }

    [Fact]
    public void Format_option_line_for_mp3_shows_mp3_and_approximate_size()
    {
        var option = new FormatOption
        {
            Kind = FormatKind.AudioMp3,
            OutputExtension = "mp3",
            AudioCodec = "mp4a.40.2",
            SizeBytes = 3_400_000,
            SizeIsApproximate = true,
            FormatSelector = "ba/b",
        };

        var line = Humanize.FormatOptionLine(option);

        Assert.Contains("MP3", line);
        Assert.Contains("~", line);
        Assert.Contains("AAC", line);
    }

    [Fact]
    public void ShortenPath_keeps_the_extension()
    {
        var path = @"C:\Users\someone\Downloads\" + new string('a', 200) + ".mp4";
        var shortened = Humanize.ShortenPath(path, 60);

        Assert.True(shortened.Length <= 61, $"length {shortened.Length}");
        Assert.EndsWith(".mp4", shortened);
    }

    [Fact]
    public void ShortenPath_leaves_short_paths_alone()
    {
        Assert.Equal(@"C:\a.mp4", Humanize.ShortenPath(@"C:\a.mp4", 60));
    }

    [Fact]
    public void Count_formats_large_numbers()
    {
        Assert.Equal("500", Humanize.Count(500));
        Assert.Equal("1.2 тыс.", Humanize.Count(1200));
        Assert.Equal("3.4 млн", Humanize.Count(3_400_000));
        Assert.Equal("", Humanize.Count(null));
    }

    [Fact]
    public void RedactUrl_removes_query_and_fragment()
    {
        Assert.Equal(
            "https://www.youtube.com/watch",
            Humanize.RedactUrl("https://www.youtube.com/watch?v=secret&token=abc#t=10"));
    }

    [Fact]
    public void RedactUrl_handles_garbage()
    {
        Assert.Equal("<unparseable-url>", Humanize.RedactUrl("not a url"));
        Assert.Equal("", Humanize.RedactUrl(null));
    }

    [Fact]
    public void RedactUrl_preserves_non_default_port()
    {
        Assert.Equal("https://example.com:8443/v", Humanize.RedactUrl("https://example.com:8443/v?t=1"));
    }
}
