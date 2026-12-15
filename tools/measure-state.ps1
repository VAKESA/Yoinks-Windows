# Drives the app to the formats state and reports geometry + a screenshot, for layout checks.
# ASCII only.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$Url = 'https://twitter.com/SpaceX/status/1732824684683784516',
    [string]$Theme = 'Dark',
    [int]$Width = 900,
    [int]$Height = 760,
    [string]$Tag = 'formats',
    [switch]$Download
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class StateWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme=$Theme; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=$Width; height=$Height; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[StateWin]::ShowWindow($hwnd, 9) | Out-Null; [StateWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
function ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
$edit = ById 'UrlBox'; $vp = $null
$edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp) | Out-Null
$vp.SetValue($Url); Start-Sleep -Milliseconds 500
$b = ById 'YoinkButton'
if (-not $b.Current.IsEnabled) { Write-Output 'resolve button disabled'; exit 1 }
$b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Write-Output 'waiting for formats...'
$rows = @()
for ($i = 0; $i -lt 70; $i++) {
    Start-Sleep -Milliseconds 500
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)))
    $rows = @($all | Where-Object { $_.Current.AutomationId -eq 'FormatRowButton' })
    if ($rows.Count -gt 0) { break }
}
Start-Sleep -Seconds 1
$wr = New-Object StateWin+RECT; [StateWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
function Save-Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [StateWin]::PrintWindow($hwnd,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
    $bmp.Save((Join-Path 'R:\younks\docs\screenshots' $name),[System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}
$shotName = "state-$Theme-$Width-$Tag.png"
Save-Shot $shotName
$shot = Join-Path 'R:\younks\docs\screenshots' $shotName
Write-Output ("rows={0} screenshot={1}" -f $rows.Count, $shot)
if ($Download -and $rows.Count -gt 0) {
    $rows[0].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 800
    $dl = ById 'DownloadButton'; $dl.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Seconds 10
    Save-Shot ("state-$Theme-$Width-$Tag-result.png")
    Write-Output 'downloaded'
}
$tcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
Write-Output '--- texts ---'
foreach ($t in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tcond)) {
    $n = $t.Current.Name; if (-not $n) { continue }
    $r = $t.Current.BoundingRectangle; if ($r.Width -le 0) { continue }
    $label = if ($n.Length -gt 60) { $n.Substring(0,60)+'...' } else { $n }
    Write-Output ("  x={0,4:N0} y={1,4:N0} w={2,4:N0} h={3,3:N0} '{4}'" -f ($r.X-$wr.Left),($r.Y-$wr.Top),$r.Width,$r.Height,$label)
}
Write-Output '--- buttons ---'
foreach ($btn in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)))) {
    $id = $btn.Current.AutomationId; if ($id -in @('Minimize','Maximize','Close')) { continue }
    $r = $btn.Current.BoundingRectangle; if ($r.Width -le 0) { continue }
    Write-Output ("  id='{0}' x={1,4:N0} y={2,4:N0} w={3,4:N0} h={4,3:N0} right={5,4:N0} enabled={6} name='{7}'" -f $id,($r.X-$wr.Left),($r.Y-$wr.Top),$r.Width,$r.Height,($r.Right-$wr.Left),$btn.Current.IsEnabled,$btn.Current.Name)
}
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
