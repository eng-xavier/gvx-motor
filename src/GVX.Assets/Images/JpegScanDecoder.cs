namespace GVX.Assets.Images;

/// <summary>
/// Un componente de la imagen (el brillo Y, el color Cb o Cr, o el gris) y sus coeficientes. Cada componente se guarda
/// en bloques de 8 × 8; los de color suelen tener menos muestras que el brillo (submuestreo).
/// </summary>
internal sealed class JpegComponent
{
    public JpegComponent(int id, int horizontal, int vertical, int quantizationTable)
    {
        Id = id;
        Horizontal = horizontal;
        Vertical = vertical;
        QuantizationTable = quantizationTable;
    }

    /// <summary>El número con el que lo nombran las pasadas.</summary>
    public int Id { get; }

    /// <summary>Muestras por cada bloque de la MCU, a lo ancho (1 a 4).</summary>
    public int Horizontal { get; }

    /// <summary>Muestras por cada bloque de la MCU, a lo alto (1 a 4).</summary>
    public int Vertical { get; }

    /// <summary>Qué tabla de cuantización usa (0 a 3).</summary>
    public int QuantizationTable { get; }

    /// <summary>Muestras que tiene de verdad, a lo ancho y a lo alto (sin el relleno hasta el bloque).</summary>
    public int SamplesWide { get; set; }

    public int SamplesHigh { get; set; }

    /// <summary>Bloques que cubren sus muestras: los que recorre una pasada solo de este componente.</summary>
    public int UsedBlocksWide { get; set; }

    public int UsedBlocksHigh { get; set; }

    /// <summary>Bloques guardados, con el relleno hasta MCU completas: los que recorre una pasada intercalada.</summary>
    public int BlocksWide { get; set; }

    public int BlocksHigh { get; set; }

    /// <summary>Los coeficientes de todos sus bloques, 64 por bloque, en orden natural (fila × 8 + columna).</summary>
    public short[] Coefficients { get; set; } = [];

    /// <summary>La tabla de cuantización, en orden natural, tal como estaba en su primera pasada; <c>null</c> si aún no tuvo ninguna.</summary>
    public ushort[]? Quantization { get; set; }

    /// <summary>El valor DC del último bloque leído: cada bloque solo guarda la diferencia con el anterior.</summary>
    public int DcPredictor { get; set; }
}

/// <summary>Lo que dice la cabecera del fotograma (SOF), ya comprobado.</summary>
internal sealed class JpegFrame
{
    public JpegFrame(int width, int height, bool progressive, JpegComponent[] components)
    {
        Width = width;
        Height = height;
        Progressive = progressive;
        Components = components;
        MaxHorizontal = components.Max(c => c.Horizontal);
        MaxVertical = components.Max(c => c.Vertical);
        McusWide = DivideUp(width, JpegFormat.BlockSize * MaxHorizontal);
        McusHigh = DivideUp(height, JpegFormat.BlockSize * MaxVertical);

        foreach (JpegComponent component in components)
        {
            component.SamplesWide = DivideUp(width * component.Horizontal, MaxHorizontal);
            component.SamplesHigh = DivideUp(height * component.Vertical, MaxVertical);
            component.UsedBlocksWide = DivideUp(component.SamplesWide, JpegFormat.BlockSize);
            component.UsedBlocksHigh = DivideUp(component.SamplesHigh, JpegFormat.BlockSize);
            component.BlocksWide = McusWide * component.Horizontal;
            component.BlocksHigh = McusHigh * component.Vertical;
            component.Coefficients = new short[component.BlocksWide * component.BlocksHigh * JpegFormat.BlockLength];
        }
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Si los coeficientes llegan en varias pasadas, de lo grueso a lo fino (SOF2).</summary>
    public bool Progressive { get; }

    public JpegComponent[] Components { get; }

    public int MaxHorizontal { get; }

    public int MaxVertical { get; }

    /// <summary>Unidades mínimas de codificación (MCU) a lo ancho y a lo alto.</summary>
    public int McusWide { get; }

    public int McusHigh { get; }

    public static int DivideUp(int value, int divisor) => (value + divisor - 1) / divisor;
}

/// <summary>Un componente de una pasada, con sus tablas Huffman.</summary>
internal readonly record struct JpegScanComponent(JpegComponent Component, JpegHuffmanTable? Dc, JpegHuffmanTable? Ac);

/// <summary>Lo que dice la cabecera de una pasada (SOS), ya comprobado.</summary>
/// <param name="Components">Los componentes que trae, en orden.</param>
/// <param name="SpectralStart">Primer coeficiente (en zigzag) que trae: 0 es el DC.</param>
/// <param name="SpectralEnd">Último coeficiente que trae.</param>
/// <param name="ApproximationHigh">En una pasada de refinamiento, el bit que se refinaba antes; 0 en la primera.</param>
/// <param name="ApproximationLow">Cuántos bits de abajo faltan todavía (aproximaciones sucesivas).</param>
internal sealed record JpegScan(
    JpegScanComponent[] Components,
    int SpectralStart,
    int SpectralEnd,
    int ApproximationHigh,
    int ApproximationLow);

/// <summary>
/// Lee los datos comprimidos de una pasada y deja los coeficientes en sus componentes. Sirve para las imágenes
/// secuenciales (todo en una pasada) y las progresivas (DC primero, después bandas de coeficientes AC, y luego los bits de
/// abajo en pasadas de refinamiento).
/// </summary>
/// <remarks>
/// Los datos van bit a bit. Un byte 0xFF de los datos va seguido de un 0x00 que se descarta; cualquier otro byte detrás
/// de 0xFF es una marca y los datos se acaban ahí. Si hiciera falta un solo bit más allá, la imagen está cortada o
/// dañada: es un error, no se rellena con ceros como hacen otros lectores, porque esos bits deciden píxeles.
/// </remarks>
internal sealed class JpegScanDecoder
{
    private readonly byte[] _data;
    private readonly int _end;
    private readonly JpegFrame _frame;
    private readonly JpegScan _scan;
    private int _position;
    private ulong _bits;
    private int _bitCount;
    private int _paddingBits;
    private bool _atMarker;
    private int _endOfBandRun;

    private JpegScanDecoder(byte[] data, int start, int end, JpegFrame frame, JpegScan scan)
    {
        _data = data;
        _position = start;
        _end = end;
        _frame = frame;
        _scan = scan;
    }

    /// <summary>Lee una pasada que empieza en <paramref name="start"/> y devuelve dónde empieza la marca que la sigue.</summary>
    /// <exception cref="ImageFileException">Si los datos están dañados o cortados.</exception>
    public static int Decode(byte[] data, int start, int end, JpegFrame frame, JpegScan scan, int restartInterval)
    {
        var decoder = new JpegScanDecoder(data, start, end, frame, scan);
        decoder.Run(restartInterval);
        return decoder.FindMarker(decoder._position);
    }

    private void Run(int restartInterval)
    {
        foreach (JpegScanComponent part in _scan.Components)
        {
            part.Component.DcPredictor = 0;
        }

        // Una pasada de un solo componente recorre sus bloques uno a uno; una de varios, MCU a MCU.
        bool single = _scan.Components.Length == 1;
        JpegComponent first = _scan.Components[0].Component;
        int units = single ? first.UsedBlocksWide * first.UsedBlocksHigh : _frame.McusWide * _frame.McusHigh;

        for (int unit = 0; unit < units; unit++)
        {
            if (restartInterval > 0 && unit > 0 && unit % restartInterval == 0)
            {
                Restart(((unit / restartInterval) - 1) % 8);
            }

            if (single)
            {
                int x = unit % first.UsedBlocksWide;
                int y = unit / first.UsedBlocksWide;
                DecodeBlock(_scan.Components[0], x, y);
                continue;
            }

            int mcuX = unit % _frame.McusWide;
            int mcuY = unit / _frame.McusWide;
            foreach (JpegScanComponent part in _scan.Components)
            {
                JpegComponent component = part.Component;
                for (int v = 0; v < component.Vertical; v++)
                {
                    for (int h = 0; h < component.Horizontal; h++)
                    {
                        DecodeBlock(part, (mcuX * component.Horizontal) + h, (mcuY * component.Vertical) + v);
                    }
                }
            }
        }
    }

    private void DecodeBlock(JpegScanComponent part, int blockX, int blockY)
    {
        JpegComponent component = part.Component;
        int offset = ((blockY * component.BlocksWide) + blockX) * JpegFormat.BlockLength;
        Span<short> block = component.Coefficients.AsSpan(offset, JpegFormat.BlockLength);

        if (!_frame.Progressive)
        {
            DecodeSequential(part, block);
        }
        else if (_scan.SpectralStart == 0)
        {
            if (_scan.ApproximationHigh == 0)
            {
                DecodeDcFirst(part, block);
            }
            else if (ReadBits(1) != 0)
            {
                // Refinamiento del DC: un bit más de su valor.
                // (Como en libjpeg, un "o" de bits en complemento a dos: ese bit aún valía 0.)
                block[0] = (short)((ushort)block[0] | (ushort)(1 << _scan.ApproximationLow));
            }
        }
        else if (_scan.ApproximationHigh == 0)
        {
            DecodeAcFirst(part.Ac!, block);
        }
        else
        {
            DecodeAcRefine(part.Ac!, block);
        }
    }

    // Norma ITU T.81, F.2.2: el DC es la diferencia con el bloque anterior y después vienen los AC, en zigzag, como pares
    // (ceros antes, tamaño del valor) hasta el final del bloque (EOB).
    private void DecodeSequential(JpegScanComponent part, Span<short> block)
    {
        block[0] = Clamp(ReadDc(part));

        JpegHuffmanTable ac = part.Ac!;
        for (int k = 1; k < JpegFormat.BlockLength;)
        {
            int symbol = ReadSymbol(ac);
            int run = symbol >> 4;
            int size = symbol & 15;
            if (size == 0)
            {
                if (run != 15)
                {
                    break; // Final del bloque: el resto son ceros.
                }

                k += 16; // 16 ceros seguidos.
                if (k > JpegFormat.BlockLength)
                {
                    throw Damaged("un bloque tiene más de 64 coeficientes");
                }

                continue;
            }

            k += run;
            if (k >= JpegFormat.BlockLength)
            {
                throw Damaged("un bloque tiene más de 64 coeficientes");
            }

            block[JpegFormat.ZigZag[k]] = Clamp(ReadValue(CheckAcSize(size)));
            k++;
        }
    }

    private int ReadDc(JpegScanComponent part)
    {
        int size = ReadSymbol(part.Dc!);
        if (size > 11)
        {
            throw Damaged($"una diferencia de DC dice tener {size} bits, y con 8 bits por muestra tiene como mucho 11");
        }

        JpegComponent component = part.Component;
        component.DcPredictor += ReadValue(size);
        return component.DcPredictor;
    }

    private void DecodeDcFirst(JpegScanComponent part, Span<short> block) =>
        block[0] = Clamp(ReadDc(part) * (1 << _scan.ApproximationLow));

    // Primera pasada de una banda AC (G.1.2.2): como la secuencial, pero un "final de banda" puede valer para muchos
    // bloques seguidos (EOBRUN), y los valores se multiplican por 2^Al (faltan los bits de abajo).
    private void DecodeAcFirst(JpegHuffmanTable ac, Span<short> block)
    {
        if (_endOfBandRun > 0)
        {
            _endOfBandRun--;
            return;
        }

        int end = _scan.SpectralEnd;
        for (int k = _scan.SpectralStart; k <= end; k++)
        {
            int symbol = ReadSymbol(ac);
            int run = symbol >> 4;
            int size = symbol & 15;
            if (size != 0)
            {
                k += run;
                if (k > end)
                {
                    throw Damaged("un coeficiente cae fuera de la banda de su pasada");
                }

                block[JpegFormat.ZigZag[k]] = Clamp(ReadValue(CheckAcSize(size)) * (1 << _scan.ApproximationLow));
            }
            else if (run == 15)
            {
                k += 15;
                if (k > end)
                {
                    throw Damaged("una serie de ceros se sale de la banda de su pasada");
                }
            }
            else
            {
                _endOfBandRun = (1 << run) - 1;
                if (run > 0)
                {
                    _endOfBandRun += ReadBits(run);
                }

                break;
            }
        }
    }

    // Pasada de refinamiento de una banda AC (G.1.2.3): los coeficientes que ya valían algo reciben un bit de corrección,
    // y los que valían 0 pueden pasar a valer ±2^Al. Sigue el mismo orden que libjpeg (jdphuff.c).
    private void DecodeAcRefine(JpegHuffmanTable ac, Span<short> block)
    {
        int plus = 1 << _scan.ApproximationLow;
        int minus = -plus;
        int end = _scan.SpectralEnd;
        int k = _scan.SpectralStart;

        if (_endOfBandRun == 0)
        {
            for (; k <= end; k++)
            {
                int symbol = ReadSymbol(ac);
                int run = symbol >> 4;
                int size = symbol & 15;
                int value = 0;
                if (size != 0)
                {
                    if (size != 1)
                    {
                        throw Damaged("en una pasada de refinamiento, un coeficiente nuevo dice tener más de 1 bit");
                    }

                    value = ReadBits(1) != 0 ? plus : minus;
                }
                else if (run != 15)
                {
                    _endOfBandRun = 1 << run;
                    if (run > 0)
                    {
                        _endOfBandRun += ReadBits(run);
                    }

                    break;
                }

                // Avanza sobre los que ya valían algo (con su bit de corrección) y sobre "run" ceros.
                do
                {
                    int position = JpegFormat.ZigZag[k];
                    if (block[position] != 0)
                    {
                        Refine(block, position, plus, minus);
                    }
                    else if (--run < 0)
                    {
                        break;
                    }

                    k++;
                }
                while (k <= end);

                if (value != 0)
                {
                    if (k > end)
                    {
                        throw Damaged("un coeficiente nuevo cae fuera de la banda de su pasada");
                    }

                    block[JpegFormat.ZigZag[k]] = (short)value;
                }
            }
        }

        if (_endOfBandRun > 0)
        {
            // Final de banda: lo que queda solo recibe bits de corrección.
            for (; k <= end; k++)
            {
                int position = JpegFormat.ZigZag[k];
                if (block[position] != 0)
                {
                    Refine(block, position, plus, minus);
                }
            }

            _endOfBandRun--;
        }
    }

    private void Refine(Span<short> block, int position, int plus, int minus)
    {
        if (ReadBits(1) != 0 && (block[position] & plus) == 0)
        {
            block[position] = Clamp(block[position] + (block[position] >= 0 ? plus : minus));
        }
    }

    private static int CheckAcSize(int size) =>
        size <= 10 ? size : throw Damaged($"un coeficiente AC dice tener {size} bits, y con 8 bits por muestra tiene como mucho 10");

    private static short Clamp(int value) => (short)Math.Clamp(value, short.MinValue, short.MaxValue);

    // Una marca de reinicio (RSTn) cada tantas MCU: los datos anteriores terminan, se rellena hasta el byte y todo vuelve a
    // empezar (el DC desde 0). Así un daño solo estropea un trozo. Las marcas van numeradas de 0 a 7, en orden.
    private void Restart(int expected)
    {
        _bits = 0;
        _bitCount = 0;
        _paddingBits = 0;

        int position = FindMarker(_position);
        while (position < _end && _data[position] == JpegFormat.MarkerPrefix)
        {
            position++;
        }

        if (position >= _end)
        {
            throw Truncated();
        }

        if (_data[position] != JpegFormat.FirstRestart + expected)
        {
            throw Damaged($"falta la marca de reinicio número {expected} (RST{expected}) donde debería estar");
        }

        _position = position + 1;
        _atMarker = false;
        _endOfBandRun = 0;
        foreach (JpegScanComponent part in _scan.Components)
        {
            part.Component.DcPredictor = 0;
        }
    }

    // Dónde empieza la siguiente marca desde una posición (un 0xFF que no va seguido de 0x00), o el final si no hay.
    private int FindMarker(int from)
    {
        for (int i = from; i + 1 < _end; i++)
        {
            if (_data[i] == JpegFormat.MarkerPrefix && _data[i + 1] != 0)
            {
                return i;
            }
        }

        return _end;
    }

    // Un símbolo Huffman: primero se miran LookupBits bits en la tabla; si el código es más largo, se prueba longitud a
    // longitud hasta 16.
    private int ReadSymbol(JpegHuffmanTable table)
    {
        Fill();
        if (table.TryLookup(Peek(JpegHuffmanTable.LookupBits), out int length, out int symbol))
        {
            Consume(length);
            return symbol;
        }

        int bits = Peek(JpegHuffmanTable.MaxLength);
        for (length = JpegHuffmanTable.LookupBits + 1; length <= JpegHuffmanTable.MaxLength; length++)
        {
            symbol = table.SymbolOf(bits >> (JpegHuffmanTable.MaxLength - length), length);
            if (symbol >= 0)
            {
                Consume(length);
                return symbol;
            }
        }

        throw Damaged("hay un código Huffman que no está en su tabla");
    }

    // Un valor de "size" bits con signo (F.2.2.1): si el primer bit es 0, es negativo.
    private int ReadValue(int size)
    {
        if (size == 0)
        {
            return 0;
        }

        int value = ReadBits(size);
        return value < 1 << (size - 1) ? value - (1 << size) + 1 : value;
    }

    private int ReadBits(int count)
    {
        Fill();
        int value = Peek(count);
        Consume(count);
        return value;
    }

    private int Peek(int count) => (int)(_bits >> (_bitCount - count)) & ((1 << count) - 1);

    private void Consume(int count)
    {
        _bitCount -= count;

        // Los bits de relleno (ceros añadidos al llegar a una marca o al final) están abajo del todo: si se llega a ellos,
        // los datos se acabaron antes de tiempo.
        if (_bitCount < _paddingBits)
        {
            throw Truncated();
        }
    }

    private void Fill()
    {
        while (_bitCount <= 56)
        {
            _bits = (_bits << 8) | NextByte();
            _bitCount += 8;
        }
    }

    private uint NextByte()
    {
        if (!_atMarker && _position < _end)
        {
            byte value = _data[_position];
            if (value != JpegFormat.MarkerPrefix)
            {
                _position++;
                return value;
            }

            if (_position + 1 < _end && _data[_position + 1] == 0)
            {
                _position += 2;
                return JpegFormat.MarkerPrefix;
            }
        }

        _atMarker = true;
        _paddingBits += 8;
        return 0;
    }

    private static ImageFileException Damaged(string detail) => new($"El archivo está dañado: {detail}.");

    private static ImageFileException Truncated() =>
        new("El archivo está incompleto o dañado: los datos de la imagen se acaban antes de tiempo.");
}
