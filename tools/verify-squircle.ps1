# Measures the rendered container corner and reports whether it is a squircle.
#
# Approach: find the card's straight left edge, then record how far the corner is pushed IN from
# that edge at each row below the top. For a circular arc of radius r:
#       pushIn(d) = r - sqrt(r^2 - (r - d)^2)
# A squircle hides the same radius but keeps its boundary OUTSIDE that arc through the corner,
# because curvature ramps in gradually instead of switching abruptly at the tangent point.
#
# ASCII only.

param(
    [string]$Image
)

if (-not $Image) { $Image = 'R:\younks\docs\screenshots\hig-light.png' }

Add-Type -AssemblyName System.Drawing

$img = [System.Drawing.Image]::FromFile($Image)
$bmp = New-Object System.Drawing.Bitmap($img)
Write-Output ("image: {0}x{1}" -f $bmp.Width, $bmp.Height)

$page = $bmp.GetPixel(14, [int]($bmp.Height / 2))
Write-Output ("page colour: {0},{1},{2}" -f $page.R, $page.G, $page.B)

function IsCard($p) { return ($p.R -ge 246) -and ($p.G -ge 246) -and ($p.B -ge 246) }

# Find the first row containing a wide card surface.
$cardTop = -1
for ($y = 60; $y -lt [Math]::Min($bmp.Height, 520); $y++) {
    $run = 0
    for ($x = 6; $x -lt $bmp.Width - 6; $x++) {
        if (IsCard ($bmp.GetPixel($x, $y))) { $run++ } else { if ($run -gt 200) { break }; $run = 0 }
    }
    if ($run -gt 200) { $cardTop = $y; break }
}

if ($cardTop -lt 0) {
    Write-Output 'RESULT: SKIP - no card found'
    $bmp.Dispose(); $img.Dispose()
    exit 2
}

function Get-LeftEdge([int]$y) {
    for ($x = 6; $x -lt $bmp.Width - 6; $x++) {
        if (IsCard ($bmp.GetPixel($x, $y))) { return $x }
    }
    return -1
}

$straightLeft = Get-LeftEdge ($cardTop + 40)
if ($straightLeft -lt 0) {
    Write-Output 'RESULT: SKIP - could not resolve the straight edge'
    $bmp.Dispose(); $img.Dispose()
    exit 2
}

Write-Output ("card top={0}  straight left edge={1}" -f $cardTop, $straightLeft)

$profile = @()
for ($d = 0; $d -lt 26; $d++) {
    $left = Get-LeftEdge ($cardTop + $d)
    if ($left -lt 0) { break }
    $profile += [pscustomobject]@{ Depth = $d; PushIn = $left - $straightLeft }
}

$bmp.Dispose(); $img.Dispose()

Write-Output ''
Write-Output 'depth below top -> push-in from the straight edge:'
foreach ($p in $profile) { Write-Output ("  {0,2} -> {1,3}" -f $p.Depth, $p.PushIn) }

$radius = ($profile | Measure-Object -Property PushIn -Maximum).Maximum
if ($radius -le 1) {
    Write-Output 'RESULT: SKIP - corner too small to resolve'
    exit 2
}

Write-Output ''
Write-Output ("corner radius: {0} px" -f $radius)
Write-Output ''
Write-Output 'depth | measured | circular arc | delta'
$deltas = New-Object System.Collections.Generic.List[double]
foreach ($p in $profile) {
    if ($p.Depth -ge $radius) { continue }
    $arc = $radius - [Math]::Sqrt([Math]::Max(0, ($radius * $radius) - [Math]::Pow($radius - $p.Depth, 2)))
    $delta = $p.PushIn - $arc
    $deltas.Add($delta)
    Write-Output ("  {0,2}  |   {1,3}    |    {2,5:N1}    | {3,6:N1}" -f $p.Depth, $p.PushIn, $arc, $delta)
}

if ($deltas.Count -lt 4) {
    Write-Output 'RESULT: SKIP - too few samples'
    exit 2
}

$mean = ($deltas | Measure-Object -Average).Average
$outside = @($deltas | Where-Object { $_ -gt 0.3 }).Count

Write-Output ''
Write-Output ("samples                : {0}" -f $deltas.Count)
Write-Output ("mean deviation from arc: {0:N2} px" -f $mean)
Write-Output ("samples outside the arc: {0} of {1}" -f $outside, $deltas.Count)
Write-Output ''
Write-Output 'A circular arc gives a mean near 0. A continuous (squircle) corner keeps the boundary'
Write-Output 'outside the arc through the corner, so the mean is clearly positive.'

if ($mean -gt 0.5 -and $outside -ge [Math]::Ceiling($deltas.Count / 2)) {
    Write-Output ''
    Write-Output 'RESULT: PASS - continuous (squircle) corner confirmed'
    exit 0
}

Write-Output ''
Write-Output 'RESULT: NOTE - corner reads as a plain circular arc'
exit 1
