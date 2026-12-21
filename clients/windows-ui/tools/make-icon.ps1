# Draws the Freefall drop mark (the same shape as docs/favicon.svg) into a
# multi-size Windows .ico: clients/windows-ui/Assets/freefall.ico.
# Run from anywhere:  pwsh clients/windows-ui/tools/make-icon.ps1
Add-Type -AssemblyName System.Drawing

$out = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\Assets\freefall.ico"))
New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$frames = New-Object System.Collections.Generic.List[byte[]]

function New-Frame([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = [single]($size / 64.0)
    # Keep a small margin so the drop does not touch the edge of the icon.
    $pad = [single]($size * 0.06)
    $k = [single](($size - 2 * $pad) / 64.0)
    $g.TranslateTransform($pad, $pad)
    $g.ScaleTransform($k, $k)

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p0 = New-Object System.Drawing.PointF(6, 4)
    $p1 = New-Object System.Drawing.PointF(44, 15)
    $p2 = New-Object System.Drawing.PointF(62, 28)
    $p3 = New-Object System.Drawing.PointF(62, 38)
    $p4 = New-Object System.Drawing.PointF(62, 52)
    $p5 = New-Object System.Drawing.PointF(51, 62)
    $p6 = New-Object System.Drawing.PointF(38, 62)
    $p7 = New-Object System.Drawing.PointF(27, 62)
    $p8 = New-Object System.Drawing.PointF(18, 55)
    $p9 = New-Object System.Drawing.PointF(15, 45)
    $path.AddLine($p0, $p1)
    $path.AddBezier($p1, $p2, $p3, $p4)
    $path.AddBezier($p4, $p5, $p6, $p7)
    $path.AddBezier($p7, $p8, $p9, $p0)
    $path.CloseFigure()

    $rect = New-Object System.Drawing.RectangleF(0, 0, 64, 64)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.ColorTranslator]::FromHtml("#FF9A6A"), [System.Drawing.ColorTranslator]::FromHtml("#E8532B"), 45.0)
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend(3)
    $blend.Colors = @(
        [System.Drawing.ColorTranslator]::FromHtml("#FF9A6A"),
        [System.Drawing.ColorTranslator]::FromHtml("#FF6A35"),
        [System.Drawing.ColorTranslator]::FromHtml("#E8532B")
    )
    $blend.Positions = @([single]0.0, [single]0.55, [single]1.0)
    $brush.InterpolationColors = $blend
    $g.FillPath($brush, $path)

    # White sheen, as in the favicon.
    $state = $g.Save()
    $g.TranslateTransform(33, 27)
    $g.RotateTransform(-40)
    $sheen = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(90, 255, 255, 255))
    $g.FillEllipse($sheen, -9, -5.5, 18, 11)
    $g.Restore($state)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $ms.Dispose()
    $brush.Dispose()
    $sheen.Dispose()
    $path.Dispose()
    $g.Dispose()
    $bmp.Dispose()
    return ,$bytes
}

foreach ($size in $sizes) { $frames.Add((New-Frame $size)) }

$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)                 # reserved
$bw.Write([uint16]1)                 # type: icon
$bw.Write([uint16]$sizes.Count)      # image count
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $size = $sizes[$i]
    $data = $frames[$i]
    $dim = if ($size -ge 256) { 0 } else { $size }
    $bw.Write([byte]$dim)            # width
    $bw.Write([byte]$dim)            # height
    $bw.Write([byte]0)               # palette
    $bw.Write([byte]0)               # reserved
    $bw.Write([uint16]1)             # planes
    $bw.Write([uint16]32)            # bits per pixel
    $bw.Write([uint32]$data.Length)  # size in bytes
    $bw.Write([uint32]$offset)       # offset
    $offset += $data.Length
}
foreach ($data in $frames) { $bw.Write($data) }
$bw.Flush(); $bw.Dispose(); $fs.Dispose()
Write-Host "wrote $out ($((Get-Item $out).Length) bytes)"
