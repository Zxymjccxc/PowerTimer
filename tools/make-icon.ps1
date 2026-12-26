[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assets = Join-Path $root 'assets'
New-Item -ItemType Directory -Force -Path $assets | Out-Null

$size = 256
$bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$g.Clear([System.Drawing.Color]::Transparent)

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

$rect = New-Object System.Drawing.RectangleF(16, 16, 224, 224)
$bg = New-RoundRect 16 16 224 224 56
$grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(255, 124, 245, 221), [System.Drawing.Color]::FromArgb(255, 38, 162, 214), 55)
$g.FillPath($grad, $bg)

# Soft highlight clipped to the tile.
$oldClip = $g.Clip
$g.SetClip($bg)
$glow = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(42, 255, 255, 255))
$g.FillEllipse($glow, -50, -70, 300, 230)
$shade = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(22, 0, 20, 40))
$g.FillEllipse($shade, 110, 150, 220, 180)
$g.Clip = $oldClip

$edge = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(70, 255, 255, 255), 2.0)
$g.DrawPath($edge, $bg)

# Power glyph.
$ink = [System.Drawing.Color]::FromArgb(255, 8, 23, 42)
$pen = New-Object System.Drawing.Pen($ink, 21.0)
$pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$arcRect = New-Object System.Drawing.RectangleF(65, 73, 126, 126)
$g.DrawArc($pen, $arcRect, -50, 280)
$g.DrawLine($pen, 128, 66, 128, 126)

# Amber timer dot.
$dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 194, 102))
$dotEdge = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 10, 30, 48), 6.0)
$g.FillEllipse($dotBrush, 183, 185, 30, 30)
$g.DrawEllipse($dotEdge, 183, 185, 30, 30)

$g.Dispose()
$pngPath = Join-Path $assets 'app.png'
$bmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)

# Build a PNG-compressed ICO container (256x256 entry).
$pngBytes = [System.IO.File]::ReadAllBytes($pngPath)
$icoPath = Join-Path $assets 'app.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]1)
$bw.Write([Byte]0)
$bw.Write([Byte]0)
$bw.Write([Byte]0)
$bw.Write([Byte]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]32)
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22)
$bw.Write($pngBytes)
$bw.Flush()
$bw.Close()
$fs.Close()
$bmp.Dispose()
Write-Host ('Wrote ' + $icoPath + ' (' + (Get-Item $icoPath).Length + ' bytes)')
