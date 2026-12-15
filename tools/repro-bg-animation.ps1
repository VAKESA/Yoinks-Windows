# Reproduces the user report: after switching the backdrop mode (glass <-> ambient) or saving
# settings, the ambient gradient animation stops and the speed slider has no visible effect.
# Measures frame-to-frame difference over 0.8s at: startup, glass->ambient, ambient speed 1x vs 2.5x.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe', [string]$Tag = 'repro')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class ReproUi {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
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
    [ReproUi]::ShowWindow($h, 9) | Out-Null; [ReproUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function ById($root, [string]$id) {
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)))
}
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function Grab($h) {
    $wr = New-Object ReproUi+RECT; [ReproUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [ReproUi]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
    return $bmp
}
function FrameDiff($a, $b) {
    # sample only the gradient area outside cards: left strip x 10..80, y 260..620
    $sum=0.0; $n=0
    for($y=260;$y -lt 620;$y+=5){ for($x=10;$x -lt 80;$x+=4){ $p=$a.GetPixel($x,$y); $q=$b.GetPixel($x,$y); $sum += [Math]::Abs($p.R-$q.R)+[Math]::Abs($p.G-$q.G)+[Math]::Abs($p.B-$q.B); $n++ } }
    return [Math]::Round($sum/$n,2)
}
$script:measureLog = @()
function Measure-Anim($h, [string]$label, [int]$waitMs = 800) {
    $a = Grab $h; Start-Sleep -Milliseconds $waitMs; $b = Grab $h
    $d = FrameDiff $a $b
    $a.Dispose(); $b.Dispose()
    $script:measureLog += ("{0,-38} frame diff over {1}ms = {2}" -f $label, $waitMs, $d)
    return $d
}
function Save-Glass($app, [string]$styleId, [string]$label) {
    Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 800
    $radio = ById $app.Root $styleId
    if ($radio) { $sel=$null; if ($radio.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sel)) { $sel.Select() } else { Invoke-El $radio } }
    Start-Sleep -Milliseconds 900
    Invoke-El (ById $app.Root 'PrimaryButton'); Start-Sleep -Seconds 3
}
function Save-Speed($app, [int]$val, [string]$label) {
    Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 800
    $sl = ById $app.Root 'BackdropSpeedSlider'
    if ($sl) { $rv=$null; if ($sl.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$rv)) { $rv.SetValue($val) } }
    Start-Sleep -Milliseconds 900
    Invoke-El (ById $app.Root 'PrimaryButton'); Start-Sleep -Seconds 3
}

try {
    $app = Start-App @{ backdropStyle='ambient'; backdropAnimated=$true; backdropSpeed=1.0 }
    $h = $app.H
    $d = Measure-Anim $h 'A. startup ambient 1.0x'
    Save-Glass $app 'BackdropGlass' 'glass'
    $dGlass = Measure-Anim $h 'B. glass mode (expected ~0)'
    Save-Glass $app 'BackdropAmbient' 'ambient'
    $dAfter = Measure-Anim $h 'C. ambient AFTER glass->ambient'
    Save-Speed $app 250 'speed 2.5'
    $dSpeed = Measure-Anim $h 'D. ambient 2.5x after speed save'
    Save-Speed $app 50 'speed 0.5'
    $dSlow = Measure-Anim $h 'E. ambient 0.5x after speed save'

    Write-Output ''
    Write-Output ("RESULT: startup anim={0}, after glass->ambient={1}, 2.5x={2}, 0.5x={3}" -f $d,$dAfter,$dSpeed,$dSlow)
    Write-Output ("diagnosis: startup animation OK={0}; animation survived mode switch={1}; speed changes frame diff={2}" -f ($d -gt 0.2), ($dAfter -gt 0.2), ([Math]::Abs($dSpeed-$dSlow) -gt 0.3))
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Settings $base
}

