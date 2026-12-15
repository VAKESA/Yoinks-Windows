using System.Diagnostics;

namespace Yoinks.Core.Tools;

/// <summary>One discovered tool binary and how it was located.</summary>
public sealed record ToolInfo(string Path, string? Version, bool Found);

public enum ToolKind
{
    YtDlp = 0,
    Ffmpeg = 1,
    Ffprobe = 2,
    Deno = 3,
}

/// <summary>
/// Locates the four external binaries the app depends on. Search order is fixed and
/// documented: (1) user-saved path, (2) app-local binaries, (3) %LOCALAPPDATA%\Yoinks\tools,
/// (4) system PATH. Never touches Program Files or writes outside the user profile.
/// </summary>
public interface IToolLocator
{
    /// <summary>Resolves one tool, probing its version so a stale/broken file is detected.</summary>
    Task<ToolInfo> LocateAsync(ToolKind kind, CancellationToken ct = default);

    /// <summary>Resolves every tool (cheap: runs the four version probes concurrently).</summary>
    Task<IDictionary<ToolKind, ToolInfo>> LocateAllAsync(CancellationToken ct = default);
}

public sealed class ToolLocator : IToolLocator
{
    private static readonly (string FileName, string[] VersionArgs)[] ToolTable =
    [
        ("yt-dlp.exe", ["--version"]),
        ("ffmpeg.exe", ["-version"]),
        ("ffprobe.exe", ["-version"]),
        ("deno.exe", ["--version"]),
    ];

    private readonly Func<ToolKind, string?> _savedPath;
    private readonly Func<string?> _appBaseDirectory;
    private readonly Func<string?> _toolsDirectory;
    private readonly Func<string?> _pathEnvironment;

    /// <summary>
    /// Creates a locator. <paramref name="savedPath"/> returns the user's saved path for a
    /// specific tool (settings can point each tool at a different file).
    /// </summary>
    public ToolLocator(
        Func<ToolKind, string?>? savedPath = null,
        Func<string?>? appBaseDirectory = null,
        Func<string?>? toolsDirectory = null,
        Func<string?>? pathEnvironment = null)
    {
        _savedPath = savedPath ?? (static _ => null);
        _appBaseDirectory = appBaseDirectory ?? (() => AppContext.BaseDirectory);
        _toolsDirectory = toolsDirectory ?? (() =>
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return string.IsNullOrEmpty(local) ? null : Path.Combine(local, "Yoinks", "tools");
        });
        _pathEnvironment = pathEnvironment ?? (() => Environment.GetEnvironmentVariable("PATH"));
    }

    public async Task<IDictionary<ToolKind, ToolInfo>> LocateAllAsync(CancellationToken ct = default)
    {
        var kinds = new[] { ToolKind.YtDlp, ToolKind.Ffmpeg, ToolKind.Ffprobe, ToolKind.Deno };
        var tasks = kinds.Select(k => LocateAsync(k, ct));
        var results = await Task.WhenAll(tasks).ConfigureAwait(false);

        var map = new Dictionary<ToolKind, ToolInfo>();
        for (var i = 0; i < kinds.Length; i++)
        {
            map[kinds[i]] = results[i];
        }

        return map;
    }

    public async Task<ToolInfo> LocateAsync(ToolKind kind, CancellationToken ct = default)
    {
        var (fileName, versionArgs) = ToolTable[(int)kind];

        // 1. Saved path (validated: must exist and be a file).
        var saved = _savedPath(kind);
        if (!string.IsNullOrWhiteSpace(saved))
        {
            var probe = await ProbeAsync(saved, versionArgs, ct).ConfigureAwait(false);
            if (probe is not null)
            {
                return probe;
            }
        }

        // 2. App-local binaries.
        var appDir = _appBaseDirectory();
        if (!string.IsNullOrWhiteSpace(appDir))
        {
            var local = Path.Combine(appDir, fileName);
            var probe = await ProbeAsync(local, versionArgs, ct).ConfigureAwait(false);
            if (probe is not null)
            {
                return probe;
            }
        }

        // 3. Managed tools folder.
        var tools = _toolsDirectory();
        if (!string.IsNullOrWhiteSpace(tools))
        {
            var managed = Path.Combine(tools, fileName);
            var probe = await ProbeAsync(managed, versionArgs, ct).ConfigureAwait(false);
            if (probe is not null)
            {
                return probe;
            }
        }

        // 4. System PATH (only the bare file name so the OS resolves it).
        var probe2 = await ProbeAsync(fileName, versionArgs, ct).ConfigureAwait(false);
        return probe2 ?? new ToolInfo(fileName, null, false);
    }

    private static async Task<ToolInfo?> ProbeAsync(string path, string[] versionArgs, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            var isRooted = Path.IsPathRooted(path);

            // A relative/bare name is resolved by the OS through PATH at process start.
            // Never call GetFullPath on it: that would fabricate "<cwd>\name" and report a
            // path that does not exist.
            if (isRooted)
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                var info = new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                foreach (var arg in versionArgs)
                {
                    info.ArgumentList.Add(arg);
                }

                using var process = new Process { StartInfo = info };
                var version = await RunVersionProbeAsync(process, ct).ConfigureAwait(false);
                return version is null ? null : new ToolInfo(Path.GetFullPath(path), version, true);
            }

            // Bare file name: only probe when the OS can actually find it somewhere.
            if (TryResolveOnPath(path) is not { } resolved)
            {
                return null;
            }

            var bareInfo = new ProcessStartInfo
            {
                FileName = resolved,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            foreach (var arg in versionArgs)
            {
                bareInfo.ArgumentList.Add(arg);
            }

            using var bareProcess = new Process { StartInfo = bareInfo };
            var bareVersion = await RunVersionProbeAsync(bareProcess, ct).ConfigureAwait(false);
            return bareVersion is null ? null : new ToolInfo(resolved, bareVersion, true);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
            or System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Finds a bare executable name on PATH, returning the fully qualified path.
    /// Mirrors the OS search order (current directory is intentionally skipped).
    /// </summary>
    private static string? TryResolveOnPath(string fileName)
    {
        var pathVariable = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathVariable))
        {
            return null;
        }

        foreach (var raw in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var dir = raw.Trim().Trim('"');
            if (dir.Length == 0)
            {
                continue;
            }

            try
            {
                var candidate = Path.Combine(dir, fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
                continue;
            }
        }

        return null;
    }

    private static async Task<string?> RunVersionProbeAsync(Process process, CancellationToken ct)
    {
        try
        {
            if (!process.Start())
            {
                return null;
            }

            using var output = process.StandardOutput;
            var readTask = output.ReadToEndAsync(ct);
            var version = await readTask.ConfigureAwait(false);

            // A short deadline keeps a hung binary from stalling startup.
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                return null;
            }

            if (process.ExitCode != 0)
            {
                return null;
            }

            var firstLine = version?.Split('\n').FirstOrDefault()?.Trim();
            return string.IsNullOrWhiteSpace(firstLine) ? "ok" : firstLine;
        }
        catch
        {
            return null;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best effort.
        }
    }
}
