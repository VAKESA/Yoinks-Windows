# Verifies the footer folder capsule is a real button that opens the native folder picker.
# The picker is an out-of-proc #32770 dialog, so detection compares all visible #32770 windows
# before/after the click instead of relying on foreground or the app process. ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class FooterWin {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    public static List<string> Dialogs() {
        var list = new List<string>();
        EnumWindows((h, l) => {
            var c = new StringBuilder(256); GetClassName(h, c, 256);
            if (c.ToString() == "#32770" && IsWindowVisible(h)) {
                var t = new StringBuilder(512); GetWindowText(h, t, 512);
                uint pid; GetWindowThreadProcessId(h, out pid);
                list.Add(h.ToInt64() + "|" + pid + "|" + t.ToString());
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }
    public static void Close(long hwnd) { PostMessage(new IntPtr(hwnd), 0x0010, IntPtr.Zero, IntPtr.Zero); }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[FooterWin]::ShowWindow($hwnd, 9) | Out-Null; [FooterWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
$c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'FolderButton')
$btn = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
if (-not $btn) { Write-Output 'FAIL: FolderButton not found'; Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; exit 1 }
$r = $btn.Current.BoundingRectangle
Write-Output ("FolderButton: name='{0}' type={1} enabled={2} rect={3}x{4}" -f $btn.Current.Name, $btn.Current.ControlType.ProgrammaticName, $btn.Current.IsEnabled, $r.Width, $r.Height)
$before = @([FooterWin]::Dialogs())
$btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
$new = @()
for ($i = 0; $i -lt 80; $i++) {
    Start-Sleep -Milliseconds 100
    $now = @([FooterWin]::Dialogs())
    $new = @($now | Where-Object { $before -notcontains $_ })
    if ($new.Count -gt 0) { break }
}
$ok = $new.Count -gt 0
if ($ok) {
    $parts = $new[0].Split('|')
    Write-Output ("after invoke: new #32770 dialog title='{0}' (pid {1})" -f $parts[2], $parts[1])
    [FooterWin]::Close([int64]$parts[0])
    Start-Sleep -Milliseconds 700
} else {
    Write-Output 'after invoke: no new #32770 dialog found'
}
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
if ($ok) { Write-Output 'RESULT: PASS - footer folder opens the native folder picker'; exit 0 } else { Write-Output 'RESULT: FAIL'; exit 1 }
