using Xunit;
using Yoinks.Core.Appearance;

namespace Yoinks.Tests;

public class GlassStyleTests
{
    private static Rgb Over(Rgb top, byte alpha, Rgb bottom) => ColorMath.Mix(bottom, top, alpha / 255.0);

    private static Rgb ScrimOverMaterial(GlassStyle s) => Over(s.ScrimColor, s.ScrimAlpha, s.TintColor);

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(100)]
    public void Brightness_RaisesTheMaterialTint(int brightness)
    {
        var dark = GlassStyleRules.Resolve(new GlassOptions { Brightness = brightness }, dark: true, ColorMath.ParseHex("#0071E3"));
        var light = GlassStyleRules.Resolve(new GlassOptions { Brightness = brightness }, dark: false, ColorMath.ParseHex("#0071E3"));
        if (brightness == 0)
        {
            Assert.Equal(ColorMath.ParseHex("#15131A"), dark.TintColor);
            Assert.Equal(ColorMath.ParseHex("#9E9EA8"), light.TintColor);
        }
        else if (brightness == 100)
        {
            Assert.Equal(ColorMath.ParseHex("#6E687F"), dark.TintColor);
            Assert.Equal(ColorMath.ParseHex("#FFFFFF"), light.TintColor);
        }
        else
        {
            Assert.NotEqual(ColorMath.ParseHex("#15131A"), dark.TintColor);
        }
    }

    [Fact]
    public void Brightness_Monotonic()
    {
        var prev = -1.0;
        for (var b = 0; b <= 100; b += 10)
        {
            var s = GlassStyleRules.Resolve(new GlassOptions { Brightness = b }, dark: true, AccentScheme.DefaultAccent);
            var lum = ColorMath.RelativeLuminance(s.TintColor);
            Assert.True(lum > prev, $"brightness {b} did not increase tint luminance");
            prev = lum;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(100)]
    public void Transparency_ControlsOpacity_AndCardAlpha(int transparency)
    {
        var s = GlassStyleRules.Resolve(new GlassOptions { Transparency = transparency }, dark: true, AccentScheme.DefaultAccent);
        if (transparency == 0)
        {
            Assert.True(s.TintOpacity > 0.85);
            Assert.True(s.SurfaceAlpha > 200);
        }
        else if (transparency == 100)
        {
            Assert.True(s.TintOpacity < 0.25);
            Assert.True(s.SurfaceAlpha < 100);
        }
        else
        {
            Assert.InRange(s.TintOpacity, 0.25, 0.85);
        }
    }

    [Fact]
    public void Transparency_Monotonic()
    {
        var prevTint = 2.0; var prevSurface = 300;
        for (var t = 0; t <= 100; t += 10)
        {
            var s = GlassStyleRules.Resolve(new GlassOptions { Transparency = t }, dark: false, AccentScheme.DefaultAccent);
            Assert.True(s.TintOpacity < prevTint, $"transparency {t}: tint opacity should fall");
            Assert.True(s.SurfaceAlpha < prevSurface, $"transparency {t}: surface alpha should fall");
            prevTint = s.TintOpacity; prevSurface = s.SurfaceAlpha;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(100)]
    public void Contrast_ChangesCardDensity(int contrast)
    {
        var s = GlassStyleRules.Resolve(new GlassOptions { Contrast = contrast }, dark: true, AccentScheme.DefaultAccent);
        if (contrast == 0) Assert.True(s.SurfaceAlpha < 120);
        else if (contrast == 100) Assert.True(s.SurfaceAlpha > 190);
    }

    [Fact]
    public void Contrast_Monotonic()
    {
        var prev = -1;
        for (var c = 0; c <= 100; c += 10)
        {
            var s = GlassStyleRules.Resolve(new GlassOptions { Contrast = c }, dark: true, AccentScheme.DefaultAccent);
            Assert.True(s.SurfaceAlpha > prev, $"contrast {c}: surface alpha should rise");
            prev = s.SurfaceAlpha;
        }
    }

    [Fact]
    public void TintModes_ApplyHue()
    {
        var neutral = GlassStyleRules.Resolve(new GlassOptions { Tint = GlassTintMode.Neutral }, dark: true, ColorMath.ParseHex("#E8378A"));
        var accent = GlassStyleRules.Resolve(new GlassOptions { Tint = GlassTintMode.Accent }, dark: true, ColorMath.ParseHex("#E8378A"));
        var warm = GlassStyleRules.Resolve(new GlassOptions { Tint = GlassTintMode.Warm }, dark: true, ColorMath.ParseHex("#E8378A"));
        var cool = GlassStyleRules.Resolve(new GlassOptions { Tint = GlassTintMode.Cool }, dark: true, ColorMath.ParseHex("#E8378A"));
        Assert.NotEqual(neutral.TintColor, accent.TintColor);
        Assert.True(accent.TintColor.R > neutral.TintColor.R);
        Assert.True(warm.TintColor.R > neutral.TintColor.R);
        Assert.True(cool.TintColor.B > neutral.TintColor.B);
    }

    [Theory]
    [InlineData("thin", GlassDensity.Thin)]
    [InlineData("base", GlassDensity.Base)]
    [InlineData("dense", GlassDensity.Dense)]
    [InlineData("bogus", GlassDensity.Base)]
    public void DensityIds_RoundTrip(string id, GlassDensity expected)
    {
        Assert.Equal(expected, GlassStyleRules.ParseDensity(id));
        Assert.Equal(id == "bogus" ? "base" : id, GlassStyleRules.DensityId(expected));
    }

    [Fact]
    public void Density_ChangesMaterialBody()
    {
        var thin = GlassStyleRules.Resolve(new GlassOptions { Density = GlassDensity.Thin }, dark: true, AccentScheme.DefaultAccent);
        var dense = GlassStyleRules.Resolve(new GlassOptions { Density = GlassDensity.Dense }, dark: true, AccentScheme.DefaultAccent);
        Assert.True(dense.TintOpacity > thin.TintOpacity);
        Assert.True(dense.LuminosityOpacity > thin.LuminosityOpacity);
    }

    [Theory]
    [InlineData(true, 0, 0.0)]
    [InlineData(true, 60, 0.0)]
    [InlineData(true, 100, 0.0)]
    [InlineData(false, 0, 0.0)]
    [InlineData(false, 60, 0.0)]
    [InlineData(false, 100, 0.0)]
    public void PrimaryCopy_StaysReadable_OnTheBrightestTint_AtEveryBrightness(bool dark, int brightness, double _)
    {
        // Worst case: the material is fully opaque in the tint colour and the scrim is on top.
        // Every accent tint mode is tested at its brightest setting.
        foreach (var tint in new[] { GlassTintMode.Neutral, GlassTintMode.Accent, GlassTintMode.Warm, GlassTintMode.Cool })
        {
            var s = GlassStyleRules.Resolve(
                new GlassOptions { Brightness = brightness, Tint = tint, Transparency = 100, Contrast = 0 },
                dark, ColorMath.ParseHex("#F6D24A")); // a bright yellow accent is the worst tint
            var bg = ScrimOverMaterial(s);
            var primary = dark ? ColorMath.ParseHex("#F5F5F7") : ColorMath.ParseHex("#1D1D1F");
            var ratio = ColorMath.Contrast(primary, bg);
            Assert.True(ratio >= 4.5, $"primary copy {primary.Hex} on glass {bg.Hex} = {ratio:0.00}:1 (dark={dark}, brightness={brightness}, tint={tint})");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecondaryCopy_OnDefaultGlass_ClearsAA(bool dark)
    {
        var s = GlassStyleRules.Resolve(new GlassOptions(), dark, AccentScheme.DefaultAccent);
        var bg = ScrimOverMaterial(s);
        var secondary = dark ? ColorMath.ParseHex("#E5E5EA") : ColorMath.ParseHex("#3A3A3C");
        var ratio = ColorMath.Contrast(secondary, bg);
        Assert.True(ratio >= 4.5, $"secondary copy on default glass = {ratio:0.00}:1 (dark={dark})");
    }

    [Fact]
    public void DefaultGlass_IsBrighterThanFirstPass()
    {
        // First pass used a fixed near-black acrylic; the default now has a visibly lighter tint.
        var s = GlassStyleRules.Resolve(new GlassOptions(), dark: true, AccentScheme.DefaultAccent);
        Assert.True(ColorMath.RelativeLuminance(s.TintColor) > ColorMath.RelativeLuminance(ColorMath.ParseHex("#15131A")));
        Assert.True(s.SurfaceAlpha < 0xCC, "default glass cards are more translucent than the first pass");
    }

    [Fact]
    public void InvalidSliderValues_FallBackToDefaults()
    {
        var o = GlassStyleRules.FromSettings("base", "neutral", double.NaN, 999, -50);
        Assert.Equal(GlassStyleRules.DefaultBrightness, o.Brightness);
        Assert.Equal(100, o.Transparency);
        Assert.Equal(0, o.Contrast);
    }
}

