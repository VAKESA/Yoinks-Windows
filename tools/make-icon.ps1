# Generates the Yoinks application icon as a multi-size .ico file.
# The mark: a downward arrow ("yoink") inside a rounded square, monochrome-friendly,
# matching the app's restrained visual character. Pure PowerShell + System.Drawing.

Add-Type -AssemblyName System.Drawing

$outDir = 'R:\younks\Yoinks\Assets\Logo'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# Sizes required for a crisp Windows icon in Explorer, taskbar and alt-tab.
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    # Rounded square plate. Scale every metric from the nominal 256px design. The 22% corner
    # radius matches the Apple continuous-tile silhouette; arrow metrics stay unchanged.
    $s = $size / 256.0
    $pad = [int](8 * $s)
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($size - 2 * $pad), ($size - 2 * $pad))
    $radius = 56 * $s

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    # Pale Apple Gray tile (the brief's light neutral canvas) with Apple Action Blue art.
    $plateBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 245, 245, 247))
    $g.FillPath($plateBrush, $path)

    # Soft Border Gray hairline around the plate.
    $penWidth = [Math]::Max(1.0, 4 * $s)
    $accent = [System.Drawing.Color]::FromArgb(255, 0, 113, 227)   # Apple Action Blue #0071e3
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 210, 210, 215), $penWidth)
    $g.DrawPath($borderPen, $path)

    # The "yoink" arrow: shaft + head, drawn as a filled polygon.
    $cx = $size / 2.0
    $top = 68 * $s
    $shaftW = 26 * $s
    $shaftBottom = 150 * $s
    $headHalf = 62 * $s
    $tipY = 198 * $s

    $pts = @(
        (New-Object System.Drawing.PointF(($cx - $shaftW / 2), $top)),
        (New-Object System.Drawing.PointF(($cx + $shaftW / 2), $top)),
        (New-Object System.Drawing.PointF(($cx + $shaftW / 2), $shaftBottom)),
        (New-Object System.Drawing.PointF(($cx + $headHalf), $shaftBottom)),
        (New-Object System.Drawing.PointF($cx, $tipY)),
        (New-Object System.Drawing.PointF(($cx - $headHalf), $shaftBottom)),
        (New-Object System.Drawing.PointF(($cx - $shaftW / 2), $shaftBottom))
    )
    $arrowBrush = New-Object System.Drawing.SolidBrush($accent)
    $g.FillPolygon($arrowBrush, $pts)

    # A short baseline under the arrow: the "landing" line.
    $lineW = 96 * $s
    $lineH = [Math]::Max(1.0, 10 * $s)
    $lineY = 216 * $s
    $g.FillRectangle($arrowBrush, ($cx - $lineW / 2), $lineY, $lineW, $lineH)

    $g.Dispose()
    return $bmp
}

# Build PNG-encoded frames (Vista+ .ico supports embedded PNG, which keeps 256px small).
$frames = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += [pscustomobject]@{ Size = $size; Bytes = $ms.ToArray() }
    $ms.Dispose()
    $bmp.Dispose()
}

# Assemble the ICO container.
$icoPath = Join-Path $outDir 'yoinks.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR
$bw.Write([uint16]0)                  # reserved
$bw.Write([uint16]1)                  # type: icon
$bw.Write([uint16]$frames.Count)      # image count

# Each entry is 16 bytes.
$offset = 6 + 16 * $frames.Count
$entries = @()
foreach ($f in $frames) {
    $dim = if ($f.Size -ge 256) { 0 } else { $f.Size }
    $entries += [pscustomobject]@{ Size = $f.Size; Dim = $dim; Length = $f.Bytes.Length; Offset = $offset }
    $offset += $f.Bytes.Length
}

foreach ($e in $entries) {
    $bw.Write([byte]$e.Dim)      # width (0 = 256)
    $bw.Write([byte]$e.Dim)      # height
    $bw.Write([byte]0)           # palette colours
    $bw.Write([byte]0)           # reserved
    $bw.Write([uint16]1)         # colour planes
    $bw.Write([uint16]32)        # bits per pixel
    $bw.Write([uint32]$e.Length) # size in bytes
    $bw.Write([uint32]$e.Offset) # offset
}

foreach ($f in $frames) {
    $bw.Write($f.Bytes)
}

$bw.Flush(); $bw.Dispose(); $fs.Dispose()

$info = Get-Item $icoPath
Write-Output ("ICO written: {0} ({1} bytes, {2} frames)" -f $info.FullName, $info.Length, $frames.Count)
Write-Output ("Frame sizes: {0}" -f (($frames | ForEach-Object { $_.Size }) -join ', '))
