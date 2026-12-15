# Verifies that the backdrop speed multiplier actually changes the animation pace and that the
# "Анимация фона" checkbox freezes it. Measures frame-to-frame difference at 1.0x vs 2.5x vs off.
# ASCII only.
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public class SpeedUi {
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
    accentMode='fixed'; backdropPalette='default'; backdropSpeed=1.0; backdropAnimated=$true; backdropStyle='ambient';
    window=@{ x=100; y=60; width=900; height=760; isMaximized=$false } }
function ShotPair([hashtable]$overrides, [string]$tag) {
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $s = $base.Clone(); foreach ($k in $overrides.Keys) { $s[$k] = $overrides[$k] }
    Write-Settings $s
    Start-Process -FilePath $Exe | Out-Null
    Start-Sleep -Seconds 9
    $p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'app did not start' }
    $p.Refresh(); $h = $p.MainWindowHandle
    [SpeedUi]::ShowWindow($h, 9) | Out-Null; [SpeedUi]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Seconds 2
    $wr = New-Object SpeedUi+RECT; [SpeedUi]::GetWindowRect($h, [ref]$wr) | Out-Null
    function Grab {
        $bmp = New-Object System.Drawing.Bitmap(($wr.Right-$wr.Left), ($wr.Bottom-$wr.Top))
        $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc(); [SpeedUi]::PrintWindow($h,$dc,2)|Out-Null; $g.ReleaseHdc($dc); $g.Dispose()
        return $bmp
    }
    $a = Grab; Start-Sleep -Milliseconds 500; $b = Grab
    $sum=0;$n=0
    for($y=260;$y -lt 700;$y+=8){ for($x=10;$x -lt 890;$x+=8){ if(($x -gt 85 -and $x -lt 815) -and ($y -gt 120 -and $y -lt 620)){ continue }; $p1=$a.GetPixel($x,$y);$p2=$b.GetPixel($x,$y); $sum += [Math]::Abs($p1.R-$p2.R)+[Math]::Abs($p1.G-$p2.G)+[Math]::Abs($p1.B-$p2.B); $n++ } }
    $diff = [Math]::Round($sum/$n,2)
    $a.Save("R:\younks\docs\screenshots\speed-$tag-a.png",[System.Drawing.Imaging.ImageFormat]::Png)
    $b.Save("R:\younks\docs\screenshots\speed-$tag-b.png",[System.Drawing.Imaging.ImageFormat]::Png)
    $a.Dispose(); $b.Dispose()
    Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
    return $diff
}
try {
    $d1 = ShotPair @{ backdropSpeed=1.0 } '1.0x'
    $d25 = ShotPair @{ backdropSpeed=2.5 } '2.5x'
    $d0 = ShotPair @{ backdropAnimated=$false } 'off'
    Write-Output ("frame diff over 0.5s: 1.0x={0}, 2.5x={1}, animation off={2}" -f $d1,$d25,$d0)
    if ($d25 -gt ($d1 * 1.6) -and $d0 -lt 0.2) {
        Write-Output 'RESULT: PASS - 2.5x visibly faster (greater frame movement); checkbox freezes the backdrop'
    } else {
        Write-Output 'RESULT: FAIL'
    }
}
finally { Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force; Write-Settings $base }
