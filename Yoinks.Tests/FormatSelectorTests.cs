namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Formats;
using Yoinks.Core.Models;

/// <summary>
/// Format selection must be driven by real yt-dlp data. These tests use format shapes
/// observed in the verified probe captures, including the awkward cases:
///  - a progressive (muxed) stream competing with separate streams,
///  - HLS variants reporting no size,
///  - audio-only m3u8 manifests with an empty acodec string,
///  - genuinely unknown sizes.
/// </summary>
public sealed class FormatSelectorTests
{
    private static RawFormat Video(
        string id,
        int height,
        string ext = "mp4",
        string vcodec = "avc1.4D400C",
        string? acodec = "none",
        long? filesize = null,
        long? approx = null,
        string protocol = "https",
        double? tbr = null,
        double? fps = 30,
        string? note = null) => new()
        {
            FormatId = id,
            Height = height,
            Ext = ext,
            VCodec = vcodec,
            ACodec = acodec,
            Filesize = filesize,
            FilesizeApprox = approx,
            Protocol = protocol,
            Tbr = tbr,
            Fps = fps,
            FormatNote = note,
            VideoExt = ext,
            AudioExt = acodec == "none" ? "none" : ext,
        };

    private static RawFormat Audio(
        string id,
        string ext = "m4a",
        string acodec = "mp4a.40.2",
        long? filesize = null,
        long? approx = null,
        double? abr = null,
        string protocol = "https",
        string? note = null,
        string? language = null) => new()
        {
            FormatId = id,
            Ext = ext,
            VCodec = "none",
            ACodec = acodec,
            Filesize = filesize,
            FilesizeApprox = approx,
            Abr = abr,
            Protocol = protocol,
            FormatNote = note,
            Language = language,
            VideoExt = "none",
            AudioExt = ext,
        };

    private static VideoInfo Info(params RawFormat[] formats) => new()
    {
        Id = "test",
        Title = "Test video",
        Formats = formats,
    };

    [Fact]
    public void Groups_separate_video_streams_by_resolution_and_pairs_best_audio()
    {
        var info = Info(
            Video("137", 1080, filesize: 80_000_000),
            Video("136", 720, filesize: 29_000_000),
            Audio("140", filesize: 3_400_000, abr: 128),
            Audio("251", ext: "webm", acodec: "opus", filesize: 3_500_000, abr: 160));

        var result = FormatSelector.Build(info);

        var video = result.Options.Where(o => o.Kind == FormatKind.Video).ToList();
        Assert.Equal(2, video.Count);

        var hd = video.Single(o => o.Height == 1080);
        Assert.True(hd.RequiresMux);
        Assert.Equal("137+251", hd.FormatSelector);
        Assert.Equal(80_000_000 + 3_500_000, hd.SizeBytes);
        Assert.True(result.AnyRequiresMux);
    }

    [Fact]
    public void Prefers_progressive_stream_over_muxing_when_same_resolution()
    {
        var info = Info(
            Video("136", 720, filesize: 29_000_000),
            Video("18", 720, acodec: "mp4a.40.2", approx: 31_000_000, vcodec: "avc1.42001E"),
            Audio("140", filesize: 3_400_000, abr: 128));

        var result = FormatSelector.Build(info);
        var row = result.Options.Single(o => o.Kind == FormatKind.Video && o.Height == 720);

        Assert.False(row.RequiresMux);
        Assert.Equal("18", row.FormatSelector);
        Assert.Equal(31_000_000, row.SizeBytes);
    }

    [Fact]
    public void Prefers_https_over_hls_because_hls_reports_no_size()
    {
        // Real captured case: id 269 is m3u8_native with no filesize; id 160 is https with one.
        var info = Info(
            Video("269", 144, protocol: "m3u8_native", vcodec: "avc1.4D400B", tbr: 139.5),
            Video("160", 144, protocol: "https", vcodec: "avc1.4D400B", filesize: 195_278, tbr: 82.5),
            Audio("140", filesize: 309_288, abr: 128));

        var result = FormatSelector.Build(info);
        var row = result.Options.Single(o => o.Kind == FormatKind.Video);

        Assert.Equal("160", row.VideoFormatId);
        Assert.Equal(195_278 + 309_288, row.SizeBytes);
    }

    [Fact]
    public void Does_not_fabricate_resolutions()
    {
        var info = Info(
            Video("137", 1080, filesize: 1_000),
            Video("136", 720, filesize: 2_000),
            Audio("140", filesize: 3_000, abr: 128));

        var result = FormatSelector.Build(info);
        var heights = result.Options
            .Where(o => o.Kind == FormatKind.Video)
            .Select(o => o.Height)
            .ToList();

        Assert.Equal([720, 1080], heights.OrderBy(h => h));
        Assert.DoesNotContain(2160, heights);
        Assert.DoesNotContain(480, heights);
    }

    [Fact]
    public void Unknown_size_stays_unknown_instead_of_guessing()
    {
        var info = Info(
            Video("137", 1080, filesize: null, approx: null),
            Audio("140", filesize: null, approx: null, abr: 128));

        var result = FormatSelector.Build(info);
        var row = result.Options.Single(o => o.Kind == FormatKind.Video);

        Assert.Null(row.SizeBytes);
        Assert.True(row.SizeIsApproximate);
    }

    [Fact]
    public void Reports_unknown_when_video_size_known_but_companion_audio_size_is_not()
    {
        // Reporting only the video size would understate the download.
        var info = Info(
            Video("137", 1080, filesize: 80_000_000),
            Audio("140", filesize: null, approx: null, abr: 128));

        var result = FormatSelector.Build(info);
        var row = result.Options.Single(o => o.Kind == FormatKind.Video);

        Assert.Null(row.SizeBytes);
    }

    [Fact]
    public void Always_offers_mp3_last()
    {
        var info = Info(
            Video("137", 1080, filesize: 1000),
            Audio("140", filesize: 500, abr: 128));

        var result = FormatSelector.Build(info);

        Assert.Equal(FormatKind.AudioMp3, result.Options[^1].Kind);
        Assert.Equal("mp3", result.Options[^1].OutputExtension);
        Assert.Equal("ba/b", result.Options[^1].FormatSelector);
    }

    [Fact]
    public void Mp3_size_is_always_marked_approximate_because_re_encoding_changes_it()
    {
        // Verified in practice: source audio 3.3 MB produced a 6.7 MB MP3.
        var info = Info(
            Video("137", 1080, filesize: 1000),
            Audio("140", filesize: 3_300_000, abr: 128));

        var result = FormatSelector.Build(info);
        var mp3 = result.Options.Single(o => o.Kind == FormatKind.AudioMp3);

        Assert.True(mp3.SizeIsApproximate);
    }

    [Fact]
    public void Empty_format_list_yields_no_video_but_still_offers_mp3()
    {
        var result = FormatSelector.Build(Info());

        Assert.DoesNotContain(result.Options, o => o.Kind == FormatKind.Video);
        Assert.Single(result.Options);
        Assert.Equal(FormatKind.AudioMp3, result.Options[0].Kind);
        Assert.Null(result.BestAudioSizeBytes);
    }

    [Fact]
    public void Audio_only_response_yields_only_mp3()
    {
        var info = Info(Audio("140", filesize: 1000, abr: 128));
        var result = FormatSelector.Build(info);

        Assert.Single(result.Options);
        Assert.Equal(FormatKind.AudioMp3, result.Options[0].Kind);
    }

    [Fact]
    public void Prefers_non_drc_audio_for_the_companion_track()
    {
        var info = Info(
            Video("137", 1080, filesize: 1000),
            Audio("140-drc", filesize: 300_000, abr: 128, note: "medium, DRC"),
            Audio("140", filesize: 309_288, abr: 128, note: "medium"));

        var result = FormatSelector.Build(info);
        var row = result.Options.Single(o => o.Kind == FormatKind.Video);

        Assert.Equal("140", row.AudioFormatId);
        Assert.Equal("137+140", row.FormatSelector);
    }

    [Fact]
    public void Format_selector_references_only_real_format_ids()
    {
        var info = Info(
            Video("137", 1080, filesize: 1000),
            Video("136", 720, filesize: 2000),
            Video("18", 360, acodec: "mp4a.40.2", approx: 3000),
            Audio("140", filesize: 500, abr: 128));

        var result = FormatSelector.Build(info);
        var realIds = info.Formats.Select(f => f.FormatId).ToHashSet(StringComparer.Ordinal);

        foreach (var option in result.Options.Where(o => o.Kind == FormatKind.Video))
        {
            foreach (var id in option.FormatSelector.Split('+'))
            {
                Assert.Contains(id, realIds);
            }
        }
    }

    [Fact]
    public void Preferred_resolution_is_listed_first_then_descending()
    {
        var info = Info(
            Video("137", 1080, filesize: 1000),
            Video("401", 2160, filesize: 4000),
            Video("400", 1440, filesize: 3000),
            Video("136", 720, filesize: 2000),
            Audio("140", filesize: 500, abr: 128));

        var result = FormatSelector.Build(info, preferredHeight: 1080);
        var heights = result.Options
            .Where(o => o.Kind == FormatKind.Video)
            .Select(o => o.Height!.Value)
            .ToList();

        Assert.Equal(1080, heights[0]);
        Assert.Equal([2160, 1440, 720], heights.Skip(1));
    }

    [Fact]
    public void Handles_audio_only_m3u8_with_empty_acodec_string()
    {
        // Verified real data: m3u8 audio manifests have vcodec="none", acodec="",
        // video_ext="none", audio_ext="mp4".
        var manifestAudio = new RawFormat
        {
            FormatId = "233",
            Ext = "mp4",
            VCodec = "none",
            ACodec = string.Empty,
            VideoExt = "none",
            AudioExt = "mp4",
            Protocol = "m3u8_native",
        };

        Assert.True(manifestAudio.HasAudio);
        Assert.False(manifestAudio.HasVideo);
        Assert.True(manifestAudio.IsAudioOnly);

        var result = FormatSelector.Build(Info(manifestAudio));
        Assert.Single(result.Options);
        Assert.Equal(FormatKind.AudioMp3, result.Options[0].Kind);
    }

    [Fact]
    public void Muxed_format_with_none_audio_ext_is_still_recognised_as_muxed()
    {
        // Verified real data: format 18 has audio_ext="none" yet carries a real acodec.
        var format18 = new RawFormat
        {
            FormatId = "18",
            Ext = "mp4",
            Height = 240,
            VCodec = "avc1.42001E",
            ACodec = "mp4a.40.2",
            VideoExt = "mp4",
            AudioExt = "none",
            FilesizeApprox = 635_110,
        };

        Assert.True(format18.HasVideo);
        Assert.True(format18.HasAudio);
        Assert.True(format18.IsMuxed);

        var result = FormatSelector.Build(Info(format18));
        var row = result.Options.Single(o => o.Kind == FormatKind.Video);
        Assert.False(row.RequiresMux);
        Assert.Equal("18", row.FormatSelector);
    }

    [Fact]
    public void Caps_the_number_of_video_rows()
    {
        var formats = Enumerable.Range(0, 40)
            .Select(i => Video($"v{i}", 100 + i, filesize: 1000))
            .Append(Audio("140", filesize: 500, abr: 128))
            .ToArray();

        var result = FormatSelector.Build(Info(formats));
        var videoRows = result.Options.Count(o => o.Kind == FormatKind.Video);

        Assert.True(videoRows <= FormatSelector.MaxVideoOptions, $"got {videoRows} video rows");
    }

    [Fact]
    public void Mp3_option_reports_requirement_for_ffmpeg()
    {
        var result = FormatSelector.Build(Info(Video("137", 1080, filesize: 1000)));
        Assert.True(result.Options.Single(o => o.Kind == FormatKind.AudioMp3).RequiresFfmpeg);
    }

    [Fact]
    public void Progressive_option_does_not_require_ffmpeg()
    {
        var info = Info(Video("18", 240, acodec: "mp4a.40.2", approx: 600_000));
        var result = FormatSelector.Build(info);
        var row = result.Options.Single(o => o.Kind == FormatKind.Video);

        Assert.False(row.RequiresMux);
        Assert.False(row.RequiresFfmpeg);
    }

    [Fact]
    public void Separate_stream_option_requires_ffmpeg()
    {
        var info = Info(
            Video("137", 1080, filesize: 1000),
            Audio("140", filesize: 500, abr: 128));

        var result = FormatSelector.Build(info);
        Assert.True(result.Options.Single(o => o.Kind == FormatKind.Video).RequiresFfmpeg);
    }

    [Fact]
    public void SelectBestVideo_is_deterministic_for_identical_input()
    {
        var candidates = new[]
        {
            Video("a", 720, filesize: 1000, tbr: 100),
            Video("b", 720, filesize: 1000, tbr: 100),
        };

        var first = FormatSelector.SelectBestVideo(candidates);
        var second = FormatSelector.SelectBestVideo(candidates.Reverse().ToArray());

        Assert.Equal(first.FormatId, second.FormatId);
    }

    [Fact]
    public void SelectBestAudio_prefers_higher_bitrate()
    {
        var best = FormatSelector.SelectBestAudio(
        [
            Audio("low", abr: 48),
            Audio("high", abr: 160),
        ]);

        Assert.Equal("high", best!.FormatId);
    }

    [Fact]
    public void SelectBestAudio_returns_null_for_empty_input()
    {
        Assert.Null(FormatSelector.SelectBestAudio([]));
    }

    [Fact]
    public void PickDefault_returns_first_option()
    {
        var result = FormatSelector.Build(Info(Video("137", 1080, filesize: 1000)));
        Assert.Same(result.Options[0], FormatSelector.PickDefault(result.Options));
        Assert.Null(FormatSelector.PickDefault([]));
    }
}
