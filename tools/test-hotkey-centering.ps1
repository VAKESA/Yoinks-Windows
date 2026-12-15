# Measures vertical centering of the hotkey text inside its field (Settings dialog).
# ASCII only.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [ValidateSet('Dark','Light')][string]$Theme = 'Light'
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class HotkeyCentering {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme=$Theme; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[HotkeyCentering]::ShowWindow($hwnd, 9) | Out-Null; [HotkeyCentering]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
function ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
(ById 'SettingsButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Start-Sleep -Seconds 3
# The hotkey row is lower in the scrollable settings column: scroll it into view first.
$all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
foreach ($e in $all) {
    $sp = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern, [ref]$sp) -and $sp.Current.VerticallyScrollable) {
        $sp.SetScrollPercent(-1, 100)
        Start-Sleep -Milliseconds 700
        break
    }
}
$wr = New-Object HotkeyCentering+RECT; [HotkeyCentering]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
$g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [HotkeyCentering]::PrintWindow($hwnd,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$bmp.Save("R:\younks\docs\screenshots\settings-hotkey-$Theme.png", [System.Drawing.Imaging.ImageFormat]::Png)
$box = ById 'HotkeyBox'
if (-not $box) { Write-Output 'FAIL: HotkeyBox not found'; Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; exit 1 }
$r = $box.Current.BoundingRectangle
# UIA rectangles can be reported a few px off the rendered pixels (DPI/scroll rounding), so use
# them only as a region of interest and find the field's actual top/bottom border rows in pixels.
$roiX0 = [int]($r.X - $wr.Left); $roiY0 = [int]($r.Y - $wr.Top); $roiX1 = [int]($r.Right - $wr.Left); $roiY1 = [int]($r.Bottom - $wr.Top)
Write-Output ("HotkeyBox UIA rect (window-relative, approximate): {0},{1} {2}x{3}" -f $roiX0, $roiY0, ($roiX1-$roiX0), ($roiY1-$roiY0))
$sampleX = [Math]::Min($roiX1 - 18, $bmp.Width - 2)
$card = $bmp.GetPixel($sampleX, [Math]::Max(0, $roiY0 - 12))
Write-Output ("card colour above field: {0},{1},{2}" -f $card.R, $card.G, $card.B)
# The border is a distinct grey line across the full field width: light theme = darker than both
# the white field and the #F5F5F7 card; dark theme = lighter than both dark fills. Scan the
# sample column for rows whose luminance clearly differs from the card fill.
$borderRows = @()
for ($y = [Math]::Max(2, $roiY0 - 24); $y -lt [Math]::Min($bmp.Height - 2, $roiY1 + 24); $y++) {
    $p = $bmp.GetPixel($sampleX, $y)
    $l = 0.2126*$p.R + 0.7152*$p.G + 0.0722*$p.B
    if ($Theme -eq 'Light') { if ($l -lt 200 -and $l -gt 90) { $borderRows += $y } }
    else { if ($l -gt 48 -and $l -lt 120) { $borderRows += $y } }
}
if ($borderRows.Count -lt 2) { Write-Output ('FAIL: could not locate the hotkey field borders (rows=' + ($borderRows -join ',') + ')'); $bmp.Dispose(); Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; exit 1 }
$yTop = ($borderRows | Measure-Object -Minimum).Minimum
$yBottom = ($borderRows | Measure-Object -Maximum).Maximum
Write-Output ("field borders (pixels, sample x={0}): top={1} bottom={2} height={3}" -f $sampleX, $yTop, $yBottom, ($yBottom - $yTop + 1))
# Find glyph pixels inside the field, away from the borders: light = dark ink, dark = bright ink.
$darkInk = ($Theme -eq 'Light')
$rows = @(); $cols = @()
for ($y = $yTop + 4; $y -lt $yBottom - 3; $y++) {
    for ($x = $roiX0 + 10; $x -lt $roiX1 - 10; $x++) {
        $p = $bmp.GetPixel($x, $y)
        $l = 0.2126*$p.R + 0.7152*$p.G + 0.0722*$p.B
        if ($darkInk) { if ($l -lt 120) { $rows += $y; $cols += $x } }
        else { if ($l -gt 140) { $rows += $y; $cols += $x } }
    }
}
if ($rows.Count -eq 0) { Write-Output 'FAIL: no glyph pixels found inside field'; $bmp.Dispose(); Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; exit 1 }
$minY = ($rows | Measure-Object -Minimum).Minimum; $maxY = ($rows | Measure-Object -Maximum).Maximum
$minX = ($cols | Measure-Object -Minimum).Minimum; $maxX = ($cols | Measure-Object -Maximum).Maximum
$topGap = $minY - $yTop; $bottomGap = $yBottom - $maxY
Write-Output ("glyphs bbox: x={0}..{1}, y={2}..{3}; ink height={4}" -f $minX, $maxX, $minY, $maxY, ($maxY-$minY+1))
Write-Output ("vertical gaps inside field: top={0} bottom={1} (delta={2})" -f $topGap, $bottomGap, [Math]::Abs($topGap-$bottomGap))
Write-Output ("left gap to field border: {0}px" -f ($minX - $roiX0))
$bmp.Dispose()
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
if ([Math]::Abs($topGap-$bottomGap) -le 2) { Write-Output 'RESULT: PASS - hotkey text is vertically centred'; exit 0 } else { Write-Output 'RESULT: FAIL'; exit 1 }
