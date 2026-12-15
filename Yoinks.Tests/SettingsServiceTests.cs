namespace Yoinks.Tests;

using System.Text.Json;
using Xunit;
using Yoinks.Core.Models;
using Yoinks.Core.Settings;

/// <summary>
/// Settings persistence must never corrupt the file, must survive a corrupt file, and must
/// round-trip every value the UI exposes.
/// </summary>
public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public SettingsServiceTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "yoinks-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "settings.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Missing_file_yields_defaults()
    {
        var service = new SettingsService(_path);
        var loaded = service.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Null(loaded.DownloadDirectory);
        Assert.Equal(AppTheme.Auto, loaded.Theme);
        Assert.Equal("Ctrl+Shift+Y", loaded.Hotkey);
        Assert.Equal(1080, loaded.PreferredResolution);
    }

    [Fact]
    public void Save_then_load_round_trips_all_values()
    {
        var service = new SettingsService(_path);
        var settings = new AppSettings
        {
            DownloadDirectory = @"R:\Downloads",
            YtDlpPath = @"C:\tools\yt-dlp.exe",
            FfmpegPath = @"C:\tools\ffmpeg.exe",
            FfprobePath = @"C:\tools\ffprobe.exe",
            DenoPath = @"C:\tools\deno.exe",
            Theme = AppTheme.Dark,
            Hotkey = "Alt+Shift+D",
            PreferredResolution = 720,
            MinimizeToTrayOnClose = false,
            Window = new WindowPlacement { X = 10, Y = 20, Width = 900, Height = 700, IsMaximized = true },
        };

        Assert.True(service.Save(settings));

        var reloaded = new SettingsService(_path).Load();
        Assert.Equal(settings.DownloadDirectory, reloaded.DownloadDirectory);
        Assert.Equal(settings.YtDlpPath, reloaded.YtDlpPath);
        Assert.Equal(settings.FfmpegPath, reloaded.FfmpegPath);
        Assert.Equal(settings.FfprobePath, reloaded.FfprobePath);
        Assert.Equal(settings.DenoPath, reloaded.DenoPath);
        Assert.Equal(AppTheme.Dark, reloaded.Theme);
        Assert.Equal("Alt+Shift+D", reloaded.Hotkey);
        Assert.Equal(720, reloaded.PreferredResolution);
        Assert.False(reloaded.MinimizeToTrayOnClose);
        Assert.Equal(10, reloaded.Window.X);
        Assert.Equal(20, reloaded.Window.Y);
        Assert.Equal(900, reloaded.Window.Width);
        Assert.Equal(700, reloaded.Window.Height);
        Assert.True(reloaded.Window.IsMaximized);
    }

    [Fact]
    public void Corrupt_json_falls_back_to_defaults_without_throwing()
    {
        File.WriteAllText(_path, "{ this is not valid json ][");

        var service = new SettingsService(_path);
        var loaded = service.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Equal("Ctrl+Shift+Y", loaded.Hotkey);
    }

    [Fact]
    public void Empty_json_object_yields_defaults()
    {
        File.WriteAllText(_path, "{}");
        var loaded = new SettingsService(_path).Load();

        Assert.Equal("Ctrl+Shift+Y", loaded.Hotkey);
        Assert.Equal(AppTheme.Auto, loaded.Theme);
    }

    [Fact]
    public void Unknown_fields_are_ignored()
    {
        File.WriteAllText(_path, """
        {
          "schemaVersion": 1,
          "hotkey": "Ctrl+Alt+Y",
          "aFieldFromTheFuture": { "nested": true }
        }
        """);

        var loaded = new SettingsService(_path).Load();
        Assert.Equal("Ctrl+Alt+Y", loaded.Hotkey);
    }

    [Fact]
    public void Old_schema_is_migrated_to_current()
    {
        File.WriteAllText(_path, """{ "schemaVersion": 0, "hotkey": "Ctrl+Alt+Y" }""");

        var loaded = new SettingsService(_path).Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Equal("Ctrl+Alt+Y", loaded.Hotkey);
    }

    [Fact]
    public void Save_is_atomic_and_leaves_no_temp_file()
    {
        var service = new SettingsService(_path);
        Assert.True(service.Save(AppSettings.Default));

        Assert.True(File.Exists(_path));
        Assert.False(File.Exists(_path + ".tmp"), "temp file should be cleaned up");
    }

    [Fact]
    public void Save_creates_missing_directory()
    {
        var nested = Path.Combine(_dir, "a", "b", "settings.json");
        var service = new SettingsService(nested);

        Assert.True(service.Save(AppSettings.Default));
        Assert.True(File.Exists(nested));
    }

    [Fact]
    public void Save_overwrites_existing_file()
    {
        var service = new SettingsService(_path);
        service.Save(new AppSettings { Theme = AppTheme.Light });
        service.Save(new AppSettings { Theme = AppTheme.Dark });

        var reloaded = new SettingsService(_path).Load();
        Assert.Equal(AppTheme.Dark, reloaded.Theme);
    }

    [Fact]
    public void Settings_file_is_valid_json_with_camel_case_names()
    {
        var service = new SettingsService(_path);
        service.Save(new AppSettings { Theme = AppTheme.Light });

        var text = File.ReadAllText(_path);
        using var doc = JsonDocument.Parse(text);

        Assert.True(doc.RootElement.TryGetProperty("schemaVersion", out _), text);
        Assert.True(doc.RootElement.TryGetProperty("preferredResolution", out _), text);
    }

    [Fact]
    public void Current_exposes_last_saved_value()
    {
        var service = new SettingsService(_path);
        service.Save(new AppSettings { PreferredResolution = 480 });

        Assert.Equal(480, service.Current.PreferredResolution);
    }

    [Fact]
    public void Default_path_lives_under_local_app_data()
    {
        var path = SettingsService.ResolveDefaultPath();

        Assert.Contains("Yoinks", path);
        Assert.EndsWith("settings.json", path);
        Assert.True(Path.IsPathRooted(path));
    }

    [Fact]
    public void Theme_round_trips_enum_values()
    {
        foreach (var theme in new[] { AppTheme.Auto, AppTheme.Light, AppTheme.Dark })
        {
            var service = new SettingsService(_path);
            service.Save(new AppSettings { Theme = theme });

            Assert.Equal(theme, new SettingsService(_path).Load().Theme);
        }
    }
}
