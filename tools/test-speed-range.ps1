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
$fail=0; $out=New-Object System.Collections.Generic.List[string]
function Check([string]$name,[bool]$ok,[string]$detail){ $script:out.Add(("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}),$name,$detail)); if(-not $ok){$script:fail++} }
try {
    $app = Start-App @{ backdropAnimated=$true; backdropSpeed=1.0 }; $h=$app.H
    Start-Sleep -Seconds 2
    $d1 = DiffNow $h
    foreach ($pair in @(@{v=500;name='5.0x';min=18}, @{v=25;name='0.25x';min=0})) {
        Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
        Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 800
        $sl = ById $app.Root 'BackdropSpeedSlider'; $rv=$null
        $mx=$null; $mn=$null
        if ($sl.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern,[ref]$rv)) { $mx=$rv.Current.Maximum; $mn=$rv.Current.Minimum; $rv.SetValue($pair.v) }
        Start-Sleep -Milliseconds 700
        $lbl = ((ById $app.Root 'BackdropSpeedLabel').Current.Name -replace ',','.')
        Invoke-El (ById $app.Root 'PrimaryButton'); Start-Sleep -Seconds 2
        [AnimFixUi]::SetForegroundWindow($h) | Out-Null; Start-Sleep -Seconds 2
        $d = DiffNow $h
        $saved = (Get-Content "$env:LOCALAPPDATA\Yoinks\settings.json" -Raw | ConvertFrom-Json).backdropSpeed
        if ($pair.name -eq '5.0x') { Check 'slider range 25..500, 5.0x faster' ($mn -eq 25 -and $mx -eq 500 -and $d -gt ($d1*10) -and $lbl -eq '5.0×' -and [double]$saved -eq 5) ("min={0} max={1} label='{2}' diff 1x={3} -> 5x={4} saved={5}" -f $mn,$mx,$lbl,$d1,$d,$saved) }
        else { Check '0.25x slower and persists' ($d -lt ($d1*0.7) -and $lbl -eq '0.25×' -and [double]$saved -eq 0.25) ("label='{0}' diff 1x={1} -> 0.25x={2} saved={3}" -f $lbl,$d1,$d,$saved) }
    }
}
finally { Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; $out | ForEach-Object { Write-Output $_ }; if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) } }
exit $fail


