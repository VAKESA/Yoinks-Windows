# Verifies the reported bug fix: with Windows "Animation effects" OFF, the gradient still animates
# and the speed slider changes the pace; moving the speed slider while "Анимация фона" is off
# switches the animation on. Also checks the Animation checkbox stops it.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class AnimFixUi {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static int GetClientAnim() { IntPtr p=Marshal.AllocHGlobal(4); Marshal.WriteInt32(p,0); bool ok=SystemParametersInfo(0x1042,0,p,0); int v=Marshal.ReadInt32(p); Marshal.FreeHGlobal(p); return ok?v:-1; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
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
    [AnimFixUi]::ShowWindow($h, 9) | Out-Null; [AnimFixUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function ById($root, [string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function DiffNow($h) {
    $wr = New-Object AnimFixUi+RECT; [AnimFixUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    function G { $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top)); $g=[System.Drawing.Graphics]::FromImage($bmp); $dc=$g.GetHdc(); [AnimFixUi]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose(); return $bmp }
    $a=G; Start-Sleep -Milliseconds 800; $b=G
    $sum=0.0;$n=0
    for($y=260;$y -lt 620;$y+=5){ for($x=10;$x -lt 80;$x+=4){ $p=$a.GetPixel($x,$y);$q=$b.GetPixel($x,$y); $sum += [Math]::Abs($p.R-$q.R)+[Math]::Abs($p.G-$q.G)+[Math]::Abs($p.B-$q.B); $n++ } }
    $a.Dispose(); $b.Dispose(); return [Math]::Round($sum/$n,2)
}
$fail = 0; $out = New-Object System.Collections.Generic.List[string]
function Check([string]$name, [bool]$ok, [string]$detail) { $script:out.Add(("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}),$name,$detail)); if(-not $ok){$script:fail++} }

try {
    $osAnim = [AnimFixUi]::GetClientAnim()
    Write-Output ("Windows animation effects (SPI_GETCLIENTAREAANIMATION) = {0}" -f $osAnim)

    # 1) OS animations OFF: backdrop must still animate at 1x.
    $app = Start-App @{ backdropAnimated=$true; backdropSpeed=1.0 }; $h=$app.H
    $d1 = DiffNow $h
    Check 'backdrop animates even with OS animations off' ($d1 -gt 0.2) ("frame diff 0.8s = {0} (OS animations={1})" -f $d1, $osAnim)

    # 2) Speed slider via the UI (2.5x) -> faster; it must also work without touching the checkbox.
    Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 800
    $sl = ById $app.Root 'BackdropSpeedSlider'; $rv=$null
    if ($sl -and $sl.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$rv)) { $rv.SetValue(250) }
    Start-Sleep -Milliseconds 700
    Invoke-El (ById $app.Root 'PrimaryButton'); Start-Sleep -Seconds 3
    $d25 = DiffNow $h
    Check 'speed slider 2.5x speeds the animation' ($d25 -gt ($d1 * 1.8)) ("frame diff 1x={0} -> 2.5x={1}" -f $d1, $d25)

    # 3) Animation OFF -> static; then moving the speed slider switches it back ON.
    $app2 = Start-App @{ backdropAnimated=$false; backdropSpeed=1.0 }; $h=$app2.H
    $d0 = DiffNow $h
    Check 'animation off = static' ($d0 -lt 0.15) ("frame diff with animation off = {0}" -f $d0)
    Invoke-El (ById $app2.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app2.Root 'TabCustom'); Start-Sleep -Milliseconds 800
    $sl2 = ById $app2.Root 'BackdropSpeedSlider'; $rv2=$null
    if ($sl2 -and $sl2.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$rv2)) { $rv2.SetValue(200) }
    Start-Sleep -Milliseconds 700
    $chk = ById $app2.Root 'BackdropAnimatedCheck'; $tp=$null; $onNow=$false
    if ($chk -and $chk.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp)) { $onNow = ($tp.Current.ToggleState -eq 'On') }
    Invoke-El (ById $app2.Root 'PrimaryButton'); Start-Sleep -Seconds 3
    $d2 = DiffNow $h
    Check 'moving speed slider turns animation on' ($onNow -and $d2 -gt 0.2) ("checkbox auto-on={0}; frame diff after slider move = {1}" -f $onNow, $d2)

    # 4) Explicit checkbox OFF stops it again.
    Invoke-El (ById $app2.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app2.Root 'TabCustom'); Start-Sleep -Milliseconds 800
    $chk2 = ById $app2.Root 'BackdropAnimatedCheck'
    if ($chk2) { $chk2.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
    Start-Sleep -Milliseconds 600
    Invoke-El (ById $app2.Root 'PrimaryButton'); Start-Sleep -Seconds 3
    $d3 = DiffNow $h
    Check 'unchecking animation stops it' ($d3 -lt 0.15) ("frame diff after uncheck = {0}" -f $d3)
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    $out | ForEach-Object { Write-Output $_ }
    if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) }
}
exit $fail

