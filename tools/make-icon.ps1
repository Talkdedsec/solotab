# Renders assets/solotab.svg into solotab.png and a multi-size solotab.ico.
Add-Type -AssemblyName PresentationCore, WindowsBase
$assets = Join-Path (Split-Path $PSScriptRoot) 'assets'
$svg = Get-Content (Join-Path $assets 'solotab.svg') -Raw
$shapes = [regex]::Matches($svg, '<path id="\w+" d="([^"]+)"') | ForEach-Object { [Windows.Media.Geometry]::Parse('F0 ' + $_.Groups[1].Value) }
$green = [Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(0xB6, 0xFF, 0x00))
$dark = [Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(0x14, 0x14, 0x14))

function Get-IconPng([int]$size) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 512, $size / 512))
    $dc.DrawRoundedRectangle($dark, $null, [Windows.Rect]::new(0, 0, 512, 512), 112, 112)
    foreach ($shape in $shapes) { $dc.DrawGeometry($green, $null, $shape) }
    $dc.Close()
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $enc = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms = [IO.MemoryStream]::new()
    $enc.Save($ms)
    , $ms.ToArray()
}

[IO.File]::WriteAllBytes((Join-Path $assets 'solotab.png'), (Get-IconPng 512))
$sizes = 16, 20, 24, 32, 48, 64, 128, 256
$images = $sizes | ForEach-Object { , (Get-IconPng $_) }
$out = [IO.MemoryStream]::new()
$w = [IO.BinaryWriter]::new($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $b = [byte]($sizes[$i] % 256)
    $w.Write($b); $w.Write($b); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
$images | ForEach-Object { $w.Write([byte[]]$_) }
[IO.File]::WriteAllBytes((Join-Path $assets 'solotab.ico'), $out.ToArray())
