// Custom entry point.
//
// Why this exists instead of the XAML-generated Main:
//   1. Single-instance redirection must happen BEFORE any WinUI window is created, and it
//      must not block the STA thread. Microsoft's documented pattern is to do the redirect
//      on a worker thread and pump messages on the STA with CoWaitForMultipleObjects.
//   2. Doing it here means App.xaml.cs stays free of startup plumbing.
//
// DISABLE_XAML_GENERATED_MAIN in the .csproj stops the generated Main from conflicting.

namespace Yoinks;

using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

public static class Program
{
    /// <summary>Command line this process was started with, captured for handoff.</summary>
    private static string[]? _commandLine;

    [STAThread]
    public static int Main(string[] args)
    {
        _commandLine = args;
        WinRT.ComWrappersSupport.InitializeComWrappers();

        if (!DecideRedirection())
        {
            // Another instance owns the app; it has been notified of our launch.
            return 0;
        }

        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);

            // The returned App instance is owned by the XAML framework; keep no reference.
            new App();
        });

        return 0;
    }

    /// <summary>
    /// Returns false when this process should exit because another instance took over.
    /// </summary>
    private static bool DecideRedirection()
    {
        try
        {
            var mainInstance = Microsoft.Windows.AppLifecycle.AppInstance.FindOrRegisterForKey("YoinksMain");

            if (!mainInstance.IsCurrent)
            {
                // Persist any URL first. Unpackaged activations do not reliably carry the
                // command line through RedirectActivationToAsync, so this file is the
                // dependable channel; the running instance consumes it on activation.
                WriteHandoffUrl();

                // Forward our activation arguments and exit.
                var activationArgs = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs();
                RedirectActivationTo(activationArgs, mainInstance);
                return false;
            }

            return true;
        }
        catch (Exception)
        {
            // If the AppLifecycle API fails, run as a normal single process rather than
            // refusing to start at all.
            return true;
        }
    }

    /// <summary>
    /// Writes the URL from our command line into the handoff file for the primary instance.
    /// </summary>
    private static void WriteHandoffUrl()
    {
        try
        {
            var url = _commandLine?.FirstOrDefault(Core.Text.UrlValidator.IsValidHttpUrl);
            if (url is null)
            {
                return;
            }

            var path = App.HandoffFilePath;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Write atomically so the reader never observes a partial value.
            var temp = path + ".tmp";
            File.WriteAllText(temp, url);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception)
        {
            // The primary instance is still brought forward without the URL.
        }
    }

    private static void RedirectActivationTo(
        Microsoft.Windows.AppLifecycle.AppActivationArguments args,
        Microsoft.Windows.AppLifecycle.AppInstance targetInstance)
    {
        var redirectDone = new ManualResetEvent(false);

        // RedirectActivationToAsync must not be awaited on the STA thread: the STA needs to
        // pump messages for the redirect to complete, so we run it on a worker and pump here.
        Task.Run(() =>
        {
            try
            {
                targetInstance.RedirectActivationToAsync(args).AsTask().GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Best effort: the second instance simply exits.
            }
            finally
            {
                redirectDone.Set();
            }
        });

        // Documented approach: wait on the STA while still processing COM/RPC calls.
        _ = CoWaitForMultipleObjects(
            CWMO_DEFAULT,
            INFINITE,
            1,
            [redirectDone.SafeWaitHandle.DangerousGetHandle()],
            out _);
        GC.KeepAlive(redirectDone);
    }

    private const uint CWMO_DEFAULT = 0;
    private const uint INFINITE = 0xFFFFFFFF;

    [DllImport("ole32.dll")]
    private static extern uint CoWaitForMultipleObjects(
        uint dwFlags,
        uint dwMilliseconds,
        ulong nHandles,
        IntPtr[] pHandles,
        out uint dwIndex);
}
