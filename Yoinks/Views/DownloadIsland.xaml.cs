namespace Yoinks.Views;

using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using Yoinks.Core.Animation;
using Yoinks.Interop;

/// <summary>
/// Dynamic-Island style completion pill (pattern inspired by mihailkotovski/DynamicIsland; own implementation).
///
/// A separate, borderless, always-on-top, non-activating window that floats at the top-centre of
/// the primary display. It morphs through three shapes with a small under-damped spring
/// (<see cref="Spring"/>, an independent implementation): a droplet slides down from the screen edge,
/// expands into a compact "Файл сохранён" capsule, then opens into a detail card with file name and
/// actions, collapses and slides back up. Width, height, corner radius and slide offset are all
/// underdamped springs, so the silhouette overshoots a hair before settling — the "liquid" feel.
///
/// The window is clipped to a rounded rect with SetWindowRgn (updated per frame while the pill
/// morphs), so the transparent stage around the pill is not part of the window and stays
/// click-through. It is a real topmost window: it shows even when the main window is hidden to
/// the tray or covered by another app.
/// </summary>
public sealed partial class DownloadIsland : Window
{
    private static readonly TimeSpan CompactHold = TimeSpan.FromMilliseconds(3200);
    private static readonly TimeSpan ExpandHold = TimeSpan.FromMilliseconds(6500);
    private static readonly TimeSpan CollapseHold = TimeSpan.FromMilliseconds(2200);

    // Window stage in DIPs (holds the largest state; the pill is centred inside and clipped).
    private const double StageWidth = 640;
    private const double StageHeight = 340;
    private const double TopGap = 10;

    // Springs (stiffness, damping) tuned for a snappy, slightly overshooting morph.
    private readonly Spring _width = new(120, 320, 26, 0.05, 0.5);
    private readonly Spring _height = new(54, 320, 26, 0.05, 0.5);
    private readonly Spring _radius = new(27, 320, 26, 0.02, 0.2);
    private readonly Spring _opacity = new(0, 380, 30, 0.004, 0.02);
    private readonly Spring _slide = new(-70, 300, 24, 0.05, 0.5);

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrameSeconds;

    private IntPtr _hwnd;
    private double _scaleFactor = 1.0;
    private bool _loopRunning;
    private bool _shown;
    private bool _expanded;
    private bool _dismissed;

    private double _compactW = 380, _compactH = 58;
    private double _expandedW = 540, _expandedH = 176;

    private Action? _openFolder;
    private Action? _showFile;

    public DownloadIsland()
    {
        InitializeComponent();
        Title = "Yoinks";
        RootGridInit();
    }

    private void RootGridInit()
    {
        try
        {
            _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        }
        catch
        {
            return;
        }

        ConfigurePresenter();
        ApplyChrome();
        Pill.PointerEntered += OnPillPointerEntered;
        Pill.PointerExited += OnPillPointerExited;
        Pill.Tapped += OnPillTapped;
        CompactRow.Tapped += OnPillTapped;

        // Start invisible above the screen; the first ShowFor drives the spring in.
        _opacity.Snap(0);
        _slide.Snap(-70);
        Pill.Opacity = 0;
        Pill.Visibility = Visibility.Collapsed;
    }

    private void ConfigurePresenter()
    {
        try
        {
            var appWindow = AppWindow;
            appWindow.IsShownInSwitchers = false;

            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.IsAlwaysOnTop = true;
            }
        }
        catch
        {
            // Presentation is best effort; the pill still works as a normal window.
        }
    }

    // Window style bits used to make the pill a borderless, non-activating tool window.
    private const long WS_POPUP = 0x80000000L;
    private const long WS_CAPTION = 0x00C00000L;
    private const long WS_THICKFRAME = 0x00040000L;
    private const long WS_BORDER = 0x00800000L;
    private const long WS_DLGFRAME = 0x00400000L;
    private const long WS_EX_NOACTIVATE = 0x08000000L;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;

    /// <summary>
    /// Strips the standard frame from the island's HWND. WinUI re-applies its own overlapped
    /// style when the window is shown, so this is called again after Show(); without it the
    /// client area is 3 px smaller than the window on each side, the SetWindowRgn pill mask is
    /// offset from the content and a dark rim/border appears around the pill.
    /// </summary>
    private void ApplyChrome()
    {
        try
        {
            if (_hwnd == IntPtr.Zero)
            {
                return;
            }

            var style = GetWindowLongPtr(_hwnd, -16).ToInt64();
            var wanted = (style | WS_POPUP) & ~(WS_CAPTION | WS_THICKFRAME | WS_BORDER | WS_DLGFRAME);
            if (wanted != style)
            {
                SetWindowLongPtr(_hwnd, -16, new IntPtr(wanted));
            }

            var ex = GetWindowLongPtr(_hwnd, -20).ToInt64();
            var exWanted = ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            if (exWanted != ex)
            {
                SetWindowLongPtr(_hwnd, -20, new IntPtr(exWanted));
            }

            SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMECHANGED | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE);
        }
        catch
        {
            // Best effort.
        }
    }

    /// <summary>Matches the pill to the current app theme (Window has no RequestedTheme in WinUI 3).</summary>
    public void SetTheme(ElementTheme theme)
    {
        try
        {
            Stage.RequestedTheme = theme;
        }
        catch
        {
            // best effort
        }
    }

    /// <summary>Shows the pill for a completed download. Safe to call repeatedly.</summary>
    public void ShowFor(
        string title,
        string fileName,
        string folder,
        string metaLine,
        string subtitle,
        Action? openFolder,
        Action? showFile)
    {
        try
        {
            _openFolder = openFolder;
            _showFile = showFile;
            _dismissed = false;

            TitleText.Text = title;
            SubtitleText.Text = subtitle;
            DetailMetaText.Text = metaLine;
            DetailFileText.Text = fileName;
            ToolTipService.SetToolTip(DetailFileText, System.IO.Path.Combine(folder, fileName));

            // Make the content measurable/layout-able before measuring (a Collapsed parent reports 0).
            Pill.Visibility = Visibility.Visible;
            Pill.Opacity = 0;
            MeasureShapes();

            if (!_shown)
            {
                // First appearance (or after a hide): place the stage at the top-centre of the
                // primary work area, then let the springs drive the pill in from above.
                PositionWindow();
            }

            _shown = true;
            _expanded = false;
            DetailRow.Visibility = Visibility.Collapsed;
            CompactRow.Visibility = Visibility.Visible;
            CompactRow.Opacity = 1;

            // Snap to a small droplet above the edge, then spring to the compact pill.
            _width.Snap(64);
            _height.Snap(36);
            _radius.Snap(18);
            _slide.Snap(-70);
            _opacity.Snap(0);

            _width.Target = _compactW;
            _height.Target = _compactH;
            _radius.Target = _compactH / 2;
            _slide.Target = 0;
            _opacity.Target = 1.0;

            // Clip the stage to the pill BEFORE the window becomes visible, so there is never a
            // frame where the whole rectangular stage (640×340, default window background) shows.
            Apply();
            ShowWindowNoActivate();
            StartLoop();

            Schedule(CompactHold, AutoExpand);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DownloadIsland.ShowFor failed: {ex}");
        }
    }

    private void ShowWindowNoActivate()
    {
        try
        {
            AppWindow.Show(false);
            NativeMethods.ShowWindow(_hwnd, 4); // SW_SHOWNOACTIVATE
            // WinUI restores its overlapped frame style when the window is shown: strip it again
            // and resize the window to the client area so the region mask aligns with content.
            ApplyChrome();
        }
        catch
        {
            // If AppWindow.Show fails, the pill just won't appear; the in-page completed state remains.
        }
    }

    private void MeasureShapes()
    {
        try
        {
            var inf = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);

            CompactRow.Visibility = Visibility.Visible;
            DetailRow.Visibility = Visibility.Collapsed;
            CompactRow.Measure(inf);
            _compactW = Math.Ceiling(CompactRow.DesiredSize.Width) + 6;
            _compactH = Math.Ceiling(CompactRow.DesiredSize.Height) + 6;

            DetailRow.Visibility = Visibility.Visible;
            DetailRow.Measure(inf);
            _expandedW = Math.Clamp(Math.Ceiling(DetailRow.DesiredSize.Width) + 6, 420, StageWidth - 40);
            _expandedH = Math.Ceiling(DetailRow.DesiredSize.Height) + 6;
        }
        catch
        {
            // Fall back to the constants.
        }
        finally
        {
            DetailRow.Visibility = Visibility.Collapsed;
            CompactRow.Visibility = Visibility.Visible;
        }
    }

    private void PositionWindow()
    {
        try
        {
            var appWindow = AppWindow;
            _scaleFactor = GetScale();
            var area = DisplayArea.Primary;
            var outer = area.OuterBounds;
            var work = area.WorkArea;
            var workLeft = outer.X + work.X;
            var workTop = outer.Y + work.Y;
            var workW = work.Width;
            var workH = work.Height;
            _ = workH;

            var sw = (int)Math.Round(StageWidth * _scaleFactor);
            var sh = (int)Math.Round(StageHeight * _scaleFactor);
            // Fit smaller screens: shrink the stage if the work area is narrower than it.
            if (sw > workW - 16)
            {
                var fit = Math.Max(0.5, (workW - 16.0) / sw);
                sw = (int)Math.Round(sw * fit);
                sh = (int)Math.Round(sh * fit);
            }

            var x = workLeft + (workW - sw) / 2;
            var y = workTop + (int)Math.Round(TopGap * _scaleFactor);
            appWindow.MoveAndResize(new RectInt32(x, y, sw, sh));
        }
        catch
        {
            // Best effort; default placement is still centred-ish.
        }
    }

    private double GetScale()
    {
        try
        {
            var s = NativeMethods.GetDpiForWindow(_hwnd) / 96.0;
            return s > 0.1 ? s : 1.0;
        }
        catch
        {
            return 1.0;
        }
    }

    // ---- State transitions ---------------------------------------------------------

    private void AutoExpand()
    {
        if (_dismissed || !_shown || _expanded)
        {
            return;
        }

        Expand();
    }

    private void Expand()
    {
        if (_expanded || _dismissed)
        {
            return;
        }

        _expanded = true;
        MeasureShapes();

        // Swap rows quickly: compact fades out over 90 ms, detail fades in from 110 ms. The 20 ms
        // gap is invisible (the pill fill and border remain), while an actual cross-fade made the
        // two rows' text overlap visibly during the morph. No long empty phase either.
        DetailRow.Visibility = Visibility.Visible;
        DetailRow.Opacity = 0;
        var translate = new TranslateTransform { Y = 10 };
        DetailRow.RenderTransform = translate;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var sb = new Storyboard();

        // Swap rows quickly: compact fades out over 90 ms, detail fades in from 110 ms. The 20 ms
        // gap is invisible (the pill fill and border remain), while an actual cross-fade made the
        // two rows' text overlap visibly during the morph. No long empty phase either.
        var compactOut = new DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(90),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            FillBehavior = FillBehavior.HoldEnd,
        };
        Storyboard.SetTarget(compactOut, CompactRow);
        Storyboard.SetTargetProperty(compactOut, "Opacity");
        sb.Children.Add(compactOut);

        var detailIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(250),
            BeginTime = TimeSpan.FromMilliseconds(110),
            EasingFunction = ease,
            FillBehavior = FillBehavior.HoldEnd,
        };
        Storyboard.SetTarget(detailIn, DetailRow);
        Storyboard.SetTargetProperty(detailIn, "Opacity");
        sb.Children.Add(detailIn);

        var move = new DoubleAnimation
        {
            From = 10,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(420),
            BeginTime = TimeSpan.FromMilliseconds(110),
            EasingFunction = ease,
        };
        Storyboard.SetTarget(move, translate);
        Storyboard.SetTargetProperty(move, "Y");
        sb.Children.Add(move);
        sb.Begin();

        // Once the compact row has faded out, remove it from layout (keeps the detail measure clean).
        After(TimeSpan.FromMilliseconds(130), () =>
        {
            if (_expanded)
            {
                CompactRow.Opacity = 0;
                CompactRow.Visibility = Visibility.Collapsed;
            }
        });

        _width.Target = _expandedW;
        _height.Target = _expandedH;
        _radius.Target = 26;
        StartLoop();

        Schedule(ExpandHold, AutoCollapse);
    }

    private void AutoCollapse()
    {
        if (_dismissed || !_shown || !_expanded)
        {
            return;
        }

        Collapse();
    }

    private void Collapse()
    {
        if (!_expanded)
        {
            return;
        }

        _expanded = false;

        // Collapse back to the compact capsule first; the slide-out runs after it settles.
        // Quick swap again (detail out 80 ms, compact in from 100 ms) — no overlapping text, no
        // noticeable empty phase.
        CompactRow.Visibility = Visibility.Visible;
        CompactRow.Opacity = 0;
        ChevronGlyph.Visibility = Visibility.Visible;

        var sb = new Storyboard();
        var detailOut = new DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(80),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            FillBehavior = FillBehavior.HoldEnd,
        };
        Storyboard.SetTarget(detailOut, DetailRow);
        Storyboard.SetTargetProperty(detailOut, "Opacity");
        sb.Children.Add(detailOut);

        var fade = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(220),
            BeginTime = TimeSpan.FromMilliseconds(100),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.HoldEnd,
        };
        Storyboard.SetTarget(fade, CompactRow);
        Storyboard.SetTargetProperty(fade, "Opacity");
        sb.Children.Add(fade);
        sb.Begin();

        After(TimeSpan.FromMilliseconds(130), () =>
        {
            if (!_expanded)
            {
                DetailRow.Visibility = Visibility.Collapsed;
                DetailRow.Opacity = 0;
            }
        });

        _width.Target = _compactW;
        _height.Target = _compactH;
        _radius.Target = _compactH / 2;
        StartLoop();

        Schedule(CollapseHold, SlideOut);
    }

    private void SlideOut()
    {
        // Note: no _dismissed guard here — FinishFromAction sets _dismissed=true before calling
        // Collapse(), and SlideOut is exactly how a dismissed island leaves the screen.
        if (!_shown)
        {
            return;
        }

        _slide.Target = -(_height.Value + TopGap + 40);
        _opacity.Target = 0;
        StartLoop();

        // After the spring has had time to move the pill out, hide the window. We don't rely on
        // the spring "rest" callback alone: a timer guarantees the hide even if a frame is late.
        Schedule(TimeSpan.FromMilliseconds(520), HideNow);
    }

    private void HideNow()
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        _expanded = false;
        try
        {
            StopLoop();
            Pill.Visibility = Visibility.Collapsed;
            AppWindow.Hide();
        }
        catch
        {
            // ignore
        }
    }

    // ---- Auto-timer (single pending action, replaced on each schedule) -------------

    private CancellationTokenSource? _autoCts;

    /// <summary>Runs a one-off UI action later without touching the main auto-timer chain.</summary>
    private void After(TimeSpan delay, Action action)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay).ConfigureAwait(false);
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (_shown && !_dismissed)
                    {
                        action();
                    }
                });
            }
            catch
            {
                // best effort
            }
        });
    }

    private void Schedule(TimeSpan delay, Action action)
    {
        _autoCts?.Cancel();
        _autoCts?.Dispose();
        var cts = new CancellationTokenSource();
        _autoCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, cts.Token).ConfigureAwait(false);
                if (!cts.Token.IsCancellationRequested)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (!cts.Token.IsCancellationRequested)
                        {
                            action();
                        }
                    });
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    // ---- Frame loop ----------------------------------------------------------------

    /// <summary>
    /// 60 fps spring driver. Uses a DispatcherQueueTimer rather than CompositionTarget.Rendering:
    /// the pill window is shown without activation (by design — it must not steal focus), and
    /// CompositionTarget.Rendering does not tick for an inactive window in WinUI 3.
    /// </summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _frameTimer;

    private void StartLoop()
    {
        if (_frameTimer is null)
        {
            _frameTimer = DispatcherQueue.CreateTimer();
            _frameTimer.Interval = TimeSpan.FromMilliseconds(16);
            _frameTimer.IsRepeating = true;
            _frameTimer.Tick += OnFrameTick;
        }

        if (!_loopRunning)
        {
            _loopRunning = true;
            _lastFrameSeconds = _clock.Elapsed.TotalSeconds;
        }

        if (!_frameTimer.IsRunning)
        {
            _frameTimer.Start();
        }
    }

    private void StopLoop()
    {
        if (!_loopRunning)
        {
            return;
        }

        _loopRunning = false;
        if (_frameTimer is { IsRunning: true })
        {
            _frameTimer.Stop();
        }
    }

    private void OnFrameTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastFrameSeconds, 0.0, 0.05);
        _lastFrameSeconds = now;

        var moving = false;
        moving |= _width.Advance(dt);
        moving |= _height.Advance(dt);
        moving |= _radius.Advance(dt);
        moving |= _opacity.Advance(dt);
        moving |= _slide.Advance(dt);

        Apply();

        if (!moving)
        {
            StopLoop();
        }
    }

    private void Apply()
    {
        var w = Math.Max(40, _width.Value);
        var h = Math.Max(28, _height.Value);
        Pill.Width = w;
        Pill.Height = h;
        Pill.CornerRadius = new CornerRadius(Math.Min(_radius.Value, h / 2));
        Pill.Opacity = Math.Clamp(_opacity.Value, 0, 1);

        // Slide the pill vertically inside the stage? The stage is clipped per-frame to the pill
        // rect, so the slide is applied through the window position instead (moves the whole
        // stage); the pill stays at the stage's top-centre.
        ApplyRegion(w, h);
        MoveWindowForSlide();
    }

    private void ApplyRegion(double pillW, double pillH)
    {
        try
        {
            // SetWindowRgn takes coordinates relative to the WINDOW origin, while the XAML content
            // lives in the CLIENT area. If the HWND still has a frame (even a 1–3 px invisible
            // one), the client origin is offset — measure it so the mask always matches the pill.
            var originX = 0;
            var originY = 0;
            var clientW = (int)Math.Round(StageWidth * _scaleFactor);
            if (NativeMethods.GetWindowRect(_hwnd, out var wr) && NativeMethods.GetClientRect(_hwnd, out var cr))
            {
                clientW = Math.Max(1, cr.Right - cr.Left);
                var pt = new NativeMethods.POINT { X = 0, Y = 0 };
                if (NativeMethods.ClientToScreen(_hwnd, ref pt))
                {
                    originX = pt.X - wr.Left;
                    originY = pt.Y - wr.Top;
                }
            }

            var scale = _scaleFactor;
            var pillPxW = (int)Math.Round(pillW * scale);
            var pillPxH = (int)Math.Round(pillH * scale);
            // The pill is centred in the actual client area (not in the nominal stage): with a
            // DPI scale the AppWindow size can round by a pixel or two.
            var x = originX + (clientW - pillPxW) / 2;
            // The pill is laid out at the top of the stage (y = 0 in client coordinates); the
            // gap from the screen top is applied by moving the whole window. The mask must use
            // the same origin as the content, otherwise the top of the pill is cut and a dark
            // strip of stage background shows below it.
            var y = originY;
            var radius = (int)Math.Round(Math.Min(_radius.Value, pillH / 2) * scale);
            NativeMethods.ApplyRoundedRegion(_hwnd, x, y, pillPxW, pillPxH, radius);
        }
        catch
        {
            // ignore
        }
    }

    private void MoveWindowForSlide()
    {
        try
        {
            if (_scaleFactor <= 0)
            {
                return;
            }

            var area = DisplayArea.Primary;
            var outer = area.OuterBounds;
            var work = area.WorkArea;
            var sw = (int)Math.Round(StageWidth * _scaleFactor);
            var x = outer.X + work.X + (work.Width - sw) / 2;
            var y = outer.Y + work.Y + (int)Math.Round((TopGap + _slide.Value) * _scaleFactor);
            AppWindow.Move(new PointInt32(x, y));
        }
        catch
        {
            // ignore
        }
    }

    // ---- Interaction -----------------------------------------------------------------

    private void OnPillPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        Log?.Invoke($"Island: pointer entered (expanded={_expanded})");
        if (_shown && !_expanded)
        {
            _autoCts?.Cancel();
            Expand();
        }
        else if (_expanded)
        {
            // Hovering keeps it open while the user decides.
            _autoCts?.Cancel();
        }
    }

    private void OnPillPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_shown && _expanded)
        {
            Schedule(TimeSpan.FromMilliseconds(1400), AutoCollapse);
        }
    }

    private void OnPillTapped(object sender, TappedRoutedEventArgs e)
    {
        Log?.Invoke($"Island: tapped (expanded={_expanded})");
        // A click on an action button bubbles up as Tapped on the pill; do not re-expand then.
        if (_shown && !_expanded && !_dismissed)
        {
            _autoCts?.Cancel();
            Expand();
            e.Handled = true;
        }
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            _openFolder?.Invoke();
        }
        finally
        {
            FinishFromAction();
        }
    }

    private void OnShowFileClick(object sender, RoutedEventArgs e)
    {
        try
        {
            _showFile?.Invoke();
        }
        finally
        {
            FinishFromAction();
        }
    }

    private void OnDismissClick(object sender, RoutedEventArgs e)
    {
        Log?.Invoke("Island: dismiss clicked");
        FinishFromAction();
    }

    private void FinishFromAction()
    {
        Log?.Invoke($"Island: finish action (expanded={_expanded}, shown={_shown})");
        _dismissed = true;
        _autoCts?.Cancel();
        // Action chosen: leave right away (slide up + fade), don't wait through a collapse hold.
        if (_shown)
        {
            _expanded = false;
            SlideOut();
        }
    }

    /// <summary>Optional log sink wired by App (to the file log).</summary>
    public static Action<string>? Log;

    // ---- Win32 helpers (local) ------------------------------------------------------

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
