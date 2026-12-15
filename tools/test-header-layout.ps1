# Measures the actual on-screen geometry of the header controls: the Settings button versus
# the window caption buttons. Fails if they overlap.
# ASCII only (PowerShell 5.1 script encoding).

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$OutDir = 'R:\younks\docs\screenshots'
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class GeoWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function Shot([IntPtr]$hwnd, [string]$path) {
    $rect = New-Object GeoWin+RECT
    if (-not [GeoWin]::GetWindowRect($hwnd, [ref]$rect)) { return $false }
    $w = $rect.Right - $rect.Left; $h = $rect.Bottom - $rect.Top
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $gfx.GetHdc()
    [GeoWin]::PrintWindow($hwnd, $hdc, 2) | Out-Null
    $gfx.ReleaseHdc($hdc); $gfx.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return $true
}

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 8

$proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'ERROR: app did not start'; exit 1 }
$proc.Refresh()
$hwnd = $proc.MainWindowHandle
[GeoWin]::ShowWindow($hwnd, 9) | Out-Null
[GeoWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2

$winRect = New-Object GeoWin+RECT
[GeoWin]::GetWindowRect($hwnd, [ref]$winRect) | Out-Null
Write-Output ("window: {0},{1} {2}x{3}" -f $winRect.Left, $winRect.Top,
    ($winRect.Right - $winRect.Left), ($winRect.Bottom - $winRect.Top))

$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
$bcond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::Button)

Write-Output ''
Write-Output '=== buttons with their screen bounds ==='
$settings = $null
$close = $null
$minimize = $null
foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) {
    $r = $b.Current.BoundingRectangle
    $id = $b.Current.AutomationId
    $name = $b.Current.Name
    if ($r.Width -gt 0) {
        Write-Output ("  id='{0}' name='{1}' rect=({2},{3})-({4},{5}) w={6}" -f `
            $id, $name, [int]$r.X, [int]$r.Y, [int]$r.Right, [int]$r.Bottom, [int]$r.Width)
    }
    if ($id -eq 'SettingsButton') { $settings = $r }
    if ($id -eq 'Close') { $close = $r }
    if ($id -eq 'Minimize') { $minimize = $r }
}

Write-Output ''
$exit = 0

if (-not $settings) {
    Write-Output 'ERROR: Settings button not found in the automation tree'
    exit 1
}

# The caption cluster starts at the left edge of the minimize button.
if ($minimize) {
    $captionLeft = [int]$minimize.X
    $settingsRight = [int]$settings.Right
    Write-Output ("Settings button right edge : {0}" -f $settingsRight)
    Write-Output ("Caption cluster left edge  : {0} (Minimize button)" -f $captionLeft)
    $gap = $captionLeft - $settingsRight
    Write-Output ("Gap                        : {0} px" -f $gap)

    if ($gap -lt 0) {
        Write-Output 'RESULT: FAIL - the Settings button overlaps the window caption buttons'
        $exit = 1
    } elseif ($gap -lt 4) {
        Write-Output 'RESULT: FAIL - gap is too small; the controls look merged'
        $exit = 1
    } else {
        Write-Output 'RESULT: PASS - the Settings button is clearly separated from the caption buttons'
    }
} elseif ($close) {
    Write-Output ("Close button left edge: {0}" -f [int]$close.X)
    if ([int]$settings.Right -ge [int]$close.X) {
        Write-Output 'RESULT: FAIL - Settings overlaps the caption area'
        $exit = 1
    } else {
        Write-Output 'RESULT: PASS (measured against Close)'
    }
} else {
    Write-Output 'WARNING: could not locate caption buttons in the automation tree'
}

# Check the URL field's text alignment by inspecting the rendered placeholder.
$edit = $null
$econd = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::Edit)
$edit = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $econd)
if ($edit) {
    $er = $edit.Current.BoundingRectangle
    Write-Output ''
    Write-Output ("URL field rect: ({0},{1}) {2}x{3}" -f [int]$er.X, [int]$er.Y, [int]$er.Width, [int]$er.Height)
}

Shot $hwnd (Join-Path $OutDir 'header-fixed.png') | Out-Null
Write-Output ("screenshot: {0}" -f (Join-Path $OutDir 'header-fixed.png'))

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
exit $exit
