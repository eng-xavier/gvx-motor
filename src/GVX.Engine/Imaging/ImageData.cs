namespace GVX.Engine.Imaging;

/// <summary>Un píxel: rojo, verde, azul y opacidad (alfa), cada uno de 0 a 255. Alfa 255 es opaco y 0, transparente.</summary>
public readonly record struct Rgba32(byte R, byte G, byte B, byte A)
{
    /// <summary>Un píxel opaco.</summary>
    public Rgba32(byte r, byte g, byte b)
        : this(r, g, b, byte.MaxValue)
    {
    }
}

/// <summary>
/// Una imagen en la memoria del procesador: 4 bytes por píxel (rojo, verde, azul y alfa), fila a fila y empezando por la
/// fila de arriba. Assets la lee de un archivo y Rendering la sube a la GPU como textura. No cambia después de crearla.
/// </summary>
public sealed class ImageData
{
    /// <summary>Bytes que ocupa cada píxel.</summary>
    public const int BytesPerPixel = 4;

    /// <summary>
    /// Lado máximo de una imagen, en píxeles. Con 4 bytes por píxel, una de 4096 × 4096 ocupa 64 MB: bastante para una
    /// textura, y un archivo no puede pedir más memoria que esa.
    /// </summary>
    public const int MaxSize = 4096;

    private readonly byte[] _pixels;

    /// <param name="width">Ancho en píxeles, de 1 a <see cref="MaxSize"/>.</param>
    /// <param name="height">Alto en píxeles, de 1 a <see cref="MaxSize"/>.</param>
    /// <param name="pixels">Los píxeles: ancho × alto × 4 bytes. Se copian.</param>
    /// <exception cref="ArgumentOutOfRangeException">Si el ancho o el alto no están entre 1 y <see cref="MaxSize"/>.</exception>
    /// <exception cref="ArgumentException">Si el número de bytes no corresponde al tamaño.</exception>
    public ImageData(int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (!IsValidSize(width, height))
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                $"Una imagen mide entre 1 y {MaxSize} píxeles de ancho y de alto (se pidió {width} × {height}).");
        }

        int expected = width * height * BytesPerPixel;
        if (pixels.Length != expected)
        {
            throw new ArgumentException(
                $"Una imagen de {width} × {height} ocupa {expected} bytes (se recibieron {pixels.Length}).",
                nameof(pixels));
        }

        // Copia propia: si quien creó la imagen modifica su arreglo después, la imagen no cambia.
        _pixels = pixels.ToArray();
        Width = width;
        Height = height;
    }

    /// <summary>Ancho en píxeles.</summary>
    public int Width { get; }

    /// <summary>Alto en píxeles.</summary>
    public int Height { get; }

    /// <summary>Todos los píxeles: 4 bytes cada uno (rojo, verde, azul, alfa), la fila de arriba primero.</summary>
    public ReadOnlySpan<byte> Pixels => _pixels;

    /// <summary>Indica si un ancho y un alto sirven para una imagen: los dos entre 1 y <see cref="MaxSize"/>.</summary>
    public static bool IsValidSize(int width, int height) =>
        width >= 1 && width <= MaxSize && height >= 1 && height <= MaxSize;

    /// <summary>El píxel de la columna <paramref name="x"/> y la fila <paramref name="y"/>; (0, 0) es la esquina de arriba a la izquierda.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si la posición queda fuera de la imagen.</exception>
    public Rgba32 GetPixel(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);

        int offset = ((y * Width) + x) * BytesPerPixel;
        return new Rgba32(_pixels[offset], _pixels[offset + 1], _pixels[offset + 2], _pixels[offset + 3]);
    }
}
