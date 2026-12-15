# Verifies the "Жидкое стекло" backdrop with a real screen capture (PrintWindow cannot capture
# DWM blur). A brightly striped magenta/yellow test window is placed *under* Yoinks; in glass mode
# the desktop around the window content must show blurred colours of that background, whereas in
# ambient mode the same pixels are the opaque dark gradient.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Drawing;
public class GlassProbe {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    window=@{ x=420; y=140; width=900; height=760; isMaximized=$false } }
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1

# --- bright striped background window (topmost false) covering the screen centre ---
$bg = New-Object System.Windows.Forms.Form
$bg.Text = 'GlassTestBackground'
$bg.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::None
$bg.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$bg.Bounds = New-Object System.Drawing.Rectangle(0, 0, 2560, 1440)
$bg.BackColor = [System.Drawing.Color]::FromArgb(255, 255, 40, 160)
$bg.add_Paint({
    param($s, $e)
    $g = $e.Graphics
    $b1 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 40, 160))
    $b2 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 230, 30))
    $b3 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 30, 220, 255))
    for ($i = 0; $i -lt 24; $i++) {
        $x = $i * 110
        $br = if ($i % 3 -eq 0) { $b1 } elseif ($i % 3 -eq 1) { $b2 } else { $b3 }
        $g.FillRectangle($br, $x, 0, 60, 1440)
    }
    $b1.Dispose(); $b2.Dispose(); $b3.Dispose()
})
$bg.Show()
[System.Windows.Forms.Application]::DoEvents()
Start-Sleep -Milliseconds 600

function Capture-Yoinks([string]$style, [string]$tag) {
    $s = $base.Clone(); $s.backdropStyle = $style; Write-Settings $s
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $h = $p.MainWindowHandle
    [GlassProbe]::ShowWindow($h, 9) | Out-Null; [GlassProbe]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    $wr = New-Object GlassProbe+RECT; [GlassProbe]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right - $wr.Left), ($wr.Bottom - $wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($wr.Left, $wr.Top, 0, 0, $bmp.Size)
    $g.Dispose()
    $path = "R:\younks\docs\screenshots\glass-$tag.png"
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    # sample the left strip of the window, away from the central column/cards (page-level backdrop)
    $sumR=0;$sumG=0;$sumB=0;$n=0
    for ($y = 420; $y -lt 690; $y += 6) { for ($x = 12; $x -lt 70; $x += 4) { $q = $bmp.GetPixel($x, $y); $sumR += $q.R; $sumG += $q.G; $sumB += $q.B; $n++ } }
    $mean = @([Math]::Round($sumR/$n,1), [Math]::Round($sumG/$n,1), [Math]::Round($sumB/$n,1))
    $bmp.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    return $mean
}

try {
    $ambient = Capture-Yoinks 'ambient' 'ambient'
    $glass = Capture-Yoinks 'glass' 'glass'
    Write-Output ("ambient edge mean RGB: {0}" -f ($ambient -join ','))
    Write-Output ("glass   edge mean RGB: {0}" -f ($glass -join ','))
    # Glass must pick up the bright magenta/yellow/cyan background: much brighter and more saturated.
    $ambSat = [Math]::Max([Math]::Abs($ambient[0]-$ambient[1]), [Math]::Abs($ambient[0]-$ambient[2]))
    $glSat = [Math]::Max([Math]::Abs($glass[0]-$glass[1]), [Math]::Abs($glass[0]-$glass[2]))
    $glLum = $glass[0] + $glass[1] + $glass[2]
    $amLum = $ambient[0] + $ambient[1] + $ambient[2]
    Write-Output ("ambient saturation={0} lum={1}; glass saturation={2} lum={3}" -f $ambSat, $amLum, $glSat, $glLum)
    if ($glLum -gt ($amLum + 60) -and $glSat -gt 18) {
        Write-Output 'RESULT: PASS - glass shows the blurred, tinted colours of the window underneath'
    } else {
        Write-Output 'RESULT: FAIL - glass does not appear to sample the background (or the desktop behind is dark)'
    }
}
finally {
    try { $bg.Close(); $bg.Dispose() } catch { }
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Settings $base
}
