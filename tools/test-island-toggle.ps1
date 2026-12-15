# Verifies the "Уведомление о загрузке" toggle: visible in Кастомизация, saving it persists
# completionToast; with completionToast=false the preview island does NOT appear.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class ToastUi {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    public static IntPtr FindIsland(uint pid, long main) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid && h.ToInt64() != main && IsWindowVisible(h)) {
                var c = new StringBuilder(128); GetClassName(h, c, 128);
                if (c.ToString().Contains("WinUIDesktopWin32WindowClass")) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
'@
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
function Read-Settings { return Get-Content $settingsPath -Raw | ConvertFrom-Json }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
    completionToast=$false; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
function Start-App([bool]$toast) {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $s = $base.Clone(); $s['completionToast'] = $toast; Write-Settings $s
    $env:YOINKS_ISLAND_PREVIEW='1'; Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Milliseconds 1300; $env:YOINKS_ISLAND_PREVIEW=''
    Start-Sleep -Seconds 8
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $h = $p.MainWindowHandle
    [ToastUi]::ShowWindow($h, 9) | Out-Null; [ToastUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    return @{ P=$p; H=$h; Root=[System.Windows.Automation.AutomationElement]::FromHandle($h) }
}
function ById($root, [string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }
$fail=0; $out=New-Object System.Collections.Generic.List[string]
function Check([string]$name,[bool]$ok,[string]$detail){ $script:out.Add(("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}),$name,$detail)); if(-not $ok){$script:fail++} }
try {
    # 1) toast disabled -> preview must not show the island
    $app = Start-App $false
    Start-Sleep -Seconds 3
    $ih = [ToastUi]::FindIsland([uint32]$app.P.Id, [int64]$app.H)
    Check 'completionToast=false suppresses the island' ($ih -eq [IntPtr]::Zero) ("island window: {0}" -f $(if($ih -eq [IntPtr]::Zero){'none'}else{'VISIBLE'}))

    # 2) open settings -> customisation -> scroll to the bottom -> checkbox visible & unchecked -> toggle -> save
    Invoke-El (ById $app.Root 'SettingsButton'); Start-Sleep -Seconds 3
    Invoke-El (ById $app.Root 'TabCustom'); Start-Sleep -Milliseconds 900
    $chk = ById $app.Root 'CompletionToastCheck'
    $scrolls = $app.Root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($e in $scrolls) { $sp=$null; if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$sp) -and $sp.Current.VerticallyScrollable) { $sp.SetScrollPercent(-1, 100); break } }
    Start-Sleep -Milliseconds 900
    $chk = ById $app.Root 'CompletionToastCheck'
    $state = 'missing'
    if ($chk) { $tp=$null; if ($chk.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp)) { $state = $tp.Current.ToggleState.ToString() } }
    Check 'toggle present in customization tab and off for false' ($state -eq 'Off') ("CompletionToastCheck state={0}" -f $state)
    # screenshot of the dialog section
    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap(900, 760); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen(100,60,0,0,$bmp.Size); $g.Dispose()
    $bmp.Save('R:\younks\docs\screenshots\island-settings-toggle.png', [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    if ($chk) { $chk.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
    Start-Sleep -Milliseconds 600
    Invoke-El (ById $app.Root 'PrimaryButton'); Start-Sleep -Seconds 4
    $saved = Read-Settings
    Check 'toggle saved to settings.json' ($saved.completionToast -eq $true) ("completionToast={0}" -f $saved.completionToast)
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force

    # 3) now enabled -> preview island appears
    $app2 = Start-App $true
    $ih2 = [IntPtr]::Zero
    for ($i=0; $i -lt 40 -and $ih2 -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 150; $ih2 = [ToastUi]::FindIsland([uint32]$app2.P.Id, [int64]$app2.H) }
    Check 'completionToast=true shows the island' ($ih2 -ne [IntPtr]::Zero) ("island window: {0}" -f $(if($ih2 -ne [IntPtr]::Zero){'shown'}else{'none'}))
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    $out | ForEach-Object { Write-Output $_ }
    if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) }
}
exit $fail

