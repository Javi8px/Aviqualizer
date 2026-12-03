$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# ---- the segmented bars mark (mirror of Aviqualizer/AppIcon.cs) ----

# heights as a fraction of the space above the baseline, matching the reference bars
$heights = @(0.71, 1.00, 0.86, 0.62)

$stops = @(
    @(0.00, 0x4A, 0x1E, 0x08),
    @(0.10, 0x7A, 0x32, 0x0C),
    @(0.18, 0xC8, 0x5C, 0x12),
    @(0.22, 0xFF, 0xD9, 0xA0),
    @(0.31, 0xFF, 0xD9, 0xA0),
    @(0.42, 0xFF, 0x9A, 0x2E),
    @(0.65, 0xFF, 0x8A, 0x22),
    @(0.85, 0xFF, 0x8A, 0x22),
    @(1.00, 0xFF, 0xA8, 0x46)
)

function Get-RampColor {
    param($Stops, [double]$T)

    if ($T -le $Stops[0][0]) {
        return [System.Drawing.Color]::FromArgb(255, $Stops[0][1], $Stops[0][2], $Stops[0][3])
    }

    for ($s = 1; $s -lt $Stops.Count; $s++) {
        if ($T -gt $Stops[$s][0]) { continue }

        $from = $Stops[$s - 1]
        $to = $Stops[$s]
        $span = [Math]::Max(0.0001, $to[0] - $from[0])
        $k = ($T - $from[0]) / $span

        return [System.Drawing.Color]::FromArgb(255,
            [int][Math]::Round($from[1] + ($to[1] - $from[1]) * $k),
            [int][Math]::Round($from[2] + ($to[2] - $from[2]) * $k),
            [int][Math]::Round($from[3] + ($to[3] - $from[3]) * $k))
    }

    $last = $Stops[$Stops.Count - 1]
    return [System.Drawing.Color]::FromArgb(255, $last[1], $last[2], $last[3])
}

function New-RoundedRect {
    param([single]$X, [single]$Y, [single]$W, [single]$H, [single]$R)

    $R = [Math]::Min($R, [Math]::Min($W, $H) / 2.0)
    $D = $R * 2
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($X, $Y, $D, $D, 180, 90)
    $path.AddArc(($X + $W - $D), $Y, $D, $D, 270, 90)
    $path.AddArc(($X + $W - $D), ($Y + $H - $D), $D, $D, 0, 90)
    $path.AddArc($X, ($Y + $H - $D), $D, $D, 90, 90)
    $path.CloseFigure()
    return $path
}

function Add-Band {
    param($G, [double]$X, [double]$W, [int]$S, [int]$Alpha)

    $band = New-Object System.Drawing.RectangleF([single]$X, [single](-$S), [single]$W, [single]($S * 2))
    $b = New-Object System.Drawing.Drawing2D.LinearGradientBrush($band, [System.Drawing.Color]::White, [System.Drawing.Color]::White, [single]0)
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend(3)
    $blend.Colors = @(
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
        [System.Drawing.Color]::FromArgb($Alpha, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255) )
    $blend.Positions = @([single]0.0, [single]0.5, [single]1.0)
    $b.InterpolationColors = $blend
    $G.FillRectangle($b, $band)
    $b.Dispose()
}

function New-BarsIcon {
    param([int]$S)

    $bmp = New-Object System.Drawing.Bitmap($S, $S, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    # the original dark tile: the shipped icon has no glass housing, that treatment is used
    # inside the app only (mirror of AppIcon.Draw size, glass: false)
    $r = [Math]::Max(2.0, $S * 0.20)
    $tile = New-RoundedRect 0 0 $S $S $r
    $tileBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 7, 3, 2))
    $g.FillPath($tileBrush, $tile)
    $tileBrush.Dispose()
    $tile.Dispose()

    $left = $S * 0.15
    $right = $S * 0.85
    $baselineY = $S * 0.80
    $barW = ($right - $left) * 0.215
    $gap = ($right - $left - 4 * $barW) / 3
    $maxH = ($baselineY - $S * 0.14)

    # fewer, thicker steps at icon sizes; the full ladder once there is room for it
    $rows = 10
    if ($S -le 20) { $rows = 6 } elseif ($S -le 64) { $rows = 8 }

    $pitch = $maxH / $rows
    $segmentGap = [Math]::Max(0.55, $pitch * 0.16)
    $segmentH = $pitch - $segmentGap
    $segmentR = [Math]::Max(0.4, [Math]::Min($barW, $segmentH) * 0.22)

    for ($i = 0; $i -lt 4; $i++) {
        $count = [int][Math]::Round($heights[$i] * $rows)
        $count = [Math]::Max(2, [Math]::Min($count, $rows))
        $x = $left + $i * ($barW + $gap)

        for ($row = $rows - $count; $row -lt $rows; $row++) {
            $cellTop = $baselineY - ($rows - $row) * $pitch
            $y = $cellTop + $segmentGap / 2

            $colour = Get-RampColor $stops (($row + 0.5) / $rows)
            $segment = New-RoundedRect $x $y $barW ([Math]::Max(0.6, $segmentH)) $segmentR
            $brush = New-Object System.Drawing.SolidBrush($colour)
            $g.FillPath($brush, $segment)
            $brush.Dispose()
            $segment.Dispose()
        }
    }

    # slim cream floor line under the bars, as on the original mark
    $floorH = [Math]::Max(1.0, $S * 0.035)
    $floor = New-RoundedRect $left $baselineY ($right - $left) $floorH ($floorH / 2)
    $floorBrush = New-Object System.Drawing.SolidBrush((Get-RampColor $stops 1.0))
    $g.FillPath($floorBrush, $floor)
    $floorBrush.Dispose()
    $floor.Dispose()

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
