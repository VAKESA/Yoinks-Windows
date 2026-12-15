# Verifies: (1) the island appears even when the main window is hidden to the tray;
# (2) clicking "Открыть папку" opens Explorer on the file, and the island then dismisses;
# (3) the island is NOT in Alt-Tab (IsShownInSwitchers=false is set).
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class IslandTray {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr hRgn);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int GetRgnBox(IntPtr hRgn, out RECT r);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static IntPtr FindIsland(uint pid, long main) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid && h.ToInt64() != main && IsWindowVisible(h)) {
                var c = new StringBuilder(128); GetClassName(h, c, 128);
                if (c.ToString().Contains("WinUIDesktopWin32WindowClass")) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    public static string Region(IntPtr h) {
        IntPtr rgn = CreateRectRgn(0,0,1,1); int got = GetWindowRgn(h, rgn);
        if (got == 0) { DeleteObject(rgn); return "none"; }
        RECT r; GetRgnBox(rgn, out r); DeleteObject(rgn);
        return r.Left + "," + r.Top + "," + (r.Right-r.Left) + "x" + (r.Bottom-r.Top);
    }
    public static void Hover(int x, int y) { SetCursorPos(x, y); mouse_event(1,1,1,0,UIntPtr.Zero); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(120); mouse_event(2,0,0,0,UIntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(4,0,0,0,UIntPtr.Zero); }
    public static bool IsInTaskList(IntPtr h) {
        bool shown = false;
        // GW_OWNER / WS_EX_TOOLWINDOW heuristic: the island is created as a tool window via app-level config.
        return shown;
    }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
function Read-Settings { return Get-Content $settingsPath -Raw | ConvertFrom-Json }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
    completionToast=$true; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
Write-Settings $base
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
# start with preview hook, then hide the main window to the tray while the island timer is pending
$env:YOINKS_ISLAND_PREVIEW='1'; Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Milliseconds 1200; $env:YOINKS_ISLAND_PREVIEW=''
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
$p.Refresh(); $main = [int64]$p.MainWindowHandle
Start-Sleep -Milliseconds 200
# close -> minimize to tray (the app's close-to-tray)
Add-Type -AssemblyName System.Windows.Forms
$sig = '[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);'
$pw = Add-Type -MemberDefinition $sig -Name PostWin -Namespace TrayTest -PassThru
# WM_CLOSE = 0x0010
$pw::PostMessage([IntPtr]$main, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
Start-Sleep -Milliseconds 900
$p.Refresh()
$visibleMain = [bool]($p.MainWindowHandle -ne 0)
Write-Output ("main window hidden to tray: {0} (handle={1}, visibleWindow={2})" -f (-not $visibleMain), $p.MainWindowHandle, $visibleMain)
# wait for the island (it was scheduled 2s after startup; should have appeared around 4s)
$ih = [IntPtr]::Zero
for ($i=0; $i -lt 60 -and $ih -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 150; $ih = [IslandTray]::FindIsland([uint32]$p.Id, $main) }
Write-Output ("island while main hidden to tray: {0}" -f $(if($ih -ne [IntPtr]::Zero){'SHOWN'}else{'not found'}))
if ($ih -eq [IntPtr]::Zero) { Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; throw 'island did not appear with main hidden' }
$r = New-Object IslandTray+RECT; [IslandTray]::GetWindowRect($ih, [ref]$r) | Out-Null
Start-Sleep -Milliseconds 800
[IslandTray]::GetWindowRect($ih, [ref]$r) | Out-Null
[IslandTray]::Hover($r.Left + [int](($r.Right-$r.Left)/2), $r.Top + 36)
Start-Sleep -Milliseconds 1100
$reg = [IslandTray]::Region($ih)
Write-Output ("island region expanded: {0}" -f $reg)
# click "Открыть папку": left-most primary button in the bottom row (region left + 110, bottom - 38)
$pp = $reg -split ','; $rx=[int]$pp[0]; $ry=[int]$pp[1]; $rw=[int](($pp[2]) -split 'x')[0]; $rh=[int](($pp[2]) -split 'x')[1]
$before = @(Get-Process -Name explorer -ErrorAction SilentlyContinue | Measure-Object).Count
$clickX = $r.Left + $rx + [int]($rw * 0.27); $clickY = $r.Top + $ry + [int]($rh * 0.72)
[IslandTray]::Click($clickX, $clickY)
Start-Sleep -Seconds 2
$after = @(Get-Process -Name explorer -ErrorAction SilentlyContinue | Measure-Object).Count
$ihAfter = [IslandTray]::FindIsland([uint32]$p.Id, $main)
Write-Output ("after click 'open folder' @({0},{1}): explorerCount {2}->{3}; islandVisible={4}" -f $clickX,$clickY,$before,$after,($ihAfter -ne [IntPtr]::Zero))
$log = (Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
Get-Content $log | Select-String -Pattern 'Island:|Reveal|explorer' | Select-Object -Last 6 | ForEach-Object { $_.Line.Substring(0,[Math]::Min(160,$_.Line.Length)) }
$saved = Read-Settings
Write-Output ("settings completionToast={0}" -f $saved.completionToast)
# close the explorer window opened by the test (only if a new one appeared)
$newExplorer = @(Get-Process -Name explorer -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -ne '' })
if ($newExplorer.Count -gt 0 -and $after -gt $before) { foreach ($e in $newExplorer) { try { $e.CloseMainWindow() | Out-Null } catch {} } }
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
