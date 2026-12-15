namespace Yoinks.Core.Appearance;

/// <summary>An sRGB colour with 8-bit channels. Kept UI-free so the accent/palette rules are unit-testable.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public string Hex => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// Colour utilities for runtime personalisation: hex parsing, WCAG relative luminance/contrast,
/// mixing and contrast-safe derivation of accent variants.
/// </summary>
public static class ColorMath
{
    public static bool TryParseHex(string? text, out Rgb color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var s = text.Trim();
        if (s.StartsWith('#'))
        {
            s = s[1..];
        }

        if (s.Length == 3)
        {
            s = string.Concat(s[0], s[0], s[1], s[1], s[2], s[2]);
        }

        if (s.Length != 6 || !int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var value))
        {
            return false;
        }

        color = new Rgb((byte)((value >> 16) & 0xFF), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
        return true;
    }

    public static Rgb ParseHex(string hex) => TryParseHex(hex, out var c) ? c : throw new FormatException($"Not a hex colour: {hex}");

    public static Rgb FromArgb(uint argb) => new((byte)((argb >> 16) & 0xFF), (byte)((argb >> 8) & 0xFF), (byte)(argb & 0xFF));

    public static Rgb Mix(Rgb a, Rgb b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new Rgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static Rgb Lighten(Rgb c, double amount) => Mix(c, new Rgb(255, 255, 255), amount);

    public static Rgb Darken(Rgb c, double amount) => Mix(c, new Rgb(0, 0, 0), amount);

    public static double RelativeLuminance(Rgb c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    public static double Contrast(Rgb a, Rgb b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    public static double Contrast(string hexA, string hexB) => Contrast(ParseHex(hexA), ParseHex(hexB));

    /// <summary>
    /// Darkens or lightens <paramref name="foreground"/> until it clears <paramref name="target"/>
    /// against every supplied background (worst case). Direction is chosen from the backgrounds'
    /// average luminance, so a colour stays on its natural side of the palette.
    /// </summary>
    public static Rgb EnsureContrast(Rgb foreground, IReadOnlyList<Rgb> backgrounds, double target = 4.5)
    {
        var worst = WorstContrast(foreground, backgrounds);
        if (worst >= target)
        {
            return foreground;
        }

        var average = backgrounds.Average(RelativeLuminance);
        var lighten = average < 0.45;
        var best = foreground;
        var bestWorst = worst;

        // Walk toward white (dark backgrounds) or black (light backgrounds) in small steps and
        // pick the first value that clears the target; fall back to the best seen.
        for (var i = 1; i <= 100; i++)
        {
            var t = i / 100.0;
            var candidate = lighten
                ? Mix(foreground, new Rgb(255, 255, 255), t)
                : Mix(foreground, new Rgb(0, 0, 0), t);
            var w = WorstContrast(candidate, backgrounds);
            if (w > bestWorst)
            {
                best = candidate;
                bestWorst = w;
            }

            if (w >= target)
            {
                return candidate;
            }
        }

        return best;
    }

    private static double WorstContrast(Rgb foreground, IReadOnlyList<Rgb> backgrounds)
    {
        var worst = double.MaxValue;
        foreach (var bg in backgrounds)
        {
            worst = Math.Min(worst, Contrast(foreground, bg));
        }

        return worst;
    }

    /// <summary>Text colour to use on top of the accent fill: white when it clears AA, else near-black.</summary>
    public static Rgb OnAccent(Rgb accent)
    {
        var white = new Rgb(255, 255, 255);
        var ink = new Rgb(17, 17, 17);
        var cw = Contrast(white, accent);
        if (cw >= 4.5)
        {
            return white;
        }

        var ci = Contrast(ink, accent);
        return ci >= cw ? ink : white;
    }
}
