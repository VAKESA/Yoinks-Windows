# Measures the UI review findings against the CURRENT build, by index rather than by localised
# text, so the script parses under Windows PowerShell 5.1 (which mangles non-ASCII literals).
#
# Every number below is read from the live window: automation geometry, or pixels from a
# PrintWindow capture. Nothing is estimated.
#
# Usage:
#   tools\measure-ui.ps1 -Theme Dark  -Width 900  -Tag before
#   tools\measure-ui.ps1 -Theme Light -Width 700  -Tag after-narrow
#   tools\measure-ui.ps1 -Theme Dark  -Width 1300 -Tag after-wide

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$OutDir = 'R:\younks\docs\screenshots',
    [string]$Theme = 'Dark',
    [int]$Width = 900,
    [int]$Height = 760,
    [string]$Tag = 'measure',
    [string]$ClipboardUrl = 'https://github.com/torvalds/linux'
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class MeasWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# ---------- deterministic state ----------
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{
    schemaVersion = 1; theme = $Theme; hotkey = 'Ctrl+Shift+Y'; preferredResolution = 1080
    minimizeToTrayOnClose = $true
    window = @{ x = 100; y = 80; width = $Width; height = $Height; isMaximized = $false }
} | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Set-Clipboard -Value $ClipboardUrl
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9

$proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'ERROR: app did not start'; exit 1 }
$proc.Refresh()
$hwnd = $proc.MainWindowHandle
[MeasWin]::ShowWindow($hwnd, 9) | Out-Null
[MeasWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 3

$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)

function FindById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}

# ---------- capture ----------
$wr = New-Object MeasWin+RECT
[MeasWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$winW = $wr.Right - $wr.Left
$winH = $wr.Bottom - $wr.Top
$bmp = New-Object System.Drawing.Bitmap($winW, $winH)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$dc = $g.GetHdc(); [MeasWin]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$shot = Join-Path $OutDir ("ui-{0}-{1}-{2}.png" -f $Theme.ToLowerInvariant(), $Width, $Tag)
$bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)

Write-Output ("=== {0} theme, window {1}x{2} ===" -f $Theme, $winW, $winH)
Write-Output ("screenshot: {0}" -f $shot)

function Rel($r) {
    [pscustomobject]@{
        X = [Math]::Round($r.X - $wr.Left); Y = [Math]::Round($r.Y - $wr.Top)
        W = [Math]::Round($r.Width); H = [Math]::Round($r.Height)
        Right = [Math]::Round($r.Right - $wr.Left); Bottom = [Math]::Round($r.Bottom - $wr.Top)
    }
}

function Lin([double]$c) {
    $c = $c / 255.0
    if ($c -le 0.03928) { return $c / 12.92 }
    return [Math]::Pow((($c + 0.055) / 1.055), 2.4)
}
function Luminance($p) { return 0.2126 * (Lin $p.R) + 0.7152 * (Lin $p.G) + 0.0722 * (Lin $p.B) }
function Contrast($fg, $bg) {
    $l1 = Luminance $fg; $l2 = Luminance $bg
    $hi = [Math]::Max($l1, $l2); $lo = [Math]::Min($l1, $l2)
    return ($hi + 0.05) / ($lo + 0.05)
}

# ---------- collect all text elements, ordered top to bottom ----------
$tcond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::Text)
$texts = @()
foreach ($t in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tcond)) {
    $n = $t.Current.Name
    if (-not $n) { continue }
    $r = Rel $t.Current.BoundingRectangle
    if ($r.W -le 0) { continue }
    $texts += [pscustomobject]@{ Text = $n; X = $r.X; Y = $r.Y; W = $r.W; H = $r.H }
}
$texts = @($texts | Sort-Object Y)

Write-Output ''
Write-Output '--- text elements (top to bottom) ---'
$i = 0
foreach ($t in $texts) {
    $label = if ($t.Text.Length -gt 56) { $t.Text.Substring(0, 56) + '...' } else { $t.Text }
    Write-Output ("  [{0}] x={1,4} y={2,4} w={3,4} h={4,3}  '{5}'" -f $i, $t.X, $t.Y, $t.W, $t.H, $label)
    $i++
}

# ---------- collect buttons ----------
$bcond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::Button)
$buttons = @()
foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) {
    $id = $b.Current.AutomationId
    if ($id -in @('Minimize', 'Maximize', 'Close')) { continue }
    $r = Rel $b.Current.BoundingRectangle
    if ($r.W -le 0) { continue }
    $buttons += [pscustomobject]@{
        Id = $id; Name = $b.Current.Name; Enabled = $b.Current.IsEnabled
        X = $r.X; Y = $r.Y; W = $r.W; H = $r.H; Right = $r.Right; Bottom = $r.Bottom
    }
}

Write-Output ''
Write-Output '--- buttons ---'
foreach ($b in $buttons) {
    Write-Output ("  id='{0}' x={1,4} y={2,4} w={3,4} h={4,3} right={5,4} enabled={6,-5} '{7}'" -f
        $b.Id, $b.X, $b.Y, $b.W, $b.H, $b.Right, $b.Enabled, $b.Name)
}

# ---------- findings ----------
Write-Output ''
Write-Output '=== FINDINGS ==='

# 1. duplicate product name
$dupCount = @($texts | Where-Object { $_.Text -eq 'Yoinks' }).Count
Write-Output ("[1] labels reading 'Yoinks' (expect 1 after fix): {0}" -f $dupCount)

# 2. clipboard icon: read the glyph from source instead; report the notice's icon box width
$sug = $texts | Where-Object { $_.W -gt 200 -and $_.Y -gt 250 -and $_.Y -lt 420 } | Select-Object -First 1
if ($sug) { Write-Output ("[2] clipboard notice text at y={0}" -f $sug.Y) } else { Write-Output '[2] clipboard notice not detected' }

# 3/4. primary action weight and disabled appearance
$yoyo = $buttons | Where-Object { $_.Id -eq 'YoinkButton' } | Select-Object -First 1
$field = $buttons | Where-Object { $_.Id -eq 'UrlBox' } | Select-Object -First 1
$urlBox = FindById 'UrlBox'
if ($yoyo) {
    $fill = $bmp.GetPixel([int]($yoyo.X + $yoyo.W / 2), [int]($yoyo.Y + $yoyo.H / 2))
    Write-Output ("[3] primary button: enabled={0} fill={1},{2},{3} size={4}x{5}" -f
        $yoyo.Enabled, $fill.R, $fill.G, $fill.B, $yoyo.W, $yoyo.H)
}
if ($urlBox) {
    $rf = Rel $urlBox.Current.BoundingRectangle
    $f = $bmp.GetPixel([int]($rf.X + 6), [int]($rf.Y + $rf.H / 2))
    Write-Output ("[3] field fill   : {0},{1},{2} size={3}x{4}" -f $f.R, $f.G, $f.B, $rf.W, $rf.H)
    if ($yoyo) {
        $b2 = $bmp.GetPixel([int]($yoyo.X + $yoyo.W / 2), [int]($yoyo.Y + $yoyo.H / 2))
        $d = [Math]::Abs($f.R - $b2.R) + [Math]::Abs($f.G - $b2.G) + [Math]::Abs($f.B - $b2.B)
        Write-Output ("[3] sum|dRGB| field vs action = {0} (0-12 means the same grey)" -f $d)
    }
}

# 5. card weight: sample just inside each card's left edge
if ($urlBox) {
    $rf = Rel $urlBox.Current.BoundingRectangle
    $linkCard = $bmp.GetPixel([Math]::Max(0, [int]($rf.X - 12)), [int]($rf.Y + $rf.H / 2))
    Write-Output ("[5] link card surface      : {0},{1},{2}" -f $linkCard.R, $linkCard.G, $linkCard.B)
}
if ($sug) {
    $sugCard = $bmp.GetPixel([Math]::Max(0, [int]($sug.X - 26)), [int]($sug.Y + 6))
    Write-Output ("[5] suggestion card surface: {0},{1},{2}" -f $sugCard.R, $sugCard.G, $sugCard.B)
}

# 6. empty area share
$empty = $texts | Where-Object { $_.Y -gt 400 } | Select-Object -First 1
if ($empty) {
    $below = $winH - ($empty.Y + $empty.H)
    Write-Output ("[6] empty text at y={0}; free space below = {1}px ({2:P0} of window)" -f
        $empty.Y, $below, ($below / $winH))
}

# 7. nested frame: does the paste button overlap the field?
$paste = $buttons | Where-Object { $_.Id -eq 'PasteButton' } | Select-Object -First 1
if ($paste -and $urlBox) {
    $rf = Rel $urlBox.Current.BoundingRectangle
    $inside = ($paste.Right -le $rf.Right) -and ($paste.X -ge $rf.X)
    Write-Output ("[7] paste button inside field bounds: {0} (field {1}..{2}, button {3}..{4})" -f
        $inside, $rf.X, $rf.Right, $paste.X, $paste.Right)
}

# 8. vertical gap scale
Write-Output '[8] vertical gaps:'
$gaps = @()
if ($texts.Count -ge 3 -and $urlBox) {
    $rf = Rel $urlBox.Current.BoundingRectangle
    $label = $texts | Where-Object { $_.Y -lt $rf.Y - 4 } | Sort-Object Y -Descending | Select-Object -First 1
    if ($label) { $gaps += [pscustomobject]@{ Name = 'label->field'; Gap = $rf.Y - ($label.Y + $label.H) } }
}
if ($urlBox -and $yoyo) {
    $rf = Rel $urlBox.Current.BoundingRectangle
    $gaps += [pscustomobject]@{ Name = 'field->action'; Gap = $yoyo.Y - $rf.Bottom }
}
if ($yoyo -and $sug) {
    $gaps += [pscustomobject]@{ Name = 'action->suggestion'; Gap = $sug.Y - $yoyo.Bottom }
}
if ($sug -and $empty) {
    $gaps += [pscustomobject]@{ Name = 'suggestion->empty'; Gap = $empty.Y - ($sug.Y + $sug.H) }
}
foreach ($x in $gaps) { Write-Output ("    {0,-22} {1,5}px" -f $x.Name, $x.Gap) }
$distinct = @($gaps | ForEach-Object { $_.Gap } | Sort-Object -Unique)
Write-Output ("    distinct values: {0} -> {1}" -f $distinct.Count, ($distinct -join ', '))

# 9. right edges
$rights = @($buttons | ForEach-Object { $_.Right } | Sort-Object -Unique)
Write-Output ("[9] distinct right edges across buttons: {0} -> {1}" -f $rights.Count, ($rights -join ', '))

# 11. contrast
Write-Output '[11] contrast against the page background:'
# The page background is sampled in the left page margin, which is always page-coloured and
# never covered by a card. Sampling near the window border would hit the frame instead.
$pageBg = $bmp.GetPixel(8, [int]($winH / 2))
Write-Output ("    page bg = {0},{1},{2}" -f $pageBg.R, $pageBg.G, $pageBg.B)

function GlyphContrast($box, $bg) {
    $best = $null; $bestC = -1.0
    $x0 = [Math]::Max(0, [int]$box.X); $y0 = [Math]::Max(0, [int]$box.Y)
    $x1 = [Math]::Min($winW - 1, [int]($box.X + $box.W)); $y1 = [Math]::Min($winH - 1, [int]($box.Y + $box.H))
    for ($y = $y0; $y -le $y1; $y++) {
        for ($x = $x0; $x -le $x1; $x++) {
            $p = $bmp.GetPixel($x, $y)
            $c = Contrast $p $bg
            if ($c -gt $bestC) { $bestC = $c; $best = $p }
        }
    }
    return $bestC
}

foreach ($t in $texts) {
    if ($t.Text -eq 'Yoinks') { continue }
    $c = GlyphContrast $t $pageBg
    $tag = if ($c -ge 4.5) { 'AA' } elseif ($c -ge 3.0) { 'AA-large-only' } else { 'FAIL' }
    $label = if ($t.Text.Length -gt 44) { $t.Text.Substring(0, 44) + '...' } else { $t.Text }
    Write-Output ("    {0,5:N2}:1 {1,-16} '{2}'" -f $c, $tag, $label)
}

# 13. clickable sizes
Write-Output '[13] clickable sizes (min 32x32):'
foreach ($b in $buttons) {
    $ok = ($b.W -ge 32) -and ($b.H -ge 32)
    Write-Output ("    {0,-14} {1,4}x{2,3}  {3}" -f $(if ($b.Id) { $b.Id } else { 'notice-link' }), $b.W, $b.H, $(if ($ok) { 'OK' } else { 'TOO SMALL' }))
}

$bmp.Dispose()
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output ''
Write-Output 'done'
