namespace Yoinks.Services;

using Windows.Storage.Pickers;
using Yoinks.Interop;

/// <summary>
/// Shell integration that needs a window handle: folder pickers, revealing files and
/// launching files. Kept behind an interface so the ViewModel stays testable.
/// </summary>
public interface IShellService
{
    /// <summary>Shows a folder picker. Returns null when the user cancelled.</summary>
    Task<string?> PickFolderAsync(string? startingFolder);

    /// <summary>Shows a file picker for choosing a tool executable.</summary>
    Task<string?> PickFileAsync(string title, string filterLabel, IReadOnlyList<string> patterns);

    /// <summary>Opens Explorer with the given file selected.</summary>
    void RevealInExplorer(string filePath);

    /// <summary>Opens the folder itself in Explorer.</summary>
    void OpenFolder(string folderPath);

    /// <summary>Opens a file with its default application.</summary>
    void OpenFile(string filePath);
}

public sealed class ShellService : IShellService
{
    private readonly Func<IntPtr> _hwndProvider;

    public ShellService(Func<IntPtr> hwndProvider)
    {
        _hwndProvider = hwndProvider ?? throw new ArgumentNullException(nameof(hwndProvider));
    }

    public async Task<string?> PickFolderAsync(string? startingFolder)
    {
        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.Downloads,
        };

        // The picker must be associated with the window so it is modal over it.
        picker.FileTypeFilter.Add("*");

        var hwnd = _hwndProvider();
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        if (!string.IsNullOrWhiteSpace(startingFolder) && Directory.Exists(startingFolder))
        {
            try
            {
                picker.SuggestedStartLocation = PickerLocationId.Unspecified;
            }
            catch (Exception)
            {
                // Non-fatal: fall back to the default location.
            }
        }

        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    public async Task<string?> PickFileAsync(string title, string filterLabel, IReadOnlyList<string> patterns)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.ComputerFolder,
            ViewMode = PickerViewMode.List,
        };

        foreach (var pattern in patterns)
        {
            picker.FileTypeFilter.Add(pattern);
        }

        var hwnd = _hwndProvider();
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public void RevealInExplorer(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        try
        {
            // /select, highlights the file rather than merely opening its folder.
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception)
        {
            // Shell integration is best-effort; the UI already shows the path.
        }
    }

    public void OpenFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return;
        }

        TryStart(folderPath);
    }

    public void OpenFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return;
        }

        TryStart(filePath);
    }

    private static void TryStart(string target)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true,
            });
        }
        catch (Exception)
        {
            // Opening external apps can fail (no association, permissions). Ignore.
        }
    }

    /// <summary>Default Downloads folder, honouring user redirection.</summary>
    public static string ResolveDefaultDownloadDirectory() =>
        KnownFolders.GetDownloadsPath()
        ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
}
