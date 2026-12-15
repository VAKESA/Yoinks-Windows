using System.Diagnostics;

namespace Yoinks.Core.Processes;

/// <summary>
/// Result of a completed child process, with stdout/stderr captured separately so the
/// caller can distinguish progress, final paths, warnings and errors.
/// </summary>
public sealed record ProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut,
    bool Cancelled);

/// <summary>
/// A cancellation-aware wrapper around <see cref="System.Diagnostics.Process"/> that
/// reads stdout and stderr concurrently (no pipe deadlock) and kills the entire process
/// tree on cancellation. The UI layer must NOT use this from the UI thread.
/// </summary>
public interface IProcessRunner
{
    /// <summary>Runs a process to completion, streaming output lines to <paramref name="onLine"/>.</summary>
    Task<ProcessResult> RunAsync(
        ProcessStartInfo startInfo,
        Func<string, CancellationToken, Task>? onStdoutLine = null,
        Func<string, CancellationToken, Task>? onStderrLine = null,
        CancellationToken ct = default);

    /// <summary>Same, but buffers everything and returns it in one result.</summary>
    Task<ProcessResult> RunAsync(ProcessStartInfo startInfo, CancellationToken ct = default);
}

public sealed class ProcessRunner : IProcessRunner
{
    private static readonly TimeSpan StreamDrainTimeout = TimeSpan.FromSeconds(15);

    public async Task<ProcessResult> RunAsync(
        ProcessStartInfo startInfo,
        Func<string, CancellationToken, Task>? onStdoutLine,
        Func<string, CancellationToken, Task>? onStderrLine,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(startInfo);

        var stdout = new StringWriter();
        var stderr = new StringWriter();

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        var timedOut = false;

        try
        {
            if (!process.Start())
            {
                return new ProcessResult(-1, string.Empty, "Процесс не запустился.", false, false);
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception
            or InvalidOperationException or System.Security.SecurityException)
        {
            return new ProcessResult(-1, string.Empty, ex.Message, false, false);
        }

        // Read both redirected streams concurrently; never read one to completion first,
        // or a full buffer on the other side deadlocks the child.
        var stdoutTask = startInfo.RedirectStandardOutput
            ? ReadLinesAsync(process.StandardOutput, onStdoutLine, stdout, ct)
            : Task.CompletedTask;
        var stderrTask = startInfo.RedirectStandardError
            ? ReadLinesAsync(process.StandardError, onStderrLine, stderr, ct)
            : Task.CompletedTask;

        // Note: WaitForExitAsync itself should never be given the cancellation token,
        // otherwise cancelling turns the wait into an exception and we lose control of the
        // kill/cleanup sequence. Instead we race the wait against a cancellation signal.
        var exitTask = process.WaitForExitAsync(CancellationToken.None);
        var cancelled = false;

        try
        {
            var cancelSignal = Task.Delay(Timeout.Infinite, ct);
            var finished = await Task.WhenAny(exitTask, cancelSignal).ConfigureAwait(false);
            if (finished != exitTask)
            {
                cancelled = true;
                KillTree(process);

                // Wait (bounded) for the process to actually die after the kill.
                var killed = await Task.WhenAny(exitTask, Task.Delay(StreamDrainTimeout)).ConfigureAwait(false);
                if (killed != exitTask)
                {
                    // A process that ignores even Kill should not hang the app.
                    timedOut = true;
                }
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            KillTree(process);
        }

        // Ensure stream readers finish before we snapshot their buffers. They stop on their
        // own once the pipes close; do not let a cancellation exception escape here.
        try
        {
            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected when the token fired while reading.
        }

        var exitCode = -1;
        if (!cancelled && !timedOut && process.HasExited)
        {
            exitCode = process.ExitCode;
        }

        return new ProcessResult(
            ExitCode: exitCode,
            StandardOutput: stdout.ToString(),
            StandardError: stderr.ToString(),
            TimedOut: timedOut,
            Cancelled: cancelled);
    }

    public Task<ProcessResult> RunAsync(ProcessStartInfo startInfo, CancellationToken ct = default) =>
        RunAsync(startInfo, null, null, ct);

    private static async Task ReadLinesAsync(
        StreamReader reader,
        Func<string, CancellationToken, Task>? onLine,
        TextWriter sink,
        CancellationToken ct)
    {
        try
        {
            while (true)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    return;
                }

                if (line is null)
                {
                    return;
                }

                sink.WriteLine(line);
                if (onLine is not null)
                {
                    try
                    {
                        await onLine(line, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Cancellation: stop reading.
        }
    }

    private static void KillTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
            or NotSupportedException)
        {
            // Already exited, or tree kill unsupported; nothing more we can do.
        }
    }
}
