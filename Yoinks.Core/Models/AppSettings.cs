namespace Yoinks.Core.Models;

public enum AppTheme
{
    /// <summary>Follow the Windows light/dark setting.</summary>
    Auto = 0,
    Light = 1,
    Dark = 2,
}

/// <summary>Saved window placement in physical pixels, relative to the virtual desktop.</summary>
public sealed record WindowPlacement
{
    public int X { get; init; } = 200;

    public int Y { get; init; } = 200;

    public int Width { get; init; } = 820;

    public int Height { get; init; } = 620;

    public bool IsMaximized { get; init; }

    public static WindowPlacement Default { get; } = new();
}

/// <summary>
/// Persisted user settings. This is the on-disk shape (see settings.json in
/// %LOCALAPPDATA%\Yoinks). Paths are stored as absolute paths — never as raw
/// environment-variable strings that JSON cannot expand.
/// </summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Final destination folder; null means the system Downloads folder.</summary>
    public string? DownloadDirectory { get; init; }

    public string? YtDlpPath { get; init; }

    public string? FfmpegPath { get; init; }

    public string? FfprobePath { get; init; }

    public string? DenoPath { get; init; }

    public AppTheme Theme { get; init; } = AppTheme.Auto;

    /// <summary>Global hotkey, e.g. <c>Ctrl+Shift+Y</c>.</summary>
    public string Hotkey { get; init; } = "Ctrl+Shift+Y";

    /// <summary>Preferred resolution used to preselect a format (1080 = prefer 1080p).</summary>
    public int PreferredResolution { get; init; } = 1080;

    /// <summary>Hide to the tray instead of exiting when the close button is pressed.</summary>
    public bool MinimizeToTrayOnClose { get; init; } = true;

    // ---- Personalisation (Settings → Кастомизация) ---------------------------------

    /// <summary>Accent mode: fixed colour (default Apple blue, or <see cref="AccentColor"/>) or live from the backdrop.</summary>
    public string AccentMode { get; init; } = "fixed";

    /// <summary>Custom accent colour as #RRGGBB; null/empty means the default Apple blue.</summary>
    public string? AccentColor { get; init; }

    /// <summary>Background gradient palette id (see BackdropPalettes): default / ocean / aurora / sunset / monochrome.</summary>
    public string BackdropPalette { get; init; } = "default";

    /// <summary>Background shimmer speed multiplier (0.6 = calm, 1 = normal, 1.6 = brisk, 2 = fast).</summary>
    public double BackdropSpeed { get; init; } = 1.0;

    /// <summary>Whether the gradient is animated. When false (or when the OS requests reduced motion) it stays still.</summary>
    public bool BackdropAnimated { get; init; } = true;

    /// <summary>Appearance mode: "ambient" (animated gradient), "glass" (system acrylic blur), "solid" (flat theme colour).</summary>
    public string BackdropStyle { get; init; } = "ambient";

    // ---- "Жидкое стекло" fine-tuning (Settings → Кастомизация) ---------------------

    /// <summary>Glass tint brightness, 0..100. Default 60 — brighter than the first pass.</summary>
    public double GlassBrightness { get; init; } = 60;

    /// <summary>Glass transparency, 0..100 (0 = solid, 100 = maximally clear).</summary>
    public double GlassTransparency { get; init; } = 50;

    /// <summary>Glass contrast / card density, 0..100 (washed-out → dense cards and stronger borders).</summary>
    public double GlassContrast { get; init; } = 60;

    /// <summary>Acrylic density variant: thin / base / dense.</summary>
    public string GlassDensity { get; init; } = "base";

    /// <summary>Glass tint family: neutral / accent / warm / cool.</summary>
    public string GlassTint { get; init; } = "neutral";

    /// <summary>Whether the theme switch uses the crossfade. Null = follow the OS animation setting.</summary>
    public bool? ThemeCrossfade { get; init; }

    /// <summary>Show the top-centre "Dynamic Island" pill when a download finishes.</summary>
    public bool CompletionToast { get; init; } = true;

    public WindowPlacement Window { get; init; } = WindowPlacement.Default;

    public static AppSettings Default { get; } = new();
}
