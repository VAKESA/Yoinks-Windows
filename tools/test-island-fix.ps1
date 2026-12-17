# Verifies the island's buttons work on the fixed borderless window (no pointer needed):
# the pill auto-expands after 3.2s; we find its UIA buttons and invoke "Скрыть уведомление".
# Also verifies the window has no caption/thickframe/border style and the client area equals
# the window size (the pixelation fix).
param([string]$Exe = 'R:\younks\dist\Yoinks-win-x64\Yoinks.exe')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public class FixProbe {
    public delegate bool E(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(E e, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static IntPtr Find(uint pid, long main){ IntPtr f=IntPtr.Zero; EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p==pid && h.ToInt64()!=main && IsWindowVisible(h)){ var c=new StringBuilder(128); GetClassName(h,c,128); if(c.ToString().Contains("WinUIDesktopWin32WindowClass")){f=h; return false;} } return true; }, IntPtr.Zero); return f; }
    public static string Fg(){ var s=new StringBuilder(256); GetWindowText(GetForegroundWindow(),s,256); return s.ToString(); }
}
'@
$fail=0; $out=New-Object System.Collections.Generic.List[string]
function Check([string]$name,[bool]$ok,[string]$detail){ $script:out.Add(("{0} {1}: {2}" -f $(if($ok){'PASS'}else{'FAIL'}),$name,$detail)); if(-not $ok){$script:fail++} }
$settingsPath = Join-Path $env:LOCALAPPDATA 'Yoinks\settings.json'
$saved = Get-Content $settingsPath -Raw -Encoding UTF8
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
$env:YOINKS_ISLAND_PREVIEW='1'; Start-Process -FilePath $Exe | Out-Null; Start-Sleep -Milliseconds 1300; $env:YOINKS_ISLAND_PREVIEW=''
$p = Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { throw 'app did not start' }
$p.Refresh(); $main = [int64]$p.MainWindowHandle
$fgBefore = [FixProbe]::Fg()
$ih = [IntPtr]::Zero
for ($i=0; $i -lt 60 -and $ih -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 150; $ih = [FixProbe]::Find([uint32]$p.Id, $main) }
if ($ih -eq [IntPtr]::Zero) { throw 'island not found' }
Start-Sleep -Milliseconds 4200   # compact 3.2s -> auto-expand
$style = [FixProbe]::GetWindowLongPtr($ih, -16).ToInt64(); $ex = [FixProbe]::GetWindowLongPtr($ih, -20).ToInt64()
$wr = New-Object FixProbe+RECT; [FixProbe]::GetWindowRect($ih, [ref]$wr) | Out-Null
$cr = New-Object FixProbe+RECT; [FixProbe]::GetClientRect($ih, [ref]$cr) | Out-Null
$w = $wr.Right-$wr.Left; $h = $wr.Bottom-$wr.Top; $cw=$cr.Right-$cr.Left; $ch=$cr.Bottom-$cr.Top
Check 'island window is borderless (no caption/thickframe/border)' ((($style -band 0x00C00000) -eq 0) -and (($style -band 0x00040000) -eq 0) -and (($style -band 0x00800000) -eq 0)) ("style=0x{0:X8}" -f $style)
Check 'client area == window size (mask aligns with content)' ($w -eq $cw -and $h -eq $ch) ("window {0}x{1}; client {2}x{3}" -f $w,$h,$cw,$ch)
Check 'WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW set' ((($ex -band 0x08000000) -ne 0) -and (($ex -band 0x00000080) -ne 0)) ("ex=0x{0:X8}" -f $ex)
Check 'showing the island does not steal focus' ([FixProbe]::Fg() -eq $fgBefore) ("foreground before='{0}' after='{1}'" -f $fgBefore, [FixProbe]::Fg())
# UIA: find buttons on the expanded pill and invoke dismiss
$iroot = [System.Windows.Automation.AutomationElement]::FromHandle($ih)
$bcond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
$buttons = @(); foreach ($b in $iroot.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bcond)) { if ($b.Current.Name) { $buttons += $b } }
Check 'expanded pill exposes 3 action buttons' ($buttons.Count -eq 3) (($buttons | ForEach-Object { $_.Current.Name }) -join ' | ')
$dismiss = $buttons | Where-Object { $_.Current.AutomationId -eq 'DismissButton' } | Select-Object -First 1
if (-not $dismiss) { $dismiss = $buttons | Where-Object { $_.Current.AutomationId -eq 'DismissButton' } | Select-Object -First 1 }
if ($dismiss) { $dismiss.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } else { Write-Output 'no dismiss button found' }
Start-Sleep -Milliseconds 1400
$after = [FixProbe]::Find([uint32]$p.Id, $main)
Check 'clicking the dismiss button hides the pill' ($after -eq [IntPtr]::Zero) ("island visible after dismiss: {0}" -f ($after -ne [IntPtr]::Zero))
Get-Process -Name Yoinks -ErrorAction SilentlyContinue | Stop-Process -Force
$out | ForEach-Object { Write-Output $_ }
if ($fail -eq 0) { Write-Output 'RESULT: PASS' } else { Write-Output ("RESULT: FAIL ({0})" -f $fail) }
exit $fail
