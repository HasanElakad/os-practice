# Renders the Windows app icon from the shared crest, matching macos/make-icon.swift.
# Output: OSPractice.App/Assets/AppIcon.ico and AppIcon.png. Run again only if the crest or design changes.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'Sources\Resources\Academy.png'
$assets = Join-Path $PSScriptRoot 'OSPractice.App\Assets'
New-Item -ItemType Directory -Force $assets | Out-Null
$crest = [System.Drawing.Image]::FromFile($source)

function New-RoundedPath([System.Drawing.RectangleF]$rect, [single]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function Get-IconPng([int]$side) {
    $bitmap = New-Object System.Drawing.Bitmap $side, $side
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'HighQuality'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::Transparent)

    $inset = $side * 0.065
    $tile = New-Object System.Drawing.RectangleF $inset, $inset, ($side - 2 * $inset), ($side - 2 * $inset)
    $g.FillPath([System.Drawing.Brushes]::White, (New-RoundedPath $tile ($side * 0.20)))

    $crestSize = $side * 0.75
    $g.DrawImage($crest, [single](($side - $crestSize) / 2), [single](($side - $crestSize) / 2), [single]$crestSize, [single]$crestSize)

    # AppKit draws from the bottom; this badge sits at the same place measured from the top.
    $badge = New-Object System.Drawing.RectangleF ($side * 0.23), ($side * 0.365), ($side * 0.54), ($side * 0.29)
    $badgePath = New-RoundedPath $badge ($side * 0.084)
    $navy = [System.Drawing.Color]::FromArgb(255, 18, 33, 74)
    $g.FillPath((New-Object System.Drawing.SolidBrush $navy), $badgePath)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([single][Math]::Max(1, $side * 0.013))
    $g.DrawPath($pen, $badgePath)

    $font = New-Object System.Drawing.Font 'Segoe UI Black', ([single]($side * 0.21)), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $format = New-Object System.Drawing.StringFormat
    $format.Alignment = 'Center'
    $format.LineAlignment = 'Center'
    $g.DrawString('OS', $font, [System.Drawing.Brushes]::White, $badge, $format)

    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bitmap.Dispose()
    , $stream.ToArray()
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$images = foreach ($size in $sizes) { , (Get-IconPng $size) }
[System.IO.File]::WriteAllBytes((Join-Path $assets 'AppIcon.png'), (Get-IconPng 256))

$stream = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $stream
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dimension = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
    $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([uint16]1); $writer.Write([uint16]32)
    $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write($image) }
[System.IO.File]::WriteAllBytes((Join-Path $assets 'AppIcon.ico'), $stream.ToArray())
$crest.Dispose()
Write-Output (Join-Path $assets 'AppIcon.ico')
