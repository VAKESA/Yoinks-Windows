# Walks the focus order with Tab and reports which element holds focus at each step, so the
# focus order and the presence of a focus indicator can be verified rather than assumed.
#
# ASCII only.

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$Theme = 'Dark',
    [int]$Width = 900,
    [int]$Height = 760,
    [int]$Steps = 10
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class FocusWin {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{
    schemaVersion = 1; theme = $Theme; hotkey = 'Ctrl+Shift+Y'; preferredResolution = 1080
    minimizeToTrayOnClose = $true
    window = @{ x = 100; y = 80; width = $Width; height = $Height; isMaximized = $false }
} | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9

$proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'ERROR: app did not start'; exit 1 }
$proc.Refresh()
$hwnd = $proc.MainWindowHandle
[FocusWin]::ShowWindow($hwnd, 9) | Out-Null
[FocusWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2

$rootForFocus = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
$editForStart = $rootForFocus.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'UrlBox')))
if ($editForStart) { $editForStart.SetFocus(); Start-Sleep -Milliseconds 500 }

Write-Output '=== Tab order (each line = element that received focus) ==='
Write-Output '(id / name / type)'

# Start from a known state: focus the window, then Tab through.
$seq = @()
for ($i = 0; $i -lt $Steps; $i++) {
    [FocusWin]::SetForegroundWindow($hwnd) | Out-Null
    [System.Windows.Forms.SendKeys]::SendWait('{TAB}')
    Start-Sleep -Milliseconds 400

    $focused = [System.Windows.Automation.AutomationElement]::FocusedElement
    if (-not $focused) { $seq += '  (no focused element)'; continue }

    $c = $focused.Current
    $id = if ($c.AutomationId) { $c.AutomationId } else { '-' }
    $name = if ($c.Name) { $c.Name } else { '-' }
    if ($name.Length -gt 30) { $name = $name.Substring(0, 30) + '...' }
    $type = $c.ControlType.ProgrammaticName.Replace('ControlType.', '')
    $line = ('  [{0,2}] id={1,-16} type={2,-9} name={3}' -f $i, $id, $type, $name)
    Write-Output $line
    $seq += $line
}

Write-Output ''
Write-Output '=== focus visibility: capture with focus on the link field ==='
# Shift-Tab back to the field is unreliable; instead set focus programmatically via UIA.
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
$ec = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'UrlBox')
$edit = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $ec)
if ($edit) {
    $edit.SetFocus()
    Start-Sleep -Milliseconds 800

    $wr = New-Object FocusWin+RECT
    [FocusWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
    $w = $wr.Right - $wr.Left; $h = $wr.Bottom - $wr.Top
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $dc = $g.GetHdc(); [FocusWin]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()

    $shot = 'R:\younks\docs\screenshots\focus-field.png'
    $bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)

    # Does the field rect contain a strong accent-coloured ring? Sample its border pixels.
    $er = $edit.Current.BoundingRectangle
    $x = [int]($er.X - $wr.Left); $y = [int]($er.Y - $wr.Top)
    $accentHits = 0
    for ($d = 0; $d -lt [int]$er.Width; $d += 4) {
        foreach ($yy in @($y, ($y + 1), ($y + [int]$er.Height - 2), ($y + [int]$er.Height - 1))) {
            $px = $bmp.GetPixel($x + $d, $yy)
            if ($px.B -gt 150 -and $px.B -gt ($px.R + 60)) { $accentHits++ }
        }
    }
    Write-Output ("accent pixels on the field border: {0}" -f $accentHits)
    Write-Output ("focus indicator visible: {0}" -f ($accentHits -gt 10))
    Write-Output ("screenshot: {0}" -f $shot)
    $bmp.Dispose()
} else {
    Write-Output 'field not found'
}

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output ''
Write-Output 'done'
