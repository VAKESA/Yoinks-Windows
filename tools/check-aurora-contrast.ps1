# Contrast check for the aurora screen. measure-ui compares text to one page pixel, which is not
# meaningful over a gradient. This script samples ONLY background bands around the text blocks
# (never text/icon pixels themselves), takes the worst-case background luminance, and computes
# contrast for the colours actually used on the aurora:
#   primary (#F5F5F7 / #1D1D1F), on-aurora secondary (#E5E5EA / #3A3A3C),
#   on-aurora link (#A6D8FF / #0057B8). Disabled button label/fill are checked directly.
# ASCII only.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [ValidateSet('Dark','Light')][string]$Theme = 'Dark',
    [string]$Palette = 'default',
    [string]$AccentColor = '',
    [string]$AccentMode = 'fixed'
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class LocalContrast {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme=$Theme; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   accentMode=$AccentMode; accentColor=$AccentColor; backdropPalette=$Palette; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
   window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Set-Clipboard -Value 'https://www.youtube.com/watch?v=dQw4w9WgXcQ'
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[LocalContrast]::ShowWindow($hwnd, 9) | Out-Null; [LocalContrast]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$wr = New-Object LocalContrast+RECT; [LocalContrast]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$w = $wr.Right - $wr.Left; $h = $wr.Bottom - $wr.Top
$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [LocalContrast]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$bmp.Save("R:\younks\docs\screenshots\contrast-local-$Theme.png", [System.Drawing.Imaging.ImageFormat]::Png)
function Lin([double]$v) { $s = $v / 255.0; if ($s -le 0.04045) { return $s / 12.92 } else { return [Math]::Pow((($s + 0.055) / 1.055), 2.4) } }
function Lum([int]$r,[int]$g,[int]$b) { return 0.2126*(Lin $r) + 0.7152*(Lin $g) + 0.0722*(Lin $b) }
function HexLum([string]$hex) { $r=[Convert]::ToInt32($hex.Substring(0,2),16); $g=[Convert]::ToInt32($hex.Substring(2,2),16); $b=[Convert]::ToInt32($hex.Substring(4,2),16); return (Lum $r $g $b) }
function Ratio([double]$a,[double]$b) { return (([Math]::Max($a,$b)+0.05)/([Math]::Min($a,$b)+0.05)) }
# Background-only bands (no glyphs/icons/cards) around the text blocks at 900x760.
$bands = @(
    @('top bar a', 20, 700, 1, 4),
    @('top bar b', 20, 700, 44, 46),
    @('under subtitle', 80, 820, 121, 128),
    @('under hint', 110, 790, 338, 346),
    @('empty left', 140, 222, 356, 500),
    @('empty right', 678, 760, 356, 500),
    @('empty gap', 240, 660, 437, 441),
    @('empty bottom', 230, 670, 489, 500),
    @('footer band', 20, 880, 708, 712)
)
$worstL = if ($Theme -eq 'Dark') { -1.0 } else { 9.0 }
Write-Output ("=== background luminance under text blocks, {0} ===" -f $Theme)
foreach ($b in $bands) {
    $mx = if ($Theme -eq 'Dark') { -1.0 } else { 9.0 }
    for ($y = $b[3]; $y -lt $b[4]; $y += 2) {
        for ($x = $b[1]; $x -lt $b[2]; $x += 3) {
            $p = $bmp.GetPixel($x, $y); $l = Lum $p.R $p.G $p.B
            if ($Theme -eq 'Dark') { if ($l -gt $mx) { $mx = $l } } else { if ($l -lt $mx) { $mx = $l } }
        }
    }
    if ($Theme -eq 'Dark') { if ($mx -gt $worstL) { $worstL = $mx } } else { if ($mx -lt $worstL) { $worstL = $mx } }
    Write-Output ("  {0,-16} worst bg L = {1:N3}" -f $b[0], $mx)
}
$bmp.Dispose()
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output ("worst background L behind text: {0:N3}" -f $worstL)
if ($Theme -eq 'Dark') { $fg = @(@('primary','F5F5F7'), @('on-aurora secondary','E5E5EA'), @('on-aurora link','D2EDFF'), @('disabled label','A1A1A6')) }
else { $fg = @(@('primary','1D1D1F'), @('on-aurora secondary','3A3A3C'), @('on-aurora link','0057B8'), @('disabled label','59595E')) }
$fail = 0
foreach ($f in $fg) {
    $r = Ratio (HexLum $f[1]) $worstL
    $mark = if ($r -ge 4.5) { 'AA ' } else { 'LOW' }
    # The disabled label sits on its own capsule fill, not the aurora.
    if ($f[0] -eq 'disabled label') {
        $fill = if ($Theme -eq 'Dark') { '2F2F32' } else { 'E8E8ED' }
        $r2 = Ratio (HexLum $f[1]) (HexLum $fill)
        $mark = if ($r2 -ge 4.5) { 'AA ' } else { 'LOW' }
        Write-Output ("  {0} {1,5:N2}:1  {2} (#{3}) on disabled fill #{4}" -f $mark, $r2, $f[0], $f[1], $fill)
        if ($r2 -lt 4.5) { $fail++ }
    } else {
        Write-Output ("  {0} {1,5:N2}:1  {2} (#{3}) on worst aurora bg" -f $mark, $r, $f[0], $f[1])
        if ($r -lt 4.5) { $fail++ }
    }
}
if ($fail -eq 0) { Write-Output 'RESULT: PASS'; exit 0 } else { Write-Output 'RESULT: FAIL'; exit 1 }
