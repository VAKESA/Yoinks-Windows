# Aurora gradient perf + animation test (ASCII only).
#   - runs the app with YOINKS_AURORA_DIAG=1 for a few seconds, reads the paint/fps diagnostics
#   - measures process CPU delta over a fixed interval while the window is active
#   - captures frames ~1.2s apart and verifies the gradient actually changes (animation present)
#   - checks reduced-motion (UISettings.AnimationsEnabled=false): no drift, near-zero extra CPU
#   - restores the OS animation setting
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [switch]$ReducedMotion
)
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class PerfWin {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static int GetAnim() { IntPtr p = Marshal.AllocHGlobal(4); Marshal.WriteInt32(p, 0); bool ok = SystemParametersInfo(0x1042, 0, p, 0); int v = Marshal.ReadInt32(p); Marshal.FreeHGlobal(p); return ok ? v : -1; }
    public static void SetAnim(bool on) { SystemParametersInfo(0x1043, 0, on ? new IntPtr(1) : IntPtr.Zero, 2); }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
# The backdrop is controlled ONLY by our own «Анимация фона» switch: the OS "Animation effects"
# setting no longer gates it (that gating was the bug where the gradient froze for users whose
# Windows animations are off). -ReducedMotion now simulates the in-app switch being off.
@{
    schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    backdropAnimated = (-not $ReducedMotion); backdropStyle='ambient'; backdropSpeed=1.0;
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false }
} | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
$perfFile = Join-Path $env:TEMP 'yoinks-aurora-perf.txt'
Remove-Item $perfFile -ErrorAction SilentlyContinue
$origAnim = [PerfWin]::GetAnim()
try {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $env:YOINKS_AURORA_DIAG = '1'
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $env:YOINKS_AURORA_DIAG = ''
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
    $p.Refresh(); $hwnd = $p.MainWindowHandle
    [PerfWin]::ShowWindow($hwnd, 9) | Out-Null; [PerfWin]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Seconds 2

    $wr = New-Object PerfWin+RECT; [PerfWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
    $w = $wr.Right - $wr.Left; $h = $wr.Bottom - $wr.Top
    function Shot([string]$name) {
        $bmp = New-Object System.Drawing.Bitmap($w, $h)
        $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [PerfWin]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
        $bmp.Save("R:\younks\docs\screenshots\aurora-$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
        return $bmp
    }
    function FrameDiff($a, $b) {
        $sum = 0.0; $n = 0
        for ($y = 0; $y -lt $h; $y += 12) { for ($x = 0; $x -lt $w; $x += 12) { $p = $a.GetPixel($x, $y); $q = $b.GetPixel($x, $y); $sum += [Math]::Abs($p.R - $q.R) + [Math]::Abs($p.G - $q.G) + [Math]::Abs($p.B - $q.B); $n++ } }
        return [Math]::Round($sum / $n, 3)
    }
    $p.Refresh(); $cpu0 = $p.TotalProcessorTime.TotalMilliseconds; $t0 = Get-Date
    $a = Shot 'perf-a'
    Start-Sleep -Milliseconds 1200
    $b = Shot 'perf-b'
    Start-Sleep -Milliseconds 2800
    $p.Refresh(); $cpu1 = $p.TotalProcessorTime.TotalMilliseconds; $t1 = Get-Date
    $wallMs = [Math]::Max(1, ($t1 - $t0).TotalMilliseconds)
    $cpuPct = ($cpu1 - $cpu0) / $wallMs * 100.0
    $diff = FrameDiff $a $b
    $a.Dispose(); $b.Dispose()

    Write-Output ("CPU over ~{0:N1}s while visible+active: {1:N0} ms -> {2:N1}% of one core" -f ($wallMs / 1000.0), ($cpu1 - $cpu0), $cpuPct)
    if (Test-Path $perfFile) {
        $lines = Get-Content $perfFile -Tail 3
        foreach ($l in $lines) { Write-Output ("  diag: {0}" -f $l) }
    } else { Write-Output '  diag: no perf file (shader diagnostics did not run)' }
    Write-Output ("frame difference over 1.2s: {0}" -f $diff)
    if ($ReducedMotion) {
        $ok = ($diff -lt 0.15)
        Write-Output ("RESULT reduced-motion: {0} (gradient is frozen; CPU {1:N1}%)" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $cpuPct)
    } else {
        $ok = ($diff -gt 0.4) -and ($cpuPct -lt 15.0)
        Write-Output ("RESULT motion: {0} (animated softly; CPU budget < 15% of one core)" -f $(if ($ok) { 'PASS' } else { 'FAIL' }))
    }
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    exit $(if ($ok) { 0 } else { 1 })
}
finally {
    [PerfWin]::SetAnim($origAnim -ne 0); Start-Sleep -Milliseconds 300
    Write-Output ("os animations: {0}" -f [PerfWin]::GetAnim())
}

