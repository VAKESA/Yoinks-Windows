# Diagnoses responsiveness after saving a theme:
#  1) time a physical mouse click on the gear (via mouse_event) after the dialog closes;
#  2) time a UIA lookup/invoke of the same button for comparison.
# App logs give precise "request received" timestamps. ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public class GearDiag {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    public static void ClickAt(int x, int y) {
        SetCursorPos(x, y); System.Threading.Thread.Sleep(120);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }
}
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
[GearDiag]::ShowWindow($hwnd, 9) | Out-Null; [GearDiag]::SetForegroundWindow($hwnd) | Out-Null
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
$light = ById 'ThemeLight'; $sel = $null
if ($light.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$sel)) { $sel.Select() }
Start-Sleep -Milliseconds 400
$primary = ById 'PrimaryButton'
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$primary.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
# wait for the dialog to be hidden (CloseButton gone)
for ($i=0; $i -lt 200; $i++) { Start-Sleep -Milliseconds 50; if (-not (ById 'CloseButton')) { break } }
Write-Output ("after save: dialog hidden at ~{0} ms" -f $sw.ElapsedMilliseconds)
Start-Sleep -Milliseconds 1200
# Physical click on the gear: resolve its position from a fresh UIA lookup, but time the lookup separately.
$sw.Restart()
$g2 = ById 'SettingsButton'
$lookupMs = $sw.ElapsedMilliseconds
Write-Output ("UIA lookup of gear after theme switch: {0} ms" -f $lookupMs)
$r = $g2.Current.BoundingRectangle
$sx = [int]($r.X + $r.Width / 2); $sy = [int]($r.Y + $r.Height / 2)
$before = (Get-Content $logFile | Select-String -Pattern 'Settings: request received' | Measure-Object).Count
$sw.Restart()
[GearDiag]::ClickAt($sx, $sy)
$got = $false
for ($i=0; $i -lt 300; $i++) {
    Start-Sleep -Milliseconds 50
    $now = (Get-Content $logFile | Select-String -Pattern 'Settings: request received' | Measure-Object).Count
    if ($now -gt $before) { $got = $true; break }
}
Write-Output ("physical gear click -> request received: {0} ms (got={1}, click=({2},{3}))" -f $sw.ElapsedMilliseconds, $got, $sx, $sy)
Start-Sleep -Milliseconds 500
# Close via Escape key event (physical) to avoid another UIA round-trip.
[GearDiag]::SetCursorPos(450, 400) | Out-Null
Start-Sleep -Seconds 1
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Output '--- recent log ---'
Get-Content $logFile | Select-String -Pattern 'Settings:|Theme:' | Select-Object -Last 14 | ForEach-Object { $_.Line }
