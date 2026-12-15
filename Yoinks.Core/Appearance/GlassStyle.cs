namespace Yoinks.Core.Appearance;

/// <summary>How dense the acrylic material is. Windows exposes three variants, not a blur radius.</summary>
public enum GlassDensity
{
    Thin = 0,
    Base = 1,
    Dense = 2,
}

/// <summary>Hue family of the glass tint.</summary>
public enum GlassTintMode
{
    Neutral = 0,
    Accent = 1,
    Warm = 2,
    Cool = 3,
}

/// <summary>User-facing glass tuning (Settings → Кастомизация → Жидкое стекло).</summary>
public sealed record GlassOptions
{
    /// <summary>0 = dark tint, 100 = bright tint. Default 60 — brighter than the earlier fixed glass.</summary>
    public double Brightness { get; init; } = 60;

    /// <summary>0 = solid (no glass), 100 = maximally clear.</summary>
    public double Transparency { get; init; } = 50;

    /// <summary>0 = thin, washed-out cards, 100 = dense cards and stronger borders.</summary>
    public double Contrast { get; init; } = 60;

    public GlassDensity Density { get; init; } = GlassDensity.Base;

    public GlassTintMode Tint { get; init; } = GlassTintMode.Neutral;
}

/// <summary>Resolved material + page-layer values for the current theme and accent.</summary>
public sealed record GlassStyle
{
    // AcrylicController material
    public Rgb TintColor { get; init; }
    public double TintOpacity { get; init; }
    public double LuminosityOpacity { get; init; }
    public Rgb Fallback { get; init; }
    public GlassDensity Density { get; init; }

    // Page layers
    public Rgb ScrimColor { get; init; }
    public byte ScrimAlpha { get; init; }
    public byte SurfaceAlpha { get; init; }
    public byte FieldAlpha { get; init; }
    public byte HoverAlpha { get; init; }
    public byte SelectedAlpha { get; init; }
    public byte BorderAlpha { get; init; }
    public byte FieldBorderAlpha { get; init; }

    /// <summary>Card base colour: the contrast slider lifts (dark theme) or deepens (light theme) it.</summary>
    public Rgb SurfaceColor { get; init; }

    /// <summary>Field base colour (slightly more body than the card).</summary>
    public Rgb FieldColor { get; init; }

    public bool IsDark { get; init; }
}

public static class GlassStyleRules
{
    public const double DefaultBrightness = 60;
    public const double DefaultTransparency = 50;
    public const double DefaultContrast = 60;

    public static GlassDensity ParseDensity(string? value) => value switch
    {
        "thin" => GlassDensity.Thin,
        "dense" => GlassDensity.Dense,
        _ => GlassDensity.Base,
    };

    public static string DensityId(GlassDensity d) => d switch
    {
        GlassDensity.Thin => "thin",
        GlassDensity.Dense => "dense",
        _ => "base",
    };

    public static GlassTintMode ParseTint(string? value) => value switch
    {
        "accent" => GlassTintMode.Accent,
        "warm" => GlassTintMode.Warm,
        "cool" => GlassTintMode.Cool,
        _ => GlassTintMode.Neutral,
    };

    public static string TintId(GlassTintMode m) => m switch
    {
        GlassTintMode.Accent => "accent",
        GlassTintMode.Warm => "warm",
        GlassTintMode.Cool => "cool",
        _ => "neutral",
    };

    public static GlassOptions FromSettings(string? density, string? tint, double brightness, double transparency, double contrast) => new()
    {
        Density = ParseDensity(density),
        Tint = ParseTint(tint),
        Brightness = ClampPercent(brightness, DefaultBrightness),
        Transparency = ClampPercent(transparency, DefaultTransparency),
        Contrast = ClampPercent(contrast, DefaultContrast),
    };

    public static double ClampPercent(double value, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, 0, 100) : fallback;

    /// <summary>
    /// Resolves all glass parameters. Pure maths so every slider range is unit-testable.
    /// </summary>
    /// <param name="options">User sliders.</param>
    /// <param name="dark">Current theme.</param>
    /// <param name="accent">Resolved accent colour (only used when Tint == Accent).</param>
    public static GlassStyle Resolve(GlassOptions options, bool dark, Rgb accent)
    {
        var b = ClampPercent(options.Brightness, DefaultBrightness) / 100.0;
        var t = ClampPercent(options.Transparency, DefaultTransparency) / 100.0;
        var c = ClampPercent(options.Contrast, DefaultContrast) / 100.0;

        // --- material tint color: dark theme goes from near-black to a medium slate violet;
        // light theme from a soft gray to white. The upper dark bound is chosen so light copy on
        // the glass still clears AA after the scrim (verified by GlassStyleTests). ---
        var low = dark ? ColorMath.ParseHex("#15131A") : ColorMath.ParseHex("#9E9EA8");
        var high = dark ? ColorMath.ParseHex("#6E687F") : ColorMath.ParseHex("#FFFFFF");
        var tintColor = ColorMath.Mix(low, high, b);

        switch (options.Tint)
        {
            case GlassTintMode.Accent:
                tintColor = ColorMath.Mix(tintColor, accent, dark ? 0.34 : 0.30);
                break;
            case GlassTintMode.Warm:
                tintColor = ColorMath.Mix(tintColor, ColorMath.ParseHex("#FF9A5C"), 0.24);
                break;
            case GlassTintMode.Cool:
                tintColor = ColorMath.Mix(tintColor, ColorMath.ParseHex("#5FBBFF"), 0.24);
                break;
        }

        // --- density: Thin lets more of the wallpaper through (lower tint/luminosity opacity),
        // Dense adds body. Windows itself decides the blur radius; this only changes the variant
        // and the opacity of the material. ---
        var densityTint = options.Density switch
        {
            GlassDensity.Thin => 0.86,
            GlassDensity.Dense => 1.10,
            _ => 1.0,
        };
        var densityLum = options.Density switch
        {
            GlassDensity.Thin => 0.84,
            GlassDensity.Dense => 1.08,
            _ => 1.0,
        };

        var tintOpacity = Math.Clamp((0.90 - 0.70 * t) * densityTint, 0.08, 0.98);
        var luminosity = Math.Clamp((0.86 - 0.66 * t) * densityLum, 0.06, 0.98);

        // Fallback when the OS refuses acrylic: a solid tone in the tint's family. Kept brighter
        // than the first pass (which was nearly black) so glass remains recognisable even when
        // Windows draws the fallback instead of the live material (e.g. Transparency effects off).
        var fallback = dark ? ColorMath.Mix(tintColor, new Rgb(0, 0, 0), 0.28) : ColorMath.Mix(tintColor, new Rgb(255, 255, 255), 0.25);

        // --- page layers ---
        // Scrim above the material: dark wash (dark theme) / pale wash (light theme) that keeps
        // copy readable; its alpha falls as brightness rises so the glass reads brighter.
        var scrimColor = dark ? ColorMath.ParseHex("#07060B") : ColorMath.ParseHex("#F7F7FA");
        var scrimAlpha = (byte)Math.Round(dark ? 0x80 - b * 0x44 : 0x80 - b * 0x40);

        // Card and field alpha: transparency makes them clearer; contrast makes them denser.
        // contrast 0..1 shifts alpha by -0.18..+0.20, transparency 0..1 maps F2..55.
        var baseSurface = 0x55 + (1.0 - t) * 0x9D;
        var surfaceAlpha = (byte)Math.Clamp(baseSurface + (c - 0.5) * 0x58, 0x35, 0xF7);
        var fieldAlpha = (byte)Math.Clamp(surfaceAlpha + 14, 0x45, 0xFA);

        // Hover / selection tint alphas track contrast/transparency but stay visible.
        var hoverAlpha = (byte)Math.Clamp(0x28 + (1.0 - t) * 0x2E + (c - 0.5) * 0x30, 0x14, 0x88);
        var selectedAlpha = dark
            ? (byte)Math.Clamp(0x40 + (1.0 - t) * 0x1C, 0x2A, 0x70)
            : (byte)Math.Clamp(0x24 + (1.0 - t) * 0x14, 0x18, 0x4A);

        // Borders follow contrast: faint at low contrast, clearly visible at high.
        var borderAlpha = (byte)Math.Round(dark ? 0x22 + c * 0x4E : 0x18 + c * 0x44);
        var fieldBorderAlpha = (byte)Math.Round(dark ? 0x40 + c * 0x50 : 0x22 + c * 0x50);

        // Card/field base colour also follows contrast so the slider is visible even when the card
        // sits over glass of similar luminance: dark theme cards go from deep graphite (recede)
        // to a lifted slate (stand out); light theme cards go from translucent haze to solid
        // white-ish panels. Combined with alpha this gives a clearly perceptible density change.
        var surfaceColor = dark
            ? ColorMath.Mix(ColorMath.ParseHex("#1A1A1F"), ColorMath.ParseHex("#3E3E4A"), c)
            : ColorMath.Mix(ColorMath.ParseHex("#F2F2F6"), ColorMath.ParseHex("#FFFFFF"), c);
        var fieldColor = dark
            ? ColorMath.Mix(ColorMath.ParseHex("#141418"), ColorMath.ParseHex("#34343E"), c)
            : ColorMath.Mix(ColorMath.ParseHex("#F7F7FA"), ColorMath.ParseHex("#FFFFFF"), c);

        return new GlassStyle
        {
            TintColor = tintColor,
            TintOpacity = tintOpacity,
            LuminosityOpacity = luminosity,
            Fallback = fallback,
            Density = options.Density,
            ScrimColor = scrimColor,
            ScrimAlpha = scrimAlpha,
            SurfaceAlpha = surfaceAlpha,
            FieldAlpha = fieldAlpha,
            HoverAlpha = hoverAlpha,
            SelectedAlpha = selectedAlpha,
            BorderAlpha = borderAlpha,
            FieldBorderAlpha = fieldBorderAlpha,
            SurfaceColor = surfaceColor,
            FieldColor = fieldColor,
            IsDark = dark,
        };
    }
}
