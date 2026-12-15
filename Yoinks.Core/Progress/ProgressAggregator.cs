using Yoinks.Core.Models;

namespace Yoinks.Core.Progress;

/// <summary>
/// Merges per-stream progress samples into one monotonic job progress.
///
/// The rule that matters: the UI must never jump backwards when yt-dlp finishes the
/// video stream and starts the audio stream. We only report a fraction when we have
/// trustworthy totals for every stream; otherwise we report the current stream's
/// fraction, prefixed by how many streams are already complete.
/// </summary>
public sealed class ProgressAggregator
{
    private readonly List<PartState> _parts = [];
    private int _currentPartIndex = -1;
    private bool _startedPostProcessing;

    /// <summary>Total streams expected for this job (1 for progressive, 2 for a merge).</summary>
    public int TotalParts { get; private set; } = 1;

    /// <summary>True once a merge or audio-extraction step has been announced.</summary>
    public bool IsPostProcessing => _startedPostProcessing;

    /// <summary>Declares how many streams the job will transfer.</summary>
    public void ExpectParts(int count)
    {
        TotalParts = Math.Max(1, count);
    }

    public void MarkPostProcessing() => _startedPostProcessing = true;

    /// <summary>
    /// Folds one sample in and returns the aggregated progress. Returns null when the
    /// sample carried nothing observable (so callers can skip UI updates).
    /// </summary>
    public DownloadProgress? Observe(ProgressSample sample)
    {
        if (sample.DownloadedBytes is null && sample.SpeedBytesPerSecond is null && sample.TotalBytes is null)
        {
            return null;
        }

        var index = ResolvePartIndex(sample.FormatId);
        var part = _parts[index];

        // A smaller downloaded count within the same part means the engine restarted the
        // file (e.g. retry); reset that part instead of letting the bar go backwards.
        if (part.DownloadedBytes is { } previous && sample.DownloadedBytes is { } current && current < previous)
        {
            part.DownloadedBytes = 0;
        }

        part.DownloadedBytes = sample.DownloadedBytes ?? part.DownloadedBytes;
        part.TotalBytes = sample.TotalBytes ?? part.TotalBytes;
        part.Speed = sample.SpeedBytesPerSecond ?? part.Speed;
        part.Eta = sample.EtaSeconds ?? part.Eta;
        part.IsFinished = sample.IsFinished || (part.TotalBytes is { } t && t > 0 && part.DownloadedBytes >= t);

        return Compose(index, sample);
    }

    private DownloadProgress Compose(int index, ProgressSample sample)
    {
        var completedBefore = 0L;
        var knownTotal = 0L;
        // A total can only be trusted when every expected stream has reported one. Otherwise
        // the last finished stream would read 100% while a second stream is still pending.
        var allTotalsKnown = _parts.Count >= TotalParts;

        for (var i = 0; i < _parts.Count; i++)
        {
            var p = _parts[i];
            if (p.TotalBytes is { } t)
            {
                knownTotal += t;
                completedBefore += Math.Min(p.DownloadedBytes ?? 0, t);
            }
            else
            {
                allTotalsKnown = false;
                completedBefore += p.DownloadedBytes ?? 0;
            }
        }

        var current = _parts[index];
        long? downloaded;
        long? total;
        double? fraction;

        if (allTotalsKnown && knownTotal > 0)
        {
            // Every stream's size is known: report one truthful overall percentage.
            downloaded = completedBefore;
            total = knownTotal;
            fraction = Math.Clamp(completedBefore / (double)knownTotal, 0d, 1d);
        }
        else if (TotalParts > 1 && current.TotalBytes is { } liveTotal && liveTotal > 0
                 && current.DownloadedBytes is { } liveDone)
        {
            // Multi-stream job with an unknown size somewhere. We can still show a truthful
            // overall value when we know how many streams are already fully transferred:
            // each completed stream contributes its own share, and the running stream
            // contributes its fraction of the remaining share. The result is monotonic and
            // never reads 100% before the job is actually done.
            var finishedWeight = CountFinishedPartsExcluding(index);
            var remainingWeight = Math.Max(1, TotalParts - finishedWeight);
            var streamFraction = Math.Clamp(liveDone / (double)liveTotal, 0d, 1d);
            var overall = (finishedWeight + streamFraction) / TotalParts;

            downloaded = current.DownloadedBytes;
            total = liveTotal;
            fraction = Math.Clamp(overall, 0d, 0.999);
        }
        else if (current is { TotalBytes: { } partTotal, DownloadedBytes: { } partDone } && partTotal > 0)
        {
            // Single stream with a known total: its own progress is the job's progress.
            downloaded = partDone;
            total = partTotal;
            fraction = Math.Clamp(partDone / (double)partTotal, 0d, 1d);
        }
        else
        {
            downloaded = current.DownloadedBytes;
            total = null;
            fraction = null;
        }

        return new DownloadProgress
        {
            Fraction = fraction,
            DownloadedBytes = downloaded,
            TotalBytes = total,
            SpeedBytesPerSecond = sample.SpeedBytesPerSecond ?? current.Speed,
            EtaSeconds = sample.EtaSeconds ?? current.Eta,
            CurrentPart = index + 1,
            TotalParts = TotalParts,
            CurrentFormatId = sample.FormatId,
        };
    }

    /// <summary>
    /// Counts streams other than <paramref name="excludeIndex"/> that have fully transferred.
    /// </summary>
    private int CountFinishedPartsExcluding(int excludeIndex)
    {
        var count = 0;
        for (var i = 0; i < _parts.Count; i++)
        {
            if (i != excludeIndex && _parts[i].IsFinished)
            {
                count++;
            }
        }

        return count;
    }

    private int ResolvePartIndex(string? formatId)    {
        // Known format id: reuse its slot; new id: open the next slot.
        if (formatId is not null)
        {
            for (var i = 0; i < _parts.Count; i++)
            {
                if (string.Equals(_parts[i].FormatId, formatId, StringComparison.Ordinal))
                {
                    _currentPartIndex = i;
                    return i;
                }
            }

            var newIndex = _parts.Count;
            _parts.Add(new PartState { FormatId = formatId });
            _currentPartIndex = newIndex;
            if (newIndex + 1 > TotalParts)
            {
                TotalParts = newIndex + 1;
            }

            return newIndex;
        }

        if (_currentPartIndex >= 0)
        {
            return _currentPartIndex;
        }

        _parts.Add(new PartState());
        _currentPartIndex = 0;
        return 0;
    }

    private sealed class PartState
    {
        public string? FormatId { get; init; }

        public long? DownloadedBytes { get; set; }

        public long? TotalBytes { get; set; }

        public double? Speed { get; set; }

        public long? Eta { get; set; }

        public bool IsFinished { get; set; }
    }
}
