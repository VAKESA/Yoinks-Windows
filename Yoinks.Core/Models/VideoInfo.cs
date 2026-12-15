namespace Yoinks.Core.Models;

/// <summary>
/// Metadata for exactly one downloadable item. When the user pastes a playlist URL,
/// the resolver collapses it to the first usable entry, so this type never describes
/// a whole playlist.
/// </summary>
public sealed record VideoInfo
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public string? Uploader { get; init; }

    public TimeSpan? Duration { get; init; }

    public string? WebpageUrl { get; init; }

    public string? ExtractorKey { get; init; }

    public string? ThumbnailUrl { get; init; }

    public long? ViewCount { get; init; }

    public bool IsLive { get; init; }

    public IReadOnlyList<RawFormat> Formats { get; init; } = [];

    /// <summary>True when the pasted URL resolved to a playlist and we picked entry #1.</summary>
    public bool WasPlaylist { get; init; }

    /// <summary>How many entries the playlist reported, when it was a playlist.</summary>
    public int? PlaylistEntryCount { get; init; }

    /// <summary>The URL that should actually be handed to the downloader.</summary>
    public string? ResolvedUrl { get; init; }
}
