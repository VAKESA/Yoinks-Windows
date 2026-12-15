# Verifies island interactions & light theme: hover expands, click X dismisses (hides window),
# and captures light-theme compact/expanded frames. Real screen capture + physical clicks.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe', [string]$Tag = 'island')
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class IslandAct {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr hRgn);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int GetRgnBox(IntPtr hRgn, out RECT r);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static IntPtr FindIsland(uint targetPid, long mainHwnd) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == targetPid && h.ToInt64() != mainHwnd && IsWindowVisible(h)) {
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
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(80); mouse_event(2,0,0,0,UIntPtr.Zero); System.Threading.Thread.Sleep(50); mouse_event(4,0,0,0,UIntPtr.Zero); }
    public static void Hover(int x, int y) { SetCursorPos(x, y); mouse_event(1,1,1,0,UIntPtr.Zero); }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($theme) {
    @{ schemaVersion=1; theme=$theme; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
       accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
       glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
       completionToast=$true; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8
}
$out = 'R:\younks\docs\screenshots'
foreach ($theme in @('Light','Dark')) {
    Write-Settings $theme
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $env:YOINKS_ISLAND_PREVIEW='1'; Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Milliseconds 1200; $env:YOINKS_ISLAND_PREVIEW=''
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $main = [int64]$p.MainWindowHandle
    # wait for the pill
    $ih = [IntPtr]::Zero
    for ($i=0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 100; $ih = [IslandAct]::FindIsland([uint32]$p.Id, $main); if ($ih -ne [IntPtr]::Zero) { break } }
    if ($ih -eq [IntPtr]::Zero) { Write-Output ("{0}: island not found" -f $theme); continue }
    $r = New-Object IslandAct+RECT; [IslandAct]::GetWindowRect($ih, [ref]$r) | Out-Null
    Start-Sleep -Milliseconds 900
    [IslandAct]::GetWindowRect($ih, [ref]$r) | Out-Null
    Write-Output ("{0}: window rect after settle = {1},{2} {3}x{4}" -f $theme, $r.Left, $r.Top, ($r.Right-$r.Left), ($r.Bottom-$r.Top))
    # compact frame
    $bmp = New-Object System.Drawing.Bitmap(800, 260); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen([Math]::Max(0,$r.Left-80), 0, 0, 0, $bmp.Size); $g.Dispose()
    $bmp.Save((Join-Path $out ("$Tag-$theme-compact.png")), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $compact = [IslandAct]::Region($ih)
    # hover the pill centre -> expand
    [IslandAct]::Hover($r.Left + [int](($r.Right-$r.Left)/2), $r.Top + 38)
    Start-Sleep -Milliseconds 1100
    $expanded = [IslandAct]::Region($ih)
    $r2 = New-Object IslandAct+RECT; [IslandAct]::GetWindowRect($ih, [ref]$r2) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(800, 260); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen([Math]::Max(0,$r2.Left-80), 0, 0, 0, $bmp.Size); $g.Dispose()
    $bmp.Save((Join-Path $out ("$Tag-$theme-expanded.png")), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Output ("{0}: compact region={1}, expanded region={2}" -f $theme, $compact, $expanded)
    # expanded region: left offset within window, y, w, h from the region string
    $pp = $expanded -split ','; $rx=[int]$pp[0]; $ry=[int]$pp[1]; $rw=[int]($pp[2] -split 'x')[0]; $rh=[int]($pp[2] -split 'x')[1]
    # click the dismiss (X) button: right-most button ~ (rw-46) from region left, vertically near the bottom row
    $clickX = $r2.Left + $rx + $rw - 44
    $clickY = $r2.Top + $ry + [int]($rh * 0.72)
    [IslandAct]::Click($clickX, $clickY)
    Start-Sleep -Milliseconds 900
    $v1 = [IslandAct]::FindIsland([uint32]$p.Id, $main)
    Start-Sleep -Milliseconds 4200
    $v2 = [IslandAct]::FindIsland([uint32]$p.Id, $main)
    Write-Output ("{0}: after dismiss click @({1},{2}): visibleNow={3}, after 2.7s visible={4}" -f $theme, $clickX, $clickY, ($v1 -ne [IntPtr]::Zero), ($v2 -ne [IntPtr]::Zero))
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 1
}
Write-Settings 'Dark'

