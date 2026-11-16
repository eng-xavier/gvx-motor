using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace GVX.Tests.Assets;

/// <summary>
/// Construye archivos PNG pieza a pieza para las pruebas, también los que están mal a propósito. No usa nada del lector
/// ni del escritor del motor: la suma de comprobación, los filtros y el entrelazado están escritos aquí de otra manera,
/// a partir de la especificación, para que un error de comprensión en un lado no se tape con el mismo error en el otro.
/// </summary>
internal static class PngBuilder
{
    public static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Firma más bloques.</summary>
    public static byte[] File(params byte[][] chunks) => Join([Signature, .. chunks]);

    /// <summary>Un bloque con su longitud, su nombre y su suma de comprobación correctas.</summary>
    public static byte[] Chunk(string name, params byte[] content)
    {
        byte[] nameBytes = Encoding.ASCII.GetBytes(name);
        var chunk = new byte[12 + content.Length];
        BinaryPrimitives.WriteUInt32BigEndian(chunk, (uint)content.Length);
        nameBytes.CopyTo(chunk, 4);
        content.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + content.Length), Crc(chunk.AsSpan(4, 4 + content.Length)));
        return chunk;
    }

    public static byte[] Header(
        uint width,
        uint height,
        int bitDepth,
        int colorType,
        int interlace = 0,
        int compression = 0,
        int filter = 0)
    {
        var content = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(content, width);
        BinaryPrimitives.WriteUInt32BigEndian(content.AsSpan(4), height);
        content[8] = (byte)bitDepth;
        content[9] = (byte)colorType;
        content[10] = (byte)compression;
        content[11] = (byte)filter;
        content[12] = (byte)interlace;
        return Chunk("IHDR", content);
    }

    /// <summary>Un bloque IDAT con esos bytes (filtro de cada fila + fila) comprimidos.</summary>
    public static byte[] ImageData(byte[] scanlines) => Chunk("IDAT", Compress(scanlines));

    public static byte[] End() => Chunk("IEND");

    public static byte[] Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    /// <summary>CRC-32 calculado bit a bit, sin tabla: lento, pero es otra forma de hacer la misma cuenta.</summary>
    public static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                uint lowest = crc & 1;
                crc >>= 1;
                if (lowest == 1)
                {
                    crc ^= 0xEDB88320;
                }
            }
        }

        return crc ^ 0xFFFFFFFF;
    }

    /// <summary>Recalcula la suma de comprobación de todos los bloques de un archivo, después de haberlo cambiado.</summary>
    public static void FixChecksums(byte[] file)
    {
        int position = Signature.Length;
        while (position + 12 <= file.Length)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position));
            if (length > (uint)(file.Length - position - 12))
            {
                return;
            }

            BinaryPrimitives.WriteUInt32BigEndian(
                file.AsSpan(position + 8 + (int)length),
                Crc(file.AsSpan(position + 4, 4 + (int)length)));
            position += 12 + (int)length;
        }
    }

    public static byte[] Join(params byte[][] parts)
    {
        var result = new byte[parts.Sum(part => part.Length)];
        int position = 0;
        foreach (byte[] part in parts)
        {
            part.CopyTo(result, position);
            position += part.Length;
        }

        return result;
    }
}

/// <summary>
/// Una imagen de prueba en cualquiera de las variantes del formato PNG: guarda las muestras tal como irían en el
/// archivo y sabe escribir el PNG y decir qué píxeles de 4 bytes debería dar un lector correcto.
/// </summary>
internal sealed class PngTestImage
{
    public const int Grayscale = 0;
    public const int Rgb = 2;
    public const int Palette = 3;
    public const int GrayscaleAlpha = 4;
    public const int Rgba = 6;

    // La tabla del entrelazado Adam7 tal como la dibuja la especificación: a qué pasada pertenece cada píxel de un
    // cuadrado de 8 × 8 que se repite por toda la imagen.
    private static readonly int[,] Adam7 =
    {
        { 1, 6, 4, 6, 2, 6, 4, 6 },
        { 7, 7, 7, 7, 7, 7, 7, 7 },
        { 5, 6, 5, 6, 5, 6, 5, 6 },
        { 7, 7, 7, 7, 7, 7, 7, 7 },
        { 3, 6, 4, 6, 3, 6, 4, 6 },
        { 7, 7, 7, 7, 7, 7, 7, 7 },
        { 5, 6, 5, 6, 5, 6, 5, 6 },
        { 7, 7, 7, 7, 7, 7, 7, 7 },
    };

    private readonly int[] _samples;

    public PngTestImage(int width, int height, int colorType, int bitDepth, bool interlaced, int seed)
    {
        Width = width;
        Height = height;
        ColorType = colorType;
        BitDepth = bitDepth;
        Interlaced = interlaced;

        var random = new Random(seed);
        if (colorType == Palette)
        {
            // Tantos colores como caben en los bits de cada píxel.
            PaletteColors = new byte[(1 << bitDepth) * 3];
            random.NextBytes(PaletteColors);
        }

        int limit = colorType == Palette ? PaletteColors!.Length / 3 : 1 << bitDepth;
        _samples = new int[width * height * Channels];
        for (int i = 0; i < _samples.Length; i++)
        {
            _samples[i] = random.Next(limit);
        }
    }

    public int Width { get; }

    public int Height { get; }

    public int ColorType { get; }

    public int BitDepth { get; }

    public bool Interlaced { get; }

    /// <summary>Contenido del bloque PLTE: 3 bytes por color.</summary>
    public byte[]? PaletteColors { get; set; }

    /// <summary>Contenido del bloque tRNS, si la imagen lo lleva.</summary>
    public byte[]? Transparency { get; set; }

    /// <summary>Qué filtro usa cada fila, según su número dentro de los datos (contando todas las pasadas).</summary>
    public Func<int, int> FilterOfRow { get; set; } = _ => 0;

    public int Channels => ColorType switch
    {
        Grayscale or Palette => 1,
        GrayscaleAlpha => 2,
        Rgb => 3,
        _ => 4,
    };

    public string Description =>
        $"tipo {ColorType}, {BitDepth} bits, {Width}×{Height}, {(Interlaced ? "entrelazado" : "sin entrelazar")}";

    public int Sample(int x, int y, int channel) => _samples[(((y * Width) + x) * Channels) + channel];

    public void SetSample(int x, int y, int channel, int value) => _samples[(((y * Width) + x) * Channels) + channel] = value;

    /// <summary>El archivo PNG completo.</summary>
    public byte[] ToPng(int imageDataChunks = 1)
    {
        var chunks = new List<byte[]>
        {
            PngBuilder.Header((uint)Width, (uint)Height, BitDepth, ColorType, Interlaced ? 1 : 0),
        };

        if (PaletteColors is not null)
        {
            chunks.Add(PngBuilder.Chunk("PLTE", PaletteColors));
        }

        if (Transparency is not null)
        {
            chunks.Add(PngBuilder.Chunk("tRNS", Transparency));
        }

        byte[] compressed = PngBuilder.Compress(Scanlines());
        int chunkLength = Math.Max(1, (compressed.Length + imageDataChunks - 1) / imageDataChunks);
        for (int start = 0; start < compressed.Length; start += chunkLength)
        {
            chunks.Add(PngBuilder.Chunk("IDAT", compressed[start..Math.Min(compressed.Length, start + chunkLength)]));
        }

        chunks.Add(PngBuilder.End());
        return PngBuilder.File([.. chunks]);
    }

    /// <summary>Lo que va dentro de los bloques IDAT antes de comprimir: el filtro de cada fila seguido de la fila filtrada.</summary>
    public byte[] Scanlines()
    {
        var output = new List<byte>();
        int stride = Math.Max(1, Channels * BitDepth / 8);
        int rowNumber = 0;

        foreach (List<List<(int X, int Y)>> pass in Passes())
        {
            byte[]? previous = null;
            foreach (List<(int X, int Y)> rowPixels in pass)
            {
                byte[] row = Pack(rowPixels);
                int filter = FilterOfRow(rowNumber++);
                output.Add((byte)filter);
                output.AddRange(Filter(filter, row, previous ?? new byte[row.Length], stride));
                previous = row;
            }
        }

        return [.. output];
    }

    /// <summary>Los píxeles que debería devolver un lector correcto: 4 bytes cada uno, la fila de arriba primero.</summary>
    public byte[] ExpectedRgba()
    {
        var rgba = new byte[Width * Height * 4];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                ExpectedPixel(x, y).CopyTo(rgba, ((y * Width) + x) * 4);
            }
        }

        return rgba;
    }

    private byte[] ExpectedPixel(int x, int y)
    {
        switch (ColorType)
        {
            case Grayscale:
            {
                int gray = Sample(x, y, 0);
                bool transparent = Transparency is not null && gray == (ReadKey(0) & ((1 << BitDepth) - 1));
                return [Scale(gray), Scale(gray), Scale(gray), (byte)(transparent ? 0 : 255)];
            }

            case Rgb:
            {
                int mask = (1 << BitDepth) - 1;
                bool transparent = Transparency is not null
                    && Sample(x, y, 0) == (ReadKey(0) & mask)
                    && Sample(x, y, 1) == (ReadKey(1) & mask)
                    && Sample(x, y, 2) == (ReadKey(2) & mask);
                return [Scale(Sample(x, y, 0)), Scale(Sample(x, y, 1)), Scale(Sample(x, y, 2)), (byte)(transparent ? 0 : 255)];
            }

            case Palette:
            {
                int index = Sample(x, y, 0);
                byte alpha = Transparency is not null && index < Transparency.Length ? Transparency[index] : (byte)255;
                return [PaletteColors![index * 3], PaletteColors[(index * 3) + 1], PaletteColors[(index * 3) + 2], alpha];
            }

            case GrayscaleAlpha:
            {
                byte gray = Scale(Sample(x, y, 0));
                return [gray, gray, gray, Scale(Sample(x, y, 1))];
            }

            default:
                return [Scale(Sample(x, y, 0)), Scale(Sample(x, y, 1)), Scale(Sample(x, y, 2)), Scale(Sample(x, y, 3))];
        }
    }

    private int ReadKey(int sample) => BinaryPrimitives.ReadUInt16BigEndian(Transparency.AsSpan(sample * 2));

    // De la profundidad del archivo a 8 bits, con números decimales: la proporción exacta, redondeada.
    private byte Scale(int sample) =>
        (byte)Math.Round(sample * 255.0 / ((1 << BitDepth) - 1), MidpointRounding.AwayFromZero);

    // Las filas de cada pasada, con las coordenadas de sus píxeles. Sin entrelazado hay una sola pasada.
    private List<List<List<(int X, int Y)>>> Passes()
    {
        var passes = new List<List<List<(int X, int Y)>>>();
        for (int pass = 1; pass <= (Interlaced ? 7 : 1); pass++)
        {
            var rows = new List<List<(int X, int Y)>>();
            for (int y = 0; y < Height; y++)
            {
                var row = new List<(int X, int Y)>();
                for (int x = 0; x < Width; x++)
                {
                    if (!Interlaced || Adam7[y % 8, x % 8] == pass)
                    {
                        row.Add((x, y));
                    }
                }

                if (row.Count > 0)
                {
                    rows.Add(row);
                }
            }

            passes.Add(rows);
        }

        return passes;
    }

    // Empaqueta las muestras de una fila: con menos de 8 bits van varias por byte, la primera en los bits altos; con 16,
    // el byte más significativo primero.
    private byte[] Pack(List<(int X, int Y)> pixels)
    {
        var bits = new List<bool>();
        foreach ((int x, int y) in pixels)
        {
            for (int channel = 0; channel < Channels; channel++)
            {
                int sample = Sample(x, y, channel);
                for (int bit = BitDepth - 1; bit >= 0; bit--)
                {
                    bits.Add(((sample >> bit) & 1) == 1);
                }
            }
        }

        var row = new byte[(bits.Count + 7) / 8];
        for (int i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                row[i / 8] |= (byte)(0x80 >> (i % 8));
            }
        }

        return row;
    }

    // Los filtros en el sentido de quien guarda: a cada byte se le resta su predicción.
    private static byte[] Filter(int filter, byte[] row, byte[] previous, int stride)
    {
        var filtered = new byte[row.Length];
        for (int i = 0; i < row.Length; i++)
        {
            int a = i >= stride ? row[i - stride] : 0;      // izquierda
            int b = previous[i];                            // arriba
            int c = i >= stride ? previous[i - stride] : 0; // esquina de arriba a la izquierda
            int prediction = filter switch
            {
                0 => 0,
                1 => a,
                2 => b,
                3 => (a + b) / 2,
                4 => Paeth(a, b, c),
                _ => 0, // Un filtro inválido, para las pruebas de errores: los bytes van tal cual.
            };
            filtered[i] = (byte)(row[i] - prediction);
        }

        return filtered;
    }

    // Tal como lo escribe la especificación.
    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    }
}
