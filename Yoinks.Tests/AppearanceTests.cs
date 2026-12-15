using Xunit;
using Yoinks.Core.Appearance;

namespace Yoinks.Tests;

public class AppearanceTests
{
    [Theory]
    [InlineData("#0071E3", 0, 0x71, 0xE3)]
    [InlineData("0071e3", 0, 0x71, 0xE3)]
    [InlineData("#abc", 0xAA, 0xBB, 0xCC)]
    [InlineData("  #FF5790 ", 0xFF, 0x57, 0x90)]
    public void HexParsing_AcceptsCommonForms(string text, byte r, byte g, byte b)
    {
        Assert.True(ColorMath.TryParseHex(text, out var c));
        Assert.Equal(new Rgb(r, g, b), c);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("#GGGGGG")]
    [InlineData("not a colour")]
    public void HexParsing_RejectsGarbage(string? text)
    {
        Assert.False(ColorMath.TryParseHex(text, out _));
    }

    [Fact]
    public void Contrast_WhiteOnAppleBlue_IsAA()
    {
        Assert.True(ColorMath.Contrast("#FFFFFF", "#0071E3") >= 4.5);
    }

    [Fact]
    public void EnsureContrast_LiftsDarkForegroundOnDarkBackgrounds()
    {
        var result = ColorMath.EnsureContrast(ColorMath.ParseHex("#1A3FCC"), [ColorMath.ParseHex("#1A0A52"), ColorMath.ParseHex("#2A146A")], 4.5);
        Assert.True(ColorMath.Contrast(result, ColorMath.ParseHex("#2A146A")) >= 4.5);
    }

    [Theory]
    [InlineData("#0071E3")]
    [InlineData("#FFD400")] // light yellow: dark label needed
    [InlineData("#101010")] // near black: white label needed
    [InlineData("#7C4DFF")]
    [InlineData("#F0563C")]
    [InlineData("#E8378A")]
    [InlineData("#10A36A")]
    public void AccentScheme_LabelAlwaysClearsAAOnFill(string hex)
    {
        var scheme = AccentScheme.FromColor(ColorMath.ParseHex(hex), darkTheme: true);
        Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Accent) >= 4.5);
        Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Hover) >= 4.5);
        Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Pressed) >= 4.5);
    }

    [Fact]
    public void AccentScheme_KeepsUserColourExactly()
    {
        var picked = ColorMath.ParseHex("#7C4DFF");
        var scheme = AccentScheme.FromColor(picked, darkTheme: true);
        Assert.Equal(picked, scheme.Accent);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("ocean", true)]
    [InlineData("aurora", true)]
    [InlineData("sunset", true)]
    [InlineData("monochrome", true)]
    [InlineData(null, false)]
    [InlineData("ocean", false)]
    [InlineData("aurora", false)]
    [InlineData("sunset", false)]
    [InlineData("monochrome", false)]
    public void LinkColour_ClearsAA_OnBothThemeBackgrounds(string? palette, bool dark)
    {
        var scheme = AppearanceRules.ResolveAccent("fixed", "#0071E3", palette, dark);
        if (dark)
        {
            Assert.True(ColorMath.Contrast(scheme.Link, ColorMath.ParseHex("#2A146A")) >= 4.5);
            Assert.True(ColorMath.Contrast(scheme.Link, ColorMath.ParseHex("#000000")) >= 4.5);
        }
        else
        {
            Assert.True(ColorMath.Contrast(scheme.Link, ColorMath.ParseHex("#F5F5F7")) >= 4.5);
            Assert.True(ColorMath.Contrast(scheme.Link, ColorMath.ParseHex("#D9CBF2")) >= 4.5);
        }
    }

    [Theory]
    [InlineData("ocean", true)]
    [InlineData("aurora", true)]
    [InlineData("sunset", true)]
    [InlineData("monochrome", true)]
    [InlineData("default", true)]
    [InlineData("ocean", false)]
    [InlineData("aurora", false)]
    [InlineData("sunset", false)]
    [InlineData("monochrome", false)]
    [InlineData("default", false)]
    public void DynamicAccent_HasReadableLabelAndComesFromPalette(string palette, bool dark)
    {
        var scheme = AppearanceRules.ResolveAccent("dynamic", null, palette, dark);
        Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Accent) >= 4.5);
        // The accent is derived from the palette's vivid mid stop (same stop for both themes,
        // contrast-adjusted), so it stays near one of the saturated middle colours.
        var stops = BackdropPalettes.DarkStops(palette);
        var minDistance = Math.Min(
            Math.Abs(scheme.Accent.R - stops[2].R) + Math.Abs(scheme.Accent.G - stops[2].G) + Math.Abs(scheme.Accent.B - stops[2].B),
            Math.Abs(scheme.Accent.R - stops[3].R) + Math.Abs(scheme.Accent.G - stops[3].G) + Math.Abs(scheme.Accent.B - stops[3].B));
        Assert.True(minDistance < 220, $"dynamic accent {scheme.Accent.Hex} is not close to palette {palette}");
    }

    [Fact]
    public void DynamicAccent_DiffersBetweenPalettes()
    {
        var a = AppearanceRules.ResolveAccent("dynamic", null, "default", true);
        var b = AppearanceRules.ResolveAccent("dynamic", null, "ocean", true);
        Assert.NotEqual(a.Accent, b.Accent);
    }

    [Fact]
    public void DynamicAccent_DiffersBetweenThemes()
    {
        var a = AppearanceRules.ResolveAccent("dynamic", null, "default", true);
        var b = AppearanceRules.ResolveAccent("dynamic", null, "default", false);
        Assert.NotEqual(a.Accent, b.Accent);
    }

    [Fact]
    public void PaletteNormalization_FallsBackToDefault()
    {
        Assert.Equal(BackdropPalettes.Default, BackdropPalettes.Normalize("bogus"));
        Assert.Equal(BackdropPalettes.Default, BackdropPalettes.Normalize(null));
        Assert.Equal(BackdropPalettes.Ocean, BackdropPalettes.Normalize("ocean"));
        Assert.Equal(5, BackdropPalettes.All.Count);
    }

    [Theory]
    [InlineData("default", true, 5)]
    [InlineData("ocean", true, 5)]
    [InlineData("aurora", false, 5)]
    [InlineData("sunset", true, 5)]
    [InlineData("monochrome", false, 5)]
    public void Palettes_ReturnFiveStopsAndDiffer(string id, bool dark, int expected)
    {
        var stops = BackdropPalettes.Stops(id, dark);
        Assert.Equal(expected, stops.Length);
        if (id != "default")
        {
            Assert.NotEqual(BackdropPalettes.Stops("default", dark)[2], stops[2]);
        }
    }

    [Theory]
    [InlineData(0, "ambient")]
    [InlineData(1, "glass")]
    [InlineData(2, "solid")]
    [InlineData(9, "ambient")]
    public void StyleIndex_MapsBothWays(int index, string style)
    {
        Assert.Equal(style, AppearanceRules.StyleFromIndex(index));
        Assert.Equal(index == 9 ? 0 : index, AppearanceRules.StyleIndex(style));
    }

    [Theory]
    [InlineData(1.0, true, true, 1.0)]
    [InlineData(2.0, true, true, 2.0)]
    [InlineData(2.0, false, true, 0.0)]
    [InlineData(2.0, true, false, 0.0)]
    [InlineData(99.0, true, true, AppearanceRules.MaxSpeed)]
    [InlineData(0.1, true, true, AppearanceRules.MinSpeed)]
    [InlineData(5.0, true, true, 5.0)]
    [InlineData(0.25, true, true, 0.25)]
    [InlineData(4.0, true, true, 4.0)]
    [InlineData(double.NaN, true, true, 1.0)]
    public void EffectiveSpeed_ClampsAndHonoursSwitches(double user, bool animated, bool os, double expected)
    {
        Assert.Equal(expected, AppearanceRules.EffectiveSpeed(user, animated, os));
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void Crossfade_HonoursSettingAndOs(bool? setting, bool os, bool expected)
    {
        Assert.Equal(expected, AppearanceRules.CrossfadeEnabled(setting, os));
    }

    [Fact]
    public void AccentMode_ParsesDynamicCaseInsensitively()
    {
        Assert.Equal(AccentMode.Dynamic, AppearanceRules.ParseAccentMode("Dynamic"));
        Assert.Equal(AccentMode.Fixed, AppearanceRules.ParseAccentMode("fixed"));
        Assert.Equal(AccentMode.Fixed, AppearanceRules.ParseAccentMode(null));
        Assert.Equal("dynamic", AppearanceRules.AccentModeId(AccentMode.Dynamic));
    }

    [Fact]
    public void AllPresetsAndPalettes_KeepLinksAndLabelsReadable()
    {
        var darkBackgrounds = new[] { ColorMath.ParseHex("#2A146A"), ColorMath.ParseHex("#30183A"), ColorMath.ParseHex("#000000") };
        var lightBackgrounds = new[] { ColorMath.ParseHex("#F5F5F7"), ColorMath.ParseHex("#D9CBF2"), ColorMath.ParseHex("#FFFFFF") };

        foreach (var preset in AccentScheme.Presets)
        {
            foreach (var palette in BackdropPalettes.All)
            {
                foreach (var dark in new[] { true, false })
                {
                    var scheme = AppearanceRules.ResolveAccent("fixed", preset.Hex, palette.Id, dark);

                    // Primary button label on the fill and its hover/pressed variants.
                    Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Accent) >= 4.5, $"{preset.Name} fill label AA ({scheme.OnAccent.Hex} on {scheme.Accent.Hex})");
                    Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Hover) >= 4.5, $"{preset.Name} hover label AA");
                    Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Pressed) >= 4.5, $"{preset.Name} pressed label AA");

                    // Quiet/link text on the page gradient (worst-case dark/light backgrounds).
                    foreach (var bg in dark ? darkBackgrounds : lightBackgrounds)
                    {
                        Assert.True(ColorMath.Contrast(scheme.Link, bg) >= 4.5, $"{preset.Name}/{palette.Id}/{(dark ? "dark" : "light")}: link {scheme.Link.Hex} on {bg.Hex} = {ColorMath.Contrast(scheme.Link, bg):0.00}");
                    }
                }
            }
        }
    }

    [Fact]
    public void AllDynamicAccents_KeepLinksReadable()
    {
        var darkBackgrounds = new[] { ColorMath.ParseHex("#2A146A"), ColorMath.ParseHex("#30183A"), ColorMath.ParseHex("#000000") };
        var lightBackgrounds = new[] { ColorMath.ParseHex("#F5F5F7"), ColorMath.ParseHex("#D9CBF2"), ColorMath.ParseHex("#FFFFFF") };

        foreach (var palette in BackdropPalettes.All)
        {
            foreach (var dark in new[] { true, false })
            {
                var scheme = AppearanceRules.ResolveAccent("dynamic", null, palette.Id, dark);
                Assert.True(ColorMath.Contrast(scheme.OnAccent, scheme.Accent) >= 4.5, $"dynamic {palette.Id} label AA");
                foreach (var bg in dark ? darkBackgrounds : lightBackgrounds)
                {
                    Assert.True(ColorMath.Contrast(scheme.Link, bg) >= 4.5, $"dynamic {palette.Id}/{(dark ? "dark" : "light")}: link {scheme.Link.Hex} on {bg.Hex} = {ColorMath.Contrast(scheme.Link, bg):0.00}");
                }
            }
        }
    }
}

