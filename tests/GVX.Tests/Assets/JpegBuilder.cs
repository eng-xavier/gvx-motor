using System.Buffers.Binary;

namespace GVX.Tests.Assets;

/// <summary>
/// Un codificador de JPEG solo para las pruebas: secuencial (en una pasada o en una por componente) y progresivo (con
/// selección espectral y aproximaciones sucesivas), con cualquier submuestreo, marcas de reinicio, tablas Huffman de la
/// norma (anexo K) o una tabla con los 256 símbolos, y piezas sueltas para escribir archivos mal hechos a propósito.
/// </summary>
/// <remarks>
/// No usa nada del lector del motor: la DCT es la directa en coma flotante, la codificación sigue la norma ITU T.81 (y,
/// para el refinamiento progresivo, el mismo orden que libjpeg, jcphuff.c). Así un error de comprensión en un lado no se
/// tapa con el mismo error en el otro. Con las mismas tablas de cuantización, una imagen secuencial y una progresiva tienen
/// exactamente los mismos coeficientes: el lector tiene que dar los mismos píxeles con las dos.
/// </remarks>
internal sealed class JpegBuilder
{
    public enum Color
    {
        /// <summary>Un componente: el gris (se toma el rojo de cada píxel).</summary>
        Gray,

        /// <summary>Tres componentes Y, Cb y Cr (JFIF).</summary>
        YCbCr,

        /// <summary>Tres componentes R, G y B sin convertir, con la marca de Adobe que lo dice.</summary>
        Rgb,
    }

    /// <summary>Una pasada: qué componentes (por posición), qué coeficientes (Ss a Se) y qué bits (Ah, Al).</summary>
    public sealed record Scan(int[] Components, int Start, int End, int High, int Low);

    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _rgba;

    public JpegBuilder(int width, int height, byte[] rgba)
    {
        _width = width;
        _height = height;
        _rgba = rgba;
    }

    public Color Mode { get; init; } = Color.YCbCr;

    /// <summary>Muestreo de cada componente (horizontal, vertical). Por defecto, 4:4:4.</summary>
    public (int H, int V)[] Sampling { get; init; } = [(1, 1), (1, 1), (1, 1)];

    /// <summary>Tabla de cuantización del brillo (o del gris), en orden natural. Por defecto, todo 1 (casi sin pérdida).</summary>
    public int[] LumaQuantization { get; init; } = Ones();

    /// <summary>Tabla de cuantización del color, en orden natural.</summary>
    public int[] ChromaQuantization { get; init; } = Ones();

    /// <summary>Escribe las tablas de cuantización con 16 bits por valor.</summary>
    public bool SixteenBitQuantization { get; init; }

    public int RestartInterval { get; init; }

    /// <summary>Progresiva (SOF2) con estas pasadas; <c>null</c> para secuencial.</summary>
    public Scan[]? ProgressiveScans { get; init; }

    /// <summary>En una secuencial: una pasada por componente en lugar de una intercalada.</summary>
    public bool SeparateScans { get; init; }

    /// <summary>Tablas Huffman del anexo K (si no, una con todos los símbolos, que es la que usan las progresivas).</summary>
    public bool StandardTables { get; init; } = true;

    /// <summary>Números de los componentes en la cabecera.</summary>
    public int[] ComponentIds { get; init; } = [1, 2, 3];

    /// <summary>Si se escribe la marca APP14 de Adobe (en RGB siempre se escribe).</summary>
    public bool AdobeMarker { get; init; }

    /// <summary>Segmentos que se añaden justo después de SOI (por ejemplo, EXIF o un comentario).</summary>
    public byte[][] ExtraSegments { get; init; } = [];

    /// <summary>Una tabla de cuantización con todos sus valores a 1.</summary>
    public static int[] Ones() => Enumerable.Repeat(1, 64).ToArray();

    /// <summary>Las tablas del anexo K de la norma, escaladas a una calidad de 1 a 100 como libjpeg.</summary>
    public static int[] StandardQuantization(bool chroma, int quality)
    {
        int[] natural = chroma ? ChromaTable : LumaTable;
        int scale = quality < 50 ? 5000 / quality : 200 - (quality * 2);
        return [.. natural.Select(v => Math.Clamp(((v * scale) + 50) / 100, 1, 255))];
    }

    /// <summary>La secuencia de pasadas que usa libjpeg por omisión para una imagen en color (jcparam.c).</summary>
    public static Scan[] LibjpegColorScript() =>
    [
        new([0, 1, 2], 0, 0, 0, 1),
        new([0], 1, 5, 0, 2),
        new([2], 1, 63, 0, 1),
        new([1], 1, 63, 0, 1),
        new([0], 6, 63, 0, 2),
        new([0], 1, 63, 2, 1),
        new([0, 1, 2], 0, 0, 1, 0),
        new([2], 1, 63, 1, 0),
        new([1], 1, 63, 1, 0),
        new([0], 1, 63, 1, 0),
    ];

    /// <summary>Solo selección espectral, sin aproximaciones sucesivas.</summary>
    public static Scan[] SpectralOnlyScript(int components) =>
    [
        new([.. Enumerable.Range(0, components)], 0, 0, 0, 0),
        .. Enumerable.Range(0, components).SelectMany(c => new Scan[] { new([c], 1, 9, 0, 0), new([c], 10, 63, 0, 0) }),
    ];

    /// <summary>Aproximaciones sucesivas de varios bits en todo: DC y AC llegan de 3 en 3 bits hasta el último.</summary>
    public static Scan[] DeepRefinementScript(int components)
    {
        var scans = new List<Scan> { new([.. Enumerable.Range(0, components)], 0, 0, 0, 3) };
        for (int c = 0; c < components; c++)
        {
            scans.Add(new([c], 1, 63, 0, 3));
        }

        for (int bit = 2; bit >= 0; bit--)
        {
            scans.Add(new([.. Enumerable.Range(0, components)], 0, 0, bit + 1, bit));
            for (int c = 0; c < components; c++)
            {
                scans.Add(new([c], 1, 63, bit + 1, bit));
            }
        }

        return [.. scans];
    }

    /// <summary>
    /// Las muestras de una imagen en gris que daría una IDCT exacta (en coma flotante) de sus coeficientes cuantizados: la
    /// referencia para la IDCT entera del lector, que no puede alejarse más de un nivel (norma IEEE 1180).
    /// </summary>
    public byte[] ExactGraySamples()
    {
        if (_components is null)
        {
            Encode();
        }

        ComponentData component = _components![0];
        var samples = new byte[_width * _height];
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                int[] block = component.Blocks[((y / 8) * component.BlocksWide) + (x / 8)];
                double sum = 0;
                for (int v = 0; v < 8; v++)
                {
                    for (int u = 0; u < 8; u++)
                    {
                        double cu = u == 0 ? 1 / Math.Sqrt(2) : 1;
                        double cv = v == 0 ? 1 / Math.Sqrt(2) : 1;
                        double coefficient = block[(v * 8) + u] * LumaQuantization[(v * 8) + u];
                        sum += cu * cv * coefficient * Math.Cos(((2 * (x % 8)) + 1) * u * Math.PI / 16) * Math.Cos(((2 * (y % 8)) + 1) * v * Math.PI / 16);
                    }
                }

                samples[(y * _width) + x] = (byte)Math.Clamp(Math.Round((sum / 4) + 128), 0, 255);
            }
        }

        return samples;
    }

    private ComponentData[]? _components;

    /// <summary>Codifica la imagen.</summary>
    public byte[] Encode()
    {
        int count = Mode == Color.Gray ? 1 : 3;
        (int H, int V)[] sampling = Sampling.Take(count).ToArray();
        int maxH = sampling.Max(s => s.H);
        int maxV = sampling.Max(s => s.V);
        int mcusWide = (_width + (8 * maxH) - 1) / (8 * maxH);
        int mcusHigh = (_height + (8 * maxV) - 1) / (8 * maxV);

        var components = new ComponentData[count];
        double[][] planes = ColorPlanes(count);
        for (int c = 0; c < count; c++)
        {
            int[] quantization = c == 0 ? LumaQuantization : ChromaQuantization;
            components[c] = new ComponentData(sampling[c].H, sampling[c].V, mcusWide, mcusHigh, _width, _height, maxH, maxV);
            components[c].Transform(planes[c], _width, _height, maxH / sampling[c].H, maxV / sampling[c].V, quantization);
        }

        _components = components;

        var output = new List<byte>();
        output.AddRange([0xFF, 0xD8]);
        foreach (byte[] segment in ExtraSegments)
        {
            output.AddRange(segment);
        }

        if (Mode == Color.Rgb || AdobeMarker)
        {
            output.AddRange(Segment(0xEE, [.. "Adobe"u8, 0, 100, 0, 0, 0, 0, (byte)(Mode == Color.Rgb ? 0 : 1)]));
        }

        output.AddRange(QuantizationSegment(0, LumaQuantization, SixteenBitQuantization));
        if (count > 1)
        {
            output.AddRange(QuantizationSegment(1, ChromaQuantization, SixteenBitQuantization));
        }

        output.AddRange(FrameSegment(ProgressiveScans is null ? (byte)0xC0 : (byte)0xC2, _width, _height, ComponentIds.Take(count).ToArray(), sampling, count == 1 ? [0] : [0, 1, 1]));

        bool standard = StandardTables && ProgressiveScans is null;
        HuffmanCode[] dcCodes = standard ? [new(DcLumaCounts, DcValues), new(DcChromaCounts, DcValues)] : [Generic(true), Generic(true)];
        HuffmanCode[] acCodes = standard ? [new(AcLumaCounts, AcLumaValues), new(AcChromaCounts, AcChromaValues)] : [Generic(false), Generic(false)];
        for (int t = 0; t < (count > 1 ? 2 : 1); t++)
        {
            output.AddRange(HuffmanSegment(0, t, dcCodes[t]));
            output.AddRange(HuffmanSegment(1, t, acCodes[t]));
        }

        if (RestartInterval > 0)
        {
            output.AddRange(Segment(0xDD, [(byte)(RestartInterval >> 8), (byte)RestartInterval]));
        }

        Scan[] scans = ProgressiveScans
            ?? (SeparateScans
                ? [.. Enumerable.Range(0, count).Select(c => new Scan([c], 0, 63, 0, 0))]
                : [new Scan([.. Enumerable.Range(0, count)], 0, 63, 0, 0)]);
        foreach (Scan scan in scans)
        {
            int[] tables = [.. scan.Components.Select(c => c == 0 ? 0 : 1)];
            output.AddRange(ScanSegment(
                [.. scan.Components.Select(c => ComponentIds[c])],
                [.. tables.Select(t => (t << 4) | t)],
                scan.Start,
                scan.End,
                scan.High,
                scan.Low));
            var writer = new ScanWriter(scan, components, dcCodes, acCodes, mcusWide, mcusHigh, RestartInterval, ProgressiveScans is not null);
            output.AddRange(writer.Write());
        }

        output.AddRange([0xFF, 0xD9]);
        return [.. output];
    }

    // Y, Cb y Cr (o R, G y B, o el gris) de cada píxel, como números reales.
    private double[][] ColorPlanes(int count)
    {
        var planes = new double[count][];
        for (int c = 0; c < count; c++)
        {
            planes[c] = new double[_width * _height];
        }

        for (int i = 0; i < _width * _height; i++)
        {
            double r = _rgba[i * 4];
            double g = _rgba[(i * 4) + 1];
            double b = _rgba[(i * 4) + 2];
            if (Mode == Color.Gray)
            {
                planes[0][i] = r;
            }
            else if (Mode == Color.Rgb)
            {
                planes[0][i] = r;
                planes[1][i] = g;
                planes[2][i] = b;
            }
            else
            {
                planes[0][i] = Math.Round((0.299 * r) + (0.587 * g) + (0.114 * b));
                planes[1][i] = Math.Round((-0.168736 * r) - (0.331264 * g) + (0.5 * b) + 128);
                planes[2][i] = Math.Round((0.5 * r) - (0.418688 * g) - (0.081312 * b) + 128);
            }
        }

        return planes;
    }

    // ---- Piezas sueltas (también para escribir archivos mal hechos) ----

    /// <summary>Un segmento: marca, longitud (que se cuenta a sí misma) y contenido.</summary>
    public static byte[] Segment(byte marker, byte[] content)
    {
        var segment = new byte[4 + content.Length];
        segment[0] = 0xFF;
        segment[1] = marker;
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(content.Length + 2));
        content.CopyTo(segment, 4);
        return segment;
    }

    /// <summary>Una tabla de cuantización (DQT), con los valores dados en orden natural.</summary>
    public static byte[] QuantizationSegment(int index, int[] natural, bool sixteenBits = false)
    {
        var content = new List<byte> { (byte)((sixteenBits ? 0x10 : 0) | index) };
        for (int k = 0; k < 64; k++)
        {
            int value = natural[ZigZag[k]];
            if (sixteenBits)
            {
                content.Add((byte)(value >> 8));
            }

            content.Add((byte)value);
        }

        return Segment(0xDB, [.. content]);
    }

    /// <summary>La cabecera (SOFn) con el tamaño y los componentes.</summary>
    public static byte[] FrameSegment(byte marker, int width, int height, int[] ids, (int H, int V)[] sampling, int[] tables, int precision = 8)
    {
        var content = new List<byte> { (byte)precision, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)ids.Length };
        for (int c = 0; c < ids.Length; c++)
        {
            content.AddRange([(byte)ids[c], (byte)((sampling[c].H << 4) | sampling[c].V), (byte)tables[c]]);
        }

        return Segment(marker, [.. content]);
    }

    /// <summary>Una tabla Huffman (DHT).</summary>
    public static byte[] HuffmanSegment(int kind, int index, HuffmanCode code) =>
        Segment(0xC4, [(byte)((kind << 4) | index), .. code.Counts, .. code.Values]);

    /// <summary>La cabecera de una pasada (SOS). "tables" lleva DC y AC juntos: (DC &lt;&lt; 4) | AC.</summary>
    public static byte[] ScanSegment(int[] ids, int[] tables, int start, int end, int high, int low)
    {
        var content = new List<byte> { (byte)ids.Length };
        for (int c = 0; c < ids.Length; c++)
        {
            content.AddRange([(byte)ids[c], (byte)tables[c]]);
        }

        content.AddRange([(byte)start, (byte)end, (byte)((high << 4) | low)]);
        return Segment(0xDA, [.. content]);
    }

    /// <summary>Una tabla Huffman con todos los símbolos: 0 a 11 para DC (4 bits) o los 256 para AC (8 y 9 bits).</summary>
    public static HuffmanCode Generic(bool dc)
    {
        var counts = new byte[16];
        if (dc)
        {
            counts[3] = 12;
            return new HuffmanCode(counts, [.. Enumerable.Range(0, 12).Select(v => (byte)v)]);
        }

        counts[7] = 254;
        counts[8] = 2;
        return new HuffmanCode(counts, [.. Enumerable.Range(0, 256).Select(v => (byte)v)]);
    }

    /// <summary>
    /// Un archivo completo y válido de un solo bloque gris de 8 × 8, de pocos bytes: la base de muchas pruebas de errores.
    /// El valor de cada muestra es <paramref name="gray"/>.
    /// </summary>
    public static byte[] TinyGray(byte gray = 128) =>
        new JpegBuilder(8, 8, [.. Enumerable.Repeat(new[] { gray, gray, gray, (byte)255 }, 64).SelectMany(p => p)]) { Mode = Color.Gray }.Encode();

    /// <summary>Los códigos de una tabla Huffman (como en el archivo: cuántos de cada longitud y los símbolos).</summary>
    public sealed class HuffmanCode
    {
        private readonly Dictionary<int, (int Code, int Length)> _codes = [];

        public HuffmanCode(byte[] counts, byte[] values)
        {
            Counts = counts;
            Values = values;
            int code = 0;
            int index = 0;
            for (int length = 1; length <= 16; length++)
            {
                for (int i = 0; i < counts[length - 1]; i++)
                {
                    _codes[values[index++]] = (code++, length);
                }

                code <<= 1;
            }
        }

        public byte[] Counts { get; }

        public byte[] Values { get; }

        public (int Code, int Length) Of(int symbol) =>
            _codes.TryGetValue(symbol, out (int Code, int Length) code) ? code : throw new InvalidOperationException($"La tabla no tiene el símbolo {symbol:X2}.");
    }

    // ---- Los coeficientes de un componente ----

    private sealed class ComponentData
    {
        public ComponentData(int h, int v, int mcusWide, int mcusHigh, int width, int height, int maxH, int maxV)
        {
            H = h;
            V = v;
            BlocksWide = mcusWide * h;
            BlocksHigh = mcusHigh * v;
            UsedBlocksWide = (((width * h) + maxH - 1) / maxH + 7) / 8;
            UsedBlocksHigh = (((height * v) + maxV - 1) / maxV + 7) / 8;
            Blocks = new int[BlocksWide * BlocksHigh][];
        }

        public int H { get; }

        public int V { get; }

        public int BlocksWide { get; }

        public int BlocksHigh { get; }

        public int UsedBlocksWide { get; }

        public int UsedBlocksHigh { get; }

        /// <summary>Los coeficientes cuantizados de cada bloque, en orden natural.</summary>
        public int[][] Blocks { get; }

        // Reduce el plano (media de cada grupo de factorX × factorY píxeles, repitiendo el borde), lo rellena hasta los
        // bloques guardados repitiendo el borde, y hace la DCT y la cuantización de cada bloque.
        public void Transform(double[] plane, int width, int height, int factorX, int factorY, int[] quantization)
        {
            int samplesWide = BlocksWide * 8;
            int samplesHigh = BlocksHigh * 8;
            int realWide = (width + factorX - 1) / factorX;
            int realHigh = (height + factorY - 1) / factorY;
            var samples = new double[samplesWide * samplesHigh];
            for (int y = 0; y < samplesHigh; y++)
            {
                for (int x = 0; x < samplesWide; x++)
                {
                    int sx = Math.Min(x, realWide - 1);
                    int sy = Math.Min(y, realHigh - 1);
                    double sum = 0;
                    for (int dy = 0; dy < factorY; dy++)
                    {
                        for (int dx = 0; dx < factorX; dx++)
                        {
                            int px = Math.Min((sx * factorX) + dx, width - 1);
                            int py = Math.Min((sy * factorY) + dy, height - 1);
                            sum += plane[(py * width) + px];
                        }
                    }

                    samples[(y * samplesWide) + x] = Math.Round(sum / (factorX * factorY));
                }
            }

            for (int by = 0; by < BlocksHigh; by++)
            {
                for (int bx = 0; bx < BlocksWide; bx++)
                {
                    var block = new int[64];
                    for (int v = 0; v < 8; v++)
                    {
                        for (int u = 0; u < 8; u++)
                        {
                            double sum = 0;
                            for (int y = 0; y < 8; y++)
                            {
                                for (int x = 0; x < 8; x++)
                                {
                                    double sample = samples[(((by * 8) + y) * samplesWide) + (bx * 8) + x] - 128;
                                    sum += sample * Math.Cos(((2 * x) + 1) * u * Math.PI / 16) * Math.Cos(((2 * y) + 1) * v * Math.PI / 16);
                                }
                            }

                            double cu = u == 0 ? 1 / Math.Sqrt(2) : 1;
                            double cv = v == 0 ? 1 / Math.Sqrt(2) : 1;
                            double coefficient = 0.25 * cu * cv * sum;
                            block[(v * 8) + u] = (int)Math.Round(coefficient / quantization[(v * 8) + u]);
                        }
                    }

                    Blocks[(by * BlocksWide) + bx] = block;
                }
            }
        }
    }

    // ---- La escritura de una pasada ----

    private sealed class ScanWriter(
        Scan scan,
        ComponentData[] components,
        HuffmanCode[] dcCodes,
        HuffmanCode[] acCodes,
        int mcusWide,
        int mcusHigh,
        int restartInterval,
        bool progressive)
    {
        private readonly List<byte> _bytes = [];
        private readonly List<int> _correctionBits = [];
        private readonly int[] _predictors = new int[3];
        private int _accumulator;
        private int _bitCount;
        private int _endOfBandRun;
        private HuffmanCode? _lastAc;

        public List<byte> Write()
        {
            bool single = scan.Components.Length == 1;
            ComponentData first = components[scan.Components[0]];
            int units = single ? first.UsedBlocksWide * first.UsedBlocksHigh : mcusWide * mcusHigh;
            int restarts = 0;
            for (int unit = 0; unit < units; unit++)
            {
                if (restartInterval > 0 && unit > 0 && unit % restartInterval == 0)
                {
                    FlushEndOfBandRun();
                    Pad();
                    _bytes.AddRange([0xFF, (byte)(0xD0 + (restarts++ % 8))]);
                    Array.Clear(_predictors);
                }

                if (single)
                {
                    int c = scan.Components[0];
                    EncodeBlock(c, first.Blocks[((unit / first.UsedBlocksWide) * first.BlocksWide) + (unit % first.UsedBlocksWide)]);
                    continue;
                }

                int mx = unit % mcusWide;
                int my = unit / mcusWide;
                foreach (int c in scan.Components)
                {
                    ComponentData component = components[c];
                    for (int v = 0; v < component.V; v++)
                    {
                        for (int h = 0; h < component.H; h++)
                        {
                            EncodeBlock(c, component.Blocks[(((my * component.V) + v) * component.BlocksWide) + (mx * component.H) + h]);
                        }
                    }
                }
            }

            FlushEndOfBandRun();
            Pad();
            return _bytes;
        }

        private void EncodeBlock(int c, int[] block)
        {
            HuffmanCode dc = dcCodes[c == 0 ? 0 : 1];
            HuffmanCode ac = acCodes[c == 0 ? 0 : 1];
            if (!progressive)
            {
                EncodeDc(c, block[0], dc);
                EncodeAcFirst(block, 1, 63, 0, ac, sequential: true);
            }
            else if (scan.Start == 0)
            {
                if (scan.High == 0)
                {
                    EncodeDc(c, block[0] >> scan.Low, dc);
                }
                else
                {
                    WriteBits((block[0] >> scan.Low) & 1, 1);
                }
            }
            else if (scan.High == 0)
            {
                EncodeAcFirst(block, scan.Start, scan.End, scan.Low, ac, sequential: false);
            }
            else
            {
                EncodeAcRefine(block, ac);
            }
        }

        private void EncodeDc(int c, int value, HuffmanCode dc)
        {
            int diff = value - _predictors[c];
            _predictors[c] = value;
            int size = Size(diff);
            WriteSymbol(dc, size);
            WriteValue(diff, size);
        }

        // Secuencial (con EOB normal) o primera pasada de una banda AC (con EOBRUN), como encode_mcu_AC_first.
        private void EncodeAcFirst(int[] block, int start, int end, int low, HuffmanCode ac, bool sequential)
        {
            int run = 0;
            for (int k = start; k <= end; k++)
            {
                int coefficient = block[ZigZag[k]];
                int magnitude = Math.Abs(coefficient) >> low;
                if (magnitude == 0)
                {
                    run++;
                    continue;
                }

                FlushEndOfBandRun();
                while (run > 15)
                {
                    WriteSymbol(ac, 0xF0);
                    run -= 16;
                }

                int size = Size(magnitude);
                WriteSymbol(ac, (run << 4) | size);
                WriteValue(coefficient < 0 ? -magnitude : magnitude, size);
                run = 0;
            }

            if (run > 0)
            {
                if (sequential)
                {
                    WriteSymbol(ac, 0x00);
                }
                else if (++_endOfBandRun == 0x7FFF)
                {
                    FlushEndOfBandRun();
                }
            }

            _lastAc = ac;
        }

        // Refinamiento de una banda AC, como encode_mcu_AC_refine de libjpeg.
        private void EncodeAcRefine(int[] block, HuffmanCode ac)
        {
            _lastAc = ac;
            var absolute = new int[64];
            int endOfBand = 0;
            for (int k = scan.Start; k <= scan.End; k++)
            {
                absolute[k] = Math.Abs(block[ZigZag[k]]) >> scan.Low;
                if (absolute[k] == 1)
                {
                    endOfBand = k;
                }
            }

            int run = 0;
            var pending = new List<int>();
            for (int k = scan.Start; k <= scan.End; k++)
            {
                int value = absolute[k];
                if (value == 0)
                {
                    run++;
                    continue;
                }

                while (run > 15 && k <= endOfBand)
                {
                    FlushEndOfBandRun();
                    WriteSymbol(ac, 0xF0);
                    run -= 16;
                    foreach (int bit in pending)
                    {
                        WriteBits(bit, 1);
                    }

                    pending.Clear();
                }

                if (value > 1)
                {
                    pending.Add(value & 1);
                    continue;
                }

                FlushEndOfBandRun();
                WriteSymbol(ac, (run << 4) | 1);
                WriteBits(block[ZigZag[k]] < 0 ? 0 : 1, 1);
                foreach (int bit in pending)
                {
                    WriteBits(bit, 1);
                }

                pending.Clear();
                run = 0;
            }

            if (run > 0 || pending.Count > 0)
            {
                _endOfBandRun++;
                _correctionBits.AddRange(pending);
                if (_endOfBandRun == 0x7FFF || _correctionBits.Count > 937)
                {
                    FlushEndOfBandRun();
                }
            }
        }

        private void FlushEndOfBandRun()
        {
            if (_endOfBandRun == 0)
            {
                return;
            }

            int bits = 0;
            while (_endOfBandRun >> (bits + 1) != 0)
            {
                bits++;
            }

            WriteSymbol(_lastAc!, bits << 4);
            if (bits > 0)
            {
                WriteBits(_endOfBandRun & ((1 << bits) - 1), bits);
            }

            _endOfBandRun = 0;
            foreach (int bit in _correctionBits)
            {
                WriteBits(bit, 1);
            }

            _correctionBits.Clear();
        }

        private static int Size(int value)
        {
            int magnitude = Math.Abs(value);
            int size = 0;
            while (magnitude > 0)
            {
                size++;
                magnitude >>= 1;
            }

            return size;
        }

        private void WriteSymbol(HuffmanCode table, int symbol)
        {
            (int code, int length) = table.Of(symbol);
            WriteBits(code, length);
        }

        // Un valor con signo de "size" bits: los negativos se escriben como (valor - 1) en sus bits bajos (F.1.2.1).
        private void WriteValue(int value, int size)
        {
            if (size > 0)
            {
                WriteBits(value < 0 ? value - 1 : value, size);
            }
        }

        private void WriteBits(int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                _accumulator = (_accumulator << 1) | ((value >> i) & 1);
                if (++_bitCount == 8)
                {
                    EmitByte();
                }
            }
        }

        // Rellena con unos hasta el byte, como manda la norma.
        private void Pad()
        {
            while (_bitCount != 0)
            {
                _accumulator = (_accumulator << 1) | 1;
                if (++_bitCount == 8)
                {
                    EmitByte();
                }
            }
        }

        private void EmitByte()
        {
            byte value = (byte)_accumulator;
            _bytes.Add(value);
            if (value == 0xFF)
            {
                _bytes.Add(0);
            }

            _accumulator = 0;
            _bitCount = 0;
        }
    }

    // ---- Tablas de la norma ----

    public static readonly int[] ZigZag =
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
        12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
        58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    // Anexo K.1, en orden natural (fila × 8 + columna).
    private static readonly int[] LumaTable =
    [
        16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55,
        14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62,
        18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92,
        49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
    ];

    private static readonly int[] ChromaTable =
    [
        17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99,
        24, 26, 56, 99, 99, 99, 99, 99, 47, 66, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
    ];

    // Anexo K.3: tablas Huffman típicas.
    private static readonly byte[] DcLumaCounts = [0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] DcChromaCounts = [0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0];
    private static readonly byte[] DcValues = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
    private static readonly byte[] AcLumaCounts = [0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7D];
    private static readonly byte[] AcChromaCounts = [0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 0x77];

    private static readonly byte[] AcLumaValues =
    [
        0x01, 0x02, 0x03, 0x00, 0x04, 0x11, 0x05, 0x12, 0x21, 0x31, 0x41, 0x06, 0x13, 0x51, 0x61, 0x07,
        0x22, 0x71, 0x14, 0x32, 0x81, 0x91, 0xA1, 0x08, 0x23, 0x42, 0xB1, 0xC1, 0x15, 0x52, 0xD1, 0xF0,
        0x24, 0x33, 0x62, 0x72, 0x82, 0x09, 0x0A, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x25, 0x26, 0x27, 0x28,
        0x29, 0x2A, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49,
        0x4A, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69,
        0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
        0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7,
        0xA8, 0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xC2, 0xC3, 0xC4, 0xC5,
        0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA, 0xE1, 0xE2,
        0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
        0xF9, 0xFA,
    ];

    private static readonly byte[] AcChromaValues =
    [
        0x00, 0x01, 0x02, 0x03, 0x11, 0x04, 0x05, 0x21, 0x31, 0x06, 0x12, 0x41, 0x51, 0x07, 0x61, 0x71,
        0x13, 0x22, 0x32, 0x81, 0x08, 0x14, 0x42, 0x91, 0xA1, 0xB1, 0xC1, 0x09, 0x23, 0x33, 0x52, 0xF0,
        0x15, 0x62, 0x72, 0xD1, 0x0A, 0x16, 0x24, 0x34, 0xE1, 0x25, 0xF1, 0x17, 0x18, 0x19, 0x1A, 0x26,
        0x27, 0x28, 0x29, 0x2A, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48,
        0x49, 0x4A, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68,
        0x69, 0x6A, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87,
        0x88, 0x89, 0x8A, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0xA2, 0xA3, 0xA4, 0xA5,
        0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xC2, 0xC3,
        0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0xCA, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0xDA,
        0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0xEA, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8,
        0xF9, 0xFA,
    ];
}
