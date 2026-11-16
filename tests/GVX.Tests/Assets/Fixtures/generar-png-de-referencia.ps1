# GVX Motor - genera los PNG de referencia de tests/GVX.Tests/Assets/Fixtures/Png.
#
# Las pruebas del lector de PNG construyen sus propios archivos, y eso tiene un riesgo: si el lector y las pruebas
# entienden mal el formato de la misma manera, todo pasa igual. Estos archivos los escriben dos codificadores de
# Windows que no tienen nada que ver con el motor (WIC, el de WPF, y GDI+, el de System.Drawing), a partir de una
# formula sencilla que la prueba PngReferenceTests repite en C#.
#
# Solo hace falta ejecutarlo si se quieren regenerar los archivos (con Windows PowerShell 5.1, que trae las dos
# bibliotecas):
#
#     powershell -File generar-png-de-referencia.ps1 -OutputFolder .\Png
#
# (Este archivo se escribe sin tildes a proposito: Windows PowerShell 5.1 las lee mal en archivos UTF-8 sin marca.)

param(
    [Parameter(Mandatory = $true)]
    [string]$OutputFolder
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase, System.Drawing

$Width = 13
$Height = 11

# El valor de la muestra del canal c del pixel (x, y), de 0 a levels - 1. La misma cuenta esta en PngReferenceTests.
function Get-Sample([int]$x, [int]$y, [int]$c, [int]$levels) {
    return ((($x * 31) + ($y * 17) + ($c * 101) + ((($x * $y) % 7) * 57)) * 7919 + 11) % $levels
}

# El color numero i de la paleta: componentes rojo, verde, azul y alfa.
function Get-PaletteColor([int]$i, [bool]$withAlpha) {
    $alpha = 255
    if ($withAlpha -and ($i % 3 -eq 0)) { $alpha = (($i * 29) + 7) % 256 }
    # Cada componente entre parentesis: en PowerShell la coma se evalua antes que el resto de la division.
    $red = (($i * 37) + 10) % 256
    $green = (($i * 91) + 20) % 256
    $blue = (($i * 53) + 30) % 256
    return @($red, $green, $blue, $alpha)
}

# Una muestra por pixel, de 1, 2, 4 u 8 bits, empaquetadas con la primera en los bits altos de cada byte.
function New-PackedPixels([int]$bits, [int]$stride) {
    $pixels = New-Object byte[] ($stride * $Height)
    for ($y = 0; $y -lt $Height; $y++) {
        for ($x = 0; $x -lt $Width; $x++) {
            $value = Get-Sample $x $y 0 ([Math]::Pow(2, $bits))
            $bit = $x * $bits
            $index = ($y * $stride) + ($bit -shr 3)
            $pixels[$index] = $pixels[$index] -bor ($value -shl (8 - $bits - ($bit % 8)))
        }
    }
    return ,$pixels
}

# Varias muestras de 8 bits por pixel, en el orden de canales que se pida (0 rojo, 1 verde, 2 azul, 3 alfa).
function New-BytePixels([int[]]$channelOrder, [int]$stride) {
    $pixels = New-Object byte[] ($stride * $Height)
    for ($y = 0; $y -lt $Height; $y++) {
        for ($x = 0; $x -lt $Width; $x++) {
            for ($i = 0; $i -lt $channelOrder.Length; $i++) {
                $pixels[($y * $stride) + ($x * $channelOrder.Length) + $i] = Get-Sample $x $y $channelOrder[$i] 256
            }
        }
    }
    return ,$pixels
}

# Muestras de 16 bits, con el byte menos significativo primero, que es como las guarda WIC en memoria.
function New-WidePixels([int]$channels) {
    $stride = $Width * $channels * 2
    $pixels = New-Object byte[] ($stride * $Height)
    for ($y = 0; $y -lt $Height; $y++) {
        for ($x = 0; $x -lt $Width; $x++) {
            for ($c = 0; $c -lt $channels; $c++) {
                $value = Get-Sample $x $y $c 65536
                $offset = ($y * $stride) + ((($x * $channels) + $c) * 2)
                $pixels[$offset] = $value -band 0xFF
                $pixels[$offset + 1] = $value -shr 8
            }
        }
    }
    return ,$pixels
}

function Save-Wic([string]$name, $format, $palette, [byte[]]$pixels, [int]$stride) {
    foreach ($interlace in @($false, $true)) {
        $source = [System.Windows.Media.Imaging.BitmapSource]::Create($Width, $Height, 96, 96, $format, $palette, $pixels, $stride)
        $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
        $suffix = ''
        if ($interlace) {
            $encoder.Interlace = [System.Windows.Media.Imaging.PngInterlaceOption]::On
            $suffix = '-i'
        }
        else {
            $encoder.Interlace = [System.Windows.Media.Imaging.PngInterlaceOption]::Off
        }

        $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($source))
        $stream = [System.IO.File]::Create((Join-Path $OutputFolder "wic-$name$suffix.png"))
        try { $encoder.Save($stream) } finally { $stream.Dispose() }
    }
}

function New-WicPalette([int]$count) {
    $colors = New-Object 'System.Collections.Generic.List[System.Windows.Media.Color]'
    for ($i = 0; $i -lt $count; $i++) {
        $c = Get-PaletteColor $i $true
        $colors.Add([System.Windows.Media.Color]::FromArgb($c[3], $c[0], $c[1], $c[2]))
    }
    return New-Object System.Windows.Media.Imaging.BitmapPalette -ArgumentList (, $colors)
}

function Save-Gdi([string]$name, $format, [int[]]$channelOrder, [int]$bits) {
    $bitmap = New-Object System.Drawing.Bitmap -ArgumentList $Width, $Height, $format
    try {
        if ($bits -gt 0) {
            # Con paleta: GDI+ la crea con el numero de colores del formato; se rellena entera, sin transparencia.
            $palette = $bitmap.Palette
            for ($i = 0; $i -lt $palette.Entries.Length; $i++) {
                $c = Get-PaletteColor $i $false
                $palette.Entries[$i] = [System.Drawing.Color]::FromArgb(255, $c[0], $c[1], $c[2])
            }
            $bitmap.Palette = $palette
        }

        $area = New-Object System.Drawing.Rectangle -ArgumentList 0, 0, $Width, $Height
        $data = $bitmap.LockBits($area, [System.Drawing.Imaging.ImageLockMode]::WriteOnly, $format)
        try {
            if ($bits -gt 0) { $pixels = New-PackedPixels $bits $data.Stride }
            else { $pixels = New-BytePixels $channelOrder $data.Stride }
            [System.Runtime.InteropServices.Marshal]::Copy($pixels, 0, $data.Scan0, $pixels.Length)
        }
        finally { $bitmap.UnlockBits($data) }

        $bitmap.Save((Join-Path $OutputFolder "gdi-$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $bitmap.Dispose() }
}

New-Item -ItemType Directory -Force $OutputFolder | Out-Null
$OutputFolder = (Resolve-Path $OutputFolder).Path
$formats = [System.Windows.Media.PixelFormats]

# WIC: gris de 1 a 16 bits, paleta de 1 a 8 bits (con transparencia), color de 8 y 16 bits, con alfa y sin el.
Save-Wic 'gray1' $formats::BlackWhite $null (New-PackedPixels 1 2) 2
Save-Wic 'gray2' $formats::Gray2 $null (New-PackedPixels 2 4) 4
Save-Wic 'gray4' $formats::Gray4 $null (New-PackedPixels 4 7) 7
Save-Wic 'gray8' $formats::Gray8 $null (New-PackedPixels 8 13) 13
Save-Wic 'gray16' $formats::Gray16 $null (New-WidePixels 1) 26
Save-Wic 'pal1' $formats::Indexed1 (New-WicPalette 2) (New-PackedPixels 1 2) 2
Save-Wic 'pal2' $formats::Indexed2 (New-WicPalette 4) (New-PackedPixels 2 4) 4
Save-Wic 'pal4' $formats::Indexed4 (New-WicPalette 16) (New-PackedPixels 4 7) 7
Save-Wic 'pal8' $formats::Indexed8 (New-WicPalette 256) (New-PackedPixels 8 13) 13
Save-Wic 'rgb8' $formats::Rgb24 $null (New-BytePixels @(0, 1, 2) 39) 39
Save-Wic 'rgb16' $formats::Rgb48 $null (New-WidePixels 3) 78
Save-Wic 'rgba8' $formats::Bgra32 $null (New-BytePixels @(2, 1, 0, 3) 52) 52
Save-Wic 'rgba16' $formats::Rgba64 $null (New-WidePixels 4) 104

# GDI+: en memoria guarda azul, verde, rojo (y alfa).
$gdi = [System.Drawing.Imaging.PixelFormat]
Save-Gdi 'rgba8' $gdi::Format32bppArgb @(2, 1, 0, 3) 0
Save-Gdi 'rgb8' $gdi::Format24bppRgb @(2, 1, 0) 0
Save-Gdi 'pal8' $gdi::Format8bppIndexed $null 8
Save-Gdi 'pal4' $gdi::Format4bppIndexed $null 4
Save-Gdi 'pal1' $gdi::Format1bppIndexed $null 1

Get-ChildItem $OutputFolder -Filter *.png | Sort-Object Name | ForEach-Object { '{0,-22} {1,5} bytes' -f $_.Name, $_.Length }
