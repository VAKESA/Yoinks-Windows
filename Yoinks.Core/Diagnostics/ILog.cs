using System.Diagnostics;

namespace Yoinks.Core.Diagnostics;

/// <summary>
/// Minimal rolling log used for technical detail. Writes to
/// %LOCALAPPDATA%\Yoinks\logs\yoinks-yyyyMMdd.log. Never logs full URLs with query
/// strings or anything that could contain a token/secret.
/// </summary>
public interface ILog
{
    void Info(string message);

    void Warn(string message);

    void Error(string message, Exception? exception = null);

    string LogDirectory { get; }
}

public sealed class FileLog : ILog
{
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string? _fileName;
    private readonly long _maxBytes;

    public FileLog(string? directory = null, long maxBytes = 2 * 1024 * 1024)
    {
        _directory = directory ?? ResolveDefaultDirectory();
        _fileName = Path.Combine(_directory, $"yoinks-{DateTime.Now:yyyyMMdd}.log");
        _maxBytes = maxBytes;
        Directory.CreateDirectory(_directory);
    }

    public string LogDirectory => _directory;

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}{Environment.NewLine}{exception}");

    private void Write(string level, string message)
    {
        if (_fileName is null)
        {
            return;
        }

        try
        {
            var line = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{DateTimeOffset.Now:O} [{level}] {message}{Environment.NewLine}");

            lock (_gate)
            {
                // Trim when the current file grows too large, keeping the folder bounded.
                var info = new FileInfo(_fileName);
                if (info.Exists && info.Length > _maxBytes)
                {
                    var rotated = _fileName + ".old";
                    File.Move(_fileName, rotated, overwrite: true);
                }

                File.AppendAllText(_fileName, line);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging must never break the app.
        }
    }

    public static string ResolveDefaultDirectory()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local))
        {
            local = Path.GetTempPath();
        }

        return Path.Combine(local, "Yoinks", "logs");
    }
}

/// <summary>No-op log used by tests and by the shell before settings are loaded.</summary>
public sealed class NullLog : ILog
{
    public static NullLog Instance { get; } = new();

    public string LogDirectory => string.Empty;

    public void Info(string message)
    {
    }

    public void Warn(string message)
    {
    }

    public void Error(string message, Exception? exception = null)
    {
    }
}
