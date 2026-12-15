namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Text;

/// <summary>
/// URL validation is a security-relevant boundary: everything the user pastes flows into a
/// child process argument list. These tests pin the accepted grammar.
/// </summary>
public sealed class UrlValidatorTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("http://example.com/video")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://www.tiktok.com/@user/video/123")]
    [InlineData("https://x.com/user/status/123")]
    [InlineData("https://www.instagram.com/p/abc123/")]
    [InlineData("https://www.threads.net/@user/post/abc")]
    [InlineData("https://192.168.1.1/video")]
    [InlineData("https://localhost:8080/video")]
    [InlineData("  https://example.com/a  ")]
    public void Accepts_valid_absolute_http_urls(string url)
    {
        Assert.True(UrlValidator.IsValidHttpUrl(url), $"expected '{url}' to be accepted");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("example.com")]
    [InlineData("ftp://example.com/video")]
    [InlineData("file:///C:/video.mp4")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://")]
    [InlineData("https://")]
    [InlineData("http://foo")]
    [InlineData("https://example.com/a b")]
    [InlineData("https://example.com/a\nb")]
    [InlineData("://example.com")]
    public void Rejects_invalid_input(string? input)
    {
        Assert.False(UrlValidator.IsValidHttpUrl(input), $"expected '{input}' to be rejected");
    }

    [Fact]
    public void Rejects_multiline_input_containing_a_valid_url()
    {
        const string text = "https://example.com/video\nhttps://example.com/other";
        Assert.False(UrlValidator.IsValidHttpUrl(text));
    }

    [Fact]
    public void Extracts_single_url_from_clipboard_text()
    {
        Assert.True(UrlValidator.TryExtractSingleUrl("https://example.com/video", out var url));
        Assert.Equal("https://example.com/video", url);
    }

    [Fact]
    public void Extracts_single_url_when_surrounded_by_newlines()
    {
        Assert.True(UrlValidator.TryExtractSingleUrl("\r\nhttps://example.com/video\r\n", out var url));
        Assert.Equal("https://example.com/video", url);
    }

    [Fact]
    public void Rejects_two_urls_in_clipboard()
    {
        Assert.False(UrlValidator.TryExtractSingleUrl(
            "https://example.com/one\nhttps://example.com/two", out _));
    }

    [Fact]
    public void Rejects_url_with_surrounding_words()
    {
        Assert.False(UrlValidator.TryExtractSingleUrl("look at https://example.com/video", out _));
    }

    [Fact]
    public void Rejects_empty_clipboard()
    {
        Assert.False(UrlValidator.TryExtractSingleUrl(null, out _));
        Assert.False(UrlValidator.TryExtractSingleUrl("", out _));
        Assert.False(UrlValidator.TryExtractSingleUrl("   \r\n  ", out _));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=x", "YouTube")]
    [InlineData("https://youtu.be/x", "YouTube")]
    [InlineData("https://x.com/a/status/1", "X")]
    [InlineData("https://twitter.com/a/status/1", "X")]
    [InlineData("https://www.instagram.com/p/x/", "Instagram")]
    [InlineData("https://www.threads.net/@a/post/x", "Threads")]
    [InlineData("https://www.tiktok.com/@a/video/1", "TikTok")]
    public void Detects_platform_labels(string url, string expected)
    {
        Assert.Equal(expected, UrlValidator.PlatformLabel(url));
    }

    [Fact]
    public void Unknown_host_falls_back_to_host_name()
    {
        Assert.Equal("example.com", UrlValidator.PlatformLabel("https://example.com/v"));
    }

    [Fact]
    public void Normalize_lowercases_scheme_and_host()
    {
        Assert.Equal("https://example.com/Path", UrlValidator.Normalize("HTTPS://EXAMPLE.COM/Path"));
    }
}
