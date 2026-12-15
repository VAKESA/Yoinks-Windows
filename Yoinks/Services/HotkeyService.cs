namespace Yoinks.Services;

using System.Diagnostics;
using Yoinks.Interop;

/// <summary>
/// Global hotkey (default Ctrl+Shift+Y) registered against the main window's HWND.
///
/// The WM_HOTKEY message is delivered to the window, so we hook the window procedure with
/// SetWindowSubclass. Two rules that are easy to get wrong:
///  - the SubclassProc delegate must be kept alive in a field, or the GC collects it and the
///    native side calls a dead function pointer;
///  - RemoveWindowSubclass must be called exactly once on teardown with the same delegate.
/// </summary>
public interface IHotkeyService : IDisposable
{
    /// <summary>Registers the hotkey. Returns false when the combination is unavailable.</summary>
    bool Register(IntPtr hwnd, string gesture, Action onPressed, out string? error);

    void Unregister();

    /// <summary>True when a hotkey is currently registered.</summary>
    bool IsRegistered { get; }
}

public sealed class HotkeyService : IHotkeyService
{
    private const int HotkeyId = 0x594F; // "YO"
    private const nuint SubclassId = 0x594F4B;

    // Held in a field: the GC must not collect the thunk while Windows holds the pointer.
    private readonly NativeMethods.SubclassProc _subclassProc;
    private IntPtr _hwnd;
    private bool _subclassInstalled;
    private Action? _onPressed;

    public HotkeyService()
    {
        _subclassProc = WindowProc;
    }

    public bool IsRegistered { get; private set; }

    public bool Register(IntPtr hwnd, string gesture, Action onPressed, out string? error)
    {
        error = null;

        if (hwnd == IntPtr.Zero)
        {
            error = "Не удалось получить окно приложения.";
            return false;
        }

        Unregister();

        if (!TryParseGesture(gesture, out var modifiers, out var virtualKey, out var parseError))
        {
            error = parseError;
            return false;
        }

        _hwnd = hwnd;
        _onPressed = onPressed;

        if (!_subclassInstalled)
        {
            // Subclass once; the subclass stays for the window's lifetime.
            _subclassInstalled = NativeMethods.SetWindowSubclass(hwnd, _subclassProc, SubclassId, IntPtr.Zero);
            if (!_subclassInstalled)
            {
                error = "Не удалось перехватить сообщения окна для горячей клавиши.";
                return false;
            }
        }

        if (!NativeMethods.RegisterHotKey(hwnd, HotkeyId, modifiers | NativeMethods.MOD_NOREPEAT, virtualKey))
        {
            var code = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            error = code == NativeMethods.ERROR_HOTKEY_ALREADY_REGISTERED
                ? "Эта комбинация уже занята другим приложением. Выберите другую."
                : $"Не удалось зарегистрировать горячую клавишу (код {code}).";
            return false;
        }

        IsRegistered = true;
        return true;
    }

    public void Unregister()
    {
        if (IsRegistered && _hwnd != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
            IsRegistered = false;
        }

        _onPressed = null;
    }

    public void Dispose()
    {
        Unregister();

        if (_subclassInstalled && _hwnd != IntPtr.Zero)
        {
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, SubclassId);
            _subclassInstalled = false;
        }

        _hwnd = IntPtr.Zero;
    }

    private IntPtr WindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, nuint uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            try
            {
                _onPressed?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Hotkey handler failed: {ex}");
            }

            return IntPtr.Zero;
        }

        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    /// <summary>
    /// Public wrapper so the settings UI can validate a gesture without registering it.
    /// </summary>
    public static bool TryParseGesturePublic(string? gesture, out string? error) =>
        TryParseGesture(gesture, out _, out _, out error);

    /// <summary>
    /// Parses gestures like "Ctrl+Shift+Y", "Alt+F9", "Win+Ctrl+N".
    /// Returns false with a human-readable reason for anything unsupported.
    /// </summary>
    internal static bool TryParseGesture(string? gesture, out int modifiers, out int virtualKey, out string? error)
    {
        modifiers = 0;
        virtualKey = 0;
        error = null;

        if (string.IsNullOrWhiteSpace(gesture))
        {
            error = "Комбинация не задана.";
            return false;
        }

        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is 0 or > 4)
        {
            error = "Некорректная комбинация клавиш.";
            return false;
        }

        var mods = 0;
        var keyPart = string.Empty;

        foreach (var part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL" or "CONTROL":
                    mods |= NativeMethods.MOD_CONTROL;
                    break;
                case "SHIFT":
                    mods |= NativeMethods.MOD_SHIFT;
                    break;
                case "ALT":
                    mods |= NativeMethods.MOD_ALT;
                    break;
                case "WIN" or "WINDOWS":
                    mods |= NativeMethods.MOD_WIN;
                    break;
                default:
                    // Anything else is the key itself; only one is allowed.
                    if (keyPart.Length > 0)
                    {
                        error = "Укажите только одну клавишу вместе с модификаторами.";
                        return false;
                    }

                    keyPart = part;
                    break;
            }
        }

        if (keyPart.Length == 0)
        {
            error = "Не указана клавиша (например, Ctrl+Shift+Y).";
            return false;
        }

        if (mods == 0)
        {
            error = "Нужен хотя бы один модификатор (Ctrl, Shift, Alt или Win).";
            return false;
        }

        if (!TryParseVirtualKey(keyPart, out var vk))
        {
            error = $"Клавиша «{keyPart}» не поддерживается.";
            return false;
        }

        modifiers = mods;
        virtualKey = vk;
        return true;
    }

    private static bool TryParseVirtualKey(string key, out int virtualKey)
    {
        virtualKey = 0;
        var upper = key.ToUpperInvariant();

        if (upper.Length == 1)
        {
            var ch = char.ToUpperInvariant(key[0]);
            if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                virtualKey = ch;
                return true;
            }

            if (ch == ' ')
            {
                virtualKey = 0x20; // VK_SPACE
                return true;
            }

            return false;
        }

        // Named keys.
        virtualKey = upper switch
        {
            "F1" => 0x70,
            "F2" => 0x71,
            "F3" => 0x72,
            "F4" => 0x73,
            "F5" => 0x74,
            "F6" => 0x75,
            "F7" => 0x76,
            "F8" => 0x77,
            "F9" => 0x78,
            "F10" => 0x79,
            "F11" => 0x7A,
            "F12" => 0x7B,
            "INSERT" or "INS" => 0x2D,
            "DELETE" or "DEL" => 0x2E,
            "HOME" => 0x24,
            "END" => 0x23,
            "PAGEUP" or "PGUP" => 0x21,
            "PAGEDOWN" or "PGDN" => 0x22,
            "SPACE" => 0x20,
            "TAB" => 0x09,
            "ENTER" or "RETURN" => 0x0D,
            "NUMPAD0" => 0x60,
            "NUMPAD1" => 0x61,
            "NUMPAD2" => 0x62,
            "NUMPAD3" => 0x63,
            _ => 0,
        };

        return virtualKey != 0;
    }
}
