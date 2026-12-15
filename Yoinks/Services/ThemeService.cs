namespace Yoinks.Services;

using Yoinks.Core.Models;

/// <summary>
/// Applies the chosen theme to the running window without restarting it.
/// Windows does not allow changing <c>Application.RequestedTheme</c> after startup, so the
/// supported approach is to set <c>FrameworkElement.RequestedTheme</c> on the window root.
/// </summary>
public interface IThemeService
{
    AppTheme Requested { get; }

    /// <summary>Applies a theme to the given root element immediately.</summary>
    void Apply(AppTheme theme, FrameworkElement root);

    /// <summary>Raised when the OS light/dark setting changes while the app is running.</summary>
    event EventHandler? SystemThemeChanged;

    /// <summary>True when the OS reports dark mode right now.</summary>
    bool IsSystemDark();

    /// <summary>True when system animations are enabled (we honour this for transitions).</summary>
    bool AreAnimationsEnabled();
}

public sealed class ThemeService : IThemeService
{
    private readonly UISettings _uiSettings;
    private EventHandler? _systemThemeChanged;

    public ThemeService()
    {
        _uiSettings = new UISettings();
    }

    public AppTheme Requested { get; private set; } = AppTheme.Auto;

    public event EventHandler? SystemThemeChanged
    {
        add
        {
            if (_systemThemeChanged is null)
            {
                // ColorValuesChanged can fire on a background thread; consumers marshal.
                _uiSettings.ColorValuesChanged += OnColorValuesChanged;
            }

            _systemThemeChanged += value;
        }
        remove
        {
            _systemThemeChanged -= value;
            if (_systemThemeChanged is null)
            {
                _uiSettings.ColorValuesChanged -= OnColorValuesChanged;
            }
        }
    }

    public void Apply(AppTheme theme, FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);

        Requested = theme;

        // ElementTheme.Default follows the OS setting, which is exactly "Auto".
        root.RequestedTheme = theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
    }

    public bool IsSystemDark()
    {
        try
        {
            // GetColorValue is the documented way to read the current system background.
            var background = _uiSettings.GetColorValue(UIColorType.Background);
            return background.R < 128 && background.G < 128 && background.B < 128;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool AreAnimationsEnabled()
    {
        try
        {
            return _uiSettings.AnimationsEnabled;
        }
        catch (Exception)
        {
            return true;
        }
    }

    private void OnColorValuesChanged(UISettings sender, object args) =>
        _systemThemeChanged?.Invoke(this, EventArgs.Empty);
}
