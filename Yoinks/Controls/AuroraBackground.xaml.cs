namespace Yoinks.Controls;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Yoinks.Core.Appearance;
using Yoinks.Services;

/// <summary>
/// Appearance layer behind the page. In <c>ambient</c> mode, pixels are produced by the native Rust
/// renderer (<see cref="BackdropNative"/>): a 240×203 BGRA frame is rasterised in well under a
/// millisecond, copied into a reused <see cref="WriteableBitmap"/> and stretched by the XAML
/// compositor. Palette, speed multiplier and on/off come from Settings → Кастомизация.
///
/// In <c>solid</c> mode a flat theme gradient is shown; in <c>glass</c> mode this control is hidden
/// and the window's acrylic backdrop (real blur of what is behind the window) takes over.
///
/// Optimisations: fixed 240×203 target (independent of window size), native per-pixel loop, 20 fps
/// timer scaled by the user's speed, WriteableBitmap buffer reuse, loop paused when inactive or
/// reduced motion / "animate backdrop" off. A static XAML gradient is the fallback if the native
/// DLL is missing.
/// </summary>
public sealed partial class AuroraBackground : UserControl
{
    private const int RenderW = 240;
    private const int RenderH = 203;
    private const double BaseGlowRate = 0.18;
    private const double BaseBandRate = 0.115;
    private const double BaseOrbitWobble = 1.0;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private DispatcherQueueTimer? _timer;
    private WriteableBitmap? _bitmap;
    private IntPtr _context;
    private byte[]? _pixels;
    private bool _motionEnabled = true;
    private bool _active = true;
    private bool _loaded;
    private bool _nativeTried;
    private bool _nativeOk;
    private double _time = 18.0;
    private double _lastTickSeconds;

    private PersonalizationService? _personalization;
    private string _paletteId = BackdropPalettes.Default;
    private Rgb[] _stops = BackdropPalettes.DarkStops(BackdropPalettes.Default);
    private double _speed = 1.0;
    private bool _isDark;
    private string _style = AppearanceRules.StyleAmbient;

    // Optional diagnostics (YOINKS_AURORA_DIAG=1): average render time / achieved fps to a temp file.
    private readonly bool _diag = Environment.GetEnvironmentVariable("YOINKS_AURORA_DIAG") == "1";
    private readonly Stopwatch _renderClock = new();
    private double _diagMs;
    private int _diagFrames;
    private double _diagStartSeconds;

    public AuroraBackground()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeChanged += (_, _) => OnThemeChanged();
    }

    private bool AnimationsOn => _motionEnabled && _active;

    /// <summary>
    /// Supplies the appearance settings (palette/speed/style) and the user's animation preference.
    /// <paramref name="userMotionEnabled"/> is the Settings switch, <paramref name="active"/> the
    /// window focus state.
    /// </summary>
    public void Configure(PersonalizationService personalization, bool userMotionEnabled, bool active)
    {
        _personalization = personalization;
        _motionEnabled = userMotionEnabled;
        _active = active;
        ApplyAppearance(restart: _loaded);
    }

    /// <summary>Re-reads settings after the user saved them (palette/speed/style may have changed).</summary>
    public void RefreshAppearance()
    {
        ApplyAppearance(restart: _loaded);
    }

    /// <summary>Called by the page with the Settings "animate backdrop" switch AND OS animation preference.</summary>
    public void SetMotionEnabled(bool enabled)
    {
        if (_motionEnabled == enabled)
        {
            return;
        }

        _motionEnabled = enabled;
        if (enabled && _loaded && _active && _nativeOk && _style != AppearanceRules.StyleSolid)
        {
            StartTimer();
        }
        else
        {
            StopTimer();
            RenderFrame();
        }
    }

    /// <summary>Pauses the render loop while the window is deactivated/minimized.</summary>
    public void SetActive(bool active)
    {
        if (_active == active)
        {
            return;
        }

        _active = active;
        if (active && _motionEnabled && _loaded && _nativeOk)
        {
            StartTimer();
        }
        else
        {
            StopTimer();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loaded = true;
        EnsureNative();
        ApplyAppearance(restart: true);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _loaded = false;
        StopTimer();
        if (_context != IntPtr.Zero)
        {
            BackdropNative.Free(_context);
            _context = IntPtr.Zero;
        }
    }

    private void OnThemeChanged()
    {
        if (_personalization is null)
        {
            return;
        }

        ApplyAppearance(restart: _loaded);
    }

    /// <summary>Reads the current appearance settings and applies them to the layers.</summary>
    private void ApplyAppearance(bool restart)
    {
        if (_personalization is null)
        {
            return;
        }

        var dark = ActualTheme == ElementTheme.Dark;
        var p = _personalization.ResolveBackdrop(dark, systemAnimationsEnabled: true);
        var styleChanged = p.Style != _style;
        _style = p.Style;
        _paletteId = p.PaletteId;
        _isDark = p.IsDark;
        _stops = p.Stops;
        _speed = p.Speed;

        if (_style == AppearanceRules.StyleGlass)
        {
            // The page collapses this control; the window's acrylic shows through.
            Visibility = Visibility.Collapsed;
            StopTimer();
            return;
        }

        Visibility = Visibility.Visible;

        if (_style == AppearanceRules.StyleSolid)
        {
            StopTimer();
            Surface.Visibility = Visibility.Collapsed;
            Scrim.Visibility = Visibility.Collapsed;
            // Flat theme canvas (no gradient): light #F5F5F7 / dark #000000.
            Fallback.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                _isDark ? Windows.UI.Color.FromArgb(255, 0, 0, 0) : Windows.UI.Color.FromArgb(255, 245, 245, 247));
            Fallback.Visibility = Visibility.Visible;
            Fallback.Opacity = 1;
            return;
        }

        // ambient: restore the gradient fallback brush (used only if the native renderer is absent).
        Fallback.ClearValue(Border.BackgroundProperty);
        if (Application.Current.Resources.TryGetValue("AuroraFallbackBrush", out var fb) && fb is Microsoft.UI.Xaml.Media.Brush fallbackBrush)
        {
            Fallback.Background = fallbackBrush;
        }

        Fallback.Visibility = Visibility.Collapsed;
        Scrim.Visibility = Visibility.Visible;
        if (!_nativeOk || _context == IntPtr.Zero)
        {
            Surface.Visibility = Visibility.Collapsed;
            Fallback.Visibility = Visibility.Visible;
            StopTimer();
            return;
        }

        Surface.Visibility = Visibility.Visible;
        RenderFrame();

        if (AnimationsOn && _speed > 0.001)
        {
            StartTimer();
        }
        else
        {
            StopTimer();
        }
    }

    private void EnsureNative()
    {
        if (_nativeTried)
        {
            return;
        }

        _nativeTried = true;
        _nativeOk = BackdropNative.IsAvailable;
        if (!_nativeOk)
        {
            return;
        }

        _context = BackdropNative.Create();
        if (_context == IntPtr.Zero)
        {
            _nativeOk = false;
            return;
        }

        _pixels = new byte[RenderW * RenderH * 4];
        _bitmap = new WriteableBitmap(RenderW, RenderH);
        Surface.Source = _bitmap;
    }

    private void StartTimer()
    {
        if (_timer is null)
        {
            _timer = DispatcherQueue.CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(50); // 20 fps at 1× speed
            _timer.IsRepeating = true;
            _timer.Tick += OnTick;
        }

        _lastTickSeconds = _clock.Elapsed.TotalSeconds;
        if (!_timer.IsRunning)
        {
            _timer.Start();
        }
    }

    private void StopTimer()
    {
        if (_timer is { IsRunning: true })
        {
            _timer.Stop();
        }
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        var now = _clock.Elapsed.TotalSeconds;
        var elapsed = Math.Clamp(now - _lastTickSeconds, 0.0, 0.25);
        _lastTickSeconds = now;

        // Wall-clock delta × the user's speed multiplier; the shader itself is unaffected.
        _time += elapsed * _speed;
        RenderFrame();
    }

    private void RenderFrame()
    {
        if (!_nativeOk || _context == IntPtr.Zero || _bitmap is null || _pixels is null)
        {
            return;
        }

        if (_diag)
        {
            _renderClock.Restart();
        }

        var glow = _time * BaseGlowRate;
        var frame = new BackdropFrame
        {
            Width = RenderW,
            Height = RenderH,
            CaX = (float)(-0.28 + 0.20 * Math.Cos(glow)),
            CaY = (float)(0.08 + 0.16 * Math.Sin(glow * 0.83)),
            CbX = (float)(0.36 + 0.20 * Math.Cos(glow * 0.72 + 2.1)),
            CbY = (float)(0.02 + 0.17 * Math.Sin(glow * 0.91 + 1.0)),
            CcX = (float)(0.18 + 0.25 * Math.Cos(glow * 0.61 + 4.2)),
            CcY = (float)(0.36 + 0.15 * Math.Sin(glow * 0.76 + 3.0)),
            CgX = (float)(-0.04 + 0.25 * Math.Cos(glow * 0.48 + 1.3)),
            CgY = (float)(-0.26 + 0.14 * Math.Sin(glow * 0.66 + 5.0)),
            Band = (float)Math.Sin(_time * BaseBandRate + 1.1),
        };

        // Five palette stops are passed straight to the native renderer. The renderer's luminance
        // model assumes a vivid ramp; for dark palettes use the "night" ramp, for light the pastel
        // one. `SetStops` below fills the frame fields.
        SetStops(ref frame, _stops, _isDark);

        var ptr = BackdropNative.Render(_context, ref frame);
        if (ptr == IntPtr.Zero)
        {
            return;
        }

        Marshal.Copy(ptr, _pixels, 0, _pixels.Length);

        using (var stream = _bitmap.PixelBuffer.AsStream())
        {
            stream.Write(_pixels, 0, _pixels.Length);
        }

        _bitmap.Invalidate();

        if (_diag)
        {
            _renderClock.Stop();
            _diagMs += _renderClock.Elapsed.TotalMilliseconds;
            _diagFrames++;
            if (_diagStartSeconds == 0)
            {
                _diagStartSeconds = _clock.Elapsed.TotalSeconds;
            }

            if (_diagFrames >= 60)
            {
                var elapsed = _clock.Elapsed.TotalSeconds - _diagStartSeconds;
                try
                {
                    File.AppendAllText(
                        Path.Combine(Path.GetTempPath(), "yoinks-aurora-perf.txt"),
                        $"{DateTime.Now:HH:mm:ss.fff} render avg {_diagMs / _diagFrames:F3} ms over {_diagFrames} frames, {_diagFrames / Math.Max(0.001, elapsed):F1} fps, bitmap {RenderW}x{RenderH} (native, {_paletteId}, ×{_speed:0.0}, {_style})\n");
                }
                catch
                {
                    // diagnostics only
                }

                _diagMs = 0;
                _diagFrames = 0;
                _diagStartSeconds = _clock.Elapsed.TotalSeconds;
            }
        }
    }

    /// <summary>
    /// Copies the five palette stops into the frame and sets the luminance/shadow profile for the
    /// theme. The native renderer blends c0→c4 with smoothsteps; dark palettes need the full
    /// luminance swing, while light pastel palettes use a compressed swing (they are already pale).
    /// </summary>
    private static void SetStops(ref BackdropFrame frame, Rgb[] stops, bool dark)
    {
        frame.C0R = stops[0].R / 255f; frame.C0G = stops[0].G / 255f; frame.C0B = stops[0].B / 255f;
        frame.C1R = stops[1].R / 255f; frame.C1G = stops[1].G / 255f; frame.C1B = stops[1].B / 255f;
        frame.C2R = stops[2].R / 255f; frame.C2G = stops[2].G / 255f; frame.C2B = stops[2].B / 255f;
        frame.C3R = stops[3].R / 255f; frame.C3G = stops[3].G / 255f; frame.C3B = stops[3].B / 255f;
        frame.C4R = stops[4].R / 255f; frame.C4G = stops[4].G / 255f; frame.C4B = stops[4].B / 255f;

        if (dark)
        {
            frame.LumMin = 0.64f; frame.LumAmp = 0.78f; frame.Shadow = 0.38f; frame.Crest = 0.34f;
        }
        else
        {
            frame.LumMin = 0.86f; frame.LumAmp = 0.20f; frame.Shadow = 0.14f; frame.Crest = 0.14f;
        }
    }
}
