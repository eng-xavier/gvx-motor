namespace GVX.Assets.Images;

/// <summary>Las marcas y constantes del formato JPEG (norma ITU T.81) que usa el lector.</summary>
internal static class JpegFormat
{
    /// <summary>Toda marca empieza con este byte; el siguiente dice cuál es.</summary>
    public const byte MarkerPrefix = 0xFF;

    public const byte StartOfImage = 0xD8;
    public const byte EndOfImage = 0xD9;
    public const byte StartOfScan = 0xDA;
    public const byte DefineQuantizationTables = 0xDB;
    public const byte DefineHuffmanTables = 0xC4;
    public const byte DefineRestartInterval = 0xDD;
    public const byte DefineNumberOfLines = 0xDC;
    public const byte DefineArithmeticConditioning = 0xCC;
    public const byte Comment = 0xFE;
    public const byte FirstRestart = 0xD0;
    public const byte LastRestart = 0xD7;
    public const byte FirstApplication = 0xE0;
    public const byte LastApplication = 0xEF;

    /// <summary>APP14: la usa Adobe para decir si los tres componentes son YCbCr o RGB.</summary>
    public const byte AdobeApplication = 0xEE;

    /// <summary>Marcas del principio de un fotograma (SOF): la cabecera con el tamaño y los componentes.</summary>
    public const byte BaselineFrame = 0xC0;
    public const byte ExtendedFrame = 0xC1;
    public const byte ProgressiveFrame = 0xC2;

    /// <summary>Lado de un bloque: la imagen se reparte en bloques de 8 × 8 muestras.</summary>
    public const int BlockSize = 8;

    /// <summary>Coeficientes de un bloque.</summary>
    public const int BlockLength = 64;

    /// <summary>
    /// Máximo de pasadas (SOS) de una imagen. Una progresiva normal tiene unas 10; cada pasada recorre la imagen, así que un
    /// archivo con miles haría trabajar al lector sin fin.
    /// </summary>
    public const int MaxScans = 128;

    /// <summary>
    /// El orden en zigzag: el coeficiente número k de los datos va en la posición <c>ZigZag[k]</c> del bloque (fila × 8 +
    /// columna). Así los de frecuencia baja, que importan más, van primero y los ceros del final se juntan.
    /// </summary>
    public static ReadOnlySpan<byte> ZigZag =>
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
        12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
        58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    /// <summary>Nombre de una marca de fotograma que el lector no admite, para explicarlo; <c>null</c> si no es de fotograma.</summary>
    public static string? UnsupportedFrameName(byte marker) => marker switch
    {
        0xC3 => "sin pérdida (lossless)",
        0xC5 or 0xC6 or 0xC7 => "jerárquico (diferencial)",
        >= 0xC9 and <= 0xCB => "con codificación aritmética",
        >= 0xCD and <= 0xCF => "jerárquico con codificación aritmética",
        _ => null,
    };
}

/// <summary>
/// Una tabla Huffman: qué código de bits corresponde a cada símbolo. Los códigos se deducen de cuántos hay de cada longitud
/// (de 1 a 16 bits), en orden, como manda el formato.
/// </summary>
internal sealed class JpegHuffmanTable
{
    /// <summary>Los códigos de hasta esta longitud se leen de una vez, mirando una tabla; los más largos, bit a bit.</summary>
    public const int LookupBits = 9;

    private const int MaxCodeLength = 16;

    // Para cada combinación de LookupBits bits: (longitud del código << 8) | símbolo, o 0 si el código es más largo.
    private readonly ushort[] _lookup = new ushort[1 << LookupBits];

    // Para cada longitud: el mayor código de esa longitud (-1 si no hay) y lo que hay que sumar a un código para hallar
    // la posición de su símbolo.
    private readonly int[] _maxCode = new int[MaxCodeLength + 1];
    private readonly int[] _valueOffset = new int[MaxCodeLength + 1];
    private readonly byte[] _values;

    private JpegHuffmanTable(byte[] values) => _values = values;

    /// <summary>Crea la tabla a partir de cuántos códigos hay de cada longitud y de los símbolos, en orden.</summary>
    /// <exception cref="ImageFileException">Si los números no forman una tabla válida.</exception>
    public static JpegHuffmanTable Create(ReadOnlySpan<byte> counts, ReadOnlySpan<byte> values)
    {
        var table = new JpegHuffmanTable(values.ToArray());
        int code = 0;
        int index = 0;
        for (int length = 1; length <= MaxCodeLength; length++)
        {
            int count = counts[length - 1];
            table._valueOffset[length] = index - code;
            for (int i = 0; i < count; i++)
            {
                // Antes de usar el código: con más códigos de los que caben en esta longitud, se saldría de la tabla.
                if (code >= 1 << length)
                {
                    throw new ImageFileException(
                        $"El archivo está dañado: una tabla Huffman tiene más códigos de {length} bits de los que caben.");
                }

                if (length <= LookupBits)
                {
                    int first = code << (LookupBits - length);
                    int entry = (length << 8) | values[index];
                    table._lookup.AsSpan(first, 1 << (LookupBits - length)).Fill((ushort)entry);
                }

                code++;
                index++;
            }

            table._maxCode[length] = count > 0 ? code - 1 : -1;

            // Ningún código puede ser todo unos: el siguiente libre tiene que caber aún en esta longitud.
            if (code >= 1 << length)
            {
                throw new ImageFileException(
                    $"El archivo está dañado: una tabla Huffman tiene más códigos de {length} bits de los que caben.");
            }

            code <<= 1;
        }

        return table;
    }

    /// <summary>El símbolo y la longitud del código que empieza con estos bits, si es de los cortos (ver <see cref="LookupBits"/>).</summary>
    public bool TryLookup(int bits, out int length, out int symbol)
    {
        int entry = _lookup[bits];
        length = entry >> 8;
        symbol = entry & 0xFF;
        return entry != 0;
    }

    /// <summary>
    /// Si <paramref name="code"/>, de <paramref name="length"/> bits, es un código de la tabla, su símbolo; si no, -1 (hay
    /// que seguir leyendo bits).
    /// </summary>
    public int SymbolOf(int code, int length) =>
        code <= _maxCode[length] ? _values[_valueOffset[length] + code] : -1;

    /// <summary>Longitud máxima de un código.</summary>
    public static int MaxLength => MaxCodeLength;
}
