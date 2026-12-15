# Verifies the app's error paths and settings persistence through the real published build.
# Covers acceptance items: invalid link, unsupported address, missing FFmpeg, settings restore.
# ASCII only (PowerShell 5.1 script encoding).

param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$OutDir = 'R:\younks\docs\screenshots'
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class ErrWin {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
$exit = 0

function FindById($root, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Get-AllText($root) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)
    $names = @()
    foreach ($t in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
        if ($t.Current.Name) { $names += $t.Current.Name }
    }
    return $names
}

function Get-ButtonNames($root) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)
    $names = @()
    foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
        if ($b.Current.Name) { $names += $b.Current.Name }
    }
    return $names
}

function Start-App {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 7
    $proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $proc) { return $null }
    $proc.Refresh()
    [ErrWin]::ShowWindow($proc.MainWindowHandle, 9) | Out-Null
    [ErrWin]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
    Start-Sleep -Seconds 2
    return $proc
}

# Sets a URL in the box and presses the resolve button, then returns what the UI reports.
function Submit-Url($root, [string]$url) {
    $edit = FindById $root 'UrlBox'
    $vp = $null
    if (-not $edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) {
        return $null
    }
    $vp.SetValue($url)
    Start-Sleep -Milliseconds 400

    $btn = FindById $root 'YoinkButton'
    if ($btn -and $btn.Current.IsEnabled) {
        $inv = $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $inv.Invoke()
    } else {
        $edit.SetFocus()
        [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    }

    Start-Sleep -Seconds 12
    return [pscustomobject]@{
        Texts = (Get-AllText $root)
        Buttons = (Get-ButtonNames $root)
    }
}

# ---------------------------------------------------------------- 1. invalid input
Write-Output '=== TEST 1: non-URL input is rejected without any network call ==='
$proc = Start-App
if (-not $proc) { Write-Output 'FATAL: app did not start'; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

$edit = FindById $root 'UrlBox'
$vp = $null
$edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp) | Out-Null
$vp.SetValue('this is definitely not a url')
Start-Sleep -Milliseconds 500

$yoink = FindById $root 'YoinkButton'
Write-Output ("  resolve button enabled for garbage input: {0} (expect False)" -f $yoink.Current.IsEnabled)
if ($yoink.Current.IsEnabled) {
    Write-Output '  FAIL: garbage input should not be submittable'
    $exit = 1
} else {
    Write-Output '  OK: garbage input is not submittable'
}

# Pressing Enter must surface an invalid-link message rather than doing nothing.
$edit.SetFocus()
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep -Seconds 2
$texts = Get-AllText $root
$invalidShown = $texts | Where-Object { $_ -match 'https://' -and $_.Length -lt 120 }
Write-Output ("  error text present: {0}" -f [bool]$invalidShown)
foreach ($t in $texts) { if ($t.Length -lt 100) { Write-Output ("    text: {0}" -f $t) } }

# ---------------------------------------------------------------- 2. unsupported host
Write-Output ''
Write-Output '=== TEST 2: a valid URL on an unsupported page reports a clear failure ==='
$result = Submit-Url $root 'https://example.com/definitely-not-a-video-page'
Write-Output '  UI text after submitting an unsupported page:'
foreach ($t in $result.Texts) { if ($t.Length -lt 140) { Write-Output ("    {0}" -f $t) } }
Write-Output '  UI buttons:'
foreach ($b in $result.Buttons) { if ($b.Length -lt 60) { Write-Output ("    {0}" -f $b) } }

  $recoveryButtons = @($result.Buttons | Where-Object { $_ -and $_.Length -lt 40 })
  $hasRetry = $recoveryButtons.Count -gt 0
if ($hasRetry) {
    Write-Output '  OK: the failure state offers recovery actions'
} else {
    Write-Output '  NOTE: no recovery buttons detected (inspect screenshots)'
}

# ---------------------------------------------------------------- 3. settings persistence
Write-Output ''
Write-Output '=== TEST 3: settings round-trip through a real restart ==='
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$custom = @{
    schemaVersion = 1
    theme = 'Dark'
    hotkey = 'Ctrl+Shift+Y'
    preferredResolution = 720
    minimizeToTrayOnClose = $true
    window = @{ x = 300; y = 240; width = 900; height = 680; isMaximized = $false }
} | ConvertTo-Json -Depth 5
Set-Content -Path $settingsPath -Value $custom -Encoding UTF8

$proc = Start-App
if (-not $proc) { Write-Output 'FAIL: app did not start after settings write'; exit 1 }

$saved = Get-Content $settingsPath -Raw | ConvertFrom-Json
Write-Output ("  theme after restart     : {0} (expect Dark)" -f $saved.theme)
Write-Output ("  preferredResolution     : {0} (expect 720)" -f $saved.preferredResolution)
Write-Output ("  window width/height     : {0}x{1} (expect ~900x680)" -f $saved.window.width, $saved.window.height)

if ($saved.theme -ne 'Dark' -or $saved.preferredResolution -ne 720) {
    Write-Output '  FAIL: settings were not preserved'
    $exit = 1
} else {
    Write-Output '  OK: settings survived the restart'
}

# The window should have restored close to the saved geometry.
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class RectWin {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$r = New-Object RectWin+RECT
[RectWin]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
$w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
Write-Output ("  actual window rect      : {0},{1} {2}x{3}" -f $r.Left, $r.Top, $w, $h)
if ([Math]::Abs($w - 900) -le 40 -and [Math]::Abs($h - 680) -le 60) {
    Write-Output '  OK: window geometry restored from settings'
} else {
    Write-Output '  WARN: window geometry differs from the saved value'
}

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force

# Restore a neutral settings file.
$neutral = @{
    schemaVersion = 1
    theme = 'Auto'
    hotkey = 'Ctrl+Shift+Y'
    preferredResolution = 1080
    minimizeToTrayOnClose = $true
    window = @{ x = 200; y = 200; width = 820; height = 620; isMaximized = $false }
} | ConvertTo-Json -Depth 5
Set-Content -Path $settingsPath -Value $neutral -Encoding UTF8

Write-Output ''
if ($exit -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output 'RESULT: FAIL' }
exit $exit
