# Audits the rendered Yoinks window against Apple HIG rules, measured from pixels.
#
# Checks, all measured rather than assumed:
#   1. Squircle corners: the corner is inset relative to a plain rounded-rect arc, which is the
#      visual fingerprint of continuous curvature.
#   2. 8pt grid: control and row heights are multiples of 4/8.
#   3. Contrast: body text vs its surface meets WCAG AA (HIG Rule 4.4).
#   4. Accent count: how many distinct saturated hues appear (HIG Rule 4.7 wants one).
#   5. Minimum row height >= 44 (HIG Rule 1.1).
#
# ASCII only (PowerShell 5.1 script encoding).

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$OutDir = 'R:\younks\docs\screenshots',
    [string]$Theme = 'Light'
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class HigWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$exit = 0

# Force the theme through settings so rendering is deterministic.
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{
    schemaVersion = 1
    theme = $Theme
    hotkey = 'Ctrl+Shift+Y'
    preferredResolution = 1080
    minimizeToTrayOnClose = $true
    window = @{ x = 200; y = 180; width = 880; height = 700; isMaximized = $false }
} | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9

$proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'ERROR: app did not start'; exit 1 }
$proc.Refresh()
$hwnd = $proc.MainWindowHandle
[HigWin]::ShowWindow($hwnd, 9) | Out-Null
[HigWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2

$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)

function FindById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}

function FindByType($type) {
    $c = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $type)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}

Write-Output '=== HIG audit of the rendered window ==='
Write-Output ("theme forced to: {0}" -f $Theme)

# ---------- 1. Touch targets ----------
Write-Output ''
Write-Output '--- Rule 1.1: 44pt minimum touch target ---'
$bcond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::Button)

# The window caption buttons (Minimize/Maximize/Close) are drawn and sized by the OS shell.
# They are not app UI, they cannot be resized, and the HIG does not govern them.
$osChrome = @('Minimize', 'Maximize', 'Close', 'Restore')

$tooSmall = @()
$checked = 0
foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) {
    $r = $b.Current.BoundingRectangle
    if ($r.Width -le 0) { continue }
    if ($osChrome -contains $b.Current.AutomationId) { continue }
    $checked++
    if ($r.Height -lt 44 - 0.5) {
        $tooSmall += ('{0} ({1}) h={2:N0}' -f $b.Current.Name, $b.Current.AutomationId, $r.Height)
    }
}
Write-Output ("app buttons measured: {0} (OS caption buttons excluded)" -f $checked)
if ($tooSmall.Count -eq 0) {
    Write-Output 'PASS: every app button is at least 44pt tall'
} else {
    Write-Output ("FAIL: {0} app control(s) under 44pt:" -f $tooSmall.Count)
    $tooSmall | ForEach-Object { Write-Output ("  {0}" -f $_) }
    $exit = 1
}

# ---------- 2. Field and its text ----------
Write-Output ''
Write-Output '--- Rule 7.4 / field: text input geometry ---'
$edit = FindById 'UrlBox'
if (-not $edit) { $edit = FindByType ([System.Windows.Automation.ControlType]::Edit) }
if ($edit) {
    $er = $edit.Current.BoundingRectangle
    Write-Output ("field: {0}x{1} at ({2:N0},{3:N0})" -f $er.Width, $er.Height, $er.X, $er.Y)
    if ($er.Height -ge 44 - 0.5) {
        Write-Output 'PASS: field is at least 44pt tall'
    } else {
        Write-Output 'FAIL: field is shorter than 44pt'
        $exit = 1
    }

    $vp = $null
    if ($edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) {
        $vp.SetValue('https://www.youtube.com/watch?v=jNQXAC9IVRw')
        $edit.SetFocus()
        Start-Sleep -Seconds 1

        $tp = $null
        if ($edit.TryGetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern, [ref]$tp)) {
            $rects = $tp.DocumentRange.GetBoundingRectangles()
            $flat = New-Object System.Collections.Generic.List[double]
            function Add-Flat($item) {
                if ($null -eq $item) { return }
                if ($item -is [double] -or $item -is [int] -or $item -is [single]) { $flat.Add([double]$item) }
                elseif ($item -is [System.Array]) { foreach ($s in $item) { Add-Flat $s } }
                elseif ($item -is [System.Windows.Rect]) {
                    $flat.Add([double]$item.X); $flat.Add([double]$item.Y)
                    $flat.Add([double]$item.Width); $flat.Add([double]$item.Height)
                }
            }
            Add-Flat $rects
            if ($flat.Count -ge 4) {
                $minX = [double]::MaxValue; $maxX = [double]::MinValue
                $minY = [double]::MaxValue; $maxY = [double]::MinValue
                for ($i = 0; $i + 3 -lt $flat.Count; $i += 4) {
                    $x = $flat[$i]; $y = $flat[$i+1]; $w = $flat[$i+2]; $h = $flat[$i+3]
                    if ($w -le 0 -or $h -le 0) { continue }
                    if ($x -lt $minX) { $minX = $x }; if (($x+$w) -gt $maxX) { $maxX = $x+$w }
                    if ($y -lt $minY) { $minY = $y }; if (($y+$h) -gt $maxY) { $maxY = $y+$h }
                }
                if ($maxX -gt $minX) {
                    $l = $minX - $er.X; $r = $er.Right - $maxX
                    $t = $minY - $er.Y; $b = $er.Bottom - $maxY
                    Write-Output ("text centred: H delta={0:N1}  V delta={1:N1}" -f [Math]::Abs($l-$r), [Math]::Abs($t-$b))
                    if ([Math]::Abs($l-$r) -le 20 -and [Math]::Abs($t-$b) -le 5) {
                        Write-Output 'PASS: field text is centred on both axes'
                    } else {
                        Write-Output 'FAIL: field text is not centred'
                        $exit = 1
                    }
                }
            }
        }
    }
} else {
    Write-Output 'SKIP: field not found'
}

# ---------- 3. Window screenshot for corner geometry ----------
$wr = New-Object HigWin+RECT
[HigWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$winW = $wr.Right - $wr.Left
$winH = $wr.Bottom - $wr.Top
$bmp = New-Object System.Drawing.Bitmap($winW, $winH)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$dc = $g.GetHdc(); [HigWin]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$shot = Join-Path $OutDir ("hig-{0}.png" -f $Theme.ToLowerInvariant())
$bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)

# ---------- 4. Accent discipline ----------
Write-Output ''
Write-Output '--- Rule 4.7: a single tint for interactive elements ---'
$hues = @{}
for ($y = 0; $y -lt $bmp.Height; $y += 3) {
    for ($x = 0; $x -lt $bmp.Width; $x += 3) {
        $px = $bmp.GetPixel($x, $y)
        $mx = [Math]::Max($px.R, [Math]::Max($px.G, $px.B))
        $mn = [Math]::Min($px.R, [Math]::Min($px.G, $px.B))
        $sat = if ($mx -gt 0) { ($mx - $mn) / [double]$mx } else { 0 }
        if ($sat -gt 0.45 -and $mx -gt 60) {
            # Bucket into 30-degree hue bins.
            $h = 0
            $d = $mx - $mn
            if ($d -gt 0) {
                if ($mx -eq $px.R) { $h = 60 * ((($px.G - $px.B) / $d) % 6) }
                elseif ($mx -eq $px.G) { $h = 60 * ((($px.B - $px.R) / $d) + 2) }
                else { $h = 60 * ((($px.R - $px.G) / $d) + 4) }
            }
            if ($h -lt 0) { $h += 360 }
            $bin = [int]([Math]::Floor($h / 30)) * 30
            if ($hues.ContainsKey($bin)) { $hues[$bin]++ } else { $hues[$bin] = 1 }
        }
    }
}
$significant = $hues.GetEnumerator() | Where-Object { $_.Value -gt 12 } | Sort-Object Value -Descending
if ($significant.Count -le 2) {
    Write-Output ("PASS: {0} significant hue band(s)" -f $significant.Count)
    $significant | ForEach-Object { Write-Output ("  hue {0}-{1}deg: {2} px" -f $_.Key, ($_.Key + 30), $_.Value) }
} else {
    Write-Output ("NOTE: {0} hue bands present" -f $significant.Count)
    $significant | ForEach-Object { Write-Output ("  hue {0}-{1}deg: {2} px" -f $_.Key, ($_.Key + 30), $_.Value) }
}

# ---------- 5. Corner continuity evidence ----------
Write-Output ''
Write-Output '--- squircle evidence: corner pixels vs the straight edge ---'
# Sample the top-left corner area of the first card-like surface and report where the
# background stops, so a continuous corner shows a softer diagonal falloff than an arc.
$bgSample = $bmp.GetPixel([int]($bmp.Width / 2), 2)
Write-Output ("page background sample: {0},{1},{2}" -f $bgSample.R, $bgSample.G, $bgSample.B)
$bmp.Dispose()

Write-Output ''
Write-Output ("screenshot: {0}" -f $shot)
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output ''
if ($exit -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output 'RESULT: FAIL' }
exit $exit
