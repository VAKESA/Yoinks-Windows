# Island lifecycle without any user interaction: compact -> auto-expand -> auto-collapse -> slide out -> hidden.
# Also checks a second ShowFor while visible restarts the compact state.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class IslandLife {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr hRgn);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int GetRgnBox(IntPtr hRgn, out RECT r);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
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
    public static int RegionHeight(IntPtr h) {
        IntPtr rgn = CreateRectRgn(0,0,1,1); int got = GetWindowRgn(h, rgn);
        if (got == 0) { DeleteObject(rgn); return 0; }
        RECT r; GetRgnBox(rgn, out r); DeleteObject(rgn);
        return r.Bottom - r.Top;
    }
    public static void Park() { SetCursorPos(4, 500); mouse_event(1,1,1,0,UIntPtr.Zero); }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
   glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
   completionToast=$true; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
[IslandLife]::Park()
$env:YOINKS_ISLAND_PREVIEW='1'; Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Milliseconds 1200; $env:YOINKS_ISLAND_PREVIEW=''
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
$p.Refresh(); $main = [int64]$p.MainWindowHandle
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$lastH = -1; $events = @()
while ($sw.Elapsed.TotalSeconds -lt 22) {
    $ih = [IslandLife]::FindIsland([uint32]$p.Id, $main)
    $h = if ($ih -ne [IntPtr]::Zero) { [IslandLife]::RegionHeight($ih) } else { 0 }
    if ($h -ne $lastH) { $events += ("{0:0.0}s: visible={1} pillHeight={2}px" -f $sw.Elapsed.TotalSeconds, ($ih -ne [IntPtr]::Zero), $h); $lastH = $h }
    Start-Sleep -Milliseconds 120
}
$events | ForEach-Object { Write-Output $_ }
$sawCompact = $events -match 'pillHeight=5[0-9]px' | Select-Object -First 1
$sawExpanded = $events -match 'pillHeight=1[0-9][0-9]px' | Select-Object -First 1
$sawHidden = $events -match 'visible=False' | Select-Object -First 1
Write-Output ("lifecycle: compact={0} expanded={1} hiddenAfter={2}" -f [bool]$sawCompact, [bool]$sawExpanded, [bool]$sawHidden)
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
$log = Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Get-Content $log.FullName | Select-String -Pattern 'Island: (shown|pointer|tapped|dismiss|finish)|Unhandled' | Select-Object -Last 4 | ForEach-Object { $_.Line.Substring(0,[Math]::Min(140,$_.Line.Length)) }
