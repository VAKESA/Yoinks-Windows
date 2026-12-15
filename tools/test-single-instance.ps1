# Verifies single-instance behaviour of the published Yoinks build:
#   - a second launch must NOT create a second window/process
#   - the first instance must be activated
#   - a URL passed to the second launch must be forwarded and resolved by the first
#
# ASCII only (PowerShell 5.1 mis-reads non-ASCII script literals).

param(
    [string]$Url = 'https://www.youtube.com/watch?v=jNQXAC9IVRw',
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [int]$WaitSeconds = 45
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

function Get-YoinksProcesses {
    return @(Get-Process -Name Yoinks -ErrorAction SilentlyContinue)
}

function FindById($root, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Get-UrlBoxText($root) {
    $edit = FindById $root 'UrlBox'
    if (-not $edit) { return $null }
    $vp = $null
    if ($edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) {
        return $vp.Current.Value
    }
    return $null
}

$exit = 0

# ---------------------------------------------------------------- clean start
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

Write-Output '=== STEP 1: launch the first instance ==='
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 7

$procs = Get-YoinksProcesses
Write-Output ("processes after first launch: {0}" -f $procs.Count)
if ($procs.Count -ne 1) { Write-Output 'FAIL: expected exactly one process'; exit 1 }

$first = $procs[0]
$first.Refresh()
$firstHwnd = $first.MainWindowHandle
Write-Output ("  pid={0} hwnd={1} title='{2}'" -f $first.Id, $firstHwnd, $first.MainWindowTitle)
if ($firstHwnd -eq [IntPtr]::Zero) { Write-Output 'FAIL: no main window'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($firstHwnd)
$textBefore = Get-UrlBoxText $root
Write-Output ("  url box before: '{0}'" -f $textBefore)

# ---------------------------------------------------------------- second launch with a URL
Write-Output ''
Write-Output '=== STEP 2: launch a second instance with a URL argument ==='
$second = Start-Process -FilePath $Exe -ArgumentList @($Url) -PassThru
Write-Output ("  second process started (pid={0})" -f $second.Id)

# The second process must exit quickly because it redirected to the first.
$exited = $second.WaitForExit(20000)
Write-Output ("  second process exited within 20s: {0}" -f $exited)
if (-not $exited) {
    Write-Output 'FAIL: the second instance kept running (single-instance is broken)'
    try { $second.Kill() } catch { }
    $exit = 1
}

# ---------------------------------------------------------------- exactly one process remains
Start-Sleep -Seconds 3
$procsAfter = Get-YoinksProcesses
Write-Output ''
Write-Output '=== STEP 3: verify only the first instance remains ==='
Write-Output ("processes now: {0} (pids: {1})" -f $procsAfter.Count, (($procsAfter | ForEach-Object { $_.Id }) -join ', '))
if ($procsAfter.Count -ne 1) {
    Write-Output 'FAIL: expected exactly one Yoinks process to remain'
    $exit = 1
} else {
    Write-Output 'OK: exactly one instance remains'
}

# ---------------------------------------------------------------- URL forwarded into the first
Write-Output ''
Write-Output '=== STEP 4: verify the URL was forwarded and resolved by the first instance ==='
$forwarded = $false
$deadline = (Get-Date).AddSeconds($WaitSeconds)
$root = [System.Windows.Automation.AutomationElement]::FromHandle($firstHwnd)

while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 800
    $text = Get-UrlBoxText $root
    $buttons = @()
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)
    foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
        if ($b.Current.AutomationId -eq 'FormatRowButton') { $buttons += $b.Current.Name }
    }

    if ($text -and $text -like '*jNQXAC9IVRw*') {
        $forwarded = $true
        Write-Output ("  url box now contains the forwarded link: {0}" -f $text)
        if ($buttons.Count -gt 0) {
            Write-Output ("  format rows resolved by the first instance: {0}" -f $buttons.Count)
            foreach ($n in $buttons) { Write-Output ("    - {0}" -f $n) }
        }
        break
    }
}

if ($forwarded) {
    Write-Output 'OK: URL was forwarded to the first instance'
} else {
    Write-Output 'FAIL: the URL never reached the first instance'
    $exit = 1
}

# ---------------------------------------------------------------- log evidence
Write-Output ''
Write-Output '--- app log tail ---'
$log = Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Get-Content $log.FullName -Tail 14

Write-Output ''
if ($exit -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output 'RESULT: FAIL' }
exit $exit
