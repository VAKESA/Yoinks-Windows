# Verifies the glass fine-tuning sliders in Settings -> Кастомизация -> Жидкое стекло on the
# published build, using real screen captures (DWM acrylic blur is not visible in PrintWindow).
#   brightness 0 vs 100 -> the page gets visibly lighter
#   transparency 0 vs 100 -> cards become more transparent (pixel at the card approaches the bg)
#   contrast 0 vs 100 -> card/border density changes
#   density / tint radios -> persisted and applied (attach stays active)
#   reset button -> back to defaults
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class GlassTuneUi {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
function Read-Settings { return Get-Content $settingsPath -Raw | ConvertFrom-Json }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='glass';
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
    [GlassTuneUi]::ShowWindow($h, 9) | Out-Null; [GlassTuneUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function ById($root, [string]$id) {
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)))
}
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function Set-Range($root, [string]$id, [double]$val) {
    $el = ById $root $id
    if (-not $el) { return $false }
    $rv = $null
    if ($el.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern, [ref]$rv)) { $rv.SetValue($val); return $true }
    return $false
}
function Capture($h, [string]$name) {
    $wr = New-Object GlassTuneUi+RECT; [GlassTuneUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($wr.Left, $wr.Top, 0, 0, $bmp.Size); $g.Dispose()
    $bmp.Save("R:\younks\docs\screenshots\glass-tune-$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
    return $bmp
}
function Mean($bmp, [int]$x0, [int]$x1, [int]$y0, [int]$y1) {
    $r=0;$g=0;$b=0;$n=0
    for($y=$y0;$y -lt $y1;$y+=5){ for($x=$x0;$x -lt $x1;$x+=5){ $p=$bmp.GetPixel($x,$y); $r+=$p.R;$g+=$p.G;$b+=$p.B;$n++ } }
    return @([Math]::Round($r/$n,1),[Math]::Round($g/$n,1),[Math]::Round($b/$n,1))
}
function Fmt($a) { return (($a | ForEach-Object { $_.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) }) -join ',') }
$fail=0
$results=@()
function Check([string]$name, [bool]$ok, [string]$detail) {
    $script:results += [pscustomobject]@{ Check=$name; Ok=$ok; Detail=$detail }
    if (-not $ok) { $script:fail++ }
    Write-Output ("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}), $name, $detail)
}

# Note: ContentDialog dims the page behind it (smoke layer), so pixel measurements are only
# meaningful after the dialog has closed. The helper below opens Settings -> Кастомизация,
# applies one change, presses Save, waits, then captures the page without the dialog.
function Apply-GlassChange($app, [scriptblock]$change, [string]$tag) {
    Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 900
    & $change
    Start-Sleep -Milliseconds 800
    $save = ById $app.Root 'PrimaryButton'
    Invoke-El $save
    Start-Sleep -Seconds 3
    $shot = Capture $app.H $tag
    return $shot
}

try {
    # ---- baseline glass at defaults (after startup, no dialog) ----
    $app = Start-App @{ glassBrightness=60; glassContrast=60; glassTransparency=50; glassDensity='base'; glassTint='neutral' }; $h=$app.H
    $a = Capture $h 'default'; $aBg = Mean $a 10 80 300 600; $aCard = Mean $a 120 300 130 160; $a.Dispose()
    Write-Output ("glass default (brightness 60): page bg {0}; card {1}" -f (Fmt $aBg), (Fmt $aCard))

    # ---- brightness 0 then 100 ----
    $b0 = Apply-GlassChange $app { Set-Range $app.Root 'GlassBrightnessSlider' 0 | Out-Null } 'bright0'
    $b0Bg = Mean $b0 10 80 300 600; $b0.Dispose()
    $b100 = Apply-GlassChange $app { Set-Range $app.Root 'GlassBrightnessSlider' 100 | Out-Null } 'bright100'
    $b100Bg = Mean $b100 10 80 300 600; $b100.Dispose()
    $bLum0 = $b0Bg[0]+$b0Bg[1]+$b0Bg[2]; $bLum100 = $b100Bg[0]+$b100Bg[1]+$b100Bg[2]
    Write-Output ("brightness 0 -> bg {0}; brightness 100 -> bg {1}" -f (Fmt $b0Bg), (Fmt $b100Bg))
    Check 'brightness slider brightens the glass' ($bLum100 -gt ($bLum0 + 40)) ("page luminance {0} -> {1} (sum RGB)" -f [Math]::Round($bLum0,1), [Math]::Round($bLum100,1))

    # ---- transparency: card body vs page backdrop (dark card over glass, sample inside the
    # link card between the title and the field, away from text). ----
    $t0 = Apply-GlassChange $app { Set-Range $app.Root 'GlassBrightnessSlider' 60 | Out-Null; Set-Range $app.Root 'GlassTransparencySlider' 0 | Out-Null } 'trans0'
    $t0Card = Mean $t0 420 470 130 142; $t0Bg = Mean $t0 10 80 300 600; $t0.Dispose()
    $t100 = Apply-GlassChange $app { Set-Range $app.Root 'GlassTransparencySlider' 100 | Out-Null } 'trans100'
    $t100Card = Mean $t100 420 470 130 142; $t100Bg = Mean $t100 10 80 300 600; $t100.Dispose()
    $d0 = [Math]::Abs(($t0Card[0]+$t0Card[1]+$t0Card[2]) - ($t0Bg[0]+$t0Bg[1]+$t0Bg[2]))
    $d100 = [Math]::Abs(($t100Card[0]+$t100Card[1]+$t100Card[2]) - ($t100Bg[0]+$t100Bg[1]+$t100Bg[2]))
    Write-Output ("transparency 0: card {0} bg {1} diff {2}; transparency 100: card {3} bg {4} diff {5}" -f (Fmt $t0Card),(Fmt $t0Bg),[Math]::Round($d0,1),(Fmt $t100Card),(Fmt $t100Bg),[Math]::Round($d100,1))
    $card0Sum = $t0Card[0]+$t0Card[1]+$t0Card[2]; $card100Sum = $t100Card[0]+$t100Card[1]+$t100Card[2]
    Check 'transparency changes card + glass opacity' ([Math]::Abs($card0Sum - $card100Sum) -gt 30) ("card luminance {0} (opaque) -> {1} (clear); card-vs-bg {2} -> {3}" -f [Math]::Round($card0Sum,1), [Math]::Round($card100Sum,1), [Math]::Round($d0,1), [Math]::Round($d100,1))

    # ---- contrast: card density at fixed transparency ----
    $c0 = Apply-GlassChange $app { Set-Range $app.Root 'GlassTransparencySlider' 50 | Out-Null; Set-Range $app.Root 'GlassContrastSlider' 0 | Out-Null } 'contrast0'
    $c0Card = Mean $c0 300 600 155 165; $c0.Dispose()
    $c100 = Apply-GlassChange $app { Set-Range $app.Root 'GlassContrastSlider' 100 | Out-Null } 'contrast100'
    $c100Card = Mean $c100 300 600 155 165; $c100.Dispose()
    $cDelta = [Math]::Abs(($c100Card[0]+$c100Card[1]+$c100Card[2]) - ($c0Card[0]+$c0Card[1]+$c0Card[2]))
    Write-Output ("contrast 0 card {0}; contrast 100 card {1}" -f (Fmt $c0Card), (Fmt $c100Card))
    Check 'contrast changes card density' ($cDelta -gt 12) ("card luminance moved {0} (sum RGB)" -f [Math]::Round($cDelta,1))

    # ---- density + tint radios (dense / warm, brightness 80) ----
    $warmShot = Apply-GlassChange $app { Set-Range $app.Root 'GlassBrightnessSlider' 80 | Out-Null; $d=ById $app.Root 'GlassDensityDense'; if($d){$s=$null; if($d.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$s)){$s.Select()}else{Invoke-El $d}}; $w=ById $app.Root 'GlassTintWarm'; if($w){$s=$null; if($w.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$s)){$s.Select()}else{Invoke-El $w}} } 'warm-dense'
    $warmBg = Mean $warmShot 10 80 300 600; $warmShot.Dispose()
    Write-Output ("dense+warm brightness 80: bg {0}" -f (Fmt $warmBg))
    Check 'tint warm shifts to warm hue' (($warmBg[0] - $warmBg[2]) -gt 6) ("R-B = {0} (bg {1})" -f [Math]::Round($warmBg[0]-$warmBg[2],1), (Fmt $warmBg))

    $saved = Read-Settings
    Check 'glass tuning persisted' ([double]$saved.glassBrightness -eq 80 -and [double]$saved.glassContrast -eq 100 -and $saved.glassDensity -eq 'dense' -and $saved.glassTint -eq 'warm' -and [double]$saved.glassTransparency -eq 50) ("brightness={0} transparency={1} contrast={2} density={3} tint={4}" -f $saved.glassBrightness,$saved.glassTransparency,$saved.glassContrast,$saved.glassDensity,$saved.glassTint)

    # no dialog is open now: capture after Save directly (the Apply-GlassChange already did) and
    # compare with the same settings after a restart — the appearance must persist.
    $liveAfterSave = Capture $h 'after-save'; $as = Mean $liveAfterSave 10 80 300 600; $liveAfterSave.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 2
    $app2 = Start-App @{ glassBrightness=80; glassContrast=100; glassDensity='dense'; glassTint='warm'; glassTransparency=50 }
    $r = Capture $app2.H 'restart'; $rBg = Mean $r 10 80 300 600; $r.Dispose()
    $moved = [Math]::Abs($as[0]-$rBg[0]) + [Math]::Abs($as[1]-$rBg[1]) + [Math]::Abs($as[2]-$rBg[2])
    Write-Output ("after Save bg {0}; after restart {1}" -f (Fmt $as), (Fmt $rBg))
    Check 'glass look stays after Save (matches restart)' ($moved -lt 15) ("post-save {0} vs restart {1} (moved {2})" -f (Fmt $as), (Fmt $rBg), [Math]::Round($moved,1))

    $saved2 = Read-Settings
    Check 'glass tuning survives restart' ($saved2.glassDensity -eq 'dense' -and $saved2.glassTint -eq 'warm' -and [double]$saved2.glassBrightness -eq 80) ("density={0} tint={1} brightness={2}" -f $saved2.glassDensity,$saved2.glassTint,$saved2.glassBrightness)
    $log = Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $attached = (Get-Content $log.FullName | Select-String -Pattern 'TunableAcrylic: attached' | Select-Object -Last 1)
    Check 'acrylic controller attached' ($attached -ne $null -and $attached.Line -match 'state=Active') ("{0}" -f $(if($attached){$attached.Line.Trim()}else{'no attach log'}))
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 2

    # ---- reset button ----
    $app3 = Start-App @{ glassBrightness=20; glassContrast=10; glassDensity='thin'; glassTint='cool' }
    Invoke-El (ById $app3.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app3.Root 'TabCustom'); Start-Sleep -Milliseconds 900
    $reset = ById $app3.Root 'GlassResetButton'; Invoke-El $reset; Start-Sleep -Milliseconds 900
    $save = ById $app3.Root 'PrimaryButton'; Invoke-El $save; Start-Sleep -Seconds 3
    $saved3 = Read-Settings
    Check 'reset restores glass defaults' ([double]$saved3.glassBrightness -eq 60 -and [double]$saved3.glassTransparency -eq 50 -and [double]$saved3.glassContrast -eq 60 -and $saved3.glassDensity -eq 'base' -and $saved3.glassTint -eq 'neutral') ("brightness={0} transparency={1} contrast={2} density={3} tint={4}" -f $saved3.glassBrightness,$saved3.glassTransparency,$saved3.glassContrast,$saved3.glassDensity,$saved3.glassTint)
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Settings @{ schemaVersion=1; theme='Auto'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true; window=@{ x=140; y=100; width=900; height=720; isMaximized=$false } }
    Write-Output ''
    $results | Format-Table -AutoSize | Out-String -Width 200 | Write-Output
    if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) }
}
exit $fail


