namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Models;
using Yoinks.Core.Progress;

/// <summary>
/// Multi-stream aggregation is the hardest progress case: a merge job downloads a video
/// stream and then an audio stream, and the bar must never jump backwards when the second
/// stream starts.
/// </summary>
public sealed class ProgressAggregatorTests
{
    private static ProgressSample Sample(
        string formatId,
        long downloaded,
        long? total,
        double? speed = null,
        long? eta = null,
        string status = "downloading") =>
        new(formatId, status, downloaded, total, speed, eta);

    [Fact]
    public void Single_stream_reports_its_own_fraction()
    {
        var aggregator = new ProgressAggregator();
        aggregator.ExpectParts(1);

        var progress = aggregator.Observe(Sample("18", 500, 1000));

        Assert.NotNull(progress);
        Assert.Equal(0.5, progress!.Fraction!.Value, 6);
        Assert.Equal(1, progress.CurrentPart);
        Assert.Equal(1, progress.TotalParts);
    }

    [Fact]
    public void Two_streams_never_regress_when_the_second_starts()
    {
        var aggregator = new ProgressAggregator();
        aggregator.ExpectParts(2);

        // Video stream completes: one of two streams done, so the job is at 50%.
        var afterVideo = aggregator.Observe(Sample("137", 1000, 1000));
        Assert.Equal(0.5, afterVideo!.Fraction!.Value, 6);

        // Audio stream begins from zero: overall progress must stay at 50%, not drop.
        var audioStart = aggregator.Observe(Sample("140", 0, 1000));
        Assert.NotNull(audioStart);
        Assert.Equal(0.5, audioStart!.Fraction!.Value, 6);

        var audioMid = aggregator.Observe(Sample("140", 500, 1000));
        Assert.Equal(0.75, audioMid!.Fraction!.Value, 6);
    }

    [Fact]
    public void Monotonic_across_a_realistic_two_stream_sequence()
    {
        var aggregator = new ProgressAggregator();
        aggregator.ExpectParts(2);

        var fractions = new List<double>();
        foreach (var downloaded in new long[] { 0, 250, 500, 750, 1000 })
        {
            aggregator.Observe(Sample("137", downloaded, 1000));
        }

        foreach (var downloaded in new long[] { 0, 250, 500, 750, 1000 })
        {
            var p = aggregator.Observe(Sample("140", downloaded, 1000));
            if (p?.Fraction is { } f)
            {
                fractions.Add(f);
            }
        }

        for (var i = 1; i < fractions.Count; i++)
        {
            Assert.True(fractions[i] >= fractions[i - 1],
                $"progress regressed at index {i}: {fractions[i - 1]} -> {fractions[i]}");
        }

        Assert.Equal(1d, fractions[^1], 6);
    }

    [Fact]
    public void Unknown_first_total_stays_indeterminate_then_becomes_truthful()
    {
        var aggregator = new ProgressAggregator();
        aggregator.ExpectParts(2);

        // First stream has no known total: nothing truthful can be shown yet.
        var first = aggregator.Observe(Sample("137", 500, null));
        Assert.Null(first!.Fraction);
        Assert.True(first.IsIndeterminate);

        // Once the second (measurable) stream runs, the shared formula gives an honest value.
        var second = aggregator.Observe(Sample("140", 500, 1000));
        Assert.NotNull(second);
        Assert.NotNull(second!.Fraction);
        Assert.InRange(second.Fraction!.Value, 0d, 1d);
    }

    [Fact]
    public void Same_format_id_retry_restarts_that_part_instead_of_going_backwards()
    {
        var aggregator = new ProgressAggregator();
        aggregator.ExpectParts(1);

        aggregator.Observe(Sample("18", 800, 1000));
        var afterRetry = aggregator.Observe(Sample("18", 10, 1000));

        Assert.NotNull(afterRetry);
        Assert.Equal(0.01, afterRetry!.Fraction!.Value, 6);
    }

    [Fact]
    public void Ignores_samples_with_no_observable_data()
    {
        var aggregator = new ProgressAggregator();
        Assert.Null(aggregator.Observe(new ProgressSample("18", "downloading", null, null, null, null)));
    }

    [Fact]
    public void Marks_post_processing()
    {
        var aggregator = new ProgressAggregator();
        Assert.False(aggregator.IsPostProcessing);
        aggregator.MarkPostProcessing();
        Assert.True(aggregator.IsPostProcessing);
    }

    [Fact]
    public void ExpectParts_is_clamped_to_at_least_one()
    {
        var aggregator = new ProgressAggregator();
        aggregator.ExpectParts(0);
        Assert.Equal(1, aggregator.TotalParts);

        aggregator.ExpectParts(-5);
        Assert.Equal(1, aggregator.TotalParts);
    }

    [Fact]
    public void Reports_the_current_format_id()
    {
        var aggregator = new ProgressAggregator();
        var progress = aggregator.Observe(Sample("137", 100, 1000));
        Assert.Equal("137", progress!.CurrentFormatId);
    }

    [Fact]
    public void Exposes_speed_and_eta_from_the_latest_sample()
    {
        var aggregator = new ProgressAggregator();
        var progress = aggregator.Observe(Sample("18", 100, 1000, speed: 1234.5, eta: 42));

        Assert.Equal(1234.5, progress!.SpeedBytesPerSecond);
        Assert.Equal(42, progress.EtaSeconds);
    }
}
