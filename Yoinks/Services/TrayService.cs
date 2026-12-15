namespace Yoinks.Services;

using System.Diagnostics;
using System.Runtime.InteropServices;
using Yoinks.Interop;

/// <summary>
/// System tray icon via the classic <c>Shell_NotifyIcon</c> API.
///
/// Chosen over a third-party package because it needs no extra dependency and its failure
/// mode is explicit: <see cref="Initialize"/> returns false and the app then keeps normal
/// close-to-exit behaviour instead of hiding with no way back.
/// </summary>
public interface ITrayService : IDisposable
{
    bool IsAvailable { get; }

    /// <summary>Creates the tray icon. Returns false when the shell rejects it.</summary>
    bool Initialize(IntPtr hwnd, string tooltip);

    void UpdateTooltip(string tooltip);

    /// <summary>Raised on left-click / double-click (open the window).</summary>
    event EventHandler? Activated;

    /// <summary>Raised when the context menu asks to exit.</summary>
    event EventHandler? ExitRequested;

    /// <summary>Shows (or hides) the tray context menu at the cursor.</summary>
    void ShowContextMenu();
}

public sealed class TrayService : ITrayService, IDisposable
{
    private const int IconId = 1;
    private const nuint SubclassId = 0x74524159; // "TRAY"

    private readonly NativeMethods.SubclassProc _subclassProc;
    private readonly Func<IntPtr>? _iconProvider;
    private readonly bool _providerOwnsHandle;
    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _iconOwned;
    private bool _installed;
    private bool _added;
    private bool _disposed;
    private string _tooltip = "Yoinks";

    /// <summary>
    /// <paramref name="iconHandleProvider"/> must return an HICON (not an HWND!). The service takes
    /// ownership of the handle when a provider is supplied and destroys it on Dispose. Without a
    /// provider the shared stock application icon is used.
    /// </summary>
    public TrayService(Func<IntPtr>? iconHandleProvider = null)
    {
        _subclassProc = WindowProc;
        _iconProvider = iconHandleProvider;
        _providerOwnsHandle = iconHandleProvider is not null;
    }

    public bool IsAvailable => _added;

    public event EventHandler? Activated;

    public event EventHandler? ExitRequested;

    public bool Initialize(IntPtr hwnd, string tooltip)
    {
        if (_added)
        {
            return true;
        }

        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        _hwnd = hwnd;
        _tooltip = tooltip;

        if (!_installed)
        {
            _installed = NativeMethods.SetWindowSubclass(hwnd, _subclassProc, SubclassId, IntPtr.Zero);
            if (!_installed)
            {
                return false;
            }
        }

        // The tray needs a real HICON. Use the app icon (private copy, freed in Dispose) and fall
        // back to the shared stock icon only if loading it failed.
        var source = _iconProvider is not null ? _iconProvider() : IntPtr.Zero;
        if (source == IntPtr.Zero)
        {
            source = NativeMethods.LoadIcon(IntPtr.Zero, (IntPtr)32512); // IDI_APPLICATION
            _iconOwned = false;
        }
        else
        {
            _iconOwned = _providerOwnsHandle;
        }

        _hIcon = source;
        if (_hIcon == IntPtr.Zero)
        {
            return false;
        }

        var data = BuildData(NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP | NativeMethods.NIF_SHOWTIP);
        if (!NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref data))
        {
            if (_iconOwned && _hIcon != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_hIcon);
                _iconOwned = false;
                _hIcon = IntPtr.Zero;
            }

            return false;
        }

        // Switch to version 4 so NIN_SELECT/context-menu notifications arrive as messages.
        var version = BuildData(0);
        version.uVersion = NativeMethods.NOTIFYICON_VERSION_4;
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_SETVERSION, ref version);

        _added = true;
        Debug.WriteLine("Tray icon created.");
        return true;
    }

    public void UpdateTooltip(string tooltip)
    {
        if (!_added)
        {
            return;
        }

        _tooltip = Shorten(tooltip, 120);
        var data = BuildData(NativeMethods.NIF_TIP);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
    }

    public void ShowContextMenu()
    {
        if (!_added || _hwnd == IntPtr.Zero)
        {
            return;
        }

        var menu = NativeMethods.CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, MenuOpen, "Открыть");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_SEPARATOR, 0, string.Empty);
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, MenuExit, "Выход");

            NativeMethods.GetCursorPos(out var point);
            // Required so the menu closes when the user clicks elsewhere.
            NativeMethods.SetForegroundWindow(_hwnd);

            var command = NativeMethods.TrackPopupMenuEx(
                menu,
                NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_NONOTIFY,
                point.X,
                point.Y,
                _hwnd,
                IntPtr.Zero);

            NativeMethods.PostMessage(_hwnd, 0, IntPtr.Zero, IntPtr.Zero);

            switch (command)
            {
                case MenuOpen:
                    Activated?.Invoke(this, EventArgs.Empty);
                    break;
                case MenuExit:
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_added && _hwnd != IntPtr.Zero)
        {
            var data = BuildData(0);
            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
            _added = false;
        }

        if (_iconOwned && _hIcon != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_hIcon);
        }

        _hIcon = IntPtr.Zero;

        if (_installed && _hwnd != IntPtr.Zero)
        {
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, SubclassId);
            _installed = false;
        }

        _hwnd = IntPtr.Zero;
    }

    private const int MenuOpen = 1001;
    private const int MenuExit = 1002;

    private NativeMethods.NOTIFYICONDATAW BuildData(int flags)
    {
        return new NativeMethods.NOTIFYICONDATAW
        {
            cbSize = Marshal.SizeOf<NativeMethods.NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = IconId,
            uFlags = flags,
            uCallbackMessage = NativeMethods.TrayCallbackMessage,
            hIcon = _hIcon,
            szTip = Shorten(_tooltip, 120),
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
            guidItem = Guid.Empty,
            hBalloonIcon = IntPtr.Zero,
        };
    }

    private static string Shorten(string text, int max) =>
        string.IsNullOrEmpty(text) ? string.Empty : (text.Length <= max ? text : text[..max]);

    private IntPtr WindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, nuint uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.TrayCallbackMessage)
        {
            // With NOTIFYICON_VERSION_4 the event id is in the low word of lParam.
            var notification = (int)((long)lParam & 0xFFFF);

            switch (notification)
            {
                case NativeMethods.WM_LBUTTONUP:
                case NativeMethods.WM_LBUTTONDBLCLK:
                case NativeMethods.NIN_SELECT:
                case NativeMethods.NIN_KEYSELECT:
                    Activated?.Invoke(this, EventArgs.Empty);
                    return IntPtr.Zero;

                case NativeMethods.WM_RBUTTONUP:
                case NativeMethods.WM_CONTEXTMENU:
                    ShowContextMenu();
                    return IntPtr.Zero;
            }
        }

        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }
}
