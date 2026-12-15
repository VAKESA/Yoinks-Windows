namespace Yoinks.ViewModels;

/// <summary>Everything the completion pill needs about a finished download.</summary>
public sealed class DownloadCompletedEventArgs : EventArgs
{
    public required string FilePath { get; init; }

    public required string Folder { get; init; }

    public required string FileName { get; init; }

    public long SizeBytes { get; init; }

    public required string SizeText { get; init; }

    /// <summary>e.g. «1080p · MP4» — the chosen format, if known.</summary>
    public string OptionLine { get; init; } = string.Empty;

    public string MediaTitle { get; init; } = string.Empty;

    /// <summary>Title · format · size, for the detail row.</summary>
    public string MetaLine { get; init; } = string.Empty;
}
