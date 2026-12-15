namespace Yoinks.Core.Appearance;

/// <summary>
/// Background palettes for the ambient gradient. The native renderer receives five RGB stops and
/// the theme's scrim; the palettes here are the named choices exposed in Settings → Кастомизация.
/// Ids are stored in settings.json as readable strings.
/// </summary>
public static class BackdropPalettes
{
    public const string Default = "default";
    public const string Ocean = "ocean";
    public const string Aurora = "aurora";
    public const string Sunset = "sunset";
    public const string Monochrome = "monochrome";

    public sealed record PaletteOption(string Id, string Title, string Description);

    public static IReadOnlyList<PaletteOption> All { get; } =
    [
        new(Default, "Фиалка", "глубокий фиолетовый → синий → пурпур → розовый"),
        new(Ocean, "Океан", "индиго → синий → бирюзовый → голубой"),
        new(Aurora, "Сияние", "изумруд → бирюза → синий → фиолетовый"),
        new(Sunset, "Закат", "оранжевый → коралловый → розовый → пурпур"),
        new(Monochrome, "Графит", "графит → сталь → серебро"),
    ];

    public static bool IsKnown(string? id) => id is not null && All.Any(p => p.Id == id);

    public static string Normalize(string? id) => IsKnown(id) ? id! : Default;

    /// <summary>Five RGB stops for the dark ("night") appearance.</summary>
    public static Rgb[] DarkStops(string? id) => Normalize(id) switch
    {
        Ocean => [RgbHex("#071A4A"), RgbHex("#1436C8"), RgbHex("#1668E8"), RgbHex("#19B8D8"), RgbHex("#6CE6E0")],
        Aurora => [RgbHex("#05261F"), RgbHex("#0A7A55"), RgbHex("#0FBF8F"), RgbHex("#1E78E6"), RgbHex("#6A5BFF")],
        Sunset => [RgbHex("#3A0A1E"), RgbHex("#B3261E"), RgbHex("#FF5A1F"), RgbHex("#FF2E7A"), RgbHex("#C43BFF")],
        Monochrome => [RgbHex("#0A0A0C"), RgbHex("#2C2D31"), RgbHex("#5C5E66"), RgbHex("#A3A6AD"), RgbHex("#E4E5E9")],
        _ => [RgbHex("#1A0A52"), RgbHex("#4A2BFF"), RgbHex("#A22BFF"), RgbHex("#FF26B8"), RgbHex("#FF57A5")],
    };

    /// <summary>Five RGB stops for the light ("dawn") appearance.</summary>
    public static Rgb[] LightStops(string? id) => Normalize(id) switch
    {
        Ocean => [RgbHex("#F2F7FF"), RgbHex("#C7E4FF"), RgbHex("#9FD8FF"), RgbHex("#A8ECF2"), RgbHex("#D9F7FF")],
        Aurora => [RgbHex("#F0FAF6"), RgbHex("#C2F2E2"), RgbHex("#A8E6DE"), RgbHex("#BFD8FF"), RgbHex("#D9C9FF")],
        Sunset => [RgbHex("#FFF4EC"), RgbHex("#FFD5B8"), RgbHex("#FFC0A8"), RgbHex("#FFC4D6"), RgbHex("#E8C6FF")],
        Monochrome => [RgbHex("#FAFAFB"), RgbHex("#E7E8EB"), RgbHex("#D2D4D8"), RgbHex("#C5C7CC"), RgbHex("#ECEDEF")],
        _ => [RgbHex("#F4F1FC"), RgbHex("#C8C2FF"), RgbHex("#B3CAFF"), RgbHex("#F8B3DD"), RgbHex("#FFDFD1")],
    };

    public static Rgb[] Stops(string? id, bool dark) => dark ? DarkStops(id) : LightStops(id);

    private static Rgb RgbHex(string hex) => ColorMath.ParseHex(hex);
}
