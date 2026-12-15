# Verifies the sun/moon theme toggle: one click must flip the rendered theme, update the button's
# accessible label (which follows the action), and persist the choice to settings.json.
# ASCII only.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [string]$OutDir = 'R:\younks\docs\screenshots'
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class TW {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
@{ schemaVersion=1; theme='Auto'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
   window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } } | ConvertTo-Json -Depth 5 | Set-Content $settingsPath -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output 'ERROR: app did not start'; exit 1 }
$p.Refresh(); $hwnd = $p.MainWindowHandle
[TW]::ShowWindow($hwnd, 9) | Out-Null; [TW]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
function ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
$toggle = ById 'ThemeToggleButton'
if (-not $toggle) { Write-Output 'ERROR: ThemeToggleButton not found'; exit 1 }
function Shot([string]$name) {
    $r = New-Object TW+RECT; [TW]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [TW]::PrintWindow($hwnd, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
    $path = Join-Path $OutDir $name
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bg = $bmp.GetPixel([int]($w * 0.5), [int]($h * 0.65))
    $bmp.Dispose()
    return @{ Path = $path; R = $bg.R; G = $bg.G; B = $bg.B }
}
# With the aurora background the sampled pixel is a coloured ribbon, not a flat page colour;
# distinguish by overall brightness instead of individual channels.
function ThemeName([int]$r, [int]$g, [int]$b) { if (($r + $g + $b) -lt 300) { 'Dark' } else { 'Light' } }

$a = Shot 'theme-toggle-1-start.png'
$nameBefore = $toggle.Current.Name
Write-Output ("start : theme={0} bg={1},{2},{3}  button='{4}'" -f (ThemeName $a.R $a.G $a.B), $a.R, $a.G, $a.B, $nameBefore)

$inv = $toggle.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
$inv.Invoke()
Start-Sleep -Seconds 2

$b = Shot 'theme-toggle-2-after.png'
$toggle = ById 'ThemeToggleButton'
$nameAfter = $toggle.Current.Name
$saved = (Get-Content $settingsPath -Raw | ConvertFrom-Json).theme
Write-Output ("after1: theme={0} bg={1},{2},{3}  button='{4}'  settings.theme={5}" -f (ThemeName $b.R $b.G $b.B), $b.R, $b.G, $b.B, $nameAfter, $saved)

$ok1 = ((ThemeName $a.R $a.G $a.B) -ne (ThemeName $b.R $b.G $b.B))
$ok2 = ($nameBefore -ne $nameAfter)
$ok3 = ($saved -eq 'Light' -or $saved -eq 'Dark')

$toggle.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Start-Sleep -Seconds 2
$c = Shot 'theme-toggle-3-back.png'
$toggle = ById 'ThemeToggleButton'
$nameBack = $toggle.Current.Name
$saved2 = (Get-Content $settingsPath -Raw | ConvertFrom-Json).theme
Write-Output ("after2: theme={0} bg={1},{2},{3}  button='{4}'  settings.theme={5}" -f (ThemeName $c.R $c.G $c.B), $c.R, $c.G, $c.B, $nameBack, $saved2)
$ok4 = ((ThemeName $c.R $c.G $c.B) -eq (ThemeName $a.R $a.G $a.B))

Write-Output ''
Write-Output ("flips rendered theme : {0}" -f $ok1)
Write-Output ("label follows action : {0}" -f $ok2)
Write-Output ("persisted to settings: {0}" -f $ok3)
Write-Output ("second click returns : {0}" -f $ok4)

Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
if ($ok1 -and $ok2 -and $ok3 -and $ok4) { Write-Output 'RESULT: PASS'; exit 0 }
Write-Output 'RESULT: FAIL'; exit 1
