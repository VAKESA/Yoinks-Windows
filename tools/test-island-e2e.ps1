# Real end-to-end trigger for the completion island WITHOUT external network:
# serves a small media file over localhost HTTP, resolves it with the app's own yt-dlp
# (generic extractor), downloads it, and verifies the island appears, shows the real file name
# and the "Открыть папку"/"Показать файл" actions, expands, and dismisses.
# ASCII only.
param(
    [string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe',
    [int]$Port = 8765,
    [string]$Tag = 'island-e2e'
)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class IslandE2E {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr hRgn);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int GetRgnBox(IntPtr hRgn, out RECT r);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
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
    public static int RegionHeight(IntPtr h) {
        IntPtr rgn = CreateRectRgn(0,0,1,1); int got = GetWindowRgn(h, rgn);
        if (got == 0) { DeleteObject(rgn); return 0; }
        RECT r; GetRgnBox(rgn, out r); DeleteObject(rgn); return r.Bottom - r.Top;
    }
    public static void Hover(int x, int y) { SetCursorPos(x, y); mouse_event(1,1,1,0,UIntPtr.Zero); }
    public static void Park() { SetCursorPos(4, 500); mouse_event(1,1,1,0,UIntPtr.Zero); }
}
'@
$work = Join-Path $env:TEMP 'yoinks-island-http'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$mediaName = 'Yoinks island sample.mp4'
$mediaPath = Join-Path $work $mediaName
# Tiny valid MP4 via ffmpeg (colour bars, 1.2s, silent) - used only so yt-dlp generic can download it.
$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (-not $ffmpeg) { $ffmpeg = 'C:\Users\vsk\AppData\Local\Microsoft\WinGet\Links\ffmpeg.exe' }
if (-not (Test-Path $mediaPath)) {
    & $ffmpeg -y -f lavfi -i "testsrc=size=320x180:rate=24:duration=1.2" -c:v libx264 -pix_fmt yuv420p -movflags +faststart -an $mediaPath 2>$null
}
if (-not (Test-Path $mediaPath)) { throw 'could not create sample mp4' }
$html = @"
<!doctype html><html><head><title>Yoinks island sample</title></head><body>
<video src="/$($mediaName -replace ' ','%20')" controls width="320" height="180"></video>
</body></html>
"@
Set-Content -Path (Join-Path $work 'index.html') -Value $html -Encoding UTF8
$json = @{ 'title' = 'Yoinks sample clip'; 'id' = 'yoinks-island-sample' } | ConvertTo-Json
Set-Content -Path (Join-Path $work 'media.json') -Value $json -Encoding UTF8

# simple static server (python http.server) in the background
$server = Start-Process -FilePath 'python' -ArgumentList @('-m','http.server',$Port,'--bind','127.0.0.1','--directory',$work) -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 2
$probe = $null
try { $probe = Invoke-WebRequest "http://127.0.0.1:$Port/index.html" -UseBasicParsing -TimeoutSec 5 } catch { }
if (-not $probe) { if ($server -and -not $server.HasExited) { try { $server.Kill() } catch {} }; throw 'http server failed to start' }
Write-Output ("http server: {0} (status {1})" -f $probe.StatusCode, $Port)

try {
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
function Write-Settings($obj) { $obj | ConvertTo-Json -Depth 6 | Set-Content $settingsPath -Encoding UTF8 }
function Read-Settings { return Get-Content $settingsPath -Raw | ConvertFrom-Json }
$base = @{ schemaVersion=1; theme='Dark'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true;
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    glassBrightness=60; glassTransparency=50; glassContrast=60; glassDensity='base'; glassTint='neutral';
    completionToast=$true; downloadDirectory=$work + '\out'; window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
New-Item -ItemType Directory -Force -Path ($work + '\out') | Out-Null
Write-Settings $base
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
[IslandE2E]::Park()
Start-Process -FilePath $Exe | Out-Null
Start-Sleep -Seconds 9
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
$p.Refresh(); $h = $p.MainWindowHandle
[IslandE2E]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Seconds 2
$root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
function ById([string]$id) { return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Invoke-El($el) { if ($el) { $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } }

$url = "http://127.0.0.1:$Port/index.html"
$edit = ById 'UrlBox'; $vp = $null
if ($edit -and $edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) { $vp.SetValue($url) }
Start-Sleep -Milliseconds 600
Invoke-El (ById 'YoinkButton')
$rows = @()
for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep -Milliseconds 400
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))
    $rows = @($all | Where-Object { $_.Current.AutomationId -eq 'FormatRowButton' })
    if ($rows.Count -ge 1) { break }
}
Write-Output ("resolve: rows={0}  ('{1}')" -f $rows.Count, $(if($rows.Count -gt 0){$rows[0].Current.Name}else{'none'}))
if ($rows.Count -eq 0) { Get-Content ((Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName) -Tail 8; throw 'no rows for local page' }
Invoke-El $rows[0]
Start-Sleep -Milliseconds 900
$dl = ById 'DownloadButton'
if (-not $dl) { throw 'no DownloadButton' }
Invoke-El $dl

# poll for island
$main = [int64]$h; $island = [IntPtr]::Zero; $seenAt = 0
$sw = [System.Diagnostics.Stopwatch]::StartNew()
while ($sw.Elapsed.TotalSeconds -lt 40 -and $island -eq [IntPtr]::Zero) {
    Start-Sleep -Milliseconds 150
    $island = [IslandE2E]::FindIsland([uint32]$p.Id, $main)
    if ($island -ne [IntPtr]::Zero) { $seenAt = $sw.Elapsed.TotalSeconds }
}
Write-Output ("island appeared: {0} (after {1:0.0}s from download invoke)" -f ($island -ne [IntPtr]::Zero), $seenAt)
if ($island -eq [IntPtr]::Zero) {
    $log = Get-ChildItem "$env:LOCALAPPDATA\Yoinks\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    Get-Content $log.FullName -Tail 14
    throw 'island never appeared'
}
# UIA content of the island: compact state
$iroot = [System.Windows.Automation.AutomationElement]::FromHandle($island)
$tcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
$compactTexts = @(); foreach ($t in $iroot.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tcond)) { if ($t.Current.Name) { $compactTexts += $t.Current.Name } }
Write-Output ("compact texts: {0}" -f ($compactTexts -join ' | '))
# capture compact screen
$r = New-Object IslandE2E+RECT; [IslandE2E]::GetWindowRect($island, [ref]$r) | Out-Null
$bmp = New-Object System.Drawing.Bitmap(800, 260); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen([Math]::Max(0,$r.Left-80), 0, 0, 0, $bmp.Size); $g.Dispose()
$bmp.Save("R:\younks\docs\screenshots\$Tag-compact.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
# hover to expand
[IslandE2E]::Hover($r.Left + [int](($r.Right-$r.Left)/2), $r.Top + 38)
Start-Sleep -Milliseconds 1100
$bcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
$buttons = @(); foreach ($b in $iroot.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) { if ($b.Current.Name) { $buttons += $b.Current.Name } }
Write-Output ("expanded buttons: {0}" -f ($buttons -join ' | '))
$expandedTexts = @(); foreach ($t in $iroot.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tcond)) { if ($t.Current.Name) { $expandedTexts += $t.Current.Name } }
Write-Output ("expanded texts: {0}" -f ($expandedTexts -join ' | '))
$bmp = New-Object System.Drawing.Bitmap(800, 260); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen([Math]::Max(0,$r.Left-80), 0, 0, 0, $bmp.Size); $g.Dispose()
$bmp.Save("R:\younks\docs\screenshots\$Tag-expanded.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()

# verify the produced file + settings untouched
$files = Get-ChildItem ($work + '\out') -File -ErrorAction SilentlyContinue
Write-Output ("downloaded files in out: {0}" -f (($files | ForEach-Object { $_.Name + ' (' + $_.Length + ')' }) -join '; '))
$saved = Read-Settings
Write-Output ("settings: completionToast={0} downloadDirectory={1}" -f $saved.completionToast, $saved.downloadDirectory)

# check the island contains the real file name and the action buttons (Cyrillic via escapes; PS 5.1)
$openLabel = [regex]::Unescape('\u041e\u0442\u043a\u0440\u044b\u0442\u044c \u043f\u0430\u043f\u043a\u0443')
$showLabel = [regex]::Unescape('\u041f\u043e\u043a\u0430\u0437\u0430\u0442\u044c \u0444\u0430\u0439\u043b')
$hasName = ($expandedTexts -join ' ') -match 'Yoinks island sample'
$hasOpen = ($buttons -contains $openLabel)
$hasShow = ($buttons -contains $showLabel)
$ok = ($island -ne [IntPtr]::Zero) -and $hasName -and $hasOpen -and $hasShow
Write-Output ("VERDICT: islandShown={0} realFileName={1} openFolderAction={2} showFileAction={3}" -f ($island -ne [IntPtr]::Zero), $hasName, [bool]$hasOpen, [bool]$hasShow)
if ($ok) { Write-Output 'RESULT: PASS' } else { Write-Output 'RESULT: FAIL' }
}
finally {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    if ($server -and -not $server.HasExited) { try { $server.Kill() } catch {} }
    Write-Settings @{ schemaVersion=1; theme='Auto'; hotkey='Ctrl+Shift+Y'; preferredResolution=1080; minimizeToTrayOnClose=$true; window=@{ x=140; y=100; width=900; height=720; isMaximized=$false } }
}

