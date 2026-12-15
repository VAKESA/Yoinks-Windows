# Targeted regression for the user report "after pressing Save in Кастомизация nothing is saved":
# change accent to violet + palette to ocean (ambient, no glass), press Save, and verify that
# WITHOUT restarting the page still renders the violet accent and the ocean backdrop.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class SaveUi {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
$defaults = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
Write-Settings $defaults
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
$p.Refresh(); $h = $p.MainWindowHandle
[SaveUi]::ShowWindow($h, 9) | Out-Null; [SaveUi]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
function ById([string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function Shot([string]$name) {
    $wr = New-Object SaveUi+RECT; [SaveUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [SaveUi]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
    $bmp.Save("R:\younks\docs\screenshots\save-regression-$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
    return $bmp
}
function Fmt($arr) { return (($arr | ForEach-Object { $_.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) }) -join ',') }
function BgMean($bmp) { $r=0;$g=0;$b=0;$n=0; for($y=260;$y -lt 600;$y+=6){ for($x=10;$x -lt 80;$x+=4){ $q=$bmp.GetPixel($x,$y); $r+=$q.R;$g+=$q.G;$b+=$q.B;$n++ } }; return @([Math]::Round($r/$n,1),[Math]::Round($g/$n,1),[Math]::Round($b/$n,1)) }
function AccentMean($bmp) {
    # Filled primary "Получить форматы" button: sample its left padding away from the label.
    # (The button is enabled once the URL field has text; we set one before opening Settings.)
    $r=0;$g=0;$b=0;$n=0
    for($y=215;$y -lt 250;$y+=3){ for($x=112;$x -lt 200;$x+=3){ $q=$bmp.GetPixel($x,$y); $r+=$q.R;$g+=$q.G;$b+=$q.B;$n++ } }
    return @([Math]::Round($r/$n,1),[Math]::Round($g/$n,1),[Math]::Round($b/$n,1))
}

try {
    # Enable the primary button so its accent fill can be measured (set URL text via UIA).
    $edit = ById 'UrlBox'
    $vp = $null
    if ($edit -and $edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) { $vp.SetValue('https://twitter.com/SpaceX/status/1732824684683784516'); Start-Sleep -Milliseconds 800 }
    $before = Shot 'before'; $b0 = BgMean $before; $c0 = AccentMean $before; $before.Dispose()
    Write-Output ("before: bg RGB [{0}]  button RGB [{1}]" -f (Fmt $b0), (Fmt $c0))

    Invoke-El (ById 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById 'TabCustom'); Start-Sleep -Milliseconds 900
    Invoke-El (ById 'AccentSwatch_7C4DFF'); Start-Sleep -Milliseconds 700
    Invoke-El (ById 'PaletteSwatch_ocean'); Start-Sleep -Milliseconds 800

    # Press Save (the button that is still visible under the dialog).
    $save = ById 'PrimaryButton'
    if (-not $save) { throw 'PrimaryButton not found' }
    Invoke-El $save
    Start-Sleep -Seconds 3
    $after = Shot 'after-save'; $a = BgMean $after; $c1 = AccentMean $after; $after.Dispose()
    Write-Output ("after Save (no restart): bg RGB [{0}] (was [{1}])  button RGB [{2}] (was [{3}])" -f (Fmt $a), (Fmt $b0), (Fmt $c1), (Fmt $c0))

    $saved = Get-Content $settingsPath -Raw | ConvertFrom-Json
    $bgMoved = [Math]::Abs($a[0]-$b0[0]) + [Math]::Abs($a[1]-$b0[1]) + [Math]::Abs($a[2]-$b0[2])
    # Violet fill vs blue fill: red channel rises a lot, green drops.
    $accentShift = [Math]::Abs($c1[0]-$c0[0]) + [Math]::Abs($c1[1]-$c0[1]) + [Math]::Abs($c1[2]-$c0[2])
    $accentViolet = ($c1[0] -gt ($c0[0] + 40)) -and ($c1[1] -lt ($c0[1] - 20))
    $accentOk = $saved.accentColor -eq '#7C4DFF' -and $saved.backdropPalette -eq 'ocean'
    Write-Output ("settings file: accent={0} palette={1}; bg moved {2:0.0} units; button accent moved {3:0.0} units (violet={4})" -f $saved.accentColor, $saved.backdropPalette, $bgMoved, $accentShift, $accentViolet)
    if ($bgMoved -gt 18 -and $accentViolet -and $accentOk) {
        Write-Output 'RESULT: PASS - after Save the page keeps the ocean backdrop and violet accent (did not revert); settings persisted'
    } else {
        Write-Output 'RESULT: FAIL - after Save the rendered appearance reverted or settings were not saved'
    }
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Settings $defaults
}

