using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>Qué números guarda cada píxel de un PNG. Los valores son los del formato.</summary>
internal enum PngColorType : byte
{
    /// <summary>Un número: el nivel de gris.</summary>
    Grayscale = 0,

    /// <summary>Tres números: rojo, verde y azul.</summary>
    Rgb = 2,

    /// <summary>Un número: la posición de un color en la paleta de la imagen.</summary>
    Palette = 3,

    /// <summary>Dos números: el nivel de gris y la opacidad.</summary>
    GrayscaleAlpha = 4,

    /// <summary>Cuatro números: rojo, verde, azul y opacidad.</summary>
    Rgba = 6,
}

/// <summary>Lo que dice la cabecera (IHDR) de un PNG, ya comprobado.</summary>
/// <param name="Width">Ancho en píxeles.</param>
/// <param name="Height">Alto en píxeles.</param>
/// <param name="BitDepth">Bits de cada número (muestra): 1, 2, 4, 8 o 16.</param>
/// <param name="ColorType">Qué números guarda cada píxel.</param>
/// <param name="Interlaced">Si las filas llegan en siete pasadas (Adam7) en lugar de arriba abajo.</param>
internal readonly record struct PngHeader(int Width, int Height, int BitDepth, PngColorType ColorType, bool Interlaced)
{
    /// <summary>Números (muestras) por píxel.</summary>
    public int Channels => ColorType switch
    {
        PngColorType.Grayscale or PngColorType.Palette => 1,
        PngColorType.GrayscaleAlpha => 2,
        PngColorType.Rgb => 3,
        _ => 4,
    };

    public int BitsPerPixel => Channels * BitDepth;

    /// <summary>
    /// Distancia, en bytes, entre un byte y "el mismo byte del píxel anterior", que es lo que comparan los filtros. Con
    /// menos de 8 bits por píxel es 1: los filtros trabajan con bytes, no con píxeles.
    /// </summary>
    public int FilterStride => Math.Max(1, BitsPerPixel / 8);

    /// <summary>Bytes que ocupa una fila de <paramref name="columns"/> píxeles; el último byte puede quedar a medias.</summary>
    public int RowBytes(int columns) => ((columns * BitsPerPixel) + 7) / 8;
}

/// <summary>Un color que el archivo declara transparente (bloque tRNS), con los valores originales de sus muestras.</summary>
internal readonly record struct PngColorKey(int Red, int Green, int Blue);

/// <summary>
/// Una pasada del entrelazado: qué píxeles de la imagen completa contiene. Empieza en (<see cref="StartX"/>,
/// <see cref="StartY"/>) y toma uno de cada <see cref="StepX"/> en horizontal y de cada <see cref="StepY"/> en vertical.
/// </summary>
internal readonly record struct PngPass(int StartX, int StartY, int StepX, int StepY)
{
    /// <summary>Sin entrelazado: una sola pasada con todos los píxeles.</summary>
    public static ReadOnlySpan<PngPass> Whole => WholePasses;

    /// <summary>
    /// Entrelazado Adam7: siete pasadas que van rellenando la imagen de menos a más detalle. Se pensó para mostrar una
    /// vista previa mientras la imagen se descargaba por una conexión lenta.
    /// </summary>
    public static ReadOnlySpan<PngPass> Adam7 => Adam7Passes;

    private static readonly PngPass[] WholePasses = [new(0, 0, 1, 1)];

    private static readonly PngPass[] Adam7Passes =
    [
        new(0, 0, 8, 8),
        new(4, 0, 8, 8),
        new(0, 4, 4, 8),
        new(2, 0, 4, 4),
        new(0, 2, 2, 4),
        new(1, 0, 2, 2),
        new(0, 1, 1, 2),
    ];

    /// <summary>Columnas de esta pasada en una imagen de ese ancho; 0 si la imagen es tan estrecha que no le toca ninguna.</summary>
    public int Columns(int width) => Count(width, StartX, StepX);

    /// <summary>Filas de esta pasada en una imagen de ese alto.</summary>
    public int Rows(int height) => Count(height, StartY, StepY);

    private static int Count(int size, int start, int step) => size > start ? (size - start + step - 1) / step : 0;
}

/// <summary>Lo que el lector saca de los bloques de un PNG antes de descomprimir los píxeles.</summary>
/// <param name="Header">La cabecera.</param>
/// <param name="Palette">Los colores de la paleta, ya con su opacidad; solo en las imágenes con paleta.</param>
/// <param name="ColorKey">El color transparente, en las imágenes de gris o RGB que declaran uno.</param>
/// <param name="ImageData">Dónde está, dentro del archivo, cada trozo de los datos comprimidos (bloques IDAT).</param>
internal sealed record PngLayout(
    PngHeader Header,
    Rgba32[]? Palette,
    PngColorKey? ColorKey,
    IReadOnlyList<(int Offset, int Length)> ImageData);

/// <summary>Las constantes del formato PNG que comparten el lector y el escritor.</summary>
internal static class PngFormat
{
    // Los nombres de los bloques, leídos como un número de 4 bytes.
    public const uint Header = 0x49484452;       // IHDR
    public const uint Palette = 0x504C5445;      // PLTE
    public const uint Transparency = 0x74524E53; // tRNS
    public const uint ImageData = 0x49444154;    // IDAT
    public const uint End = 0x49454E44;          // IEND

    /// <summary>Bytes de la cabecera (IHDR).</summary>
    public const int HeaderLength = 13;

    /// <summary>Lo que ocupa un bloque además de su contenido: 4 bytes de longitud, 4 de nombre y 4 de suma de comprobación.</summary>
    public const int ChunkOverhead = 12;

    public const int MaxPaletteEntries = 256;

    /// <summary>
    /// Los 8 bytes con los que empieza todo PNG. No son casuales: el primero (0x89) no es texto, así que nadie lo toma
    /// por un archivo de texto; "PNG" se lee al abrirlo; y los saltos de línea de Windows (0D 0A) y de Unix (0A) delatan
    /// si el archivo se copió "en modo texto", que los cambia y lo estropea.
    /// </summary>
    public static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Indica si el formato permite esa combinación de tipo de color y bits por muestra.</summary>
    public static bool IsValidCombination(byte colorType, byte bitDepth) => (PngColorType)colorType switch
    {
        PngColorType.Grayscale => bitDepth is 1 or 2 or 4 or 8 or 16,
        PngColorType.Palette => bitDepth is 1 or 2 or 4 or 8,
        PngColorType.Rgb or PngColorType.GrayscaleAlpha or PngColorType.Rgba => bitDepth is 8 or 16,
        _ => false,
    };
}
