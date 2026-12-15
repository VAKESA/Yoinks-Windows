# Captures the glass tuning panel in Settings and a light-theme glass page for the docs.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class GlassShot {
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
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='glass';
    glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
function Shot($h, [string]$name, [bool]$screen) {
    $wr = New-Object GlassShot+RECT; [GlassShot]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    if ($screen) { $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($wr.Left,$wr.Top,0,0,$bmp.Size); $g.Dispose() }
    else { $g=[System.Drawing.Graphics]::FromImage($bmp); $dc=$g.GetHdc(); [GlassShot]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose() }
    $bmp.Save("R:\younks\docs\screenshots\glass-$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
    return $bmp
}
function ById($root, [string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
try {
    # ---- dark: dialog with glass panel visible ----
    Write-Settings $base
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 2
    Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks | Select-Object -First 1; $p.Refresh(); $h=$p.MainWindowHandle
    [GlassShot]::ShowWindow($h,9)|Out-Null; [GlassShot]::SetForegroundWindow($h)|Out-Null; Start-Sleep -Seconds 2
    $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
    Invoke-El (ById $root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $root 'TabCustom'); Start-Sleep -Milliseconds 900
    # scroll to the glass panel
    foreach ($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
        $sp=$null; if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$sp) -and $sp.Current.VerticallyScrollable) { $sp.SetScrollPercent(-1, 62); Start-Sleep -Milliseconds 700; break }
    }
    $d = Shot $h 'tuning-dialog-dark' $false; $d.Dispose()
    # list the glass controls that are exposed
    $ids = @('GlassBrightnessSlider','GlassTransparencySlider','GlassContrastSlider','GlassDensityThin','GlassDensityBase','GlassDensityDense','GlassTintNeutral','GlassTintAccent','GlassTintWarm','GlassTintCool','GlassResetButton')
    $found = @(); foreach ($id in $ids) { if (ById $root $id) { $found += $id } }
    Write-Output ("glass controls found in dialog: {0}" -f ($found -join ', '))
    Invoke-El (ById $root 'CloseButton'); Start-Sleep -Seconds 2
    $live = Shot $h 'page-dark' $true; $q=$live.GetPixel(20,500); Write-Output ("dark glass page bg: {0},{1},{2}" -f $q.R,$q.G,$q.B); $live.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 2

    # ---- light theme glass ----
    $s = $base.Clone(); $s.theme='Light'; $s.glassBrightness=70; Write-Settings $s
    Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks | Select-Object -First 1; $p.Refresh(); $h=$p.MainWindowHandle
    [GlassShot]::ShowWindow($h,9)|Out-Null; [GlassShot]::SetForegroundWindow($h)|Out-Null; Start-Sleep -Seconds 2
    $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
    Invoke-El (ById $root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $root 'TabCustom'); Start-Sleep -Milliseconds 900
    foreach ($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
        $sp=$null; if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$sp) -and $sp.Current.VerticallyScrollable) { $sp.SetScrollPercent(-1, 62); Start-Sleep -Milliseconds 700; break }
    }
    $l = Shot $h 'tuning-dialog-light' $false; $l.Dispose()
    Invoke-El (ById $root 'CloseButton'); Start-Sleep -Seconds 2
    $light = Shot $h 'page-light' $true; $q=$light.GetPixel(20,500); $c=$light.GetPixel(450,138); Write-Output ("light glass page bg: {0},{1},{2}; card {3},{4},{5}" -f $q.R,$q.G,$q.B,$c.R,$c.G,$c.B); $light.Dispose()
    Write-Output 'RESULT: captured'
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Settings @{ schemaVersion=1; theme='Auto'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true; window=@{ x=140; y=100; width=900; height=720; isMaximized=$false } }
}
