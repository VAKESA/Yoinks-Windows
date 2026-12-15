namespace Yoinks.Services;

using System.Runtime.InteropServices;
using Yoinks.Core.Text;

/// <summary>
/// Reads the clipboard only when the app asks for it (startup or an explicit user action).
/// Never polls, never logs clipboard contents.
/// </summary>
public interface IClipboardService
{
    /// <summary>
    /// Returns true when the clipboard holds exactly one valid link.
    /// <paramref name="url"/> is empty otherwise.
    /// </summary>
    bool TryGetSingleUrl(out string url);

    /// <summary>Copies text to the clipboard (used by "copy path").</summary>
    bool SetText(string text);
}

public sealed class ClipboardService : IClipboardService
{
    public bool TryGetSingleUrl(out string url)
    {
        url = string.Empty;

        string? text;
        try
        {
            text = ReadText();
        }
        catch (Exception)
        {
            // Clipboard busy or unavailable: treat as "no suggestion" rather than failing.
            return false;
        }

        return UrlValidator.TryExtractSingleUrl(text, out url);
    }

    public bool SetText(string text)
    {
        if (text is null)
        {
            return false;
        }

        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string? ReadText()
    {
        // WinRT clipboard APIs can throw when another app holds a lock; retry briefly.
        const int attempts = 4;
        for (var i = 0; i < attempts; i++)
        {
            try
            {
                if (Clipboard.GetContent() is { } content && content.Contains(StandardDataFormats.Text))
                {
                    // ContainsAsync completes quickly for text; blocking briefly here is
                    // acceptable because callers invoke this off the UI critical path.
                    var operation = content.GetTextAsync();
                    return WaitForOperation(operation);
                }

                return null;
            }
            catch (COMException) when (i < attempts - 1)
            {
                Thread.Sleep(20);
            }
        }

        return null;
    }

    private static string WaitForOperation(Windows.Foundation.IAsyncOperation<string> operation)
    {
        // AsTask + a short bounded wait avoids a hung clipboard blocking startup forever.
        var task = operation.AsTask();
        if (task.Wait(TimeSpan.FromMilliseconds(750)))
        {
            return task.Result;
        }

        return string.Empty;
    }
}
