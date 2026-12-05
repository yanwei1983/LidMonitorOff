Add-Type -AssemblyName System.Drawing

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$icoPath = Join-Path $scriptDir "app.ico"

function New-IconPngBytes([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size

    # Rounded square background (dark slate gradient)
    $pad = $s * 0.06
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($s - $pad * 2), ($s - $pad * 2))
    $radius = $s * 0.22
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF($s, $s)),
        [System.Drawing.Color]::FromArgb(255, 30, 41, 59),
        [System.Drawing.Color]::FromArgb(255, 15, 23, 42)
    )
    $g.FillPath($bgBrush, $path)

    # Subtle border
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(90, 148, 163, 184), [Math]::Max(1.0, $s * 0.025))
    $g.DrawPath($borderPen, $path)

    # Monitor bezel
    $mX = $s * 0.18
    $mY = $s * 0.20
    $mW = $s * 0.64
    $mH = $s * 0.44
    $mRad = $s * 0.06
    $mPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $md = $mRad * 2
    $mPath.AddArc($mX, $mY, $md, $md, 180, 90)
    $mPath.AddArc($mX + $mW - $md, $mY, $md, $md, 270, 90)
    $mPath.AddArc($mX + $mW - $md, $mY + $mH - $md, $md, $md, 0, 90)
    $mPath.AddArc($mX, $mY + $mH - $md, $md, $md, 90, 90)
    $mPath.CloseFigure()

    $screenBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 12, 20, 36))
    $g.FillPath($screenBrush, $mPath)

    $framePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 226, 232, 240), [Math]::Max(1.5, $s * 0.055))
    $framePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($framePen, $mPath)

    # Monitor stand neck & base
    $standPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 203, 213, 225), [Math]::Max(1.5, $s * 0.06))
    $standPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $standPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($standPen, ($s * 0.50), ($mY + $mH + $s * 0.02), ($s * 0.50), ($s * 0.78))
    $g.DrawLine($standPen, ($s * 0.34), ($s * 0.78), ($s * 0.66), ($s * 0.78))

    # Glowing cyan power icon inside monitor
    $cx = $s * 0.50
    $cy = $mY + $mH * 0.52
    $pr = $s * 0.115
    $pwrPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 56, 189, 248), [Math]::Max(1.4, $s * 0.052))
    $pwrPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pwrPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($pwrPen, ($cx - $pr), ($cy - $pr), ($pr * 2), ($pr * 2), -50, 280)
    $g.DrawLine($pwrPen, $cx, ($cy - $pr * 1.15), $cx, ($cy - $pr * 0.10))

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose()
    $pwrPen.Dispose()
    $standPen.Dispose()
    $framePen.Dispose()
    $screenBrush.Dispose()
    $mPath.Dispose()
    $borderPen.Dispose()
    $bgBrush.Dispose()
    $path.Dispose()
    $g.Dispose()
    $bmp.Dispose()

    return ,$bytes
}

$sizes = @(16, 32, 48, 64, 256)
$images = @()
foreach ($sz in $sizes) {
    $images += ,@($sz, (New-IconPngBytes $sz))
}

$fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([uint16]0)              # Reserved
$bw.Write([uint16]1)              # Type = ICO
$bw.Write([uint16]$images.Count)  # Image count

$offset = 6 + (16 * $images.Count)
foreach ($entry in $images) {
    $sz = [int]$entry[0]
    $data = [byte[]]$entry[1]
    $w = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($w)                 # Width
    $bw.Write($w)                 # Height
    $bw.Write([byte]0)            # ColorCount
    $bw.Write([byte]0)            # Reserved
    $bw.Write([uint16]1)          # Planes
    $bw.Write([uint16]32)         # BitCount
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}

foreach ($entry in $images) {
    $bw.Write([byte[]]$entry[1])
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Host "已生成图标: $icoPath"
