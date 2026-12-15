# Fast visual iteration on the Dynamic-Island completion pill (dev hook YOINKS_ISLAND_PREVIEW=1).
# Captures frames of the top-centre screen band and measures the window region (GetWindowRgn)
# so the pill's real morphing size is recorded: compact -> expanded -> collapsed -> gone.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe', [string]$Tag = 'island', [int]$Frames = 30, [int]$IntervalMs = 180, [switch]$HoverExpand)
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class IslandSnap {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr hRgn);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int GetRgnBox(IntPtr hRgn, out RECT r);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static List<string> Wins(uint targetPid) {
        var list = new List<string>();
        EnumWindows((h, l) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == targetPid) {
                var c = new StringBuilder(128); GetClassName(h, c, 128);
                RECT r; GetWindowRect(h, out r);
                list.Add(h.ToInt64() + "|" + c + "|" + IsWindowVisible(h) + "|" + r.Left + "," + r.Top + "," + (r.Right-r.Left) + "x" + (r.Bottom-r.Top));
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }
    public static string RegionBox(IntPtr h) {
        IntPtr rgn = CreateRectRgn(0,0,1,1);
        int got = GetWindowRgn(h, rgn);
        if (got == 0) { DeleteObject(rgn); return "none"; }
        RECT r; GetRgnBox(rgn, out r); DeleteObject(rgn);
        return r.Left + "," + r.Top + "," + (r.Right-r.Left) + "x" + (r.Bottom-r.Top);
    }
    public static void Hover(int x, int y) { SetCursorPos(x, y); mouse_event(0x0001, 1, 1, 0, UIntPtr.Zero); }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
   glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
   completionToast=$true; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
$out = 'R:\younks\docs\screenshots'
Get-ChildItem $out -Filter "$Tag-frame-*.png" -ErrorAction SilentlyContinue | Remove-Item -Force
$env:YOINKS_ISLAND_PREVIEW='1'
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Milliseconds 1200
$env:YOINKS_ISLAND_PREVIEW=''
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
# minimise the main window so the pill is seen against the desktop and the band is clean
$p.Refresh(); $mh = $p.MainWindowHandle
[IslandSnap]::ShowWindow($mh, 6) | Out-Null

$island = $null
for ($i = 0; $i -lt 40; $i++) {
    $wins = [IslandSnap]::Wins([uint32]$p.Id)
    $cand = @($wins | Where-Object { $_ -match 'WinUIDesktopWin32WindowClass\|True\|' -and $_ -notmatch '\|100,60,900x760' -and $_ -notmatch '\|-32000,' })
    if ($cand.Count -gt 0) { $island = $cand[0]; break }
    Start-Sleep -Milliseconds 100
}
Write-Output ("island window: {0}" -f $island)
if (-not $island) { Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; throw 'island window not found' }
$ih = [IntPtr][int64]$island.Split('|')[0]
$wr = $island.Split('|')[3] -split ','
$ix = [int]$wr[0]; $iy = [int]$wr[1]
$bandX = [Math]::Max(0, $ix - 80); $bandW = 800; $bandH = 260
$maxH = 0; $sawExpand = $false
for ($f = 0; $f -lt $Frames; $f++) {
    $visible = [IslandSnap]::Wins([uint32]$p.Id) | Where-Object { $_ -match ('^' + $island.Split('|')[0] + '\|WinUIDesktopWin32WindowClass\|True\|') }
    $rgn = [IslandSnap]::RegionBox($ih)
    $h = 0
    if ($rgn -match ',(\d+)x(\d+)$') { $h = [int]$Matches[2]; $w = [int]$Matches[1] } else { $w = 0 }
    if ($visible -and $h -gt $maxH) { $maxH = $h }
    if ($h -ge 90) { $sawExpand = $true }
    Write-Output ("frame {0:00}: windowVisible={1} region={2}" -f $f, [bool]$visible, $rgn)
    $bmp = New-Object System.Drawing.Bitmap($bandW, $bandH)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($bandX, 0, 0, 0, $bmp.Size); $g.Dispose()
    $bmp.Save((Join-Path $out ("$Tag-frame-{0:000}.png" -f $f)), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    if ($HoverExpand -and $f -eq 9) { [IslandSnap]::Hover([int]($ix + 320), $iy + 34) }
    if ($HoverExpand -and $f -eq 22) { [IslandSnap]::Hover(20, 20) }
    Start-Sleep -Milliseconds $IntervalMs
}
Write-Output ("max pill height: {0}px; expanded seen: {1}" -f $maxH, $sawExpand)
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
