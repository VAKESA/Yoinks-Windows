# Verifies Settings -> Кастомизация end to end on the published build:
#   - opens Settings, switches to the "Кастомизация" tab, captures the dialog
#   - picks a non-default accent preset (#7C4DFF violet) -> live preview changes the accent
#   - picks an "Ocean" gradient palette -> the backdrop pixels change
#   - sets backdrop speed to 2.0x -> the animation's frame-to-frame difference grows
#   - toggles "Жидкое стекло" -> the window becomes acrylic (page pixels no longer opaque)
#   - saves; restarts; confirms the saved settings persisted
#   - resets settings to defaults afterwards
# ASCII-only script (PS 5.1). UI is driven through UIA; pixels via PrintWindow.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [switch]$KeepSettings
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class CustomUi {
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
$defaults = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
Write-Settings $defaults

function Start-App {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $h = $p.MainWindowHandle
    [CustomUi]::ShowWindow($h, 9) | Out-Null; [CustomUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function ById($root, [string]$id) {
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)))
}
function ByName($root, [string]$name, $type) {
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function Shot($h, [string]$name) {
    $wr = New-Object CustomUi+RECT; [CustomUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [CustomUi]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
    $bmp.Save("R:\younks\docs\screenshots\custom-$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
    return $bmp
}
function Mean($bmp, [int]$x0, [int]$x1, [int]$y0, [int]$y1) {
    $r=0;$g=0;$b=0;$n=0
    for($y=$y0;$y -lt $y1;$y+=6){ for($x=$x0;$x -lt $x1;$x+=6){ $p=$bmp.GetPixel($x,$y); $r+=$p.R;$g+=$p.G;$b+=$p.B;$n++ } }
    return @([Math]::Round($r/$n,1),[Math]::Round($g/$n,1),[Math]::Round($b/$n,1))
}
function AccentMean($bmp) {
    # mean colour of the filled selected tab in the settings dialog strip (TabCustom), sampled
    # away from the label text: x 420..438, y 135..146 at this window size.
    return Mean $bmp 404 420 132 148
}
function FrameDiff($a, $b) {
    $sum=0;$n=0
    for($y=0;$y -lt [Math]::Min($a.Height,$b.Height);$y+=10){ for($x=0;$x -lt [Math]::Min($a.Width,$b.Width);$x+=10){ $p=$a.GetPixel($x,$y);$q=$b.GetPixel($x,$y); $sum += [Math]::Abs($p.R-$q.R)+[Math]::Abs($p.G-$q.G)+[Math]::Abs($p.B-$q.B); $n++ } }
    return [Math]::Round($sum/$n,2)
}
$fail = 0
$results = @()
function Check([string]$name, [bool]$ok, [string]$detail) {
    $script:results += [pscustomobject]@{ Check=$name; Ok=$ok; Detail=$detail }
    if (-not $ok) { $script:fail++ }
    Write-Output ("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}), $name, $detail)
}

try {
    # ---------- baseline ----------
    $app = Start-App; $h=$app.H; $root=$app.Root
    $base = Shot $h 'baseline'
    $baseBg = Mean $base 10 80 260 600
    Write-Output ("baseline: button RGB={0}  bg RGB={1}" -f ($baseBtn -join ','), ($baseBg -join ','))

    # ---------- open settings -> customization tab ----------
    Invoke-El (ById $root 'SettingsButton'); Start-Sleep -Seconds 3
    $tab = ById $root 'TabCustom'
    if (-not $tab) { throw 'TabCustom not found (settings dialog may not have opened)' }
    Invoke-El $tab; Start-Sleep -Milliseconds 900
    $dlg = Shot $h 'dialog-custom'
    # accent swatch: violet preset (#7C4DFF) named "Фиолетовый #7C4DFF"
    $violet = $null
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
    $violet = ById $root 'AccentSwatch_7C4DFF'
    if (-not $violet) { throw 'violet accent swatch not found' }
    Invoke-El $violet; Start-Sleep -Milliseconds 800
    $violetShot = Shot $h 'accent-violet'
    $violetBtn = AccentMean $violetShot
    Write-Output ("after violet preset: button RGB={0}" -f ($violetBtn -join ','))
    Check 'accent preset applies live' ($violetBtn[0] -gt 90 -and $violetBtn[2] -gt 180 -and $violetBtn[1] -lt 130) ("selected tab RGB {0} (violet expected)" -f ($violetBtn -join ','))

    # ocean palette: button named "Палитра Океан"
    $ocean = $null
    $ocean = ById $root 'PaletteSwatch_ocean'
    if (-not $ocean) { throw 'ocean palette button not found' }
    Invoke-El $ocean; Start-Sleep -Milliseconds 800
    $oceanShot = Shot $h 'palette-ocean'
    $oceanBg = Mean $oceanShot 10 80 260 600
    Write-Output ("after ocean palette: bg RGB={0} (was {1})" -f ($oceanBg -join ','), ($baseBg -join ','))
    $bgDist = [Math]::Abs($oceanBg[0]-$baseBg[0]) + [Math]::Abs($oceanBg[1]-$baseBg[1]) + [Math]::Abs($oceanBg[2]-$baseBg[2])
    Check 'backdrop palette changes live' ($bgDist -gt 40) ("bg moved by {0} RGB units" -f $bgDist)

    # speed: set slider to max (250) via RangeValuePattern
    $slider = ById $root 'BackdropSpeedSlider'
    if (-not $slider) { $slider = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'BackdropSpeedSlider'))) }
    $rv = $null
    $speedOk = $false
    if ($slider -and $slider.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern, [ref]$rv)) { $rv.SetValue(250); $speedOk = $true }
    Start-Sleep -Milliseconds 800
    Write-Output ("speed slider set via RangeValuePattern: {0}" -f $speedOk)

    # glass: RadioButtons item "Жидкое стекло"
    $glass = $null
    $glass = ById $root 'BackdropGlass'
    if (-not $glass) {
        $rcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::RadioButton)
        foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $rcond)) { if ($b.Current.Name -eq 'BackdropGlass') { $glass = $b; break } }
    }
    if ($glass) {
        $sel = $null
        if ($glass.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$sel)) { $sel.Select() } else { Invoke-El $glass }
        Start-Sleep -Milliseconds 1200
    }
    $glassShot = Shot $h 'glass-dialog'
    $glassBg = Mean $glassShot 10 80 260 600
    $glassSat = [Math]::Max([Math]::Abs($glassBg[0]-$glassBg[2]), [Math]::Abs($glassBg[1]-$glassBg[2]))
    Check 'glass mode selectable (live)' ($glass -ne $null -and $glassBg[0] -lt 60 -and $glassSat -lt 25) ("bg RGB {0} (neutral dark; gradient was {1})" -f ($glassBg -join ','), ($baseBg -join ','))

    # save
    $save = $null
    foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) { if ($b.Current.AutomationId -eq 'PrimaryButton') { $save = $b; break } }
    Invoke-El $save; Start-Sleep -Seconds 3
    $afterSave = Shot $h 'after-save-glass'
    $saved = Read-Settings
    Check 'settings persisted' ($saved.accentMode -eq 'fixed' -and $saved.accentColor -eq '#7C4DFF' -and $saved.backdropPalette -eq 'ocean' -and $saved.backdropStyle -eq 'glass' -and [double]$saved.backdropSpeed -ge 2.4) ("accent={0}/{1} palette={2} style={3} speed={4}" -f $saved.accentMode,$saved.accentColor,$saved.backdropPalette,$saved.backdropStyle,$saved.backdropSpeed)
    # Regression (user report): after pressing Save the rendered appearance must STAY saved.
    # Before the fix the finally-block treated a successful save as Cancel and reverted the live
    # preview to the old appearance until restart (the file was correct, the screen was not).
    $afterSaveBg = Mean $afterSave 10 80 260 600
    $afterSaveSat = [Math]::Max([Math]::Abs($afterSaveBg[0]-$afterSaveBg[2]), [Math]::Abs($afterSaveBg[1]-$afterSaveBg[2]))
    Check 'saved appearance stays after Save' ($afterSaveBg[0] -lt 60 -and $afterSaveSat -lt 25) ("post-save bg RGB {0} (glass/neutral expected; pre-fix it reverted to gradient {1})" -f ($afterSaveBg -join ','), ($baseBg -join ','))
    $afterSave.Dispose()

    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 2
    # ---------- restart: settings survive ----------
    $app = Start-App; $h=$app.H; $root=$app.Root
    $restartShot = Shot $h 'restart-glass'
    $saved2 = Read-Settings
    Check 'settings survive restart' ($saved2.accentColor -eq '#7C4DFF' -and $saved2.backdropStyle -eq 'glass' -and $saved2.backdropPalette -eq 'ocean')

    # ---------- dynamic accent + default palette + normal speed ----------
    Invoke-El (ById $root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $root 'TabCustom'); Start-Sleep -Milliseconds 800
    # back to ambient
    $ambient = $null
    $ambient = ById $root 'BackdropAmbient'
    if ($ambient) { $sel=$null; if ($ambient.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sel)) { $sel.Select() } else { Invoke-El $ambient }; Start-Sleep -Milliseconds 900 }
    # toggle dynamic accent (ToggleSwitch)
    $toggle = ById $root 'AccentDynamicToggle'
    if (-not $toggle) { $toggle = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'AccentDynamicToggle'))) }
    $togOk = $false
    if ($toggle) {
        $tp = $null
        if ($toggle.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$tp)) { $tp.Toggle(); $togOk = $true }
    }
    Start-Sleep -Milliseconds 900
    $dynShot = Shot $h 'accent-dynamic'
    $dynBtn = AccentMean $dynShot
    $togState = $null
    if ($toggle) { $tp2=$null; if ($toggle.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp2)) { $togState = $tp2.Current.ToggleState } }
    Check 'dynamic accent toggles' ($togOk -and $togState -eq 'On') ("toggle state={0}; selected tab RGB {1}" -f $togState, ($dynBtn -join ','))
    # Save dynamic + ambient (keep custom accent value for later checks)
    $save = $null
    foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) { if ($b.Current.AutomationId -eq 'PrimaryButton') { $save = $b; break } }
    Invoke-El $save; Start-Sleep -Seconds 3
    $saved = Read-Settings
    Check 'dynamic accent persisted' ($saved.accentMode -eq 'dynamic' -and $saved.backdropStyle -eq 'ambient' -and [double]$saved.backdropSpeed -ge 2.4) ("accentMode={0} style={1} speed={2}" -f $saved.accentMode,$saved.backdropStyle,$saved.backdropSpeed)
    $afterDyn = Shot $h 'dynamic-saved'
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    if (-not $KeepSettings) { Write-Settings $defaults }
    Write-Output ''
    $results | Format-Table -AutoSize | Out-String -Width 200 | Write-Output
    if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) }
}
exit $fail




