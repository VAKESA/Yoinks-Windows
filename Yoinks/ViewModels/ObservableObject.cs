namespace Yoinks.ViewModels;

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Yoinks.Core.Models;

/// <summary>
/// Minimal observable base class. Implemented here rather than pulling in a whole MVVM
/// toolkit, because the app needs only property change notification.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

/// <summary>
/// One selectable row in the format list. Wraps a <see cref="FormatOption"/> and exposes
/// exactly the strings the row template binds to.
/// </summary>
public sealed class FormatRowViewModel : ObservableObject
{
    private bool _isSelected;

    public FormatRowViewModel(FormatOption option, int index, bool isLast = false)
    {
        Option = option;
        Index = index;
        IsLast = isLast;
    }

    public FormatOption Option { get; }

    /// <summary>1-based position, used for the 1-9 quick-pick shortcut.</summary>
    public int Index { get; }

    /// <summary>True for the final row, which suppresses the trailing hairline.</summary>
    public bool IsLast { get; }

    /// <summary>Inverse of <see cref="IsLast"/>: the separator shows above every row but the last.</summary>
    public bool IsNotLast => !IsLast;

    public string NumberLabel => Index is >= 1 and <= 9 ? Index.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>Number chips only appear for the 1-9 shortcut range.</summary>
    public bool NumberVisible => Index is >= 1 and <= 9;

    /// <summary>True when there is secondary detail to show.</summary>
    public bool SecondaryVisible => SecondaryLine.Length > 0;

    /// <summary>The primary line: "1080p · ~1.4 GB · MP4 · H.264".</summary>
    public string PrimaryLine => Core.Text.Humanize.FormatOptionLine(Option);

    /// <summary>Secondary detail: codecs / fps / mux hint. Empty when there is nothing to add.</summary>
    public string SecondaryLine
    {
        get
        {
            var parts = new List<string>(3);

            if (Option.Kind == FormatKind.AudioMp3)
            {
                parts.Add("Только звук");
            }
            else
            {
                if (Option.Fps is { } fps && fps > 0)
                {
                    parts.Add($"{fps} к/с");
                }

                var audio = Core.Text.Humanize.FriendlyAudioCodec(Option.AudioCodec);
                if (audio.Length > 0)
                {
                    parts.Add(audio);
                }

                if (Option.RequiresMux)
                {
                    parts.Add("видео + звук отдельно");
                }
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>True when this row needs FFmpeg; the UI can warn before starting.</summary>
    public bool RequiresFfmpeg => Option.Kind == FormatKind.AudioMp3 || Option.RequiresMux;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string AccessibleName => $"{PrimaryLine}";
}
