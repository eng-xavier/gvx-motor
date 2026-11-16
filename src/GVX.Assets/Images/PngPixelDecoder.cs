using System.IO.Compression;
using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>
/// Convierte los datos comprimidos de un PNG en píxeles de 4 bytes. Cada fila pasa por cuatro pasos:
/// <list type="number">
/// <item>se descomprime (zlib, la misma compresión de los archivos .zip);</item>
/// <item>se le quita el filtro: para comprimir mejor, el PNG no guarda cada byte sino su diferencia con los vecinos;</item>
/// <item>sus muestras (de 1 a 16 bits; gris, paleta o color) se convierten a rojo, verde, azul y alfa de 8 bits;</item>
/// <item>sus píxeles se colocan en su sitio, que con entrelazado no es una fila seguida.</item>
/// </list>
/// Se trabaja fila a fila: la memoria que se usa es la de la imagen final más dos filas, sea cual sea el archivo.
/// </summary>
internal static class PngPixelDecoder
{
    // Lo máximo que puede comprimir el método de zlib (deflate): 258 bytes repetidos caben, como poco, en 2 bits.
    private const long MaxCompressionRatio = 1032;

    private const string IncompleteMessage = "El archivo está incompleto: los datos de la imagen se acaban antes de completarla.";

    /// <summary>
    /// Los bytes que ocupan, ya descomprimidos, los datos de una imagen con esa cabecera: por cada fila de cada pasada,
    /// el byte del filtro y la fila.
    /// </summary>
    internal static long ScanlineBytes(PngHeader header)
    {
        long total = 0;
        foreach (PngPass pass in header.Interlaced ? PngPass.Adam7 : PngPass.Whole)
        {
            int columns = pass.Columns(header.Width);
            if (columns > 0)
            {
                total += (long)pass.Rows(header.Height) * (1 + header.RowBytes(columns));
            }
        }

        return total;
    }

    /// <exception cref="ImageFileException">Si los datos están dañados o no son los que corresponden al tamaño de la imagen.</exception>
    public static byte[] Decode(ReadOnlyMemory<byte> file, PngLayout layout)
    {
        PngHeader header = layout.Header;

        // Antes de reservar la memoria de la imagen: unos pocos bytes comprimidos no pueden contener una imagen
        // grande, así que un archivo diminuto que anuncia 4096 × 4096 píxeles se rechaza sin gastar nada.
        long compressedBytes = 0;
        foreach ((_, int length) in layout.ImageData)
        {
            compressedBytes += length;
        }

        if (compressedBytes * MaxCompressionRatio < ScanlineBytes(header))
        {
            throw new ImageFileException(IncompleteMessage);
        }

        var pixels = new byte[header.Width * header.Height * ImageData.BytesPerPixel];

        // La fila que se está leyendo y la anterior, que los filtros necesitan. Se intercambian en cada fila.
        byte[] current = new byte[header.RowBytes(header.Width)];
        byte[] previous = new byte[current.Length];
        byte[] expanded = new byte[header.Width * ImageData.BytesPerPixel];
        Span<byte> single = stackalloc byte[1];
        uint checksum = Adler32.Initial;

        try
        {
            using var compressed = new ChunkDataStream(file, layout.ImageData, compressedBytes);
            using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);

            foreach (PngPass pass in header.Interlaced ? PngPass.Adam7 : PngPass.Whole)
            {
                int columns = pass.Columns(header.Width);
                int rows = pass.Rows(header.Height);
                if (columns == 0 || rows == 0)
                {
                    // En una imagen pequeña hay pasadas a las que no les toca ningún píxel: no ocupan ni un byte.
                    continue;
                }

                // Cada pasada es una imagen pequeña independiente: su primera fila no tiene fila anterior.
                int rowBytes = header.RowBytes(columns);
                previous.AsSpan(0, rowBytes).Clear();

                for (int passRow = 0; passRow < rows; passRow++)
                {
                    Span<byte> row = current.AsSpan(0, rowBytes);

                    // Se pide justo lo que la cabecera anuncia, ni un byte más: unos datos preparados para
                    // descomprimirse en gigas (una "bomba de descompresión") no llegan a ocupar memoria.
                    if (!TryFill(zlib, single) || !TryFill(zlib, row))
                    {
                        throw new ImageFileException(IncompleteMessage);
                    }

                    // La suma de comprobación de zlib es la de los bytes tal como salen de descomprimir, con el filtro puesto.
                    checksum = Adler32.Update(Adler32.Update(checksum, single), row);

                    Unfilter(single[0], row, previous.AsSpan(0, rowBytes), header.FilterStride);

                    Span<byte> rgba = expanded.AsSpan(0, columns * ImageData.BytesPerPixel);
                    Expand(row, rgba, layout);
                    Place(rgba, pixels, header.Width, pass, passRow);

                    (current, previous) = (previous, current);
                }
            }

            // Si después de la última fila sale algo más, la cabecera y los datos se contradicen. Con pedir un byte
            // basta para saberlo, y no se descomprime el resto.
            if (zlib.Read(single) != 0)
            {
                throw new ImageFileException("El archivo está dañado: contiene más datos de los que caben en una imagen de su tamaño.");
            }

            // Los datos comprimidos terminan con su propia suma de comprobación. Si llegan enteros, zlib ya la ha
            // comprobado; pero si se acaban antes de ella, .NET no avisa, y hay que mirarlo aquí. Hay dos formas de
            // saber que llegaron enteros: zlib terminó sin necesitar el último byte (lo que venga detrás del final no
            // son datos y se ignora), o los 4 últimos bytes son justo la suma de lo descomprimido.
            if (compressed.WasReadToTheEnd && !compressed.EndsWith(checksum))
            {
                throw new ImageFileException(IncompleteMessage);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw new ImageFileException("El archivo está dañado: los datos comprimidos de la imagen no se pueden descomprimir.", ex);
        }

        return pixels;
    }

    /// <summary>
    /// Deshace el filtro de una fila, en el mismo arreglo. Al guardar, a cada byte se le restó una predicción hecha con
    /// sus vecinos ya conocidos (el de la izquierda, el de arriba o los dos); aquí se le vuelve a sumar. Las sumas dan
    /// la vuelta al pasar de 255, como las restas al bajar de 0.
    /// </summary>
    /// <param name="filter">El filtro de la fila, de 0 a 4.</param>
    /// <param name="row">La fila filtrada; al terminar contiene los bytes originales.</param>
    /// <param name="previous">La fila de arriba, ya sin filtro; todo ceros para la primera fila.</param>
    /// <param name="stride">Distancia en bytes hasta "el mismo byte del píxel de la izquierda".</param>
    internal static void Unfilter(byte filter, Span<byte> row, ReadOnlySpan<byte> previous, int stride)
    {
        switch (filter)
        {
            case 0: // Ninguno: la fila se guardó tal cual.
                break;

            case 1: // Sub: la diferencia con el píxel de la izquierda. Los primeros bytes no tienen izquierda.
                for (int i = stride; i < row.Length; i++)
                {
                    row[i] = (byte)(row[i] + row[i - stride]);
                }

                break;

            case 2: // Up: la diferencia con el píxel de arriba.
                for (int i = 0; i < row.Length; i++)
                {
                    row[i] = (byte)(row[i] + previous[i]);
                }

                break;

            case 3: // Average: la diferencia con la media (hacia abajo) del de la izquierda y el de arriba.
                for (int i = 0; i < row.Length; i++)
                {
                    int left = i >= stride ? row[i - stride] : 0;
                    row[i] = (byte)(row[i] + ((left + previous[i]) >> 1));
                }

                break;

            case 4: // Paeth: la diferencia con el vecino que más se parece a "izquierda + arriba - esquina".
                for (int i = 0; i < row.Length; i++)
                {
                    int left = i >= stride ? row[i - stride] : 0;
                    int upperLeft = i >= stride ? previous[i - stride] : 0;
                    row[i] = (byte)(row[i] + PaethPredictor(left, previous[i], upperLeft));
                }

                break;

            default:
                throw new ImageFileException($"El archivo está dañado: una fila usa el filtro {filter}, y solo existen del 0 al 4.");
        }
    }

    // La predicción de Alan Paeth: de los tres vecinos, el más cercano a (izquierda + arriba - esquina). En los empates
    // gana la izquierda, luego arriba y luego la esquina; el orden importa, porque quien guardó la imagen usó el mismo.
    private static int PaethPredictor(int left, int up, int upperLeft)
    {
        int estimate = left + up - upperLeft;
        int distanceLeft = Math.Abs(estimate - left);
        int distanceUp = Math.Abs(estimate - up);
        int distanceUpperLeft = Math.Abs(estimate - upperLeft);

        if (distanceLeft <= distanceUp && distanceLeft <= distanceUpperLeft)
        {
            return left;
        }

        return distanceUp <= distanceUpperLeft ? up : upperLeft;
    }

    // Convierte una fila ya sin filtro en píxeles de 4 bytes. El número de píxeles lo da el tamaño del destino.
    private static void Expand(ReadOnlySpan<byte> row, Span<byte> rgba, PngLayout layout)
    {
        PngHeader header = layout.Header;
        int columns = rgba.Length / ImageData.BytesPerPixel;
        int depth = header.BitDepth;

        // Los dos casos de casi todas las texturas, por la vía rápida.
        if (depth == 8 && header.ColorType == PngColorType.Rgba)
        {
            row[..rgba.Length].CopyTo(rgba);
            return;
        }

        if (depth == 8 && header.ColorType == PngColorType.Rgb && layout.ColorKey is null)
        {
            for (int x = 0; x < columns; x++)
            {
                rgba[x * 4] = row[x * 3];
                rgba[(x * 4) + 1] = row[(x * 3) + 1];
                rgba[(x * 4) + 2] = row[(x * 3) + 2];
                rgba[(x * 4) + 3] = byte.MaxValue;
            }

            return;
        }

        for (int x = 0; x < columns; x++)
        {
            Rgba32 pixel = ReadPixel(row, x, layout);
            rgba[x * 4] = pixel.R;
            rgba[(x * 4) + 1] = pixel.G;
            rgba[(x * 4) + 2] = pixel.B;
            rgba[(x * 4) + 3] = pixel.A;
        }
    }

    private static Rgba32 ReadPixel(ReadOnlySpan<byte> row, int x, PngLayout layout)
    {
        int depth = layout.Header.BitDepth;
        switch (layout.Header.ColorType)
        {
            case PngColorType.Grayscale:
            {
                int gray = Sample(row, x, depth);
                byte value = ToByte(gray, depth);

                // El color transparente se compara con el valor original, antes de pasarlo a 8 bits.
                bool transparent = layout.ColorKey is { } key && gray == key.Red;
                return new Rgba32(value, value, value, transparent ? byte.MinValue : byte.MaxValue);
            }

            case PngColorType.Rgb:
            {
                int red = Sample(row, x * 3, depth);
                int green = Sample(row, (x * 3) + 1, depth);
                int blue = Sample(row, (x * 3) + 2, depth);
                bool transparent = layout.ColorKey is { } key && red == key.Red && green == key.Green && blue == key.Blue;
                return new Rgba32(ToByte(red, depth), ToByte(green, depth), ToByte(blue, depth), transparent ? byte.MinValue : byte.MaxValue);
            }

            case PngColorType.Palette:
            {
                // El número lo dice el archivo: hay que comprobar que ese color existe antes de ir a buscarlo.
                Rgba32[] palette = layout.Palette!;
                int index = Sample(row, x, depth);
                if (index >= palette.Length)
                {
                    throw new ImageFileException(
                        $"El archivo está dañado: un píxel usa el color número {index} de la paleta, que solo tiene {palette.Length}.");
                }

                return palette[index];
            }

            case PngColorType.GrayscaleAlpha:
            {
                byte value = ToByte(Sample(row, x * 2, depth), depth);
                return new Rgba32(value, value, value, ToByte(Sample(row, (x * 2) + 1, depth), depth));
            }

            default:
                return new Rgba32(
                    ToByte(Sample(row, x * 4, depth), depth),
                    ToByte(Sample(row, (x * 4) + 1, depth), depth),
                    ToByte(Sample(row, (x * 4) + 2, depth), depth),
                    ToByte(Sample(row, (x * 4) + 3, depth), depth));
        }
    }

    // La muestra número `index` de la fila, con su valor original: de 0 a 2^bits - 1.
    private static int Sample(ReadOnlySpan<byte> row, int index, int depth)
    {
        switch (depth)
        {
            case 8:
                return row[index];

            case 16: // Dos bytes, el más significativo primero.
                return (row[index * 2] << 8) | row[(index * 2) + 1];

            default: // 1, 2 o 4 bits: varias muestras por byte, la primera en los bits más altos.
                int bit = index * depth;
                int shift = 8 - depth - (bit & 7);
                return (row[bit >> 3] >> shift) & ((1 << depth) - 1);
        }
    }

    // Pasa una muestra a 8 bits conservando la proporción: el máximo sigue siendo el máximo (255) y el resto se
    // redondea al valor más cercano.
    private static byte ToByte(int sample, int depth) => depth switch
    {
        8 => (byte)sample,
        16 => (byte)(((sample * 255) + 32767) / 65535),
        _ => (byte)(sample * 255 / ((1 << depth) - 1)),
    };

    // Copia los píxeles de una fila de una pasada a su sitio en la imagen completa.
    private static void Place(ReadOnlySpan<byte> rgba, Span<byte> pixels, int width, PngPass pass, int passRow)
    {
        int rowStart = (pass.StartY + (passRow * pass.StepY)) * width * ImageData.BytesPerPixel;
        if (pass.StepX == 1)
        {
            rgba.CopyTo(pixels[rowStart..]);
            return;
        }

        for (int source = 0, x = pass.StartX; source < rgba.Length; source += ImageData.BytesPerPixel, x += pass.StepX)
        {
            rgba.Slice(source, ImageData.BytesPerPixel).CopyTo(pixels.Slice(rowStart + (x * ImageData.BytesPerPixel), ImageData.BytesPerPixel));
        }
    }

    // Llena el destino entero; devuelve false si los datos se acaban antes.
    private static bool TryFill(Stream stream, Span<byte> destination)
    {
        while (!destination.IsEmpty)
        {
            int read = stream.Read(destination);
            if (read == 0)
            {
                return false;
            }

            destination = destination[read..];
        }

        return true;
    }

    /// <summary>
    /// Presenta los bloques IDAT de un archivo, que pueden ser muchos, como una sola secuencia seguida de bytes, sin
    /// copiarlos: zlib los lee como si fueran un único tramo.
    /// </summary>
    private sealed class ChunkDataStream : Stream
    {
        private readonly ReadOnlyMemory<byte> _file;
        private readonly IReadOnlyList<(int Offset, int Length)> _chunks;
        private readonly long _totalBytes;
        private long _delivered;
        private int _chunk;
        private int _consumed;

        public ChunkDataStream(ReadOnlyMemory<byte> file, IReadOnlyList<(int Offset, int Length)> chunks, long totalBytes)
        {
            _file = file;
            _chunks = chunks;
            _totalBytes = totalBytes;
        }

        /// <summary>
        /// Indica si zlib llegó a pedir el último byte. Ese byte se entrega siempre solo, y zlib deja de pedir en
        /// cuanto sus datos terminan: si no lo pidió, es que terminaron antes y lo que queda es relleno.
        /// </summary>
        public bool WasReadToTheEnd => _delivered == _totalBytes;

        /// <summary>Indica si los 4 últimos bytes de todos los bloques juntos son ese número.</summary>
        public bool EndsWith(uint value)
        {
            // Los 4 bytes pueden estar repartidos entre varios bloques: se recogen de atrás adelante.
            uint last = 0;
            int found = 0;
            for (int chunk = _chunks.Count - 1; chunk >= 0 && found < 4; chunk--)
            {
                (int offset, int length) = _chunks[chunk];
                ReadOnlySpan<byte> content = _file.Span.Slice(offset, length);
                for (int i = content.Length - 1; i >= 0 && found < 4; i--)
                {
                    last |= (uint)content[i] << (8 * found);
                    found++;
                }
            }

            return found == 4 && last == value;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            while (_chunk < _chunks.Count && !buffer.IsEmpty)
            {
                (int offset, int length) = _chunks[_chunk];
                int available = length - _consumed;
                if (available == 0)
                {
                    _chunk++;
                    _consumed = 0;
                    continue;
                }

                // Todo menos el último byte se entrega de una vez; el último, aparte (ver WasReadToTheEnd).
                long beforeTheLast = _totalBytes - _delivered - 1;
                int count = (int)Math.Min(Math.Min(available, buffer.Length), Math.Max(beforeTheLast, 1));
                _file.Span.Slice(offset + _consumed, count).CopyTo(buffer);
                _consumed += count;
                _delivered += count;
                return count;
            }

            return 0;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
