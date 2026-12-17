# Measures the island window geometry: window rect, client rect, region box, UIA element bounds,
# and saves 1:1 captures of compact and expanded states. Used to diagnose region/content mismatch.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe', [string]$Tag = 'pill')
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public class PillProbe {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr hRgn);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int GetRgnBox(IntPtr hRgn, out RECT r);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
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
    public static void Park() { SetCursorPos(4, 700); mouse_event(1,1,1,0,UIntPtr.Zero); }
}
'@
[PillProbe]::SetProcessDPIAware() | Out-Null
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true
   accentMode='dynamic'; backdropPalette='sunset'; backdropSpeed=2.5; backdropAnimated=$true; backdropStyle='ambient'
   glassBrightness=100; glassTransparency=100; glassContrast=15; glassDensity='thin'; glassTint='neutral'
   completionToast=$true; themeCrossfade=$true; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
[PillProbe]::Park()
$env:YOINKS_ISLAND_PREVIEW='1'; Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Milliseconds 1300; $env:YOINKS_ISLAND_PREVIEW=''
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
$p.Refresh(); $main = [int64]$p.MainWindowHandle
$ih = [IntPtr]::Zero
for ($i=0; $i -lt 60 -and $ih -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 150; $ih = [PillProbe]::FindIsland([uint32]$p.Id, $main) }
if ($ih -eq [IntPtr]::Zero) { throw 'island not found' }
Start-Sleep -Milliseconds 700
$script:dump = @()
function Dump([string]$label) {
    $wr = New-Object PillProbe+RECT; [PillProbe]::GetWindowRect($ih, [ref]$wr) | Out-Null
    $cr = New-Object PillProbe+RECT; [PillProbe]::GetClientRect($ih, [ref]$cr) | Out-Null
    $pt = New-Object PillProbe+POINT; [PillProbe]::ClientToScreen($ih, [ref]$pt) | Out-Null
    $script:dump += ("[{0}] windowRect=({1},{2})-({3},{4}) {5}x{6}; clientRect={7}x{8} at screen ({9},{10}); region={11}; dpi={12}; exStyle=0x{13:X}" -f $label,$wr.Left,$wr.Top,$wr.Right,$wr.Bottom,($wr.Right-$wr.Left),($wr.Bottom-$wr.Top),($cr.Right-$cr.Left),($cr.Bottom-$cr.Top),$pt.X,$pt.Y,([PillProbe]::Region($ih)),([PillProbe]::GetDpiForWindow($ih)),([PillProbe]::GetWindowLongPtr($ih,-20).ToInt64()))
    return $wr
}

$r0 = Dump 'compact'; $script:dump | ForEach-Object { Write-Output $_ }; $script:dump=@()
$bmp = New-Object System.Drawing.Bitmap(600, 200); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r0.Left-100, $r0.Top-20, 0, 0, $bmp.Size); $g.Dispose(); $bmp.Save("R:\younks\docs\screenshots\$Tag-compact-1to1.png",[System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
# UIA bounds of island children (compact)
$iroot = [System.Windows.Automation.AutomationElement]::FromHandle($ih)
$all = $iroot.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($e in $all) { $b=$e.Current.BoundingRectangle; if ($b.Width -gt 0 -and $b.Height -gt 0) { Write-Output ("  UIA '{0}' [{1}] {2},{3} {4}x{5}" -f $e.Current.Name,$e.Current.ControlType.ProgrammaticName,$b.X,$b.Y,$b.Width,$b.Height) } }
# hover -> expanded
[PillProbe]::Hover($r0.Left + 320, $r0.Top + 38)
Start-Sleep -Milliseconds 1200
$r1 = Dump 'expanded'; $script:dump | ForEach-Object { Write-Output $_ }; $script:dump=@()
$bmp = New-Object System.Drawing.Bitmap(700, 260); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r1.Left-80, $r1.Top-10, 0, 0, $bmp.Size); $g.Dispose(); $bmp.Save("R:\younks\docs\screenshots\$Tag-expanded-1to1.png",[System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
$all = $iroot.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($e in $all) { $b=$e.Current.BoundingRectangle; if ($b.Width -gt 0 -and $b.Height -gt 0) { Write-Output ("  UIA '{0}' [{1}] {2},{3} {4}x{5}" -f $e.Current.Name,$e.Current.ControlType.ProgrammaticName,$b.X,$b.Y,$b.Width,$b.Height) } }
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force

