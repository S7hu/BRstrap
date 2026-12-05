# Builds assets/logo.png (transparent wordmark) and app.ico from the source art.
# Source: the BR RANKINGS webp. Black plate -> alpha, colour -> white.
param(
    [string]$Source = "$env:USERPROFILE\Downloads\3d76670e60247b11e397f80a3a53c656.webp"
)

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName PresentationCore

$root = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $root 'assets'
New-Item -ItemType Directory -Force $assets | Out-Null

if (-not (Test-Path $Source)) { throw "fonte não encontrada: $Source" }

# --- webp -> pixels -------------------------------------------------------
$decoder = [System.Windows.Media.Imaging.BitmapDecoder]::Create(
    (New-Object System.Uri($Source)), 'None', 'OnLoad')
$frame = $decoder.Frames[0]
$converted = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap
$converted.BeginInit()
$converted.Source = $frame
$converted.DestinationFormat = [System.Windows.Media.PixelFormats]::Bgra32
$converted.EndInit()

$w = $converted.PixelWidth
$h = $converted.PixelHeight
$stride = $w * 4
$pixels = New-Object byte[] ($stride * $h)
$converted.CopyPixels($pixels, $stride, 0)

# --- trim to the ink ------------------------------------------------------
$minX = $w; $minY = $h; $maxX = -1; $maxY = -1
for ($y = 0; $y -lt $h; $y++) {
    $row = $y * $stride
    for ($x = 0; $x -lt $w; $x++) {
        $i = $row + $x * 4
        $lum = [Math]::Max($pixels[$i + 2], [Math]::Max($pixels[$i + 1], $pixels[$i]))
        if ($lum -lt 26) { continue }
        if ($x -lt $minX) { $minX = $x }
        if ($x -gt $maxX) { $maxX = $x }
        if ($y -lt $minY) { $minY = $y }
        if ($y -gt $maxY) { $maxY = $y }
    }
}

if ($maxX -lt 0) { throw "imagem sem conteúdo visível" }

$cropW = $maxX - $minX + 1
$cropH = $maxY - $minY + 1
Write-Host "[*] ink $cropW x $cropH at $minX,$minY of $w x $h"

# --- transparent white mark ----------------------------------------------
$logo = New-Object System.Drawing.Bitmap $cropW, $cropH,
    ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$data = $logo.LockBits(
    (New-Object System.Drawing.Rectangle 0, 0, $cropW, $cropH),
    [System.Drawing.Imaging.ImageLockMode]::WriteOnly,
    [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

$out = New-Object byte[] ($cropW * $cropH * 4)
for ($y = 0; $y -lt $cropH; $y++) {
    $srcRow = ($y + $minY) * $stride
    $dstRow = $y * $cropW * 4
    for ($x = 0; $x -lt $cropW; $x++) {
        $si = $srcRow + ($x + $minX) * 4
        $di = $dstRow + $x * 4
        $lum = [Math]::Max($pixels[$si + 2], [Math]::Max($pixels[$si + 1], $pixels[$si]))
        # Alpha from luminance keeps the brushed shading; colour stays pure white.
        $a = [int][Math]::Min(255, [Math]::Round(($lum - 12) * 255 / 243))
        if ($a -lt 0) { $a = 0 }
        $out[$di] = 255
        $out[$di + 1] = 255
        $out[$di + 2] = 255
        $out[$di + 3] = $a
    }
}
[System.Runtime.InteropServices.Marshal]::Copy($out, 0, $data.Scan0, $out.Length)
$logo.UnlockBits($data)

$logoPath = Join-Path $assets 'logo.png'
$logo.Save($logoPath, [System.Drawing.Imaging.ImageFormat]::Png)
Write-Host "[*] $logoPath"

# --- square mark: the "BR" letters from the same art ----------------------
# The letters sit alone on the top line, before the chevrons. Walk that band
# and keep the first run of ink columns; everything after is the chevron row.
$bandTop = $minY
$bandBottom = [Math]::Min($h - 1, $minY + 95)
$ink = New-Object bool[] $w
for ($y = $bandTop; $y -le $bandBottom; $y++) {
    $row = $y * $stride
    for ($x = 0; $x -lt $w; $x++) {
        $i = $row + $x * 4
        $lum = [Math]::Max($pixels[$i + 2], [Math]::Max($pixels[$i + 1], $pixels[$i]))
        if ($lum -ge 26) { $ink[$x] = $true }
    }
}

$runStart = -1
$runEnd = -1
for ($x = 0; $x -lt $w; $x++) {
    if ($ink[$x]) {
        if ($runStart -lt 0) { $runStart = $x }
        $runEnd = $x
    }
    elseif ($runStart -ge 0 -and ($x - $runEnd) -gt 12) { break }
}

if ($runStart -lt 0) { throw "marca BR não encontrada" }

# Vertical extent of just those columns, inside the same band.
$markTop = $h
$markBottom = -1
for ($y = $bandTop; $y -le $bandBottom; $y++) {
    $row = $y * $stride
    for ($x = $runStart; $x -le $runEnd; $x++) {
        $i = $row + $x * 4
        $lum = [Math]::Max($pixels[$i + 2], [Math]::Max($pixels[$i + 1], $pixels[$i]))
        if ($lum -lt 26) { continue }
        if ($y -lt $markTop) { $markTop = $y }
        if ($y -gt $markBottom) { $markBottom = $y }
        break
    }
}

$markW = $runEnd - $runStart + 1
$markH = $markBottom - $markTop + 1
Write-Host "[*] mark $markW x $markH at $runStart,$markTop"

$mark = New-Object System.Drawing.Bitmap $markW, $markH,
    ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$mdata = $mark.LockBits(
    (New-Object System.Drawing.Rectangle 0, 0, $markW, $markH),
    [System.Drawing.Imaging.ImageLockMode]::WriteOnly,
    [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

$mout = New-Object byte[] ($markW * $markH * 4)
for ($y = 0; $y -lt $markH; $y++) {
    $srcRow = ($y + $markTop) * $stride
    $dstRow = $y * $markW * 4
    for ($x = 0; $x -lt $markW; $x++) {
        $si = $srcRow + ($x + $runStart) * 4
        $di = $dstRow + $x * 4
        $lum = [Math]::Max($pixels[$si + 2], [Math]::Max($pixels[$si + 1], $pixels[$si]))
        $a = [int][Math]::Min(255, [Math]::Round(($lum - 12) * 255 / 243))
        if ($a -lt 0) { $a = 0 }
        $mout[$di] = 255
        $mout[$di + 1] = 255
        $mout[$di + 2] = 255
        $mout[$di + 3] = $a
    }
}
[System.Runtime.InteropServices.Marshal]::Copy($mout, 0, $mdata.Scan0, $mout.Length)
$mark.UnlockBits($mdata)

$markPath = Join-Path $assets 'mark.png'
$mark.Save($markPath, [System.Drawing.Imaging.ImageFormat]::Png)
Write-Host "[*] $markPath"

# --- app.ico: black plate, white mark ------------------------------------
function New-RoundedPath([int]$size, [int]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $edge = $size - 1
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($edge - $d, 0, $d, $d, 270, 90)
    $path.AddArc($edge - $d, $edge - $d, $d, $d, 0, 90)
    $path.AddArc(0, $edge - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

$master = New-Object System.Drawing.Bitmap 256, 256,
    ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($master)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.Clear([System.Drawing.Color]::Transparent)

$plate = New-RoundedPath 256 54
$plateBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 6, 6, 7))
$g.FillPath($plateBrush, $plate)

$edgePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 42, 43, 47)), 2
$g.DrawPath($edgePen, $plate)

# Fit the mark inside a 190 px box, centred.
$scale = [Math]::Min(190.0 / $mark.Width, 190.0 / $mark.Height)
$drawW = [int]($mark.Width * $scale)
$drawH = [int]($mark.Height * $scale)
$drawX = [int]((256 - $drawW) / 2)
$drawY = [int]((256 - $drawH) / 2)
$g.DrawImage($mark, $drawX, $drawY, $drawW, $drawH)
$g.Dispose()

# 32bpp DIB frames, not PNG: System.Drawing.Icon cannot read PNG entries and
# the shell wants the classic layout for the small sizes anyway.
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($size in $sizes) {
    $scaled = New-Object System.Drawing.Bitmap $size, $size,
        ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $sg = [System.Drawing.Graphics]::FromImage($scaled)
    $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $sg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $sg.Clear([System.Drawing.Color]::Transparent)
    $sg.DrawImage($master, 0, 0, $size, $size)
    $sg.Dispose()

    $rect = New-Object System.Drawing.Rectangle 0, 0, $size, $size
    $bits = $scaled.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $raw = New-Object byte[] ($size * $size * 4)
    [System.Runtime.InteropServices.Marshal]::Copy($bits.Scan0, $raw, 0, $raw.Length)
    $scaled.UnlockBits($bits)
    $scaled.Dispose()

    $maskStride = [int]([Math]::Ceiling($size / 8.0 / 4.0) * 4)
    $mask = New-Object byte[] ($maskStride * $size)

    $stream = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $stream
    $w.Write([UInt32]40)
    $w.Write([Int32]$size)
    $w.Write([Int32]($size * 2))
    $w.Write([UInt16]1)
    $w.Write([UInt16]32)
    $w.Write([UInt32]0)
    $w.Write([UInt32]($size * $size * 4))
    $w.Write([Int32]0)
    $w.Write([Int32]0)
    $w.Write([UInt32]0)
    $w.Write([UInt32]0)

    # Rows go bottom-up, BGRA, and LockBits already hands back BGRA.
    for ($y = $size - 1; $y -ge 0; $y--) {
        $w.Write($raw, $y * $size * 4, $size * 4)
    }
    $w.Write($mask)
    $w.Flush()
    $frames += ,$stream.ToArray()
    $w.Close()
}

$icoPath = Join-Path $root 'app.ico'
$file = [System.IO.File]::Create($icoPath)
$writer = New-Object System.IO.BinaryWriter $file

$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]$frames.Count)

$offset = 6 + 16 * $frames.Count
for ($i = 0; $i -lt $frames.Count; $i++) {
    $size = $sizes[$i]
    $bytes = $frames[$i]
    $writer.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $writer.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]$bytes.Length)
    $writer.Write([UInt32]$offset)
    $offset += $bytes.Length
}

foreach ($bytes in $frames) { $writer.Write($bytes) }
$writer.Flush()
$writer.Close()

Write-Host "[*] $icoPath ($($sizes -join ', '))"
