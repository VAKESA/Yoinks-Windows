# Verifies single-instance behaviour when the primary window is hidden to tray or minimized:
#   launch 2nd instance -> it must exit, primary must become visible/restored and foreground.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class SingleTray {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static IntPtr FindMain(uint targetPid) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == targetPid) {
                var c = new StringBuilder(256); GetClassName(h, c, 256);
                if (c.ToString().Contains("WinUIDesktopWin32WindowClass")) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    public static string State(IntPtr h) {
        var r = new RECT(); GetWindowRect(h, out r);
        return "visible=" + IsWindowVisible(h) + " iconic=" + IsIconic(h) + " rect=" + r.Left + "," + r.Top + "," + (r.Right-r.Left) + "x" + (r.Bottom-r.Top);
    }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
$logFile = Join-Path $env:LOCALAPPDATA 'Yoinks\logs\current.log'
$result = 0

function Start-App {
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
    $h = [SingleTray]::FindMain([uint32]$p.Id)
    return @{ P = $p; H = $h }
}

function Launch-Second([string]$label) {
    $before = @(Get-Process -Name Yoinks -ErrorAction SilentlyContinue)
    $t0 = Get-Date
    $second = Start-Process -FilePath $Exe -PassThru
    $exited = $second.WaitForExit(20000)
    $ms = [int]((Get-Date) - $t0).TotalMilliseconds
    Start-Sleep -Milliseconds 1500
    $after = @(Get-Process -Name Yoinks -ErrorAction SilentlyContinue)
    Write-Output ("[{0}] second exit={1} in {2} ms; processes {3} -> {4}" -f $label, $exited, $ms, $before.Count, $after.Count)
    return ($exited -and $after.Count -eq 1)
}

# ---------------- Scenario A: window hidden to tray ----------------
Write-Output '=== SCENARIO A: hidden to tray ==='
$app = Start-App; $p = $app.P; $h = $app.H
Write-Output ("  hwnd={0}; initial: {1}" -f $h, [SingleTray]::State($h))
# Close via WM_CLOSE -> close-to-tray
[SingleTray]::PostMessage($h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
Start-Sleep -Seconds 2
Write-Output ("  after WM_CLOSE: {0}; process alive={1}" -f [SingleTray]::State($h), [bool](Get-Process -Id $p.Id -ErrorAction SilentlyContinue))
$aliveHidden = (-not [SingleTray]::IsWindowVisible($h)) -and [bool](Get-Process -Id $p.Id -ErrorAction SilentlyContinue)
if (-not $aliveHidden) { Write-Output '  FAIL: close-to-tray did not hide the window while keeping the process'; $result = 1 }
$one = Launch-Second 'tray-hidden'
$vis = [SingleTray]::IsWindowVisible($h); $icon = [SingleTray]::IsIconic($h); $fg = [SingleTray]::GetForegroundWindow()
Write-Output ("  after 2nd launch: visible={0} iconic={1} foregroundIsPrimary={2} ({3})" -f $vis, $icon, ($fg -eq $h), [SingleTray]::State($h))
if (-not ($one -and $vis -and -not $icon -and $fg -eq $h)) { Write-Output '  RESULT A: FAIL'; $result = 1 } else { Write-Output '  RESULT A: PASS' }
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

# ---------------- Scenario B: minimized ----------------
Write-Output '=== SCENARIO B: minimized ==='
$app = Start-App; $p = $app.P; $h = $app.H
[SingleTray]::ShowWindow($h, 6) | Out-Null   # SW_MINIMIZE
Start-Sleep -Seconds 2
Write-Output ("  after minimize: {0}" -f [SingleTray]::State($h))
$one = Launch-Second 'minimized'
$vis = [SingleTray]::IsWindowVisible($h); $icon = [SingleTray]::IsIconic($h); $fg = [SingleTray]::GetForegroundWindow()
Write-Output ("  after 2nd launch: visible={0} iconic={1} foregroundIsPrimary={2} ({3})" -f $vis, $icon, ($fg -eq $h), [SingleTray]::State($h))
if (-not ($one -and $vis -and -not $icon -and $fg -eq $h)) { Write-Output '  RESULT B: FAIL'; $result = 1 } else { Write-Output '  RESULT B: PASS' }
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Output ''
Write-Output '--- log tail ---'
$log = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Yoinks\logs') -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Get-Content $log.FullName -Tail 16
Write-Output ''
if ($result -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output 'RESULT: FAIL' }
exit $result
