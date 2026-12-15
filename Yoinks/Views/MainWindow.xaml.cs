namespace Yoinks.Views;

using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Yoinks.Core.Appearance;
using Yoinks.Core.Models;
using Yoinks.Interop;
using Yoinks.ViewModels;

/// <summary>
/// Shell window: owns the native window (chrome, backdrop, placement) and hosts MainPage,
/// which holds the actual UI and bindings.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly App _app;

    public MainWindow(MainViewModel viewModel, App app)
    {
        _app = app;
        ViewModel = viewModel;

        InitializeComponent();

        Title = "Yoinks";
        ContentPage.Attach(viewModel, app, this);

        ApplyBackdrop();
        ConfigureTitleBar();
        RestorePlacement();
        HookEvents();
    }

    public MainViewModel ViewModel { get; }

    /// <summary>The page that hosts all UI. Exposed so App can re-apply the theme to it.</summary>
    public MainPage UiPage => ContentPage;

    internal Grid PageRoot => ContentPage.Root;

    /// <summary>HWND of this window, used by tray, hotkey and pickers.</summary>
    public IntPtr Handle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    // ---- Window appearance -----------------------------------------------------

    /// <summary>Custom tunable acrylic controller (exposes tint/opacity/density). Only set in glass mode.</summary>
    private Controls.TunableAcrylicBackdrop? _acrylicBackdrop;

    /// <summary>Reads the Windows "Transparency effects" toggle (Settings → Personalisation → Colours).</summary>
    private static bool IsTransparencyEnabled()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("EnableTransparency") is int value && value != 0;
        }
        catch
        {
            return true;
        }
    }

    internal void ApplyBackdrop()
    {
        try
        {
            // The page draws its own opaque background in ambient/solid mode, so whatever the
            // window backdrop is only matters in "glass" mode. We still install the Mica/Acrylic
            // controller for glass and for the window chrome; in ambient mode the opaque page
            // covers it completely.
            var style = AppearanceRules.NormalizeStyle(_app.Settings.Current.BackdropStyle);
            _app.Log.Info($"Backdrop: style={style}, acrylicSupported={DesktopAcrylicController.IsSupported()}, micaSupported={MicaController.IsSupported()}, current={SystemBackdrop?.GetType().Name ?? "null"}");

            if (style == AppearanceRules.StyleGlass)
            {
                // "Liquid glass": a tunable DesktopAcrylicController backdrop (tint colour/opacity,
                // luminosity, thin/base/dense variant) driven by the glass sliders in
                // Settings → Кастомизация. Reuse the existing instance so slider changes are live
                // and cheap; the page supplies the translucent card/scrim layers on top.
                NativeMethods.DisableAcrylicBlur(Handle);
                var dark = ContentPage.ActualTheme == ElementTheme.Dark;
                var glassStyle = _app.Personalization.ResolveGlass(dark);

                if (DesktopAcrylicController.IsSupported())
                {
                    if (_acrylicBackdrop is null)
                    {
                        _acrylicBackdrop = new Controls.TunableAcrylicBackdrop(glassStyle);
                        SystemBackdrop = _acrylicBackdrop;
                    }
                    else
                    {
                        _acrylicBackdrop.Update(glassStyle);
                    }
                }
                else if (_acrylicBackdrop is null && MicaController.IsSupported())
                {
                    SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
                }

                WindowRoot.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                _app.Log.Info($"Backdrop: glass (acrylicSupported={DesktopAcrylicController.IsSupported()}, DWM transparency={IsTransparencyEnabled()}, tint={glassStyle.TintColor.Hex} opacity={glassStyle.TintOpacity:0.00} lum={glassStyle.LuminosityOpacity:0.00} density={glassStyle.Density}, attached={_acrylicBackdrop?.IsAttached}).");
            }
            else if (MicaController.IsSupported())
            {
                // On Windows 11 Mica is the right material: it respects the desktop wallpaper
                // while keeping text readable.
                _acrylicBackdrop = null;
                NativeMethods.DisableAcrylicBlur(Handle);
                SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
                WindowRoot.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
            else if (DesktopAcrylicController.IsSupported())
            {
                // Windows 10 fallback: acrylic is supported from 1809 onward.
                _acrylicBackdrop = null;
                NativeMethods.DisableAcrylicBlur(Handle);
                SystemBackdrop = new DesktopAcrylicBackdrop();
                WindowRoot.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
            else
            {
                _acrylicBackdrop = null;
                NativeMethods.DisableAcrylicBlur(Handle);
                WindowRoot.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
        }
        catch (Exception)
        {
            // Never let window chrome break the app; the themed page background stays.
        }
    }

    /// <summary>
    /// Re-applies the window-level appearance after the user saved Settings → Кастомизация:
    /// glass uses the system acrylic backdrop, ambient/solid use the page's own layer (the window
    /// backdrop is covered by the opaque page in those modes).
    /// </summary>
    public void RefreshAppearance()
    {
        try
        {
            ApplyBackdrop();
            ContentPage.RefreshAppearance();
        }
        catch (Exception ex)
        {
            _app.Log.Error("Refreshing the window appearance failed.", ex);
        }
    }

    private void ConfigureTitleBar()
    {
        try
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(ContentPage.DragRegionElement);

            if (AppWindow is not null)
            {
                // Tall (48dip) caption buttons align vertically with the 48dip app bar, so the
                // Settings gear sits on the same optical line as minimise/maximise/close.
                AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            }

            // The window caption buttons (minimise/maximise/close) are drawn by the shell on
            // top of our extended content. Reserve exactly their measured width so the
            // Settings button can never sit underneath them.
            UpdateCaptionInset();
        }
        catch (Exception)
        {
            // Custom title bar is cosmetic; keep going with the default one.
        }
    }

    /// <summary>
    /// Pushes the header's right edge in by the width the caption buttons occupy.
    /// </summary>
    public void UpdateCaptionInset()
    {
        try
        {
            var titleBar = AppWindow?.TitleBar;
            if (titleBar is null)
            {
                return;
            }

            var scale = ContentPage.XamlRoot?.RasterizationScale ?? 1d;
            if (scale <= 0)
            {
                scale = 1d;
            }

            var inset = titleBar.RightInset;
            var height = titleBar.Height;

            // RightInset and Height are physical pixels; the layout works in DIPs.
            var dipInset = (inset > 0 ? inset / scale : 0) + CaptionGapDip;
            var dipHeight = height > 0 ? height / scale : 0;

            ContentPage.SetCaptionInsets(dipInset, dipHeight);
        }
        catch (Exception)
        {
            // Fall back to the stylesheet default inset.
        }
    }

    /// <summary>Extra breathing room between our button and the caption cluster.</summary>
    private const double CaptionGapDip = 10d;

    /// <summary>Re-applies caption button colours after a light/dark switch.</summary>
    public void RefreshTitleBarTheme()
    {
        try
        {
            var titleBar = AppWindow?.TitleBar;
            if (titleBar is null)
            {
                return;
            }

            var isDark = ContentPage.ActualTheme == ElementTheme.Dark;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonHoverBackgroundColor = isDark
                ? Windows.UI.Color.FromArgb(26, 245, 245, 247)
                : Windows.UI.Color.FromArgb(16, 29, 29, 31);
            titleBar.ButtonPressedBackgroundColor = isDark
                ? Windows.UI.Color.FromArgb(46, 245, 245, 247)
                : Windows.UI.Color.FromArgb(30, 29, 29, 31);
            // #F5F5F7 on black, #1D1D1F on #F5F5F7 — the same ink roles as the page text.
            titleBar.ButtonForegroundColor = isDark
                ? Windows.UI.Color.FromArgb(255, 245, 245, 247)
                : Windows.UI.Color.FromArgb(255, 29, 29, 31);
            titleBar.ButtonHoverForegroundColor = titleBar.ButtonForegroundColor;
            titleBar.ButtonInactiveForegroundColor = isDark
                ? Windows.UI.Color.FromArgb(255, 161, 161, 166)
                : Windows.UI.Color.FromArgb(255, 110, 110, 115);
        }
        catch (Exception)
        {
            // Title bar colouring is unsupported on some builds; ignore.
        }
    }

    // ---- Placement -------------------------------------------------------------

    private void RestorePlacement()
    {
        try
        {
            var placement = _app.Settings.Current.Window;
            var appWindow = AppWindow;
            if (appWindow is null)
            {
                return;
            }

            var width = Math.Max(560, placement.Width);
            var height = Math.Max(420, placement.Height);

            // Translate the saved physical rect onto a connected monitor. If the monitor that
            // held the window is gone, fall back to the nearest available display area.
            var display = DisplayArea.GetFromPoint(
                new PointInt32(placement.X, placement.Y),
                DisplayAreaFallback.Nearest);

            if (display is not null)
            {
                var work = display.WorkArea;
                var w = Math.Min(width, work.Width);
                var h = Math.Min(height, work.Height);
                var x = Math.Clamp(placement.X, work.X, work.X + work.Width - w);
                var y = Math.Clamp(placement.Y, work.Y, work.Y + work.Height - h);

                appWindow.MoveAndResize(new RectInt32(x, y, w, h));
            }
            else
            {
                appWindow.Resize(new SizeInt32(width, height));
            }
        }
        catch (Exception)
        {
            try
            {
                AppWindow?.Resize(new SizeInt32(820, 620));
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>Saves the current placement so the next launch restores it.</summary>
    public void SavePlacement()
    {
        try
        {
            var appWindow = AppWindow;
            if (appWindow is null)
            {
                return;
            }

            var isMaximized = appWindow.Presenter is OverlappedPresenter presenter
                              && presenter.State == OverlappedPresenterState.Maximized;

            if (isMaximized)
            {
                // Keep the restored bounds so un-maximizing next launch looks right.
                var saved = _app.Settings.Current.Window;
                _app.SaveWindowPlacement(new WindowPlacement
                {
                    X = saved.X,
                    Y = saved.Y,
                    Width = saved.Width,
                    Height = saved.Height,
                    IsMaximized = true,
                });
                return;
            }

            var position = appWindow.Position;
            var size = appWindow.Size;

            _app.SaveWindowPlacement(new WindowPlacement
            {
                X = position.X,
                Y = position.Y,
                Width = size.Width,
                Height = size.Height,
                IsMaximized = false,
            });
        }
        catch (Exception)
        {
            // Never fail shutdown because placement could not be saved.
        }
    }

    // ---- Events ----------------------------------------------------------------

    private void HookEvents()
    {
        ViewModel.BringToFrontRequested += (_, _) => BringToFront();
        Closed += OnClosed;

        // React to OS theme changes so light/dark switching is immediate.
        _app.ThemeService.SystemThemeChanged += OnSystemThemeChanged;

        // Accent / backdrop palette / glass mode follow the live theme too. RefreshTitleBarTheme
        // must run first so the caption glyphs match the new palette.
        ContentPage.ActualThemeChanged += (_, _) =>
        {
            RefreshTitleBarTheme();
            RefreshAppearance();
        };

        // Pause the ambient aurora drift while the window is in the background.
        Activated += (_, args) =>
            ContentPage.SetAuroraActive(args.WindowActivationState != WindowActivationState.Deactivated);

        // The caption inset is measured in physical pixels, so it must be recomputed when the
        // window moves to a monitor with a different DPI or is resized.
        if (ContentPage.XamlRoot is { } root)
        {
            root.Changed += (_, _) => UpdateCaptionInset();
        }

        AppWindow.Changed += OnAppWindowChanged;
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidSizeChange || args.DidPositionChange || args.DidPresenterChange)
        {
            UpdateCaptionInset();
        }
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        SavePlacement();
        _app.ThemeService.SystemThemeChanged -= OnSystemThemeChanged;
        ViewModel.Dispose();
    }

    private void OnSystemThemeChanged(object? sender, EventArgs e)
    {
        // ColorValuesChanged can arrive on a background thread; marshal before touching XAML.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_app.Settings.Current.Theme == AppTheme.Auto)
            {
                RefreshTitleBarTheme();
                ApplyBackdrop();
            }
        });
    }

    public void BringToFront()
    {
        try
        {
            var hwnd = Handle;
            var wasMinimized = NativeMethods.IsIconic(hwnd);

            if (wasMinimized)
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            }
            else if (_app is not null && !_app.IsWindowVisible(hwnd))
            {
                // Hidden to tray: AppWindow.Show restores the taskbar entry before we activate.
                AppWindow.Show();
            }

            Activate();

            // A process that did not receive the last input event is not allowed to steal the
            // foreground (SetForegroundWindow silently fails). A second launch is exactly that
            // case, so attach to the current foreground thread for the duration of the call.
            NativeMethods.ForceForeground(hwnd);

            if (wasMinimized)
            {
                // Some shells ignore SW_RESTORE when the window belongs to a background process.
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOW);
            }

            // No long reveal animation: focus the link box so typing works immediately.
            ContentPage.FocusUrlBox();
        }
        catch (Exception)
        {
        }
    }

    /// <summary>
    /// Sets the window icon explicitly from the generated .ico. WinUI derives the taskbar/title
    /// bar icon from the exe resource, but unpackaged launches can show the default icon; this
    /// covers both the large and small slots via WM_SETICON (the owned HICONs are kept for the
    /// lifetime of the window).
    /// </summary>
    internal void ApplyAppIcon(string iconPath)
    {
        try
        {
            if (!File.Exists(iconPath))
            {
                return;
            }

            var hwnd = Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            var small = NativeMethods.LoadIconFromFile(iconPath, Math.Max(16, NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSMICON)));
            var big = NativeMethods.LoadIconFromFile(iconPath, Math.Max(32, NativeMethods.GetSystemMetrics(NativeMethods.SM_CXICON)));

            if (small != IntPtr.Zero)
            {
                _ownedIcons.Add(small);
                NativeMethods.SendMessage(hwnd, NativeMethods.WM_SETICON, (IntPtr)NativeMethods.ICON_SMALL, small);
            }

            if (big != IntPtr.Zero)
            {
                _ownedIcons.Add(big);
                NativeMethods.SendMessage(hwnd, NativeMethods.WM_SETICON, (IntPtr)NativeMethods.ICON_BIG, big);
            }
        }
        catch (Exception)
        {
            // Icon polish is best-effort; never block window creation.
        }
    }

    private readonly List<IntPtr> _ownedIcons = [];
}
