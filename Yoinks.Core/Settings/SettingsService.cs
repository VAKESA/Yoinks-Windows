using System.Text.Json;
using System.Text.Json.Serialization;
using Yoinks.Core.Models;

namespace Yoinks.Core.Settings;

/// <summary>
/// Loads, validates and atomically saves <see cref="AppSettings"/> from
/// %LOCALAPPDATA%\Yoinks\settings.json. Handles missing, corrupt and old-schema files.
/// The file path is injectable so the logic stays unit-testable without the real profile.
/// </summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    string SettingsFilePath { get; }

    /// <summary>Loads (or creates) settings and returns them.</summary>
    AppSettings Load();

    /// <summary>Atomically persists settings; returns false on failure without corrupting the file.</summary>
    bool Save(AppSettings settings);
}

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            // The on-disk contract is camelCase (schemaVersion, downloadDirectory, ...).
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        };

        // Enums are stored as readable names ("auto", "light", "dark"), matching the
        // documented settings.json shape and staying hand-editable. Numbers are still
        // accepted on read for forward/backward compatibility.
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true));

        return options;
    }

    private readonly string _filePath;

    public SettingsService(string? filePath = null)
    {
        _filePath = filePath ?? ResolveDefaultPath();
    }

    public string SettingsFilePath => _filePath;

    public AppSettings Current { get; private set; } = AppSettings.Default;

    /// <summary>
    /// Applies a draft to <see cref="Current"/> in memory only, for live preview while the user
    /// edits the settings dialog. Nothing is written to disk; the caller restores a snapshot on
    /// Cancel and calls <see cref="Save"/> on Save.
    /// </summary>
    public void Preview(AppSettings settings) => Current = settings;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                Current = AppSettings.Default;
                return Current;
            }

            var json = File.ReadAllText(_filePath);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded is null)
            {
                Current = AppSettings.Default;
                return Current;
            }

            Current = Migrate(loaded);
            return Current;
        }
        catch (JsonException)
        {
            // Corrupt JSON: keep the file for forensics but start from defaults.
            Current = AppSettings.Default;
            return Current;
        }
        catch (IOException)
        {
            Current = AppSettings.Default;
            return Current;
        }
        catch (UnauthorizedAccessException)
        {
            Current = AppSettings.Default;
            return Current;
        }
    }

    public bool Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        try
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, JsonOptions);

            // Atomic write: write to a temp file in the same directory, then replace.
            var temp = _filePath + ".tmp";
            File.WriteAllText(temp, json);

            // On Windows, File.Replace is atomic; fall back to move+delete when Replace fails.
            if (File.Exists(_filePath))
            {
                try
                {
                    File.Replace(temp, _filePath, null);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Delete(_filePath);
                    File.Move(temp, _filePath);
                }
                catch (IOException)
                {
                    // Replace can fail on some filesystems; try copy-over as a last resort.
                    File.Delete(_filePath);
                    File.Move(temp, _filePath);
                }
            }
            else
            {
                File.Move(temp, _filePath);
            }

            Current = settings;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    /// <summary>Applies schema migrations. Schema v1 is current, so this is future-proofing.</summary>
    internal static AppSettings Migrate(AppSettings loaded)
    {
        if (loaded.SchemaVersion <= 0)
        {
            loaded = loaded with { SchemaVersion = AppSettings.CurrentSchemaVersion };
        }

        // Future migrations land here keyed on loaded.SchemaVersion.
        return loaded;
    }

    /// <summary>Resolves %LOCALAPPDATA%\Yoinks\settings.json, honouring the user profile.</summary>
    public static string ResolveDefaultPath()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local))
        {
            local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
        }

        return Path.Combine(local, "Yoinks", "settings.json");
    }
}
