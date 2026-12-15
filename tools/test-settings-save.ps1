# Measures Save -> dialog closed -> Settings reopened timing from the app's own log, and
# exercises the theme-switch path in the dialog. ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices;
public class SaveWin { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n); }
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[SaveWin]::ShowWindow($hwnd, 9) | Out-Null; [SaveWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
function ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
$logFile = (Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Yoinks\logs') -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
$gear = ById 'SettingsButton'
$gear.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
for ($i=0; $i -lt 100; $i++) { Start-Sleep -Milliseconds 50; if (ById 'PrimaryButton') { break } }
Start-Sleep -Milliseconds 600
$light = ById 'ThemeLight'
$sel = $null
if ($light.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$sel)) { $sel.Select() }
Start-Sleep -Milliseconds 500
$primary = ById 'PrimaryButton'
$t0 = [DateTimeOffset]::Now
$primary.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Write-Output 'Save invoked; waiting 2.5s...'
Start-Sleep -Milliseconds 2500
$gear2 = ById 'SettingsButton'
$t1 = [DateTimeOffset]::Now
$gear2.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Write-Output 'Settings button invoked again; waiting 2s...'
Start-Sleep -Seconds 2
$close = ById 'CloseButton'
if ($close) { $close.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
Start-Sleep -Seconds 1
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output ("theme now: {0}" -f (Get-Content $settingsPath -Raw | ConvertFrom-Json).theme)
Write-Output '--- app log (Settings/Theme lines) ---'
Get-Content $logFile | Select-String -Pattern 'Settings:|Theme:' | Select-Object -Last 24 | ForEach-Object { $_.Line }
