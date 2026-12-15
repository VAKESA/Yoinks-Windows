namespace Yoinks.Controls;

using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Yoinks.Core.Appearance;
using Windows.UI;

/// <summary>
/// A custom <see cref="SystemBackdrop"/> built on <see cref="DesktopAcrylicController"/> so the
/// glass is tunable: the built-in <c>DesktopAcrylicBackdrop</c> gives no access to the tint,
/// opacity or density variant, while the controller exposes <c>TintColor</c>, <c>TintOpacity</c>,
/// <c>LuminosityOpacity</c>, <c>Kind</c> and <c>FallbackColor</c>. Those map onto the sliders in
/// Settings → Кастомизация → Жидкое стекло (brightness / transparency / contrast / density / tint).
///
/// Windows does not expose a numeric blur radius for acrylic — the "density" variant
/// (Тонкое / Базовое / Плотное) is the closest OS-level control and changes how much the material
/// diffuses and how opaque it is.
/// </summary>
public sealed class TunableAcrylicBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    private SystemBackdropConfiguration? _configuration;

    /// <summary>Optional diagnostic sink (App wires this to its file log).</summary>
    public static Action<string>? Log;

    public TunableAcrylicBackdrop(GlassStyle style)
    {
        Style = style;
    }

    /// <summary>Current resolved style. Set via <see cref="Update"/>.</summary>
    public GlassStyle Style { get; private set; }

    /// <summary>True once the controller is attached to a window target.</summary>
    public bool IsAttached => _controller is not null;

    /// <summary>Applies new values to the live controller (if attached).</summary>
    public void Update(GlassStyle style)
    {
        Style = style;
        Apply();
        try
        {
            if (_configuration is not null)
            {
                _configuration.Theme = style.IsDark ? SystemBackdropTheme.Dark : SystemBackdropTheme.Light;
            }
        }
        catch
        {
            // best effort
        }
    }

    /// <summary>Tracks window focus so the acrylic switches between active/inactive material.</summary>
    public void SetInputActive(bool active)
    {
        try
        {
            if (_configuration is not null)
            {
                _configuration.IsInputActive = active;
            }
        }
        catch
        {
            // best effort
        }
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        try
        {
            // GetDefaultSystemBackdropConfiguration() returns null for a custom SystemBackdrop in
            // this WinUI build, so build the configuration explicitly (public constructor).
            _configuration = new SystemBackdropConfiguration
            {
                IsInputActive = true,
                Theme = Style.IsDark ? SystemBackdropTheme.Dark : SystemBackdropTheme.Light,
            };
            _controller = new DesktopAcrylicController();
            _controller.AddSystemBackdropTarget(connectedTarget);
            _controller.SetSystemBackdropConfiguration(_configuration);
            Apply();
            Log?.Invoke($"TunableAcrylic: attached, state={_controller.State}, tint={_controller.TintColor} opacity={_controller.TintOpacity} lum={_controller.LuminosityOpacity} kind={_controller.Kind}");
        }
        catch (Exception ex)
        {
            Log?.Invoke($"TunableAcrylic: attach failed: {ex.GetType().Name}: {ex.Message}");
            // Leave _controller null: the page's translucent tint still gives a glass look, and
            // MainWindow logs the fallback.
            _controller = null;
        }
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        try
        {
            _controller?.RemoveSystemBackdropTarget(disconnectedTarget);
            _controller?.Dispose();
        }
        catch
        {
            // best effort
        }
        finally
        {
            _controller = null;
            _configuration = null;
        }
    }

    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnDefaultSystemBackdropConfigurationChanged(target, xamlRoot);
        try
        {
            if (_controller is not null && _configuration is not null)
            {
                _controller.SetSystemBackdropConfiguration(_configuration);
            }
        }
        catch
        {
            // best effort
        }
    }

    private void Apply()
    {
        if (_controller is null)
        {
            return;
        }

        try
        {
            var s = Style;
            _controller.Kind = s.Density switch
            {
                GlassDensity.Thin => DesktopAcrylicKind.Thin,
                GlassDensity.Dense => DesktopAcrylicKind.Base,
                _ => DesktopAcrylicKind.Base,
            };
            _controller.TintColor = ToColor(s.TintColor);
            _controller.TintOpacity = (float)s.TintOpacity;
            _controller.LuminosityOpacity = (float)s.LuminosityOpacity;
            _controller.FallbackColor = ToColor(s.Fallback);
        }
        catch
        {
            // Property changes are best effort; a previous valid material stays.
        }
    }

    private static Color ToColor(Core.Appearance.Rgb c) => Color.FromArgb(0xFF, c.R, c.G, c.B);
}
