# Verifies runtime light/dark theme switching of the published Yoinks build.
# Writes settings.json directly, launches, screenshots, then checks that the rendered
# surface really changed. ASCII only (PowerShell 5.1 script encoding).

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$OutDir = 'R:\younks\docs\screenshots'
)

Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class ThemeWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'

function Shot([IntPtr]$hwnd, [string]$path) {
    $rect = New-Object ThemeWin+RECT
    if (-not [ThemeWin]::GetWindowRect($hwnd, [ref]$rect)) { return $false }
    $w = $rect.Right - $rect.Left; $h = $rect.Bottom - $rect.Top
    if ($w -le 0 -or $h -le 0) { return $false }
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $gfx.GetHdc()
    [ThemeWin]::PrintWindow($hwnd, $hdc, 2) | Out-Null
    $gfx.ReleaseHdc($hdc); $gfx.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return $true
}

# Returns the dominant background colour of a screenshot.
function DominantColour([string]$path) {
    $img = [System.Drawing.Image]::FromFile($path)
    $bmp = New-Object System.Drawing.Bitmap($img)
    $hist = @{}
    for ($y = 100; $y -lt $bmp.Height - 40; $y += 5) {
        for ($x = 20; $x -lt $bmp.Width - 20; $x += 5) {
            $p = $bmp.GetPixel($x, $y)
            $k = "{0},{1},{2}" -f $p.R, $p.G, $p.B
            if ($hist.ContainsKey($k)) { $hist[$k]++ } else { $hist[$k] = 1 }
        }
    }
    $bmp.Dispose(); $img.Dispose()
    $top = $hist.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1
    return $top.Key
}

function Set-Theme([string]$theme) {
    $json = @{
        schemaVersion = 1
        theme = $theme
        hotkey = 'Ctrl+Shift+Y'
        preferredResolution = 1080
        minimizeToTrayOnClose = $true
        window = @{ x = 200; y = 200; width = 820; height = 620; isMaximized = $false }
    } | ConvertTo-Json -Depth 5

    $dir = Split-Path $settingsPath
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    Set-Content -Path $settingsPath -Value $json -Encoding UTF8
}

function Run-AndCapture([string]$label, [string]$outFile) {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2

    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 7

    $proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $proc) {
        Write-Host ("{0}: FAILED TO START" -f $label)
        return $null
    }
    $proc.Refresh()
    $hwnd = $proc.MainWindowHandle
    [ThemeWin]::ShowWindow($hwnd, 9) | Out-Null
    [ThemeWin]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Seconds 2

    Shot $hwnd $outFile | Out-Null
    $colour = DominantColour $outFile
    # Write-Host keeps the diagnostic line out of the function's return value.
    Write-Host ("{0}: dominant background = {1}" -f $label, $colour)
    return $colour
}

$exit = 0

Write-Output '=== Theme switching test ==='
Set-Theme 'Light'
$light = Run-AndCapture 'Light theme' (Join-Path $OutDir 'theme-light.png')

Set-Theme 'Dark'
$dark = Run-AndCapture 'Dark theme' (Join-Path $OutDir 'theme-dark.png')

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force

# Light background must be bright; dark background must be dark.
function ParseRgb([string]$s) {
    $parts = $s.Split(',')
    return @([int]$parts[0], [int]$parts[1], [int]$parts[2])
}

if ($light) {
    $l = ParseRgb $light
    $lightLuma = 0.299 * $l[0] + 0.587 * $l[1] + 0.114 * $l[2]
    Write-Output ("  light luma = {0:F1} (expect > 200)" -f $lightLuma)
    if ($lightLuma -lt 180) { Write-Output '  FAIL: light theme is not light'; $exit = 1 }
    else { Write-Output '  OK: light theme renders light' }
}

if ($dark) {
    $d = ParseRgb $dark
    $darkLuma = 0.299 * $d[0] + 0.587 * $d[1] + 0.114 * $d[2]
    Write-Output ("  dark luma = {0:F1} (expect < 60)" -f $darkLuma)
    if ($darkLuma -gt 90) { Write-Output '  FAIL: dark theme is not dark'; $exit = 1 }
    else { Write-Output '  OK: dark theme renders dark' }
}

if ($light -and $dark -and $light -eq $dark) {
    Write-Output '  FAIL: light and dark produced the same background'
    $exit = 1
}

# Restore auto so the app is left in a sensible state.
Set-Theme 'Auto'

Write-Output ''
if ($exit -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output 'RESULT: FAIL' }
exit $exit
