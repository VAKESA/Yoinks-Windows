namespace Yoinks.Core.Appearance;

public enum AccentMode
{
    /// <summary>Custom colour (or the default Apple blue when no custom colour is saved).</summary>
    Fixed = 0,

    /// <summary>Derived live from the current backdrop: the accent follows the gradient behind it.</summary>
    Dynamic = 1,
}

/// <summary>How buttons, links and focus respond to the chosen accent.</summary>
public sealed record AccentScheme
{
    public Rgb Accent { get; init; }
    public Rgb Hover { get; init; }
    public Rgb Pressed { get; init; }
    public Rgb OnAccent { get; init; }
    public Rgb Link { get; init; }
    public Rgb Focus { get; init; }
    public Rgb Soft { get; init; }

    /// <summary>Whether the accent is a dark colour (needs light text on it).</summary>
    public bool Dark => ColorMath.RelativeLuminance(Accent) < 0.25;

    public static Rgb DefaultAccent { get; } = ColorMath.ParseHex("#0071E3");

    /// <summary>Presets offered as swatches in the customisation tab.</summary>
    public sealed record Preset(string Name, string Hex);

    public static IReadOnlyList<Preset> Presets { get; } =
    [
        new("Синий", "#0071E3"),
        new("Фиолетовый", "#7C4DFF"),
        new("Розовый", "#E8378A"),
        new("Коралловый", "#F0563C"),
        new("Оранжевый", "#E88400"),
        new("Изумрудный", "#10A36A"),
        new("Бирюзовый", "#009FB7"),
        new("Графит", "#3B3B40"),
    ];

    /// <summary>
    /// Builds the accent family from a base colour. The accent is nudged only when white text
    /// would not clear 4.5:1 on it, so user-picked bright colours still produce readable buttons
    /// (white label where possible, dark label otherwise). Links use a separate, contrast-safe
    /// shade (see <see cref="LinkFor"/>) that suits the current background.
    /// </summary>
    public static AccentScheme FromColor(Rgb baseColor, bool darkTheme)
    {
        // The label colour adapts (white or near-black) so the fill can stay exactly the colour
        // the user picked while the label always clears AA on it.
        var accent = baseColor;
        var hover = darkTheme ? ColorMath.Lighten(accent, 0.10) : ColorMath.Lighten(accent, 0.07);
        var pressed = ColorMath.Darken(accent, 0.10);

        // Hover/pressed variants must not drop the label below AA either: pick the variant that
        // keeps the same label colour readable (fall back to the base accent if it would not).
        var onAccent = ColorMath.OnAccent(accent);
        if (ColorMath.Contrast(onAccent, hover) < 4.5)
        {
            hover = accent;
        }

        if (ColorMath.Contrast(onAccent, pressed) < 4.5)
        {
            pressed = accent;
        }

        var link = LinkFor(accent, darkTheme);
        var focus = FocusFor(accent, darkTheme);

        return new AccentScheme
        {
            Accent = accent,
            Hover = hover,
            Pressed = pressed,
            OnAccent = onAccent,
            Link = link,
            Focus = focus,
            Soft = accent,
        };
    }

    /// <summary>Link/quiet text colour on the page: a contrast-safe shade of the accent.</summary>
    public static Rgb LinkFor(Rgb accent, bool darkTheme)
    {
        // On the dark page, lighten toward a luminous tint; on the light page, darken toward ink.
        var target = darkTheme ? new Rgb(255, 255, 255) : new Rgb(0, 0, 0);
        var start = ColorMath.Mix(accent, target, darkTheme ? 0.45 : 0.38);

        // The page behind copy is the aurora gradient: test against dark (#1A0A52-ish) / light
        // (#F5F5F7-ish) extremes to stay AA even on the brightest ribbon.
        if (darkTheme)
        {
            return ColorMath.EnsureContrast(start, [new Rgb(0x2A, 0x14, 0x6A), new Rgb(0x30, 0x18, 0x3A)], 4.5);
        }

        return ColorMath.EnsureContrast(start, [new Rgb(0xF5, 0xF5, 0xF7), new Rgb(0xD9, 0xCB, 0xF2)], 4.5);
    }

    public static Rgb FocusFor(Rgb accent, bool darkTheme)
    {
        if (darkTheme)
        {
            // Focus ring needs visibility against the dark field; lift the accent until it reads.
            return ColorMath.EnsureContrast(ColorMath.Lighten(accent, 0.18), [new Rgb(0x1D, 0x1D, 0x1F), new Rgb(0x00, 0x00, 0x00)], 3.0);
        }

        return accent;
    }

    /// <summary>
    /// Dynamic accent: sampled from the current background palette so the action colour always
    /// belongs to the ambient gradient. The palette's vivid mid stop is used for both themes (the
    /// pastel light stops are too pale to read as text/actions on a light page); on dark it is
    /// kept light enough for white labels, on light it is deepened until it clears AA on the page.
    /// So the same palette yields a violet accent in dark and a deeper violet in light.
    /// </summary>
    public static Rgb DynamicBase(string? paletteId, bool darkTheme)
    {
        var stops = BackdropPalettes.DarkStops(paletteId);
        var candidate = stops[2];
        if (darkTheme)
        {
            // Keep it vivid but ensure white text clears 4.5:1.
            return ColorMath.EnsureContrast(candidate, [new Rgb(255, 255, 255)], 4.5);
        }

        return ColorMath.EnsureContrast(candidate, [new Rgb(0xF5, 0xF5, 0xF7), new Rgb(0xFF, 0xFF, 0xFF)], 4.5);
    }

    /// <summary>Resolves the effective accent colour for the current mode/palette/theme.</summary>
    public static Rgb ResolveBase(AccentMode mode, string? customHex, string? paletteId, bool darkTheme)
    {
        if (mode == AccentMode.Dynamic)
        {
            return DynamicBase(paletteId, darkTheme);
        }

        return ColorMath.TryParseHex(customHex, out var custom) ? custom : DefaultAccent;
    }
}
