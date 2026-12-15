namespace Yoinks.Services;

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Yoinks.Core.Appearance;
using Yoinks.Core.Models;

/// <summary>
/// Applies the user's appearance settings (accent, backdrop palette/speed/style, crossfade) to a
/// page at runtime. All colours come from <see cref="AppearanceRules"/> in Yoinks.Core (unit
/// tested); this class only turns them into brushes and pushes them into the page's resource
/// dictionary, where the existing <c>{ThemeResource YoinksAccent*}</c> lookups pick them up.
/// </summary>
public sealed class PersonalizationService
{
    private readonly Func<AppSettings> _settings;

    public PersonalizationService(Func<AppSettings> settings)
    {
        _settings = settings;
    }

    /// <summary>The keys overridden on the page; also used to clear them when resetting to defaults.</summary>
    public static readonly string[] AccentKeys =
    [
        "YoinksAccentBrush",
        "YoinksAccentHoverBrush",
        "YoinksAccentPressedBrush",
        "YoinksAccentSoftBrush",
        "YoinksOnAccentBrush",
        "YoinksLinkBrush",
        "YoinksAuroraLinkBrush",
        "YoinksFocusRingBrush",
        "YoinksFieldBorderFocusBrush",
        "YoinksProgressFillBrush",
    ];

    /// <summary>
    /// Applies the accent palette at application scope. The accent/surface brushes are declared as
    /// mutable <see cref="SolidColorBrush"/> resources in App.xaml; changing their Color updates
    /// every control that uses {ThemeResource ...} immediately (main page, settings dialog, etc.).
    /// When the user has not customised anything, the theme's own defaults are restored.
    /// </summary>
    public AccentScheme ApplyAccent(FrameworkElement root, bool darkTheme)
    {
        var s = _settings();
        var mode = AppearanceRules.ParseAccentMode(s.AccentMode);
        var custom = ColorMath.TryParseHex(s.AccentColor, out _);
        var scheme = AppearanceRules.ResolveAccent(s.AccentMode, s.AccentColor, s.BackdropPalette, darkTheme);
        var resources = Application.Current.Resources;

        if (mode == AccentMode.Fixed && !custom)
        {
            // Fixed with no custom colour: restore the theme's shipped defaults.
            var defaults = darkTheme
                ? new Dictionary<string, Color>
                {
                    ["YoinksAccentBrush"] = C(0x0071E3),
                    ["YoinksAccentHoverBrush"] = C(0x0A7AE8),
                    ["YoinksAccentPressedBrush"] = C(0x0068D4),
                    ["YoinksOnAccentBrush"] = C(0xFFFFFF),
                    ["YoinksLinkBrush"] = C(0x2997FF),
                    ["YoinksAuroraLinkBrush"] = C(0xD2EDFF),
                    ["YoinksFocusRingBrush"] = C(0x2997FF),
                    ["YoinksFieldBorderFocusBrush"] = C(0x2997FF),
                    ["YoinksProgressFillBrush"] = C(0x2997FF),
                }
                : new Dictionary<string, Color>
                {
                    ["YoinksAccentBrush"] = C(0x0071E3),
                    ["YoinksAccentHoverBrush"] = C(0x0077ED),
                    ["YoinksAccentPressedBrush"] = C(0x0068D4),
                    ["YoinksOnAccentBrush"] = C(0xFFFFFF),
                    ["YoinksLinkBrush"] = C(0x0066CC),
                    ["YoinksAuroraLinkBrush"] = C(0x0057B8),
                    ["YoinksFocusRingBrush"] = C(0x0071E3),
                    ["YoinksFieldBorderFocusBrush"] = C(0x0071E3),
                    ["YoinksProgressFillBrush"] = C(0x0071E3),
                };
            foreach (var pair in defaults)
            {
                SetBrush(resources, pair.Key, pair.Value);
            }

            SetBrush(resources, "YoinksAccentSoftBrush", Color.FromArgb(0x1A, 0x00, 0x71, 0xE3));
            return scheme;
        }

        SetBrush(resources, "YoinksAccentBrush", ToColor(scheme.Accent));
        SetBrush(resources, "YoinksAccentHoverBrush", ToColor(scheme.Hover));
        SetBrush(resources, "YoinksAccentPressedBrush", ToColor(scheme.Pressed));
        SetBrush(resources, "YoinksAccentSoftBrush", Color.FromArgb(0x1A, scheme.Accent.R, scheme.Accent.G, scheme.Accent.B));
        SetBrush(resources, "YoinksOnAccentBrush", ToColor(scheme.OnAccent));
        SetBrush(resources, "YoinksLinkBrush", ToColor(scheme.Link));
        SetBrush(resources, "YoinksAuroraLinkBrush", ToColor(scheme.Link));
        SetBrush(resources, "YoinksFocusRingBrush", ToColor(scheme.Focus));
        SetBrush(resources, "YoinksFieldBorderFocusBrush", ToColor(scheme.Focus));
        SetBrush(resources, "YoinksProgressFillBrush", ToColor(scheme.Focus));
        return scheme;
    }

    /// <summary>
    /// Resolves the glass material and page-layer values from the user's glass sliders
    /// (brightness / transparency / contrast / density / tint). Pure logic lives in
    /// <see cref="GlassStyleRules"/>.
    /// </summary>
    public GlassStyle ResolveGlass(bool darkTheme)
    {
        var s = _settings();
        var options = GlassStyleRules.FromSettings(s.GlassDensity, s.GlassTint, s.GlassBrightness, s.GlassTransparency, s.GlassContrast);
        var accent = AppearanceRules.ResolveAccent(s.AccentMode, s.AccentColor, s.BackdropPalette, darkTheme).Accent;
        return GlassStyleRules.Resolve(options, darkTheme, accent);
    }

    /// <summary>
    /// Glass mode: translucent, tunable card/field/hover/selection surfaces plus glass-tuned
    /// border, divider and text tokens so copy stays readable over the acrylic material and the
    /// page scrim. In ambient/solid mode all of these are restored to the theme defaults.
    /// </summary>
    public void ApplySurfaces(bool darkTheme)
    {
        var s = _settings();
        var resources = Application.Current.Resources;
        var glass = AppearanceRules.NormalizeStyle(s.BackdropStyle) == AppearanceRules.StyleGlass;

        // Text/secondary tokens overridden only in glass mode (restored below).
        if (!glass)
        {
            // Restore shipped opaque surfaces and the theme text tokens.
            SetBrush(resources, "YoinksSurfaceBrush", darkTheme ? C(0x272729) : C(0xFFFFFF));
            SetBrush(resources, "YoinksFieldBackgroundBrush", darkTheme ? C(0x1D1D1F) : C(0xFFFFFF));
            SetBrush(resources, "YoinksRowBackgroundHoverBrush", darkTheme ? C(0x2F2F32) : C(0xF5F5F7));
            SetBrush(resources, "YoinksDividerBrush", darkTheme ? C(0x3A3A3C) : C(0xD2D2D7));
            SetBrush(resources, "YoinksFieldBorderBrush", darkTheme ? C(0x424245) : C(0x86868B));
            SetBrush(resources, "YoinksOnAuroraSecondaryBrush", darkTheme ? C(0xE5E5EA) : C(0x3A3A3C));
            SetBrush(resources, "YoinksTextPrimaryBrush", darkTheme ? C(0xF5F5F7) : C(0x1D1D1F));
            SetBrush(resources, "YoinksTextSecondarySolidBrush", darkTheme ? C(0xA1A1A6) : C(0x6E6E73));
            SetBrush(resources, "YoinksDisabledFillBrush", darkTheme ? C(0x2F2F32) : C(0xE8E8ED));
            SetBrush(resources, "YoinksDisabledForegroundBrush", darkTheme ? C(0xA1A1A6) : C(0x59595E));
            var schemeDefault = AppearanceRules.ResolveAccent(s.AccentMode, s.AccentColor, s.BackdropPalette, darkTheme);
            var fixedCustom = AppearanceRules.ParseAccentMode(s.AccentMode) == AccentMode.Fixed && ColorMath.TryParseHex(s.AccentColor, out _);
            SetBrush(resources, "YoinksRowBackgroundSelectedBrush",
                fixedCustom ? Color.FromArgb(0x40, schemeDefault.Accent.R, schemeDefault.Accent.G, schemeDefault.Accent.B)
                            : (darkTheme ? C(0x1B3A5C) : C(0xEAF3FE)));
            return;
        }

        // ---- glass: tunable translucent surfaces ----
        var g = ResolveGlass(darkTheme);
        var scheme = AppearanceRules.ResolveAccent(s.AccentMode, s.AccentColor, s.BackdropPalette, darkTheme);

        // Card/field body: the contrast-tuned surface colour at the alpha the sliders resolved.
        if (darkTheme)
        {
            SetBrush(resources, "YoinksSurfaceBrush", WithAlpha(g.SurfaceColor.R, g.SurfaceColor.G, g.SurfaceColor.B, g.SurfaceAlpha));
            SetBrush(resources, "YoinksFieldBackgroundBrush", WithAlpha(g.FieldColor.R, g.FieldColor.G, g.FieldColor.B, g.FieldAlpha));
            SetBrush(resources, "YoinksRowBackgroundHoverBrush", WithAlpha(0x54, 0x54, 0x60, g.HoverAlpha));
        }
        else
        {
            SetBrush(resources, "YoinksSurfaceBrush", WithAlpha(g.SurfaceColor.R, g.SurfaceColor.G, g.SurfaceColor.B, g.SurfaceAlpha));
            SetBrush(resources, "YoinksFieldBackgroundBrush", WithAlpha(g.FieldColor.R, g.FieldColor.G, g.FieldColor.B, g.FieldAlpha));
            SetBrush(resources, "YoinksRowBackgroundHoverBrush", WithAlpha(0xFF, 0xFF, 0xFF, g.HoverAlpha));
        }

        SetBrush(resources, "YoinksRowBackgroundSelectedBrush", WithAlpha(scheme.Accent.R, scheme.Accent.G, scheme.Accent.B, g.SelectedAlpha));

        // Borders follow the contrast slider; on a bright glass, dark borders keep edges visible
        // and on a dark glass the light family does the same.
        if (darkTheme)
        {
            SetBrush(resources, "YoinksDividerBrush", WithAlpha(0xFF, 0xFF, 0xFF, g.BorderAlpha));
            SetBrush(resources, "YoinksFieldBorderBrush", WithAlpha(0xFF, 0xFF, 0xFF, g.FieldBorderAlpha));
        }
        else
        {
            SetBrush(resources, "YoinksDividerBrush", WithAlpha(0x1D, 0x1D, 0x1F, g.BorderAlpha));
            SetBrush(resources, "YoinksFieldBorderBrush", WithAlpha(0x1D, 0x1D, 0x1F, g.FieldBorderAlpha));
        }

        // Copy directly on the glass (page title, subtitle, hint, empty state): choose the ink
        // colour from the effective glass luminance after the scrim, so both very bright and very
        // dark glass stay readable. Cards' own copy follows the theme (the card is themed too).
        var effective = ColorMath.Mix(g.ScrimColor, g.TintColor, g.ScrimAlpha / 255.0);
        var inkIsDark = ColorMath.RelativeLuminance(effective) > 0.36;
        SetBrush(resources, "YoinksOnAuroraSecondaryBrush", inkIsDark ? C(0x3A3A3C) : C(0xE5E5EA));
        SetBrush(resources, "YoinksTextPrimaryBrush", inkIsDark ? C(0x1D1D1F) : C(0xF5F5F7));
        SetBrush(resources, "YoinksTextSecondarySolidBrush", inkIsDark ? C(0x515154) : C(0xB8B8BD));
    }

    private static Color WithAlpha(byte r, byte g, byte b, byte alpha) => Color.FromArgb(alpha, r, g, b);

    /// <summary>Changes a brush resource's colour in place (falling back to replacing it).</summary>
    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        if (resources.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else
        {
            resources[key] = new SolidColorBrush(color);
        }
    }

    private static Color ToColor(Rgb c) => Color.FromArgb(0xFF, c.R, c.G, c.B);

    private static Color C(uint rgb) => Color.FromArgb(0xFF, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    /// <summary>Keeps the Settings dialog's own radio/checkbox/slider glyphs on the chosen accent.</summary>
    public void ApplyDialogAccent(ResourceDictionary resources, AccentScheme scheme)
    {
        resources["RadioButtonOuterEllipseCheckedFill"] = Solid(scheme.Accent);
        resources["RadioButtonOuterEllipseCheckedFillPointerOver"] = Solid(scheme.Hover);
        resources["RadioButtonOuterEllipseCheckedFillPressed"] = Solid(scheme.Pressed);
        resources["RadioButtonOuterEllipseCheckedStroke"] = Solid(scheme.Accent);
        resources["RadioButtonOuterEllipseCheckedStrokePointerOver"] = Solid(scheme.Hover);
        resources["RadioButtonOuterEllipseCheckedStrokePressed"] = Solid(scheme.Pressed);
        resources["CheckBoxCheckBackgroundFillChecked"] = Solid(scheme.Accent);
        resources["CheckBoxCheckBackgroundFillCheckedPointerOver"] = Solid(scheme.Hover);
        resources["CheckBoxCheckBackgroundFillCheckedPressed"] = Solid(scheme.Pressed);
        resources["CheckBoxCheckBackgroundStrokeChecked"] = Solid(scheme.Accent);
        resources["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = Solid(scheme.Hover);
        resources["CheckBoxCheckBackgroundStrokeCheckedPressed"] = Solid(scheme.Pressed);
        resources["SliderTrackValueFill"] = Solid(scheme.Accent);
        resources["SliderTrackValueFillPointerOver"] = Solid(scheme.Hover);
        resources["SliderTrackValueFillPressed"] = Solid(scheme.Pressed);
        resources["SliderThumbBackground"] = Solid(scheme.Accent);
        resources["SliderThumbBackgroundPointerOver"] = Solid(scheme.Hover);
        resources["SliderThumbBackgroundPressed"] = Solid(scheme.Pressed);
    }

    /// <summary>Palette stops + effective speed for the native backdrop.</summary>
    public BackdropParameters ResolveBackdrop(bool darkTheme, bool systemAnimationsEnabled)
    {
        var s = _settings();
        var style = AppearanceRules.NormalizeStyle(s.BackdropStyle);
        // Backdrop motion is controlled by our own «Анимация фона» switch, not the OS animation
        // setting (see MainPage.RefreshAppearance for why). The system flag is ignored here.
        return new BackdropParameters
        {
            Style = style,
            PaletteId = BackdropPalettes.Normalize(s.BackdropPalette),
            Stops = BackdropPalettes.Stops(s.BackdropPalette, darkTheme),
            Speed = AppearanceRules.EffectiveSpeed(s.BackdropSpeed, s.BackdropAnimated, true),
            IsDark = darkTheme,
        };
    }

    /// <summary>Whether the theme switch shows the crossfade. Controlled by our own checkbox
    /// (default on) — not gated by the OS "Animation effects" toggle, which is off on some
    /// machines and used to make this switch look dead.</summary>
    public bool CrossfadeEnabled(bool systemAnimationsEnabled)
    {
        var s = _settings();
        return s.ThemeCrossfade ?? true;
    }

    private static SolidColorBrush Solid(Rgb c, byte alpha = 0xFF) =>
        new(Color.FromArgb(alpha, c.R, c.G, c.B));
}

/// <summary>Snapshot passed to the backdrop renderer for the current frame.</summary>
public sealed class BackdropParameters
{
    public string Style { get; init; } = AppearanceRules.StyleAmbient;
    public string PaletteId { get; init; } = BackdropPalettes.Default;
    public Rgb[] Stops { get; init; } = BackdropPalettes.DarkStops(BackdropPalettes.Default);
    public double Speed { get; init; } = 1.0;
    public bool IsDark { get; init; }
}

