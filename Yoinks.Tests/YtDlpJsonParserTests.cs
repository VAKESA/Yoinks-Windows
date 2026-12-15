namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.YtDlp;

/// <summary>
/// JSON parsing must tolerate real yt-dlp output, including the playlist shapes that the
/// probe verified: null holes in the entry array, nested playlists, and per-entry errors
/// that still leave valid JSON on stdout.
/// </summary>
public sealed class YtDlpJsonParserTests
{
    /// <summary>Trimmed real shape from a verified YouTube probe.</summary>
    private const string RealVideoJson = """
    {
      "_type": "video",
      "id": "jNQXAC9IVRw",
      "title": "Me at the zoo",
      "uploader": "jawed",
      "duration": 19,
      "view_count": 350000000,
      "webpage_url": "https://www.youtube.com/watch?v=jNQXAC9IVRw",
      "extractor_key": "Youtube",
      "is_live": false,
      "formats": [
        {
          "format_id": "18",
          "format_note": "240p",
          "ext": "mp4",
          "vcodec": "avc1.42001E",
          "acodec": "mp4a.40.2",
          "height": 240,
          "width": 320,
          "fps": 15,
          "tbr": 266.531,
          "filesize": null,
          "filesize_approx": 635110,
          "protocol": "https",
          "video_ext": "mp4",
          "audio_ext": "none",
          "resolution": "320x240"
        },
        {
          "format_id": "140",
          "ext": "m4a",
          "vcodec": "none",
          "acodec": "mp4a.40.2",
          "abr": 128.5,
          "filesize": 309288,
          "protocol": "https",
          "video_ext": "none",
          "audio_ext": "m4a",
          "resolution": "audio only"
        }
      ]
    }
    """;

    [Fact]
    public void Parses_a_real_video_payload()
    {
        var info = YtDlpJsonParser.TryParse(RealVideoJson, out var error);

        Assert.NotNull(info);
        Assert.Null(error);
        Assert.Equal("jNQXAC9IVRw", info!.Id);
        Assert.Equal("Me at the zoo", info.Title);
        Assert.Equal("jawed", info.Uploader);
        Assert.Equal(TimeSpan.FromSeconds(19), info.Duration);
        Assert.Equal(350_000_000, info.ViewCount);
        Assert.Equal("Youtube", info.ExtractorKey);
        Assert.False(info.WasPlaylist);
        Assert.Equal(2, info.Formats.Count);
    }

    [Fact]
    public void Maps_format_fields_exactly()
    {
        var info = YtDlpJsonParser.TryParse(RealVideoJson, out _)!;

        var muxed = info.Formats[0];
        Assert.Equal("18", muxed.FormatId);
        Assert.Equal(240, muxed.Height);
        Assert.Equal(320, muxed.Width);
        Assert.Equal("mp4", muxed.Ext);
        Assert.True(muxed.HasVideo);
        Assert.True(muxed.HasAudio);
        Assert.Equal(635_110, muxed.KnownSize);
        // filesize is null and only filesize_approx is present, so the size is approximate.
        Assert.True(muxed.KnownSizeIsApproximate);

        var audio = info.Formats[1];
        Assert.True(audio.IsAudioOnly);
        Assert.Equal(309_288, audio.Filesize);
        Assert.Equal(128.5, audio.Abr);
    }

    [Fact]
    public void Parses_playlist_and_selects_first_usable_entry()
    {
        const string json = """
        {
          "_type": "playlist",
          "id": "PL_test",
          "title": "Popular Music Videos",
          "entries": [
            null,
            {
              "id": "8c7KOGxeY3w",
              "_type": "url_transparent",
              "title": "Blocked video",
              "formats": []
            },
            {
              "_type": "video",
              "id": "fOT0BUpITw8",
              "title": "BELLAKEO",
              "webpage_url": "https://www.youtube.com/watch?v=fOT0BUpITw8",
              "formats": [
                { "format_id": "18", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a", "height": 360 }
              ]
            }
          ]
        }
        """;

        var info = YtDlpJsonParser.TryParse(json, out var error);

        Assert.NotNull(info);
        Assert.Null(error);
        Assert.True(info!.WasPlaylist);
        Assert.Equal(3, info.PlaylistEntryCount);
        Assert.Equal("fOT0BUpITw8", info.Id);
        Assert.Equal("BELLAKEO", info.Title);
        Assert.Single(info.Formats);
        Assert.Equal("https://www.youtube.com/watch?v=fOT0BUpITw8", info.ResolvedUrl);
    }

    [Fact]
    public void Handles_nested_playlist_entries()
    {
        const string json = """
        {
          "_type": "playlist",
          "entries": [
            {
              "_type": "playlist",
              "title": "nested",
              "entries": [
                { "_type": "video", "id": "inner1", "title": "Inner", "formats": [
                    { "format_id": "18", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a", "height": 360 } ] }
              ]
            }
          ]
        }
        """;

        var info = YtDlpJsonParser.TryParse(json, out _);
        Assert.NotNull(info);
        Assert.Equal("inner1", info!.Id);
        Assert.True(info.WasPlaylist);
    }

    [Fact]
    public void Playlist_without_usable_entries_reports_an_error()
    {
        const string json = """
        { "_type": "playlist", "entries": [null, null] }
        """;

        var info = YtDlpJsonParser.TryParse(json, out var error);

        Assert.Null(info);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{ broken")]
    [InlineData("[1,2,3]")]
    [InlineData("null")]
    public void Rejects_unusable_payloads(string json)
    {
        var info = YtDlpJsonParser.TryParse(json, out var error);
        Assert.Null(info);
        Assert.NotNull(error);
    }

    [Fact]
    public void Tolerates_unknown_extra_fields()
    {
        const string json = """
        {
          "_type": "video", "id": "x", "title": "t",
          "some_future_field": { "nested": [1, 2, 3] },
          "formats": [{ "format_id": "18", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a", "height": 360 }]
        }
        """;

        Assert.NotNull(YtDlpJsonParser.TryParse(json, out _));
    }

    [Fact]
    public void Skips_formats_without_an_id()
    {
        const string json = """
        {
          "_type": "video", "id": "x", "title": "t",
          "formats": [
            { "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a", "height": 360 },
            { "format_id": "18", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a", "height": 360 }
          ]
        }
        """;

        var info = YtDlpJsonParser.TryParse(json, out _)!;
        Assert.Single(info.Formats);
        Assert.Equal("18", info.Formats[0].FormatId);
    }

    [Fact]
    public void Numeric_values_reported_as_strings_are_parsed()
    {
        const string json = """
        {
          "_type": "video", "id": "x", "title": "t",
          "duration": "19.5",
          "view_count": "12345",
          "formats": [
            { "format_id": "18", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a",
              "height": "360", "fps": "29.97", "filesize": "1000" }
          ]
        }
        """;

        var info = YtDlpJsonParser.TryParse(json, out _)!;
        Assert.Equal(19.5, info.Duration!.Value.TotalSeconds, 3);
        Assert.Equal(12_345, info.ViewCount);
        Assert.Equal(360, info.Formats[0].Height);
        Assert.Equal(1000, info.Formats[0].Filesize);
    }

    [Fact]
    public void Missing_title_falls_back_without_throwing()
    {
        const string json = """
        { "_type": "video", "id": "x", "formats": [
            { "format_id": "18", "ext": "mp4", "vcodec": "avc1", "acodec": "mp4a", "height": 360 } ] }
        """;

        var info = YtDlpJsonParser.TryParse(json, out _)!;
        Assert.False(string.IsNullOrWhiteSpace(info.Title));
    }

    [Fact]
    public void Empty_formats_array_is_preserved_not_invented()
    {
        const string json = """
        { "_type": "video", "id": "x", "title": "t", "formats": [] }
        """;

        var info = YtDlpJsonParser.TryParse(json, out _)!;
        Assert.Empty(info.Formats);
    }

    [Fact]
    public void Live_stream_flag_is_read()
    {
        const string json = """
        { "_type": "video", "id": "x", "title": "t", "is_live": true, "formats": [] }
        """;

        Assert.True(YtDlpJsonParser.TryParse(json, out _)!.IsLive);
    }

    [Theory]
    [InlineData("none", "mp4a.40.2", false, true)]   // audio only
    [InlineData("avc1.4D400C", "none", true, false)] // video only
    [InlineData("avc1.4D400C", "mp4a.40.2", true, true)] // progressive
    [InlineData("none", "none", false, false)]      // neither
    public void Classifies_streams_from_codecs(string vcodec, string acodec, bool hasVideo, bool hasAudio)
    {
        const string template = """
        { "_type": "video", "id": "x", "title": "t", "formats": [
            { "format_id": "1", "ext": "mp4", "vcodec": "VCODEC", "acodec": "ACODEC", "height": 360 } ] }
        """;

        var json = template.Replace("VCODEC", vcodec).Replace("ACODEC", acodec);
        var format = YtDlpJsonParser.TryParse(json, out _)!.Formats[0];

        Assert.Equal(hasVideo, format.HasVideo);
        Assert.Equal(hasAudio, format.HasAudio);
    }
}
