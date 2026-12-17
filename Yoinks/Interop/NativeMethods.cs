namespace Yoinks.Interop;

using System.Runtime.InteropServices;

/// <summary>
/// Win32 entry points used by the app. Kept in one place so every P/Invoke signature can be
/// reviewed together. All handles are HWND (pointer-sized).
/// </summary>
internal static partial class NativeMethods
{
    // ---- Hotkeys ---------------------------------------------------------------
    public const int WM_HOTKEY = 0x0312;
    public const int MOD_ALT = 0x0001;
    public const int MOD_CONTROL = 0x0002;
    public const int MOD_SHIFT = 0x0004;
    public const int MOD_WIN = 0x0008;
    public const int MOD_NOREPEAT = 0x4000;

    /// <summary>Error returned by RegisterHotKey when the combination is already taken.</summary>
    public const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnregisterHotKey(IntPtr hWnd, int id);

    // ---- Window subclassing ----------------------------------------------------
    public const int WM_CLOSE = 0x0010;

    public delegate IntPtr SubclassProc(
        IntPtr hWnd,
        uint uMsg,
        IntPtr wParam,
        IntPtr lParam,
        nuint uIdSubclass,
        IntPtr dwRefData);

    [LibraryImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowSubclass(
        IntPtr hWnd,
        SubclassProc pfnSubclass,
        nuint uIdSubclass,
        IntPtr dwRefData);

    [LibraryImport("comctl32.dll")]
    public static partial IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [LibraryImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, nuint uIdSubclass);

    // ---- Known folders ---------------------------------------------------------
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int SHGetKnownFolderPath(
        in Guid rfid,
        uint dwFlags,
        IntPtr hToken,
        out IntPtr ppszPath);

    [LibraryImport("ole32.dll")]
    public static partial void CoTaskMemFree(IntPtr ptr);

    /// <summary>FOLDERID_Downloads — honours the user's redirected Downloads folder.</summary>
    public static readonly Guid FolderIdDownloads = new("374DE290-123F-4565-9164-39C4925E467B");

    // ---- Shell_NotifyIcon (tray) ----------------------------------------------
    public const int NIM_ADD = 0x00000000;
    public const int NIM_MODIFY = 0x00000001;
    public const int NIM_DELETE = 0x00000002;
    public const int NIM_SETVERSION = 0x00000004;

    public const int NIF_MESSAGE = 0x00000001;
    public const int NIF_ICON = 0x00000002;
    public const int NIF_TIP = 0x00000004;
    public const int NIF_INFO = 0x00000010;
    public const int NIF_SHOWTIP = 0x00000080;

    public const int NOTIFYICON_VERSION_4 = 4;

    public const int WM_APP = 0x8000;
    public const int TrayCallbackMessage = WM_APP + 1;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_LBUTTONDBLCLK = 0x0203;
    public const int WM_RBUTTONUP = 0x0205;
    public const int WM_CONTEXTMENU = 0x007B;

    /// <summary>Notification codes that arrive with NOTIFYICON_VERSION_4.</summary>
    public const int NIN_SELECT = WM_APP + 1024;      // 0x8400
    public const int NIN_KEYSELECT = WM_APP + 1025;   // 0x8401

    // ---- Popup menu ------------------------------------------------------------
    public const int MF_STRING = 0x00000000;
    public const int MF_SEPARATOR = 0x00000800;
    public const int TPM_RIGHTBUTTON = 0x0002;
    public const int TPM_RETURNCMD = 0x0100;
    public const int TPM_NONOTIFY = 0x0080;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AppendMenu(IntPtr hMenu, int uFlags, nuint uIDNewItem, string lpNewItem);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial int TrackPopupMenuEx(IntPtr hMenu, int uFlags, int x, int y, IntPtr hWnd, IntPtr lptpm);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyMenu(IntPtr hMenu);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out POINT lpPoint);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATAW
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;

        public int dwState;
        public int dwStateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;

        public int uVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;

        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    // Shell_NotifyIcon takes a struct with inline fixed-length strings. The source-generated
    // LibraryImport marshaller rejects that shape, so this one uses classic DllImport.
    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATAW lpData);

    // ---- Icon loading ----------------------------------------------------------
    public const int IMAGE_ICON = 1;
    public const int LR_LOADFROMFILE = 0x0010;
    public const int LR_DEFAULTSIZE = 0x0040;
    public const int LR_SHARED = 0x8000;

    public const int SM_CXICON = 11;
    public const int SM_CYICON = 12;
    public const int SM_CXSMICON = 49;
    public const int SM_CYSMICON = 50;

    public const uint WM_SETICON = 0x0080;
    public const int ICON_SMALL = 0;
    public const int ICON_BIG = 1;

    [LibraryImport("user32.dll")]
    public static partial int GetSystemMetrics(int nIndex);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    public static partial IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll", EntryPoint = "LoadImageW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial IntPtr LoadImage(
        IntPtr hInst,
        string lpszName,
        int uType,
        int cxDesired,
        int cyDesired,
        int fuLoad);

    /// <summary>Loads one icon frame from an .ico/.exe file; caller owns the returned HICON.</summary>
    public static IntPtr LoadIconFromFile(string path, int size) =>
        LoadImage(IntPtr.Zero, path, IMAGE_ICON, size, size, LR_LOADFROMFILE);

    [LibraryImport("user32.dll", EntryPoint = "LoadIconW", SetLastError = true)]
    public static partial IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(IntPtr hIcon);

    [LibraryImport("user32.dll")]
    public static partial IntPtr GetForegroundWindow();

    // ---- Window placement ------------------------------------------------------
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;

        public int Height => Bottom - Top;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    public static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [LibraryImport("kernel32.dll")]
    public static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AttachThreadInput(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool fAttach);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool BringWindowToTop(IntPtr hWnd);

    /// <summary>
    /// Brings <paramref name="hwnd"/> to the foreground even when this process does not own the
    /// current foreground window (e.g. a second instance launched from Explorer or a hotkey).
    /// Attaching input for the call lifts the foreground-lock restriction; the window is then
    /// activated, raised and focused. Best effort — returns the resulting foreground state.
    /// </summary>
    public static bool ForceForeground(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        var target = GetWindowThreadProcessId(hwnd, out _);
        var foreground = GetForegroundWindow();
        var fgThread = foreground == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foreground, out _);
        var self = GetCurrentThreadId();

        if (target != self)
        {
            AttachThreadInput(self, target, true);
        }

        if (fgThread != 0 && fgThread != self && fgThread != target)
        {
            AttachThreadInput(self, fgThread, true);
        }

        try
        {
            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            SetFocus(hwnd);
        }
        finally
        {
            if (fgThread != 0 && fgThread != self && fgThread != target)
            {
                AttachThreadInput(self, fgThread, false);
            }

            if (target != self)
            {
                AttachThreadInput(self, target, false);
            }
        }

        return GetForegroundWindow() == hwnd;
    }

    [LibraryImport("user32.dll")]
    public static partial IntPtr SetFocus(IntPtr hWnd);

    // ---- Live "liquid glass" (DWM acrylic blur of whatever is behind the window) ----
    // WinUI's DesktopAcrylicBackdrop samples the desktop wallpaper, not windows underneath.
    // The classic composition attribute ACCENT_ENABLE_ACRYLICBLURBEHIND (Windows 10 1803+ /
    // Windows 11) tells DWM to blur the actual content behind the window and tint it with
    // GradientColor (ABGR). This is what makes the window a live frosted pane.
    private const int WCA_ACCENT_POLICY = 19;
    private const int ACCENT_DISABLED = 0;
    private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
    private const int ACCENT_FLAG_DRAW_ALL_BORDERS = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct ACCENTPOLICY
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINCOMPATTRDATA
    {
        public int Attribute;
        public IntPtr Data;
        public nuint SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINCOMPATTRDATA data);

    [StructLayout(LayoutKind.Sequential)]
    public struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

    /// <summary>
    /// Enables DWM acrylic blur behind the window with an ABGR tint (0xAABBGGRR). Returns true when
    /// the attribute call reported success; callers should treat a failure as "fall back to the
    /// opaque themed background".
    /// </summary>
    public static bool EnableAcrylicBlur(IntPtr hwnd, uint tintAbgr)
    {
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            // Extend the DWM frame over the whole client area so the blur covers the custom
            // title bar as well (we use ExtendsContentIntoTitleBar).
            var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            _ = DwmExtendFrameIntoClientArea(hwnd, ref margins);

            var policy = new ACCENTPOLICY
            {
                AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
                AccentFlags = ACCENT_FLAG_DRAW_ALL_BORDERS,
                GradientColor = unchecked((int)tintAbgr),
                AnimationId = 0,
            };

            var size = Marshal.SizeOf<ACCENTPOLICY>();
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, buffer, false);
                var data = new WINCOMPATTRDATA { Attribute = WCA_ACCENT_POLICY, Data = buffer, SizeOfData = (nuint)size };
                var hr = SetWindowCompositionAttribute(hwnd, ref data);
                return hr != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Disables the acrylic accent and resets DWM frame extension to the default.</summary>
    public static void DisableAcrylicBlur(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var policy = new ACCENTPOLICY { AccentState = ACCENT_DISABLED, AccentFlags = 0, GradientColor = 0, AnimationId = 0 };
            var size = Marshal.SizeOf<ACCENTPOLICY>();
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, buffer, false);
                var data = new WINCOMPATTRDATA { Attribute = WCA_ACCENT_POLICY, Data = buffer, SizeOfData = (nuint)size };
                _ = SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            var margins = new MARGINS { Left = 0, Right = 0, Top = 0, Bottom = 0 };
            _ = DwmExtendFrameIntoClientArea(hwnd, ref margins);
        }
        catch
        {
            // Best-effort: the opaque page background still covers the window.
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(IntPtr hWnd);

    // ---- Rounded-window clipping for the Dynamic Island pill ----
    [LibraryImport("gdi32.dll")]
    public static partial IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowRgn(IntPtr hWnd, IntPtr hRgn, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(IntPtr hObject);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;

    /// <summary>Clips a window to a rounded rectangle of the given physical pixel size. Takes ownership of the region on success.</summary>
    public static void ApplyRoundedRegion(IntPtr hwnd, int width, int height, int radius)
    {
        ApplyRoundedRegion(hwnd, 0, 0, width, height, radius);
    }

    /// <summary>Clips a window to a rounded rectangle at (x, y) in window coordinates (physical pixels).</summary>
    public static void ApplyRoundedRegion(IntPtr hwnd, int x, int y, int width, int height, int radius)
    {
        if (hwnd == IntPtr.Zero || width <= 0 || height <= 0)
        {
            return;
        }

        var r = Math.Max(0, radius);
        var rgn = CreateRoundRectRgn(x, y, x + width + 1, y + height + 1, r * 2, r * 2);
        if (rgn == IntPtr.Zero)
        {
            return;
        }

        if (!SetWindowRgn(hwnd, rgn, true))
        {
            DeleteObject(rgn);
        }
    }

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForWindow(IntPtr hWnd);

    public const int SW_RESTORE = 9;
    public const int SW_SHOW = 5;
}
