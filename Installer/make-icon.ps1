$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-BarsIcon {
    param([int]$S)

    $bmp = New-Object System.Drawing.Bitmap($S, $S, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    # dark tile, same near-black as the visualiser panel
    $r = [Math]::Max(2.0, $S * 0.20)
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tile.AddArc(0, 0, $r * 2, $r * 2, 180, 90)
    $tile.AddArc($S - $r * 2, 0, $r * 2, $r * 2, 270, 90)
    $tile.AddArc($S - $r * 2, $S - $r * 2, $r * 2, $r * 2, 0, 90)
    $tile.AddArc(0, $S - $r * 2, $r * 2, $r * 2, 90, 90)
    $tile.CloseFigure()
    $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 7, 3, 2))
    $g.FillPath($bg, $tile)
    $bg.Dispose()

    $left = $S * 0.15
    $right = $S * 0.85
    $baselineY = $S * 0.80
    $barW = ($right - $left) * 0.215
    $gap = ($right - $left - 4 * $barW) / 3

    # heights as a fraction of the space above the baseline, matching the reference bars
    $heights = @(0.71, 1.00, 0.86, 0.62)
    $maxH = ($baselineY - $S * 0.14)

    $stops = @(
        @(0.00, 255, 235, 190),
        @(0.16, 255, 208, 135),
        @(0.32, 255, 185, 97),
        @(0.46, 255, 168, 70),
        @(0.60, 255, 149, 47),
        @(0.70, 255, 138, 36),
        @(0.80, 255, 128, 25),
        @(0.88, 246, 114, 16),
        @(0.94, 227, 102, 18),
        @(1.00, 214, 93, 20)
    )

    $radius = [Math]::Max(1.0, $barW / 2)

    for ($i = 0; $i -lt 4; $i++) {
        $x = $left + $i * ($barW + $gap)
        $h = [Math]::Max($barW, $maxH * $heights[$i])
        $top = $baselineY - $h

        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddArc($x, $top, $radius * 2, $radius * 2, 180, 90)
        $path.AddArc($x + $barW - $radius * 2, $top, $radius * 2, $radius * 2, 270, 90)
        $path.AddLine($x + $barW, $baselineY, $x, $baselineY)
        $path.CloseFigure()

        $rect = New-Object System.Drawing.RectangleF($x, $top, $barW, $h)
        $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.PointF($x, $top)),
            (New-Object System.Drawing.PointF($x, $baselineY)),
            [System.Drawing.Color]::White, [System.Drawing.Color]::Black)
        $blend = New-Object System.Drawing.Drawing2D.ColorBlend($stops.Count)
        $blend.Positions = [single[]]($stops | ForEach-Object { [single]$_[0] })
        $blend.Colors = [System.Drawing.Color[]]($stops | ForEach-Object {
            [System.Drawing.Color]::FromArgb(255, $_[1], $_[2], $_[3]) })
        $grad.InterpolationColors = $blend
        $g.FillPath($grad, $path)

        $grad.Dispose()
        $path.Dispose()
    }

    # cream floor line under the bars
    $floorH = [Math]::Max(1.0, $S * 0.045)
    $floorRect = New-Object System.Drawing.RectangleF($left, $baselineY, ($right - $left), $floorH)
    $floorGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF($left, $baselineY)),
        (New-Object System.Drawing.PointF($left, ($baselineY + $floorH))),
        [System.Drawing.Color]::FromArgb(255, 248, 182, 107),
        [System.Drawing.Color]::FromArgb(255, 234, 179, 107))
    $g.FillRectangle($floorGrad, $floorRect)
    $floorGrad.Dispose()

    $g.Dispose()
    return $bmp
}

function Get-BmpBytes {
    param([System.Drawing.Bitmap]$Bmp)

    $S = $Bmp.Width
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    # BITMAPINFOHEADER: height is doubled because the AND mask follows the colour data
    $bw.Write([int]40)
    $bw.Write([int]$S)
    $bw.Write([int]($S * 2))
    $bw.Write([int16]1)
    $bw.Write([int16]32)
    $bw.Write([int]0)
    $bw.Write([int]($S * $S * 4))
    $bw.Write([int]0); $bw.Write([int]0)
    $bw.Write([int]0); $bw.Write([int]0)

    for ($y = $S - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $S; $x++) {
            $c = $Bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B)
            $bw.Write([byte]$c.G)
            $bw.Write([byte]$c.R)
            $bw.Write([byte]$c.A)
        }
    }

    $maskRow = [int]([Math]::Ceiling($S / 32.0) * 4)
    $mask = New-Object byte[] ($maskRow * $S)
    for ($y = 0; $y -lt $S; $y++) {
        for ($x = 0; $x -lt $S; $x++) {
            if ($Bmp.GetPixel($x, $y).A -lt 128) {
                $byteIndex = $y * $maskRow + [int]([Math]::Floor($x / 8))
                $mask[$byteIndex] = $mask[$byteIndex] -bor (0x80 -shr ($x % 8))
            }
        }
    }
    $bw.Write($mask)
    $bw.Flush()

    $bytes = $ms.ToArray()
    $bw.Dispose()
    $ms.Dispose()
    return , $bytes
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = @()
foreach ($s in $sizes) {
    $bmp = New-BarsIcon -S $s
    $images += , @($s, (Get-BmpBytes -Bmp $bmp))
    $bmp.Dispose()
}

$out = Join-Path $PSScriptRoot '..\Aviqualizer\Assets\aviqualizer.ico'
$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter($fs)

$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$images.Count)

$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $s = $img[0]
    $data = $img[1]
    $bw.Write([byte]$(if ($s -ge 256) { 0 } else { $s }))
    $bw.Write([byte]$(if ($s -ge 256) { 0 } else { $s }))
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}

foreach ($img in $images) { $bw.Write($img[1]) }
$bw.Flush(); $bw.Dispose(); $fs.Dispose()

# preview sheet: the mark at the sizes Windows actually uses
$sheet = New-Object System.Drawing.Bitmap(500, 160)
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.Clear([System.Drawing.Color]::FromArgb(255, 12, 12, 14))
$x = 14
foreach ($s in @(16, 24, 32, 48, 256)) {
    $bmp = New-BarsIcon -S $s
    $g.DrawImage($bmp, $x, (150 - $s), $s, $s)
    $x += $s + 18
    $bmp.Dispose()
}
$g.Dispose()
$sheet.Save((Join-Path $PSScriptRoot '..\icon-preview.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose()

'{0} entries, {1:N0} bytes' -f $images.Count, (Get-Item $out).Length
