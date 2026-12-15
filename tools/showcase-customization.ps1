# Captures showcase screenshots of the personalisation feature and verifies Cancel reverts live
# preview. ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class ShowUi {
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
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
function Start-App([hashtable]$settings) {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $s = $base.Clone(); foreach ($k in $settings.Keys) { $s[$k] = $settings[$k] }
    Write-Settings $s
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $h = $p.MainWindowHandle
    [ShowUi]::ShowWindow($h, 9) | Out-Null; [ShowUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function Shot($h, [string]$name) {
    $wr = New-Object ShowUi+RECT; [ShowUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [ShowUi]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
    $bmp.Save("R:\younks\docs\screenshots\custom-$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
    return $bmp
}
function ById($root, [string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
function Mean($bmp, [int]$x0, [int]$x1, [int]$y0, [int]$y1) {
    $r=0;$g=0;$b=0;$n=0
    for($y=$y0;$y -lt $y1;$y+=4){ for($x=$x0;$x -lt $x1;$x+=4){ $p=$bmp.GetPixel($x,$y); $r+=$p.R;$g+=$p.G;$b+=$p.B;$n++ } }
    return @([Math]::Round($r/$n,1),[Math]::Round($g/$n,1),[Math]::Round($b/$n,1))
}

# --- showcase: each palette (dark + one light), plus accent presets and dynamic accent ---
try {
    foreach ($pal in @('ocean','aurora','sunset','monochrome')) {
        $app = Start-App @{ backdropPalette=$pal; theme='Dark' }; $h=$app.H
        $bmp = Shot $h "showcase-$pal-dark"; $bmp.Dispose()
        Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1
    }
    $app = Start-App @{ backdropPalette='ocean'; theme='Light' }; $h=$app.H
    $bmp = Shot $h 'showcase-ocean-light'; $bmp.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1

    # accent showcase: violet accent + ocean palette (dark)
    $app = Start-App @{ backdropPalette='ocean'; accentColor='#7C4DFF'; accentMode='fixed'; theme='Dark' }; $h=$app.H
    $bmp = Shot $h 'showcase-accent-violet'; $bmp.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1

    # dynamic accent (follows the palette)
    $app = Start-App @{ backdropPalette='sunset'; accentMode='dynamic'; theme='Dark' }; $h=$app.H
    $bmp = Shot $h 'showcase-accent-dynamic-sunset'; $bmp.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1

    $app = Start-App @{ backdropPalette='sunset'; accentMode='dynamic'; theme='Light' }; $h=$app.H
    $bmp = Shot $h 'showcase-accent-dynamic-sunset-light'; $bmp.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1

    # --- Cancel reverts live preview: open, change accent+palette, press Cancel, verify saved state is intact ---
    $app = Start-App @{ backdropPalette='default'; accentColor='#0071E3'; accentMode='fixed'; theme='Dark' }; $h=$app.H; $root=$app.Root
    $before = Shot $h 'cancel-before'; $beforeBg = Mean $before 10 80 260 600; $before.Dispose()
    Invoke-El (ById $root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $root 'TabCustom'); Start-Sleep -Milliseconds 800
    Invoke-El (ById $root 'AccentSwatch_7C4DFF'); Start-Sleep -Milliseconds 600
    Invoke-El (ById $root 'PaletteSwatch_ocean'); Start-Sleep -Milliseconds 600
    $preview = Shot $h 'cancel-preview'; $previewBg = Mean $preview 10 80 260 600; $preview.Dispose()
    $cancel = ById $root 'CloseButton'
    Invoke-El $cancel; Start-Sleep -Seconds 3
    $after = Shot $h 'cancel-after'; $afterBg = Mean $after 10 80 260 600; $after.Dispose()
    $saved = Read-Settings
    $previewDist = [Math]::Abs($previewBg[0]-$beforeBg[0]) + [Math]::Abs($previewBg[1]-$beforeBg[1]) + [Math]::Abs($previewBg[2]-$beforeBg[2])
    $afterDist = [Math]::Abs($afterBg[0]-$beforeBg[0]) + [Math]::Abs($afterBg[1]-$beforeBg[1]) + [Math]::Abs($afterBg[2]-$beforeBg[2])
    Write-Output ("cancel: before bg={0}; preview bg={1} (moved {2}); after cancel bg={3} (moved {4})" -f ($beforeBg -join ','), ($previewBg -join ','), $previewDist, ($afterBg -join ','), $afterDist)
    if ($previewDist -gt 30 -and $afterDist -lt 10 -and $saved.backdropPalette -eq 'default' -and $saved.accentColor -eq '#0071E3') {
        Write-Output 'RESULT: PASS - live preview applied, Cancel restored the previous appearance and settings untouched'
    } else {
        Write-Output 'RESULT: FAIL'
    }
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Settings $base
}

