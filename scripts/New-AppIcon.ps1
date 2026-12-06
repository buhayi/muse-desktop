# Run on Windows with Windows PowerShell 5.1 or PowerShell 7.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$path = Join-Path $PSScriptRoot '..\src\MuseDesktop\MuseDesktop.ico'
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = foreach ($size in $sizes) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size)
    $canvas = [System.Drawing.Graphics]::FromImage($bitmap)
    $tile = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $background = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#253047'))
    $mark = [System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml('#EEEEFF'), 2.8)
    $stream = [System.IO.MemoryStream]::new()
    try {
        $canvas.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $canvas.ScaleTransform($size / 32.0, $size / 32.0)
        $tile.AddArc(1, 1, 14, 14, 180, 90)
        $tile.AddArc(17, 1, 14, 14, 270, 90)
        $tile.AddArc(17, 17, 14, 14, 0, 90)
        $tile.AddArc(1, 17, 14, 14, 90, 90)
        $tile.CloseFigure()
        $canvas.FillPath($background, $tile)
        $mark.StartCap = $mark.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $mark.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $canvas.DrawLines($mark, [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(8.5, 22), [System.Drawing.PointF]::new(8.5, 10),
            [System.Drawing.PointF]::new(16, 17.5), [System.Drawing.PointF]::new(23.5, 10),
            [System.Drawing.PointF]::new(23.5, 22)))
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        ,$stream.ToArray()
    }
    finally {
        $stream.Dispose(); $mark.Dispose(); $background.Dispose(); $tile.Dispose(); $canvas.Dispose(); $bitmap.Dispose()
    }
}
$output = [System.IO.BinaryWriter]::new([System.IO.File]::Create($path))
try {
    $output.Write([uint16]0)
    $output.Write([uint16]1)
    $output.Write([uint16]$sizes.Length)
    $offset = 6 + 16 * $sizes.Length
    for ($i = 0; $i -lt $sizes.Length; $i++) {
        $output.Write([byte]($sizes[$i] % 256))
        $output.Write([byte]($sizes[$i] % 256))
        $output.Write([byte]0)
        $output.Write([byte]0)
        $output.Write([uint16]1)
        $output.Write([uint16]32)
        $output.Write([uint32]$pngs[$i].Length)
        $output.Write([uint32]$offset)
        $offset += $pngs[$i].Length
    }
    foreach ($png in $pngs) { $output.Write([byte[]]$png) }
}
finally { $output.Dispose() }
