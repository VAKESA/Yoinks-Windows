namespace Yoinks.Core.Appearance;

/// <summary>
/// Resolves the user's personalisation settings into an <see cref="AccentScheme"/> and concrete
/// backdrop parameters. Kept UI-free so every rule (mode, palette, speed, contrast safety) is
/// covered by unit tests; the WinUI layer only applies the result.
/// </summary>
public static class AppearanceRules
{
    public const string StyleAmbient = "ambient";
    public const string StyleGlass = "glass";
    public const string StyleSolid = "solid";

    public const double MinSpeed = 0.25;
    public const double MaxSpeed = 5.0;

    public static string NormalizeStyle(string? style) => style switch
    {
        StyleGlass => StyleGlass,
        StyleSolid => StyleSolid,
        _ => StyleAmbient,
    };

    public static int StyleIndex(string? style) => NormalizeStyle(style) switch
    {
        StyleGlass => 1,
        StyleSolid => 2,
        _ => 0,
    };

    public static string StyleFromIndex(int index) => index switch
    {
        1 => StyleGlass,
        2 => StyleSolid,
        _ => StyleAmbient,
    };

    public static double ClampSpeed(double speed) =>
        double.IsFinite(speed) ? Math.Clamp(speed, MinSpeed, MaxSpeed) : 1.0;

    public static AccentMode ParseAccentMode(string? value) =>
        string.Equals(value, "dynamic", StringComparison.OrdinalIgnoreCase) ? AccentMode.Dynamic : AccentMode.Fixed;

    public static string AccentModeId(AccentMode mode) => mode == AccentMode.Dynamic ? "dynamic" : "fixed";

    /// <summary>Resolves the accent family for the current theme (light/dark) and backdrop palette.</summary>
    public static AccentScheme ResolveAccent(
        string? mode,
        string? customHex,
        string? paletteId,
        bool darkTheme)
    {
        var accentMode = ParseAccentMode(mode);
        var baseColor = AccentScheme.ResolveBase(accentMode, customHex, paletteId, darkTheme);
        return AccentScheme.FromColor(baseColor, darkTheme);
    }

    /// <summary>Effective animation speed: user speed × (0.55 if OS reduced motion) → 0 when disabled.</summary>
    public static double EffectiveSpeed(double userSpeed, bool animated, bool systemAnimationsEnabled)
    {
        if (!animated || !systemAnimationsEnabled)
        {
            return 0;
        }

        return ClampSpeed(userSpeed);
    }

    /// <summary>Effective backdrop style: glass/solid are explicit; reduced motion turns the shimmer into a still gradient (still ambient).</summary>
    public static string EffectiveStyle(string? style, bool systemAnimationsEnabled)
    {
        var normalized = NormalizeStyle(style);
        return normalized;
    }

    public static bool CrossfadeEnabled(bool? setting, bool systemAnimationsEnabled) =>
        systemAnimationsEnabled && (setting ?? true);
}

