namespace Yoinks.Views;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

/// <summary>Shows an element when the bound boolean is true.</summary>
public sealed class BoolVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        value is Visibility.Visible;
}

/// <summary>Shows an element when the bound boolean is false.</summary>
public sealed class InverseBoolVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        value is not Visibility.Visible;
}

/// <summary>
/// Shared helper for the two row-state converters. Resolves a brush by key from the merged
/// application resources, and falls back to a transparent brush so a missing key can never
/// crash the list.
/// </summary>
internal static class ThemeBrushLookup
{
    public static Brush Resolve(string key)
    {
        try
        {
            if (Application.Current.Resources.TryGetValue(key, out var value) && value is Brush brush)
            {
                return brush;
            }
        }
        catch (Exception)
        {
            // Fall through to the transparent brush below.
        }

        return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }
}

/// <summary>
/// Row border: a blue ring when the row is the selected format, nothing otherwise.
/// On iOS the selected cell is marked by a tint plus a checkmark, so the unselected border
/// is transparent rather than a visible grey box.
/// </summary>
public sealed class SelectedRowBorderConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        ThemeBrushLookup.Resolve(value is true ? "YoinksRowBorderSelectedBrush" : "YoinksRowBorderBrush");

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

/// <summary>Row fill: tinted blue when selected, standard cell surface otherwise.</summary>
public sealed class SelectedRowBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        ThemeBrushLookup.Resolve(value is true ? "YoinksRowBackgroundSelectedBrush" : "YoinksRowBackgroundBrush");

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
