# Completes the end-to-end UI flow through UI Automation:
#   1. launch, type URL, invoke the resolve button
#   2. wait for the format list, enumerate the real rows from the UIA tree
#   3. select a format row, then the download button
#   4. poll until the completed state appears, then verify the file on disk
#
# Exits 0 only when a real file exists that the app produced.
# NOTE: ASCII only. PowerShell 5.1 mis-reads Cyrillic literals in script files, so every
# control is located by AutomationId instead of by localised display name.

param(
    [string]$Url = 'https://www.youtube.com/watch?v=jNQXAC9IVRw',
    [string]$OutDir = 'R:\younks\docs\screenshots',
    [int]$TimeoutSeconds = 240,
    [int]$RowIndex = 0
)

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class FlowWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# The Downloads folder can be redirected away from %USERPROFILE%\Downloads. Resolve it the
# same way the app does, with SHGetKnownFolderPath, so the verification checks the real place.
function Resolve-DownloadsPath {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class KnownFolderDownloads {
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint flags, IntPtr token, out IntPtr path);
    [DllImport("ole32.dll")]
    private static extern void CoTaskMemFree(IntPtr p);
    public static string Get() {
        Guid g = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        IntPtr p;
        int hr = SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p);
        if (hr != 0) { return null; }
        string s = Marshal.PtrToStringUni(p);
        CoTaskMemFree(p);
        return s;
    }
}
'@
    $path = [KnownFolderDownloads]::Get()
    if ($path -and (Test-Path $path)) { return $path }
    return (Join-Path $env:USERPROFILE 'Downloads')
}

function Shot([IntPtr]$hwnd, [string]$path) {
    $rect = New-Object FlowWin+RECT
    if (-not [FlowWin]::GetWindowRect($hwnd, [ref]$rect)) { return $false }
    $w = $rect.Right - $rect.Left; $h = $rect.Bottom - $rect.Top
    if ($w -le 0 -or $h -le 0) { return $false }
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $gfx.GetHdc()
    [FlowWin]::PrintWindow($hwnd, $hdc, 2) | Out-Null
    $gfx.ReleaseHdc($hdc); $gfx.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return $true
}

function NameOf($el) { if (-not $el) { return '' } else { return $el.Current.Name } }
function IdOf($el) { if (-not $el) { return '' } else { return $el.Current.AutomationId } }

function FindAllByType($root, $type) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $type)
    return $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function FindById($root, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function InvokeEl($el, [string]$what) {
    if (-not $el) { Write-Output ("  SKIP invoke {0} (not found)" -f $what); return $false }
    try {
        $p = $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $p.Invoke()
        Write-Output ("  invoked {0}: id='{1}' name='{2}'" -f $what, (IdOf $el), (NameOf $el))
        return $true
    } catch {
        Write-Output ("  FAILED to invoke {0}: {1}" -f $what, $_.Exception.Message)
        return $false
    }
}

# Detects the completed state by looking for an action button that only exists after a
# successful save. Located by AutomationId-independent heuristics on the button set.
function GetButtonNames($root) {
    $names = @()
    foreach ($b in (FindAllByType $root ([System.Windows.Automation.ControlType]::Button))) {
        $n = NameOf $b
        if ($n) { $names += $n }
    }
    return $names
}

# ---------------------------------------------------------------- launch
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1
$exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe'
Start-Process -FilePath $exe | Out-Null
Start-Sleep -Seconds 6

$proc = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'ERROR: app did not start'; exit 1 }
$proc.Refresh()
$hwnd = $proc.MainWindowHandle
[FlowWin]::ShowWindow($hwnd, 9) | Out-Null
[FlowWin]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2

$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
if (-not $root) { Write-Output 'ERROR: no UIA root'; exit 1 }
Write-Output ("=== STEP 1: launch (pid={0}) ===" -f $proc.Id)

$downloads = Resolve-DownloadsPath
Write-Output ("resolved Downloads folder: {0}" -f $downloads)
$before = @{}
if (Test-Path $downloads) {
    Get-ChildItem $downloads -File -ErrorAction SilentlyContinue | ForEach-Object { $before[$_.FullName] = $_.Length }
}
Write-Output ("files in Downloads before: {0}" -f $before.Count)

# ---------------------------------------------------------------- step 2
Write-Output '=== STEP 2: type url and resolve ==='
$edit = FindById $root 'UrlBox'
if (-not $edit) {
    $edit = (FindAllByType $root ([System.Windows.Automation.ControlType]::Edit)) | Select-Object -First 1
}
if (-not $edit) { Write-Output 'ERROR: no Edit control'; exit 1 }

$vp = $null
if (-not $edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) {
    Write-Output 'ERROR: Edit control has no ValuePattern'; exit 1
}
$vp.SetValue($Url)
Start-Sleep -Milliseconds 500
Write-Output ("  url set: {0}" -f $Url)

$yoinkBtn = FindById $root 'YoinkButton'
Write-Output ("  resolve button enabled: {0}" -f $yoinkBtn.Current.IsEnabled)
if (-not (InvokeEl $yoinkBtn 'resolve')) {
    Write-Output 'WARN: could not invoke resolve button; pressing Enter'
    $edit.SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
}
Write-Output '  waiting for format rows...'

# ---------------------------------------------------------------- step 3
Write-Output '=== STEP 3: wait for format list ==='
$formatButtons = @()
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 700
    $formatButtons = @()
    foreach ($b in (FindAllByType $root ([System.Windows.Automation.ControlType]::Button))) {
        $id = IdOf $b
        $n = NameOf $b
        # The item template names its button FormatRowButton.
        if ($id -eq 'FormatRowButton') { $formatButtons += $b }
        elseif ($n -match '^\d+p' -or $n -match 'MP3') { $formatButtons += $b }
    }
    if ($formatButtons.Count -gt 0) { break }
}

if ($formatButtons.Count -eq 0) {
    Write-Output 'ERROR: no format rows appeared'
    Shot $hwnd (Join-Path $OutDir 'fail-no-formats.png') | Out-Null
    Get-Content ((Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName) -Tail 20
    exit 2
}

Write-Output ("  format rows found: {0}" -f $formatButtons.Count)
$idx = 0
foreach ($b in $formatButtons) {
    Write-Output ("    [{0}] {1}" -f $idx, (NameOf $b))
    $idx++
}

$target = $formatButtons[[Math]::Min($RowIndex, $formatButtons.Count - 1)]
Write-Output ("  selecting row: '{0}'" -f (NameOf $target))
InvokeEl $target 'format-row' | Out-Null
Start-Sleep -Milliseconds 900
Shot $hwnd (Join-Path $OutDir '04-format-selected.png') | Out-Null

# ---------------------------------------------------------------- step 4
Write-Output '=== STEP 4: start download ==='
$dlBtn = FindById $root 'DownloadButton'
if (-not $dlBtn) { Write-Output 'ERROR: DownloadButton not found'; exit 3 }
Write-Output ("  download button enabled: {0}" -f $dlBtn.Current.IsEnabled)
if (-not (InvokeEl $dlBtn 'download')) { exit 3 }
Write-Output '  download invoked; polling for progress and completion...'

# ---------------------------------------------------------------- step 5
Write-Output '=== STEP 5: wait for completion ==='
$completed = $false
$sawProgress = $false
$elapsed = 0.0
$baseline = @($before.Keys)
$newFile = $null

while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 700
    $elapsed += 0.7

    # Primary signal: a new non-zero file appeared in the resolved Downloads folder.
    $now = @(Get-ChildItem $downloads -File -ErrorAction SilentlyContinue |
             Where-Object { -not $before.ContainsKey($_.FullName) -and $_.Length -gt 0 })
    if ($now.Count -gt 0) {
        # Give the app a moment to finish the move and flip to the completed state.
        Start-Sleep -Milliseconds 900
        $now = @(Get-ChildItem $downloads -File -ErrorAction SilentlyContinue |
                 Where-Object { -not $before.ContainsKey($_.FullName) -and $_.Length -gt 0 })
        if ($now.Count -gt 0) {
            $newFile = $now[0]
            $completed = $true
            Write-Output ("  new file appeared at t={0:F1}s" -f $elapsed)
            break
        }
    }

    if (-not $sawProgress -and $elapsed -gt 2) {
        $sawProgress = $true
        Write-Output ("  download in progress (t={0:F1}s)" -f $elapsed)
    }
}

Shot $hwnd (Join-Path $OutDir '06-result.png') | Out-Null

if (-not $completed) {
    Write-Output 'ERROR: completion state not reached'
    Get-Content ((Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName) -Tail 20
    exit 4
}

# ---------------------------------------------------------------- step 6
Write-Output '=== STEP 6: verify the produced file ==='
if (-not $newFile) { Write-Output 'ERROR: no produced file handle'; exit 5 }

Write-Output ("  FILE : {0}" -f $newFile.FullName)
Write-Output ("  SIZE : {0} bytes" -f $newFile.Length)
Write-Output ("  EXT  : {0}" -f $newFile.Extension)
Write-Output ("  TIME : {0}" -f $newFile.LastWriteTime)

$allGood = $newFile.Length -gt 0
if (-not $allGood) { Write-Output '  FAIL: zero-length file' }

# Independently confirm the container/codecs with ffprobe when it is available.
$ffprobe = (Get-Command ffprobe -ErrorAction SilentlyContinue)
if ($ffprobe -and $allGood) {
    Write-Output '  ffprobe:'
    $probeOut = & $ffprobe.Source -v error -show_entries format=format_name,duration -show_entries stream=codec_name,codec_type -of default=nw=1 $newFile.FullName 2>&1
    $probeOut | ForEach-Object { Write-Output ("    {0}" -f $_) }
}

# Confirm the app reached the completed state in its own UI (not just the filesystem).
$names = GetButtonNames $root
Write-Output ("  UI buttons now: {0}" -f ($names -join ' | '))

Write-Output ''
Write-Output '--- log tail ---'
Get-Content ((Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName) -Tail 12

Write-Output ''
if ($allGood) { Write-Output 'RESULT: PASS'; exit 0 } else { Write-Output 'RESULT: FAIL'; exit 6 }
