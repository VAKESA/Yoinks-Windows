# Opens the settings dialog, captures it, and reports its element geometry.
# ASCII only (PS 5.1 mangles non-ASCII script literals).
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$Theme = 'Dark'
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class SD {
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
[SD]::ShowWindow($hwnd, 9) | Out-Null; [SD]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
function ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
$btn = ById 'SettingsButton'
$btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Start-Sleep -Seconds 3

$wr = New-Object SD+RECT; [SD]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
$g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [SD]::PrintWindow($hwnd,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
$bmp.Save('R:\younks\docs\screenshots\settings-dialog.png', [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

Write-Output '--- dialog texts / controls (window-relative) ---'
$tcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
foreach ($t in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tcond)) {
    $n = $t.Current.Name; if (-not $n) { continue }
    $r = $t.Current.BoundingRectangle; if ($r.Width -le 0) { continue }
    $label = if ($n.Length -gt 50) { $n.Substring(0,50)+'...' } else { $n }
    Write-Output ("  T x={0,4:N0} y={1,4:N0} w={2,4:N0} h={3,3:N0} '{4}'" -f ($r.X-$wr.Left),($r.Y-$wr.Top),$r.Width,$r.Height,$label)
}
$bcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) {
    $id = $b.Current.AutomationId; if ($id -in @('Minimize','Maximize','Close')) { continue }
    $r = $b.Current.BoundingRectangle; if ($r.Width -le 0) { continue }
    $label = if ($b.Current.Name.Length -gt 40) { $b.Current.Name.Substring(0,40)+'...' } else { $b.Current.Name }
    Write-Output ("  B id='{0}' x={1,4:N0} y={2,4:N0} w={3,4:N0} h={4,3:N0} '{5}'" -f $id,($r.X-$wr.Left),($r.Y-$wr.Top),$r.Width,$r.Height,$label)
}

Write-Output ''
Write-Output '--- trying ThemeLight radio then dialog primary action ---'
$light = ById 'ThemeLight'
if ($light) {
    $sel = $null
    if ($light.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$sel)) {
        $sel.Select(); Write-Output 'selected ThemeLight'
    } else { Write-Output 'ThemeLight has no SelectionItemPattern' }
    Start-Sleep -Milliseconds 500
    # find the dialog's primary (default) button: ContentDialog names it with PrimaryButtonText
    $primary = $null
    foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) {
        if ($b.Current.Name -match '^\u0421\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c$') { $primary = $b; break }
    }
    if ($primary) {
        $primary.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        Start-Sleep -Seconds 2
        $saved = (Get-Content $settingsPath -Raw | ConvertFrom-Json).theme
        Write-Output ("primary invoked; settings.theme = {0}" -f $saved)
    } else {
        Write-Output 'primary button not found by name'
        Write-Output ("available button names: " + (($root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond) | ForEach-Object { $_.Current.Name }) -join ' | '))
    }
}
Start-Sleep -Seconds 1
$bmp2 = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
$g2 = [System.Drawing.Graphics]::FromImage($bmp2); $dc2 = $g2.GetHdc(); [SD]::PrintWindow($hwnd,$dc2,2)|Out-Null; $g2.ReleaseHdc($dc2); $g2.Dispose()
$bmp2.Save('R:\younks\docs\screenshots\settings-dialog-after-save.png', [System.Drawing.Imaging.ImageFormat]::Png)
$px = $bmp2.GetPixel(450, 700)
Write-Output ("after save page bg sample: {0},{1},{2}" -f $px.R,$px.G,$px.B)
$bmp2.Dispose()
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
