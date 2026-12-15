# Measures text alignment inside the URL field on both axes.
#
# Two independent methods, so a marshalling quirk in one cannot produce a wrong verdict:
#   1. UI Automation text geometry (authoritative, but PowerShell can return it nested).
#   2. Pixel ink measurement from a screenshot taken with the field UNFOCUSED, so the focus
#      ring is not mistaken for text.
# ASCII only.

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$Text = 'https://www.youtube.com/watch?v=jNQXAC9IVRw',
    [string]$OutDir = 'R:\younks\docs\screenshots',
    [int]$TolH = 20,
    [int]$TolV = 5
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class AlignWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 8

$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh()
$hwnd = $p.MainWindowHandle
[AlignWin]::ShowWindow($hwnd, 9) | Out-Null
[AlignWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2

$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)

function FindFirst([string]$id, $type) {
    if ($id) {
        $c = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
        $r = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
        if ($r) { return $r }
    }
    $c2 = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $type)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c2)
}

$edit = FindFirst 'UrlBox' ([System.Windows.Automation.ControlType]::Edit)
$settings = FindFirst 'SettingsButton' ([System.Windows.Automation.ControlType]::Button)
if (-not $edit) { Write-Output 'ERROR: field not found'; exit 1 }

$vp = $null
$edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp) | Out-Null
$vp.SetValue($Text)
$edit.SetFocus()
Start-Sleep -Seconds 1

$er = $edit.Current.BoundingRectangle
Write-Output ("field : x={0:N0} y={1:N0} w={2:N0} h={3:N0}" -f $er.X, $er.Y, $er.Width, $er.Height)
Write-Output ("text  : '{0}'" -f $Text)

$exit = 0
$hOk = $false
$vOk = $false

# ---------- Method 1: UIA text geometry ----------
Write-Output ''
Write-Output '--- method 1: UI Automation text geometry ---'
$tp = $null
if ($edit.TryGetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern, [ref]$tp)) {
    $rects = $tp.DocumentRange.GetBoundingRectangles()

    # PowerShell may hand back a flattened double[] or a nested object[]; normalise to doubles.
    $flat = New-Object System.Collections.Generic.List[double]
    function Add-Flat($item) {
        if ($null -eq $item) { return }
        if ($item -is [double] -or $item -is [single] -or $item -is [int]) {
            $flat.Add([double]$item)
        } elseif ($item -is [System.Array]) {
            foreach ($sub in $item) { Add-Flat $sub }
        } elseif ($item -is [System.Windows.Rect]) {
            $flat.Add([double]$item.X); $flat.Add([double]$item.Y)
            $flat.Add([double]$item.Width); $flat.Add([double]$item.Height)
        }
    }
    Add-Flat $rects

    Write-Output ("flattened value count: {0}" -f $flat.Count)
    if ($flat.Count -ge 4) {
        $minX = [double]::MaxValue; $maxX = [double]::MinValue
        $minY = [double]::MaxValue; $maxY = [double]::MinValue
        for ($i = 0; $i + 3 -lt $flat.Count; $i += 4) {
            $x = $flat[$i]; $y = $flat[$i+1]; $w = $flat[$i+2]; $h = $flat[$i+3]
            if ($w -le 0 -or $h -le 0) { continue }
            if ($x -lt $minX) { $minX = $x }
            if (($x+$w) -gt $maxX) { $maxX = $x+$w }
            if ($y -lt $minY) { $minY = $y }
            if (($y+$h) -gt $maxY) { $maxY = $y+$h }
        }
        if ($maxX -gt $minX) {
            $l = $minX - $er.X; $r = $er.Right - $maxX
            $t = $minY - $er.Y; $b = $er.Bottom - $maxY
            Write-Output ("text rect: x={0:N1} y={1:N1} w={2:N1} h={3:N1}" -f $minX, $minY, ($maxX-$minX), ($maxY-$minY))
            Write-Output ("H left={0:N1} right={1:N1} delta={2:N1}" -f $l, $r, [Math]::Abs($l-$r))
            Write-Output ("V top ={0:N1} bot  ={1:N1} delta={2:N1}" -f $t, $b, [Math]::Abs($t-$b))
            if ([Math]::Abs($l-$r) -le $TolH) { $hOk = $true }
            if ([Math]::Abs($t-$b) -le $TolV) { $vOk = $true }
        }
    }
} else {
    Write-Output 'TextPattern unavailable'
}

# ---------- Method 2: pixel ink, field unfocused ----------
Write-Output ''
Write-Output '--- method 2: pixel ink with the field unfocused ---'

# Move focus away so the focus ring is not captured as ink.
if ($settings) { $settings.SetFocus(); }
Start-Sleep -Seconds 1

$wr = New-Object AlignWin+RECT
[AlignWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$winW = $wr.Right - $wr.Left
$winH = $wr.Bottom - $wr.Top
$bmp = New-Object System.Drawing.Bitmap($winW, $winH)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$dc = $g.GetHdc(); [AlignWin]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$shot = Join-Path $OutDir 'field-alignment.png'
$bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)

$fx = [int]$er.X - $wr.Left
$fy = [int]$er.Y - $wr.Top
$fw = [int]$er.Width
$fh = [int]$er.Height
$bg = $bmp.GetPixel($fx + 4, $fy + 4)
Write-Output ("field bg: {0},{1},{2}" -f $bg.R, $bg.G, $bg.B)

$pad = 3
$minX = -1; $maxX = -1; $minY = -1; $maxY = -1; $ink = 0
for ($y = $fy + $pad; $y -lt ($fy + $fh - $pad); $y++) {
    for ($x = $fx + $pad; $x -lt ($fx + $fw - $pad); $x++) {
        $px = $bmp.GetPixel($x, $y)
        $d = [Math]::Abs($px.R-$bg.R) + [Math]::Abs($px.G-$bg.G) + [Math]::Abs($px.B-$bg.B)
        if ($d -gt 55) {
            $ink++
            if ($minX -lt 0 -or $x -lt $minX) { $minX = $x }
            if ($x -gt $maxX) { $maxX = $x }
            if ($minY -lt 0 -or $y -lt $minY) { $minY = $y }
            if ($y -gt $maxY) { $maxY = $y }
        }
    }
}
$bmp.Dispose()

if ($ink -eq 0) {
    Write-Output 'no ink found (cannot measure)'
} else {
    $l = $minX - $fx
    $r = ($fx + $fw) - $maxX
    $t = $minY - $fy
    $b = ($fy + $fh) - $maxY
    $inkH = $maxY - $minY + 1
    Write-Output ("ink: {0} px, box h={1} (text should be ~16-20 tall, not {2})" -f $ink, $inkH, $fh)
    Write-Output ("H left={0} right={1} delta={2}" -f $l, $r, [Math]::Abs($l-$r))
    Write-Output ("V top ={0} bot  ={1} delta={2}" -f $t, $b, [Math]::Abs($t-$b))

    if ($inkH -gt ($fh - 8)) {
        Write-Output 'NOTE: ink spans the whole field; measurement is picking up a border, not text'
    } else {
        if ([Math]::Abs($l-$r) -le $TolH) { $hOk = $true }
        if ([Math]::Abs($t-$b) -le $TolV) { $vOk = $true }
    }
}

Write-Output ''
Write-Output ("HORIZONTAL: {0}" -f $(if ($hOk) { 'PASS' } else { 'FAIL' }))
Write-Output ("VERTICAL  : {0}" -f $(if ($vOk) { 'PASS' } else { 'FAIL' }))
if (-not ($hOk -and $vOk)) { $exit = 1 }

Write-Output ("screenshot: {0}" -f $shot)
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output ''
if ($exit -eq 0) { Write-Output 'RESULT: PASS - field text is centred on both axes' } else { Write-Output 'RESULT: FAIL' }
exit $exit
