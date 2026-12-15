# Measures Settings open latency from the app's own timeline: the gap between
# "Settings: request received." and "Settings: Opened event fired." in Yoinks.log.
# The dialog's PrimaryButton is still used to confirm it is actually on screen and clickable,
# but UIA tree-walking adds >1s of observation overhead, so that wall time is reported
# separately and is NOT the open latency.
# ASCII only.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [int]$Runs = 3
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class TimWin2 {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Auto'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=900; height=720; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[TimWin2]::ShowWindow($hwnd, 9) | Out-Null; [TimWin2]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
function ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
$logFile = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Yoinks\logs') -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$gear = ById 'SettingsButton'
$results = @()
for ($run = 1; $run -le $Runs; $run++) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $gear.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $save = $null
    for ($i = 0; $i -lt 400; $i++) {
        Start-Sleep -Milliseconds 20
        $save = ById 'PrimaryButton'
        if ($save) { break }
    }
    $sw.Stop()
    if (-not $save) { Write-Output ("open #{0}: timeout waiting for dialog" -f $run); break }

    # App-side timeline from the log written by App.ShowSettings / SettingsDialog.
    $tail = Get-Content $logFile.FullName -Tail 60 -ErrorAction SilentlyContinue
    $reqLine = $tail | Where-Object { $_ -match 'Settings: request received\.' } | Select-Object -Last 1
    $opLine = $tail | Where-Object { $_ -match 'Settings: Opened event fired' } | Select-Object -Last 1
    $reqTs = [DateTimeOffset]::Parse(($reqLine -split ' ')[0])
    $opTs = [DateTimeOffset]::Parse(($opLine -split ' ')[0])
    $appMs = ($opTs - $reqTs).TotalMilliseconds
    $results += $appMs
    Write-Output ("open #{0}: app click->Opened = {1:N0} ms   (UIA observed dialog in {2:N0} ms)" -f $run, $appMs, $sw.Elapsed.TotalMilliseconds)

    $close = ById 'CloseButton'
    if ($close) { $close.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
    Start-Sleep -Seconds 2
}
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
if ($results.Count -gt 0) {
    $avg = ($results | Measure-Object -Average).Average
    Write-Output ("average app click->Opened: {0:N0} ms" -f $avg)
}
