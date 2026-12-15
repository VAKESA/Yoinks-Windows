namespace Yoinks;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Yoinks.Core.Diagnostics;
using Yoinks.Core.Files;
using Yoinks.Core.Models;
using Yoinks.Core.Settings;
using Yoinks.Core.Tools;
using Yoinks.Core.YtDlp;
using Yoinks.Interop;
using Yoinks.Services;
using Yoinks.ViewModels;
using Yoinks.Views;

/// <summary>
/// Application composition root: builds the service container, owns the single window, the
/// tray icon and the global hotkey, and routes second-instance activations.
/// </summary>
public partial class App : Application
{
    private IServiceProvider? _services;
    private MainWindow? _window;
    private MainViewModel? _mainViewModel;
    private TrayService? _tray;
    private HotkeyService? _hotkey;
    private bool _exiting;
    private bool _themeSwitchInProgress;
    private Views.DownloadIsland? _island;

    public App()
    {
        InitializeComponent();

        // Surface unhandled exceptions in the log instead of vanishing silently.
        UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log?.Error("AppDomain unhandled exception.", e.ExceptionObject as Exception);
    }

    public SettingsService Settings { get; private set; } = null!;

    public ThemeService ThemeService { get; private set; } = null!;

    /// <summary>Applies accent/backdrop/glass personalisation from settings (Settings → Кастомизация).</summary>
    public PersonalizationService Personalization { get; private set; } = null!;

    public ILog Log { get; private set; } = NullLog.Instance;

    public bool TrayAvailable => _tray?.IsAvailable == true;

    /// <summary>
    /// DispatcherQueue for the UI thread. Captured once at startup because App itself has no
    /// DispatcherQueue property (only Window/FrameworkElement do).
    /// </summary>
    private Microsoft.UI.Dispatching.DispatcherQueue UiDispatcher { get; set; } = null!;

    /// <summary>Root element of the main window, used to re-apply themes live.</summary>
    public FrameworkElement? MainWindowRoot => _window?.UiPage;

    /// <summary>The main view model, used by settings to refresh paths after edits.</summary>
    public MainViewModel? ActiveViewModel => _mainViewModel;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        UiDispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        // 1. Settings first: theme and tool paths depend on them.
        Settings = new SettingsService();
        Settings.Load();

        var fileLog = new FileLog();
        Log = fileLog;
        Log.Info("Yoinks starting.");

        ThemeService = new ThemeService();
        Personalization = new PersonalizationService(() => Settings.Current);
        Controls.TunableAcrylicBackdrop.Log = message => Log?.Info(message);
        Views.DownloadIsland.Log = message => Log?.Info(message);

        // 2. DI container.
        _services = BuildServices(fileLog);

        // 3. Main window. The view model is created once and held: resolving it again from
        //    the container would produce a different instance with no tools loaded.
        var viewModel = _services.GetRequiredService<MainViewModel>();
        _mainViewModel = viewModel;
        _window = new MainWindow(viewModel, this);
        _window.Activate();

        // Taskbar / Alt-Tab / title bar icon: apply the same generated artwork explicitly.
        _window.ApplyAppIcon(AppIconPath);

        // 4. Apply the saved theme before interacting further so there is no light flash.
        ThemeService.Apply(Settings.Current.Theme, _window.UiPage);
        _window.RefreshTitleBarTheme();
        _window.RefreshAppearance();

        // 5. Tray + hotkey are best-effort platform features.
        SetupTray();
        SetupHotkey();
        HookViewModelEvents(viewModel);
        HookActivation();

        // 6. Startup work (tool discovery + clipboard suggestion) runs off the UI thread.
        _ = viewModel.InitializeAsync();

        // Dev/diagnostic hook: YOINKS_ISLAND_PREVIEW=1 shows the completion pill with sample data
        // shortly after start (used by tools/test-completion-island.ps1 on networks where a real
        // download cannot run). It is inert in normal launches.
        if (Environment.GetEnvironmentVariable("YOINKS_ISLAND_PREVIEW") == "1")
        {
            var preview = UiDispatcher.CreateTimer();
            preview.Interval = TimeSpan.FromSeconds(2);
            preview.IsRepeating = false;
            preview.Tick += (_, _) => ShowCompletionIsland(new DownloadCompletedEventArgs
            {
                FilePath = @"R:\Downloads\SpaceX - At dawn from the gateway to Mars.mp4",
                Folder = @"R:\Downloads",
                FileName = "SpaceX - At dawn from the gateway to Mars.mp4",
                SizeBytes = 21193311,
                SizeText = "20,2 МБ",
                OptionLine = "1080p · MP4",
                MediaTitle = "SpaceX — At dawn from the gateway to Mars",
                MetaLine = "SpaceX — At dawn from the gateway to Mars · 1080p · MP4 · 20,2 МБ",
            });
            preview.Start();
        }

        Log.Info($"Startup complete. tray={TrayAvailable} hotkey={_hotkey?.IsRegistered}");
    }

    private IServiceProvider BuildServices(ILog fileLog)
    {
        var services = new ServiceCollection();

        services.AddSingleton<ILog>(fileLog);
        services.AddSingleton<ISettingsService>(Settings);
        services.AddSingleton<IThemeService>(ThemeService);
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IYtDlpService, YtDlpService>();
        services.AddSingleton<IFileService>(_ => new FileService());

        // The tool locator reads the user's saved tool paths from settings on every lookup, so a
        // path chosen in Settings takes effect without restarting the app.
        services.AddSingleton<IToolLocator>(_ => new ToolLocator(
            savedPath: kind => kind switch
            {
                ToolKind.YtDlp => Settings.Current.YtDlpPath,
                ToolKind.Ffmpeg => Settings.Current.FfmpegPath,
                ToolKind.Ffprobe => Settings.Current.FfprobePath,
                ToolKind.Deno => Settings.Current.DenoPath,
                _ => null,
            },
            pathEnvironment: null));

        services.AddSingleton<IShellService>(sp => new ShellService(() => _window?.Handle ?? IntPtr.Zero));
        services.AddSingleton<MainViewModel>(sp => new MainViewModel(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<IToolLocator>(),
            sp.GetRequiredService<IYtDlpService>(),
            sp.GetRequiredService<IFileService>(),
            sp.GetRequiredService<IClipboardService>(),
            sp.GetRequiredService<IShellService>(),
            sp.GetRequiredService<IThemeService>(),
            sp.GetRequiredService<ILog>(),
            Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));

        return services.BuildServiceProvider();
    }

    private void HookViewModelEvents(MainViewModel viewModel)
    {
        viewModel.ExitRequested += (_, _) => ExitApplication();
        viewModel.DownloadCompleted += (_, info) => UiDispatcher.TryEnqueue(() => ShowCompletionIsland(info));

        // Close-to-tray: only when the tray really exists, otherwise the user could hide the
        // app with no way to get it back.
        if (_window is not null)
        {
            _window.AppWindow.Closing += OnWindowClosing;
        }
    }

    private void OnWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exiting)
        {
            return;
        }

        if (TrayAvailable && Settings.Current.MinimizeToTrayOnClose)
        {
            // Cancel the close and hide instead.
            args.Cancel = true;
            HideToTray();
        }
    }

    private void HideToTray()
    {
        try
        {
            _window?.SavePlacement();
            _window?.AppWindow.Hide();
            Log.Info("Window hidden to tray.");
        }
        catch (Exception ex)
        {
            Log.Error("Hiding to tray failed.", ex);
        }
    }

    /// <summary>
    /// The app icon as a full path (copied next to the exe). Used by the tray and by the window so
    /// the taskbar/titlebar and notification area all show the Yoinks artwork instead of the
    /// default Windows application icon.
    /// </summary>
    public static string AppIconPath =>
        Path.Combine(AppContext.BaseDirectory, "Assets", "Logo", "yoinks.ico");

    private void SetupTray()
    {
        try
        {
            // Pass an HICON provider — NOT the window handle. TrayService takes ownership of the
            // loaded icon and destroys it on Dispose. The shell picks the right size for the DPI.
            var tray = new TrayService(() =>
            {
                var icon = NativeMethods.LoadIconFromFile(AppIconPath, 32);
                return icon;
            });

            var hwnd = _window is null ? IntPtr.Zero : _window.Handle;
            if (tray.Initialize(hwnd, "Yoinks"))
            {
                tray.Activated += (_, _) => UiDispatcher.TryEnqueue(() => ShowWindowFromTray());
                tray.ExitRequested += (_, _) => UiDispatcher.TryEnqueue(ExitApplication);
                _tray = tray;
                Log.Info("Tray icon initialised.");
            }
            else
            {
                tray.Dispose();
                Log.Warn("Tray icon unavailable; close will exit the app.");
            }
        }
        catch (Exception ex)
        {
            Log.Error("Tray setup failed.", ex);
        }
    }

    private void SetupHotkey()
    {
        try
        {
            var hotkey = new HotkeyService();
            var hwnd = _window?.Handle ?? IntPtr.Zero;

            if (hotkey.Register(hwnd, Settings.Current.Hotkey, ShowWindowFromTray, out var error))
            {
                _hotkey = hotkey;
                Log.Info($"Hotkey registered: {Settings.Current.Hotkey}");
            }
            else
            {
                hotkey.Dispose();
                Log.Warn($"Hotkey unavailable: {error}");
            }
        }
        catch (Exception ex)
        {
            Log.Error("Hotkey setup failed.", ex);
        }
    }

    /// <summary>True when the main window is visible (not hidden to the tray or minimized away).</summary>
    public bool IsWindowVisible(IntPtr hwnd) => hwnd != IntPtr.Zero && NativeMethods.IsWindowVisible(hwnd);

    /// <summary>
    /// Shows the Dynamic-Island style completion pill (separate always-on-top window) when a
    /// download finishes. Controlled by Settings → Кастомизация → «Уведомление о загрузке».
    /// </summary>
    private void ShowCompletionIsland(DownloadCompletedEventArgs info)
    {
        try
        {
            if (!Settings.Current.CompletionToast || _exiting)
            {
                return;
            }

            // The island is a second Window; it inherits the theme the user picked.
            if (_island is null)
            {
                _island = new Views.DownloadIsland();
            }

            _island.SetTheme(ThemeService.Requested switch
            {
                Core.Models.AppTheme.Light => Microsoft.UI.Xaml.ElementTheme.Light,
                Core.Models.AppTheme.Dark => Microsoft.UI.Xaml.ElementTheme.Dark,
                _ => _window?.UiPage.ActualTheme ?? Microsoft.UI.Xaml.ElementTheme.Dark,
            });

            var title = string.IsNullOrWhiteSpace(info.MediaTitle) ? "Файл сохранён" : info.MediaTitle;
            _island.ShowFor(
                title: "Файл сохранён",
                fileName: info.FileName,
                folder: info.Folder,
                metaLine: info.MetaLine,
                subtitle: string.Join(" · ", new[] { info.OptionLine, info.SizeText }.Where(s => !string.IsNullOrWhiteSpace(s))),
                openFolder: () => OpenResultFolder(info.Folder),
                showFile: () => RevealInExplorer(info.FilePath));
            Log.Info($"Island: shown for '{info.FileName}'.");
        }
        catch (Exception ex)
        {
            Log.Error("Showing the completion island failed.", ex);
        }
    }

    private void OpenResultFolder(string folder)
    {
        try
        {
            _services?.GetService<IShellService>()?.OpenFolder(folder);
        }
        catch (Exception ex)
        {
            Log.Error("Opening the download folder failed.", ex);
        }
    }

    private void RevealInExplorer(string filePath)
    {
        try
        {
            _services?.GetService<IShellService>()?.RevealInExplorer(filePath);
        }
        catch (Exception ex)
        {
            Log.Error("Revealing the completed file failed.", ex);
        }
    }

    /// <summary>Re-applies accent/backdrop/glass after a live preview from the settings dialog.</summary>
    public void RefreshAppearanceAfterPreview() => _window?.RefreshAppearance();

    private void ShowWindowFromTray()
    {
        try
        {
            if (_window is null)
            {
                return;
            }

            // AppWindow.Show restores a window hidden via AppWindow.Hide (close-to-tray). For a
            // minimized window, BringToFront restores the presenter itself.
            if (!IsWindowVisible(_window.Handle))
            {
                _window.AppWindow.Show();
            }

            _window.BringToFront();
        }
        catch (Exception ex)
        {
            Log.Error("Showing the window failed.", ex);
        }
    }

    /// <summary>
    /// Handles activations forwarded from a second launch, including a URL in the arguments.
    /// </summary>
    private void HookActivation()
    {
        try
        {
            var instance = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent();
            instance.Activated += OnAppActivated;

            // The launch that created this process may itself carry a URL.
            var initial = instance.GetActivatedEventArgs();
            HandleActivationArgs(initial);
        }
        catch (Exception ex)
        {
            Log.Error("Activation hook failed.", ex);
        }
    }

    private void OnAppActivated(object? sender, Microsoft.Windows.AppLifecycle.AppActivationArguments args)
    {
        // The event can arrive on a non-UI thread.
        UiDispatcher.TryEnqueue(() =>
        {
            ShowWindowFromTray();

            try
            {
                HandleActivationArgs(args);
            }
            catch (Exception ex)
            {
                Log.Error("Handling activation arguments failed.", ex);
            }
        });
    }

    private void HandleActivationArgs(Microsoft.Windows.AppLifecycle.AppActivationArguments args)
    {
        var detail = args.Data is Windows.ApplicationModel.Activation.LaunchActivatedEventArgs launch
            ? $"Launch args='{launch.Arguments}'"
            : args.Data?.GetType().Name ?? "null";
        Log.Info($"Activation of kind {args.Kind}. {detail}");

        var url = TryExtractUrl(args);
        if (url is null)
        {
            // A redirecting second instance may hand the URL over through the handoff file,
            // because unpackaged activations do not always carry the command line.
            url = ConsumeHandoffUrl();
            if (url is not null)
            {
                Log.Info("URL recovered from the single-instance handoff file.");
            }
        }

        if (url is null)
        {
            Log.Info("No URL present in the activation arguments.");
            return;
        }

        Log.Info("Received a URL from an external activation.");
        var viewModel = _mainViewModel;
        if (viewModel is not null)
        {
            _ = viewModel.AcceptExternalUrlAsync(url);
        }
    }

    /// <summary>
    /// Path of the one-shot handoff file a secondary instance uses to pass its URL over.
    /// </summary>
    public static string HandoffFilePath
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "Yoinks", "pending-url.txt");
        }
    }

    /// <summary>Reads and deletes the handoff file, returning the URL when one is present.</summary>
    private static string? ConsumeHandoffUrl()
    {
        try
        {
            var path = HandoffFilePath;
            if (!File.Exists(path))
            {
                return null;
            }

            var text = File.ReadAllText(path).Trim();
            File.Delete(path);

            return Core.Text.UrlValidator.IsValidHttpUrl(text) ? text : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Pulls a single URL out of the activation arguments. Supports a launch command line,
    /// protocol activation, and — crucially — the raw command line of the process.
    /// </summary>
    private static string? TryExtractUrl(Microsoft.Windows.AppLifecycle.AppActivationArguments args)
    {
        try
        {
            if (args.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Launch
                && args.Data is Windows.ApplicationModel.Activation.LaunchActivatedEventArgs launch)
            {
                if (TryFindUrlIn(launch.Arguments) is { } fromLaunch)
                {
                    return fromLaunch;
                }
            }

            if (args.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Protocol
                && args.Data is Windows.ApplicationModel.Activation.ProtocolActivatedEventArgs protocol)
            {
                var candidate = protocol.Uri?.ToString();
                if (Core.Text.UrlValidator.IsValidHttpUrl(candidate))
                {
                    return candidate;
                }
            }
        }
        catch (Exception)
        {
            // Fall through to the raw command line below.
        }

        // Unpackaged apps commonly receive only the plain command line. The redirected
        // activation does not always populate LaunchActivatedEventArgs.Arguments, so the
        // forwarded process command line is the reliable source.
        foreach (var raw in Environment.GetCommandLineArgs())
        {
            if (Core.Text.UrlValidator.IsValidHttpUrl(raw))
            {
                return raw;
            }
        }

        return TryFindUrlIn(Environment.CommandLine);
    }

    /// <summary>Finds the first well-formed URL in a raw argument string.</summary>
    private static string? TryFindUrlIn(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return null;
        }

        foreach (var token in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var cleaned = token.Trim('"', '\'');
            if (Core.Text.UrlValidator.IsValidHttpUrl(cleaned))
            {
                return cleaned;
            }
        }

        return null;
    }

    // ---- Public API used by the window -----------------------------------------

    public void ShowSettings(MainWindow owner)
    {
        try
        {
            Log.Info("Settings: request received.");
            var dialog = new Views.SettingsDialog(Settings, Log, () => owner.Handle, this);
            var root = (FrameworkElement)owner.UiPage;
            if (root is null)
            {
                return;
            }

            Log.Info("Settings: dialog constructed; showing.");
            _ = dialog.ShowSettingsAsync(root.XamlRoot);
        }
        catch (Exception ex)
        {
            Log.Error("Opening settings failed.", ex);
        }
    }

    public void CopyToClipboard(string text)
    {
        try
        {
            var service = _services?.GetService<IClipboardService>();
            service?.SetText(text);
        }
        catch (Exception ex)
        {
            Log.Error("Clipboard copy failed.", ex);
        }
    }

    public void SaveWindowPlacement(WindowPlacement placement)
    {
        try
        {
            var current = Settings.Current;
            Settings.Save(current with { Window = placement });
        }
        catch (Exception ex)
        {
            Log.Warn("Saving window placement failed: " + ex.Message);
        }
    }

    public void ReapplyTheme(FrameworkElement root)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        ThemeService.Apply(Settings.Current.Theme, root);
        _window?.RefreshTitleBarTheme();
        Log.Info($"Theme: applied in {clock.ElapsedMilliseconds} ms.");
    }

    /// <summary>
    /// Applies the saved theme behind a short crossfade: a snapshot of the old appearance is laid
    /// over the page, the theme switches once underneath, and the snapshot fades out. Text and
    /// icons are never transformed/faded themselves, so they stay crisp; the user sees the old
    /// palette dissolve into the new one. Falls back to an instant switch when animations are off,
    /// when the page is not laid out yet, or if the snapshot cannot be captured.
    /// </summary>
    public async Task ReapplyThemeAnimatedAsync()
    {
        var root = MainWindowRoot;
        if (root is null)
        {
            return;
        }

        if (root is not MainPage page
            || !Personalization.CrossfadeEnabled(true)
            || page.ActualWidth < 16
            || page.ActualHeight < 16)
        {
            ReapplyTheme(root);
            return;
        }

        if (_themeSwitchInProgress)
        {
            // A rapid second switch while a crossfade is running: apply instantly, keep the
            // existing veil (it is already fading out over the page).
            ReapplyTheme(root);
            return;
        }

        _themeSwitchInProgress = true;
        Image? veil = null;
        var applied = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var snapshot = new RenderTargetBitmap();
            await snapshot.RenderAsync(page);
            Log.Info($"Theme: crossfade snapshot captured in {clock.ElapsedMilliseconds} ms.");

            veil = new Image
            {
                Source = snapshot,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Fill,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                IsHitTestVisible = false,
                Opacity = 1,
            };
            Grid.SetRowSpan(veil, 3);
            Canvas.SetZIndex(veil, 1000);
            page.Root.Children.Add(veil);

            // Let the compositor present the snapshot once before the theme flips underneath.
            await Task.Yield();

            ReapplyTheme(root);
            applied = true;

            var fade = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(280),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
            };
            Storyboard.SetTarget(fade, veil);
            Storyboard.SetTargetProperty(fade, "Opacity");
            var storyboard = new Storyboard();
            storyboard.Children.Add(fade);
            var finished = new TaskCompletionSource<bool>();
            storyboard.Completed += (_, _) => finished.TrySetResult(true);
            storyboard.Begin();
            await Task.WhenAny(finished.Task, Task.Delay(1000));
            Log.Info($"Theme: crossfade finished in {clock.ElapsedMilliseconds} ms.");
        }
        catch (Exception ex)
        {
            Log.Warn($"Theme crossfade fell back to an instant switch: {ex.Message}");
        }
        finally
        {
            if (!applied)
            {
                ReapplyTheme(root);
            }

            if (veil is not null)
            {
                page.Root.Children.Remove(veil);
            }

            _themeSwitchInProgress = false;
        }
    }

    public void ReapplyHotkey()
    {
        _hotkey?.Dispose();
        _hotkey = null;
        SetupHotkey();
    }

    public void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;

        try
        {
            _window?.SavePlacement();
            _hotkey?.Dispose();
            _hotkey = null;
            _tray?.Dispose();
            _tray = null;
            try
            {
                _island?.Close();
                _island = null;
            }
            catch
            {
                // best effort
            }

            _window?.Close();

            try
            {
                Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().UnregisterKey();
            }
            catch (Exception)
            {
            }
        }
        catch (Exception ex)
        {
            Log.Error("Exit cleanup failed.", ex);
        }

        Log.Info("Yoinks exiting.");
        Exit();
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Log?.Error("Unhandled UI exception.", e.Exception);
        e.Handled = true;
    }
}
