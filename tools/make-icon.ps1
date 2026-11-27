# Generates assets/icon.ico (16-256 px, PNG-compressed entries) for Dynamic Island.
# Usage: powershell -ExecutionPolicy Bypass -File tools/make-icon.ps1
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'assets'
New-Item -ItemType Directory -Force $assets | Out-Null

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    # background tile with a gradient
    $bg = New-RoundedPath (8 * $s) (8 * $s) (240 * $s) (240 * $s) (56 * $s)
    $rect = New-Object System.Drawing.RectangleF 0, 0, $size, $size
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 124, 77, 255)), ([System.Drawing.Color]::FromArgb(255, 0, 170, 255)), 45.0
    $g.FillPath($grad, $bg)

    # the island (black pill)
    $pill = New-RoundedPath (32 * $s) (92 * $s) (192 * $s) (72 * $s) (36 * $s)
    $black = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 8, 8, 10))
    $g.FillPath($black, $pill)

    # tiny album cover
    $cover = New-RoundedPath (50 * $s) (108 * $s) (40 * $s) (40 * $s) (11 * $s)
    $coverRect = New-Object System.Drawing.RectangleF (50 * $s), (108 * $s), (40 * $s), (40 * $s)
    $coverBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $coverRect, ([System.Drawing.Color]::FromArgb(255, 255, 94, 98)), ([System.Drawing.Color]::FromArgb(255, 255, 196, 0)), 45.0
    $g.FillPath($coverBrush, $cover)

    # equalizer bars
    if ($size -ge 32) {
        $bar = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 255, 255))
        $heights = 22, 40, 28, 34
        for ($i = 0; $i -lt 4; $i++) {
            $h = $heights[$i] * $s
            $bx = (150 + $i * 15) * $s
            $by = 128 * $s - $h / 2
            $bp = New-RoundedPath $bx $by (8 * $s) $h (4 * $s)
            $g.FillPath($bar, $bp)
        }
    }
    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($sz in $sizes) {
    $b = New-IconBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    if ($sz -eq 256) { $b.Save((Join-Path $assets 'icon.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $b.Dispose()
}

# write the .ico container
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $assets 'icon.ico'), $out.ToArray())
Write-Host "Wrote $(Join-Path $assets 'icon.ico')"
