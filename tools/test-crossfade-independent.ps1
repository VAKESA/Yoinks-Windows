# Verifies the in-app «Плавность смены темы» checkbox works independently of the OS animation
# setting: with the checkbox ON the theme switch shows a crossfade (~330ms); with it OFF the
# switch is instant. Reads app logs (crossfade lines) to distinguish.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class CrossUi {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
function Read-Settings { return Get-Content $settingsPath -Raw | ConvertFrom-Json }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
    completionToast=$true; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
function Start-App([hashtable]$overrides) {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $s = $base.Clone(); foreach ($k in $overrides.Keys) { $s[$k] = $overrides[$k] }
    Write-Settings $s
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $h = $p.MainWindowHandle
    [CrossUi]::ShowWindow($h, 9) | Out-Null; [CrossUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function ById($root, [string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function LogPath { return (Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName }
$fail=0; $out=New-Object System.Collections.Generic.List[string]
function Check([string]$name,[bool]$ok,[string]$detail){ $script:out.Add(("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}),$name,$detail)); if(-not $ok){$script:fail++} }
try {
    foreach ($mode in @(@{name='crossfade ON'; value=$true}, @{name='crossfade OFF'; value=$false})) {
        $app = Start-App @{ backdropStyle='ambient'; backdropAnimated=$true; themeCrossfade=$mode.value }
        # Open settings: on the General tab switch the theme to Light (radio ThemeLight), then go
        # to Customisation to set the crossfade checkbox to the mode under test.
        Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
        $light = ById $app.Root 'ThemeLight'
        if ($light) { $sel=$null; if ($light.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sel)) { $sel.Select() } else { Invoke-El $light } }
        Start-Sleep -Milliseconds 500
        Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 800
        $chk = ById $app.Root 'CrossfadeCheck'
        $tp=$null; $now=$false
        if ($chk -and $chk.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp)) { $now = ($tp.Current.ToggleState -eq 'On') }
        if ($now -ne $mode.value) { $chk.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500 }
        Start-Sleep -Milliseconds 500
        $log = LogPath
        $before = (Get-Content $log | Select-String -Pattern 'Theme: crossfade finished').Count
        Invoke-El (ById $app.Root 'PrimaryButton'); Start-Sleep -Seconds 4
        $after = (Get-Content $log | Select-String -Pattern 'Theme: crossfade finished').Count
        $saved = Read-Settings
        $didCrossfade = ($after -gt $before)
        if ($mode.value) {
            Check ("{0}: theme switch crossfades" -f $mode.name) ($didCrossfade -and $saved.theme -eq 'Light') ("crossfadeFinished lines +{0}; theme={1}" -f ($after-$before), $saved.theme)
        } else {
            Check ("{0}: theme switch is instant" -f $mode.name) ((-not $didCrossfade) -and $saved.theme -eq 'Light') ("crossfadeFinished lines +{0}; theme={1}" -f ($after-$before), $saved.theme)
        }
        Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    }
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    $out | ForEach-Object { Write-Output $_ }
    if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) }
}
exit $fail

