namespace Yoinks.Views;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Yoinks.Core.Appearance;
using Yoinks.Core.Models;
using Yoinks.Services;
using Yoinks.ViewModels;

/// <summary>
/// The actual main UI. It is a Page (not a Window) so x:Bind converters and theme-resource
/// lookups resolve against a FrameworkElement root. Contains only view logic.
///
/// Motion lives in fills, the focus ring, the theme crossfade and the ambient aurora. Text and
/// icons are deliberately never scaled/faded: doing that drops ClearType/subpixel quality until
/// the animation ends and was the cause of the brief "low resolution icons" after a theme switch.
/// </summary>
public sealed partial class MainPage : Page
{
    private App? _app;
    private MainWindow? _window;

    public MainPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    public MainViewModel ViewModel { get; private set; } = null!;

    internal Grid Root => RootGrid;

    /// <summary>The area that acts as the custom title-bar drag region.</summary>
    internal FrameworkElement DragRegionElement => DragRegion;

    internal void Attach(MainViewModel viewModel, App app, MainWindow window)
    {
        ViewModel = viewModel;
        _app = app;
        _window = window;
        DataContext = viewModel;
    }

    /// <summary>
    /// Reserves space on the right of the header equal to the window caption cluster, so the
    /// Settings button never sits underneath minimise/maximise/close. With the Tall caption
    /// height (48dip) the bar and the caption glyphs share one horizontal centre line.
    /// </summary>
    internal void SetCaptionInsets(double rightDipWidth, double titleBarDipHeight)
    {
        if (HeaderActions is not null)
        {
            // The trailing bar action must clear the window caption cluster entirely.
            HeaderActions.Margin = new Thickness(0, 0, Math.Max(0, rightDipWidth), 0);
        }

        if (NavigationBar is not null && titleBarDipHeight > 0)
        {
            // The bar never becomes shorter than the toolbar token, so the touch target and the
            // caption band stay aligned even on builds where the caption reports a smaller height.
            NavigationBar.Height = Math.Max(titleBarDipHeight, MinNavigationBarHeight);
        }
    }

    /// <summary>48dip matches the Tall caption band and the toolbar token.</summary>
    private const double MinNavigationBarHeight = 48d;

    internal void FocusUrlBox() => UrlBox?.Focus(FocusState.Programmatic);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Subscribe before applying: ActualThemeChanged can fire as soon as RequestedTheme is
        // set, and the glyph/label/backdrop/accent must follow every change.
        ActualThemeChanged += (_, _) => OnActualThemeChanged();

        // Apply the saved theme to this element so light/dark is correct immediately.
        if (_app is not null)
        {
            _app.ThemeService.Apply(_app.Settings.Current.Theme, this);
        }

        UpdateThemeToggle();

        // ActualTheme may settle on the next layout pass; re-sync once so the toggle is correct
        // on the very first frame even when the saved theme differs from the OS theme.
        DispatcherQueue.TryEnqueue(UpdateThemeToggle);

        FocusUrlBox();

        // Global shortcuts that belong to the page (number keys, Escape).
        KeyDown += OnPageKeyDown;

        // Personalisation + ambient backdrop: accent palette, gradient palette/speed/style.
        RefreshAppearance();

        // First ActualThemeChanged may arrive after Apply; apply accent again then.
        DispatcherQueue.TryEnqueue(RefreshAppearance);
    }

    private void OnActualThemeChanged()
    {
        // UpdateThemeToggle() must run before RefreshAppearance() because the latter resolves the
        // accent for ActualTheme; both are idempotent.
        UpdateThemeToggle();
        RefreshAppearance();
    }

    /// <summary>
    /// Applies the user's personalisation (accent, gradient palette/speed, glass/solid style) to
    /// this page. Called on load, after Settings save and on theme changes.
    /// </summary>
    internal void RefreshAppearance()
    {
        if (_app is null)
        {
            return;
        }

        var dark = ActualTheme == ElementTheme.Dark;
        _app.Personalization.ApplyAccent(this, dark);
        _app.Personalization.ApplySurfaces(dark);

        var systemAnimations = _app.ThemeService.AreAnimationsEnabled();
        var settings = _app.Settings.Current;

        // The gradient shimmer is controlled ONLY by our own «Анимация фона» switch. It used to
        // be gated by Windows «Эффекты анимации» too; on machines where that OS toggle is off the
        // switch did nothing and the speed slider looked dead. The explicit in-app switch wins
        // for the backdrop; the OS reduced-motion preference still controls the theme crossfade
        // and the focus-ring fade.
        var userMotion = settings.BackdropAnimated;

        if (Aurora is not null)
        {
            Aurora.Configure(_app.Personalization, userMotion, _auroraActive);
        }

        // Glass: the page root and the ambient layer are transparent, so the tunable acrylic
        // backdrop shows through; the scrim colour/alpha and the translucent cards come from the
        // glass sliders (GlassStyleRules). Solid: flat fallback. Ambient: Rust gradient.
        var glass = AppearanceRules.NormalizeStyle(settings.BackdropStyle) == AppearanceRules.StyleGlass;
        RootGrid.Background = null;
        if (GlassScrim is not null)
        {
            if (glass)
            {
                var g = _app.Personalization.ResolveGlass(dark);
                GlassScrim.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                    Windows.UI.Color.FromArgb(g.ScrimAlpha, g.ScrimColor.R, g.ScrimColor.G, g.ScrimColor.B));
                GlassScrim.Visibility = Visibility.Visible;
            }
            else
            {
                GlassScrim.Visibility = Visibility.Collapsed;
            }
        }
    }

    private bool _auroraActive = true;

    internal void SetAuroraActive(bool active)
    {
        _auroraActive = active;
        Aurora?.SetActive(active);
    }
    /// <summary>
    /// Keeps the sun/moon button honest: it shows the mode it will switch to, not the current
    /// one — sun while dark (click for light), moon while light (click for dark).
    /// </summary>
    /// <summary>
    /// True when the page is showing the dark palette. For explicit Light/Dark themes the
    /// requested mode is authoritative (ActualTheme can lag one layout pass behind Apply);
    /// Auto follows the element's effective theme.
    /// </summary>
    private bool IsDarkEffective => _app?.ThemeService.Requested switch
    {
        AppTheme.Light => false,
        AppTheme.Dark => true,
        _ => ActualTheme == ElementTheme.Dark,
    };

    private void UpdateThemeToggle()
    {
        if (ThemeToggleGlyph is null || ThemeToggleButton is null)
        {
            return;
        }

        var isDark = IsDarkEffective;

        // E706 = Brightness (sun), E708 = QuietHours (moon); both verified present in
        // Segoe Fluent Icons and Segoe MDL2 Assets.
        ThemeToggleGlyph.Glyph = isDark ? "\uE706" : "\uE708";

        var description = isDark ? "Переключить на светлую тему" : "Переключить на тёмную тему";
        ToolTipService.SetToolTip(ThemeToggleButton, description);
        AutomationProperties.SetName(ThemeToggleButton, description);
    }

    private void OnThemeToggleClick(object sender, RoutedEventArgs e)
    {
        if (_app is null)
        {
            return;
        }

        // Toggle against what is actually on screen, so a click always flips the appearance
        // even when the saved mode is Auto.
        var target = IsDarkEffective ? AppTheme.Light : AppTheme.Dark;

        if (!_app.Settings.Save(_app.Settings.Current with { Theme = target }))
        {
            return;
        }

        // Crossfade the page (old appearance fades into the new one). The glyph/label follow via
        // ThemeService.Requested + ActualThemeChanged; no transform/opacity touches the icon.
        _ = _app.ReapplyThemeAnimatedAsync();
        UpdateThemeToggle();
    }

    private void OnPageKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Escape:
                if (ViewModel.CanCancel)
                {
                    ViewModel.CancelCommand.Execute(null);
                    e.Handled = true;
                }

                break;

            case >= Windows.System.VirtualKey.Number1 and <= Windows.System.VirtualKey.Number9:
                if (ViewModel.ShowFormatList)
                {
                    var number = (int)e.Key - (int)Windows.System.VirtualKey.Number1 + 1;
                    ViewModel.SelectFormatByIndex(number);
                    e.Handled = true;
                }

                break;

            case Windows.System.VirtualKey.Enter:
                if (ViewModel.IsFormatsReady && ViewModel.CanDownload)
                {
                    ViewModel.DownloadCommand.Execute(null);
                    e.Handled = true;
                }
                else if (ViewModel.IsCompleted && ViewModel.OpenFolderCommand.CanExecute(null))
                {
                    ViewModel.OpenFolderCommand.Execute(null);
                    e.Handled = true;
                }

                break;
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_app is not null && _window is not null)
        {
            _app.ShowSettings(_window);
        }
    }

    private void OnUrlBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter && ViewModel.ResolveUrlCommand.CanExecute(null))
        {
            ViewModel.ResolveUrlCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Shows/hides the closed four-sided blue focus outline with a short fade.</summary>
    private void OnUrlBoxGotFocus(object sender, RoutedEventArgs e) => FadeFocusRing(show: true);

    private void OnUrlBoxLostFocus(object sender, RoutedEventArgs e) => FadeFocusRing(show: false);

    private void FadeFocusRing(bool show)
    {
        if (UrlFocusRing is null)
        {
            return;
        }

        if (_app is null || !_app.ThemeService.AreAnimationsEnabled())
        {
            UrlFocusRing.Opacity = show ? 1 : 0;
            return;
        }

        var animation = new DoubleAnimation
        {
            To = show ? 1 : 0,
            Duration = TimeSpan.FromMilliseconds(show ? 140 : 170),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, UrlFocusRing);
        Storyboard.SetTargetProperty(animation, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    /// <summary>
    /// The footer's folder label is a button: pick a new download folder, persist it and refresh
    /// the footer path immediately. The same folder can still be changed in Settings.
    /// </summary>
    private async void OnChangeDownloadFolderClick(object sender, RoutedEventArgs e)
    {
        if (_app is null || _window is null)
        {
            return;
        }

        try
        {
            var shell = new ShellService(() => _window.Handle);
            var picked = await shell.PickFolderAsync(ViewModel.DownloadDirectory);
            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            if (!_app.Settings.Save(_app.Settings.Current with { DownloadDirectory = picked }))
            {
                return;
            }

            ViewModel.ReloadSettings();
        }
        catch (Exception ex)
        {
            _app.Log.Error("Changing the download folder from the footer failed.", ex);
        }
    }

    private void OnFormatRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FormatRowViewModel row })
        {
            ViewModel.SelectFormatCommand.Execute(row);
        }
    }

    private void OnCopyPathClick(object sender, RoutedEventArgs e) =>
        _app?.CopyToClipboard(ViewModel.ResultPath);

    private void OnOpenFolderClick(object sender, RoutedEventArgs e) =>
        ViewModel.OpenFolderCommand.Execute(null);

    private void OnRetryClick(object sender, RoutedEventArgs e) => _ = ViewModel.ResolveAsync();
}
