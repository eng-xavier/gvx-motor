using System.Runtime.InteropServices;
using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>
/// Lee imágenes JPEG: las secuenciales (base y extendida de 8 bits) y las progresivas, en gris o en color (YCbCr o RGB),
/// con cualquier submuestreo del color y con marcas de reinicio. El resultado es el mismo que el del PNG: 4 bytes por
/// píxel, opacos.
/// <para>
/// Un JPEG es una serie de segmentos, cada uno con una marca (0xFF y un byte): las tablas de cuantización (DQT) y Huffman
/// (DHT), la cabecera con el tamaño y los componentes (SOF), y una o varias pasadas (SOS) con los datos comprimidos. La
/// imagen se guarda en bloques de 8 × 8 transformados (DCT): cada bloque son 64 coeficientes, del tono medio (DC) a los
/// detalles más finos.
/// </para>
/// <para>
/// La misma regla que con el PNG (D-078): <b>lo que decide el color de un píxel tiene que ser correcto, y lo que no se usa
/// se ignora</b>. Un dato cortado, un código que no está en su tabla o una marca de reinicio fuera de orden son un error
/// con su explicación; los segmentos de información (EXIF, perfiles de color, comentarios) se pasan por alto. Nunca se
/// reserva más memoria que la del tamaño que admite <see cref="ImageData"/>.
/// </para>
/// <para>
/// Lo que no lee, explicándolo: CMYK (de imprenta), 12 bits por muestra, codificación aritmética, sin pérdida y jerárquico.
/// Tampoco aplica perfiles de color ni la orientación EXIF.
/// </para>
/// </summary>
public static class JpegReader
{
    /// <summary>Indica si unos bytes empiezan como un JPEG (FF D8 FF). No dice que el resto sea válido.</summary>
    public static bool HasSignature(ReadOnlySpan<byte> file) =>
        file.Length >= 3 && file[0] == JpegFormat.MarkerPrefix && file[1] == JpegFormat.StartOfImage && file[2] == JpegFormat.MarkerPrefix;

    /// <summary>Convierte el contenido de un archivo JPEG en una imagen.</summary>
    /// <param name="file">Todos los bytes del archivo.</param>
    /// <exception cref="ImageFileException">Si no es un JPEG, está dañado o incompleto, usa algo que no se lee o es mayor de lo admitido.</exception>
    public static ImageData Decode(ReadOnlyMemory<byte> file)
    {
        byte[] data = MemoryMarshal.TryGetArray(file, out ArraySegment<byte> segment) && segment.Offset == 0 && segment.Array!.Length == file.Length
            ? segment.Array
            : file.ToArray();
        return new Parser(data).Read();
    }

    private sealed class Parser(byte[] data)
    {
        private readonly byte[] _data = data;
        private readonly ushort[]?[] _quantization = new ushort[4][];
        private readonly JpegHuffmanTable?[] _dcTables = new JpegHuffmanTable[4];
        private readonly JpegHuffmanTable?[] _acTables = new JpegHuffmanTable[4];
        private readonly HashSet<int> _scannedComponents = [];
        private JpegFrame? _frame;
        private int _restartInterval;
        private int _scans;
        private int? _adobeTransform;

        public ImageData Read()
        {
            CheckSignature();
            int position = 2;
            while (true)
            {
                (byte marker, position) = ReadMarker(position);
                if (marker == JpegFormat.EndOfImage)
                {
                    // Lo que haya detrás del final no es parte de la imagen y no se mira.
                    break;
                }

                if (marker == JpegFormat.StartOfImage)
                {
                    throw Damaged("tiene dos marcas de principio de imagen (SOI)");
                }

                if (marker is >= JpegFormat.FirstRestart and <= JpegFormat.LastRestart)
                {
                    throw Damaged("hay una marca de reinicio (RST) fuera de los datos de la imagen");
                }

                if (marker == 0x01)
                {
                    continue; // TEM: marca sin contenido, de uso privado.
                }

                ReadOnlySpan<byte> content = ReadSegment(position, marker, out int next);
                switch (marker)
                {
                    case JpegFormat.BaselineFrame or JpegFormat.ExtendedFrame or JpegFormat.ProgressiveFrame:
                        ReadFrame(content, marker);
                        break;
                    case JpegFormat.DefineQuantizationTables:
                        ReadQuantizationTables(content);
                        break;
                    case JpegFormat.DefineHuffmanTables:
                        ReadHuffmanTables(content);
                        break;
                    case JpegFormat.DefineRestartInterval:
                        ReadRestartInterval(content);
                        break;
                    case JpegFormat.StartOfScan:
                        next = ReadScan(content, next);
                        break;
                    case JpegFormat.AdobeApplication:
                        ReadAdobe(content);
                        break;
                    case JpegFormat.DefineNumberOfLines:
                        throw Unsupported("da su altura al final, en una marca DNL");
                    case JpegFormat.DefineArithmeticConditioning:
                        throw Unsupported("usa codificación aritmética");
                    default:
                        if (JpegFormat.UnsupportedFrameName(marker) is string kind)
                        {
                            throw Unsupported($"es un JPEG {kind}");
                        }

                        if (marker is (>= JpegFormat.FirstApplication and <= JpegFormat.LastApplication) or JpegFormat.Comment)
                        {
                            break; // Información (EXIF, perfil de color, comentario): no decide ningún píxel.
                        }

                        throw Damaged($"tiene una marca desconocida (0xFF{marker:X2}) en el byte {position - 2}");
                }

                position = next;
            }

            if (_frame is null)
            {
                throw Damaged("le falta la cabecera de la imagen (SOF)");
            }

            if (_scans == 0)
            {
                throw Damaged("no contiene los datos de la imagen (ninguna pasada SOS)");
            }

            foreach (JpegComponent component in _frame.Components)
            {
                if (!_scannedComponents.Contains(component.Id))
                {
                    throw Damaged($"el componente {component.Id} no aparece en ninguna pasada");
                }
            }

            return JpegPixels.Build(_frame, IsRgb(_frame));
        }

        private void CheckSignature()
        {
            if (HasSignature(_data))
            {
                return;
            }

            if (_data.Length == 0)
            {
                throw new ImageFileException("El archivo está vacío.");
            }

            ReadOnlySpan<byte> start = [JpegFormat.MarkerPrefix, JpegFormat.StartOfImage, JpegFormat.MarkerPrefix];
            if (_data.Length < start.Length && start.StartsWith(_data))
            {
                throw new ImageFileException("El archivo está incompleto: solo contiene el principio de un JPEG.");
            }

            throw new ImageFileException(PngReader.HasSignature(_data)
                ? "El archivo es una imagen PNG, no un JPEG."
                : "El archivo no es una imagen JPEG.");
        }

        // Una marca: 0xFF (puede haber varios de relleno) y su código. Devuelve también dónde empieza lo que la sigue.
        private (byte Marker, int Next) ReadMarker(int position)
        {
            if (position >= _data.Length)
            {
                throw new ImageFileException("El archivo está incompleto: termina antes de la marca de final de imagen (EOI).");
            }

            if (_data[position] != JpegFormat.MarkerPrefix)
            {
                throw Damaged($"en el byte {position} debería empezar una marca (0xFF)");
            }

            while (position < _data.Length && _data[position] == JpegFormat.MarkerPrefix)
            {
                position++;
            }

            if (position >= _data.Length)
            {
                throw new ImageFileException("El archivo está incompleto: termina antes de la marca de final de imagen (EOI).");
            }

            return (_data[position], position + 1);
        }

        // El contenido de un segmento: dos bytes de longitud (que se cuentan a sí mismos) y lo demás.
        private ReadOnlySpan<byte> ReadSegment(int position, byte marker, out int next)
        {
            if (_data.Length - position < 2)
            {
                throw new ImageFileException("El archivo está incompleto: un segmento se corta en su longitud.");
            }

            int length = (_data[position] << 8) | _data[position + 1];
            if (length < 2)
            {
                throw Damaged($"el segmento 0xFF{marker:X2} dice medir {length} bytes, menos que su propia longitud");
            }

            if (length > _data.Length - position)
            {
                throw new ImageFileException(
                    $"El archivo está incompleto: el segmento 0xFF{marker:X2} dice medir {length} bytes y el archivo termina antes.");
            }

            next = position + length;
            return _data.AsSpan(position + 2, length - 2);
        }

        private void ReadFrame(ReadOnlySpan<byte> content, byte marker)
        {
            if (_frame is not null)
            {
                throw Damaged("tiene dos cabeceras de imagen (SOF)");
            }

            if (content.Length < 6)
            {
                throw Damaged("la cabecera de la imagen (SOF) está cortada");
            }

            int precision = content[0];
            int height = (content[1] << 8) | content[2];
            int width = (content[3] << 8) | content[4];
            int count = content[5];

            if (precision != 8)
            {
                throw precision == 12
                    ? Unsupported("usa 12 bits por muestra (solo se leen los de 8)")
                    : Damaged($"dice usar {precision} bits por muestra, que no existe en el formato");
            }

            if (height == 0)
            {
                throw Unsupported("da su altura al final, en una marca DNL");
            }

            if (width == 0)
            {
                throw Damaged("dice medir 0 píxeles de ancho");
            }

            // Antes de reservar memoria: el tamaño lo dice el archivo.
            if (!ImageData.IsValidSize(width, height))
            {
                throw new ImageFileException(
                    $"La imagen mide {width} × {height} píxeles y el máximo es {ImageData.MaxSize} × {ImageData.MaxSize}.");
            }

            if (count == 4)
            {
                throw Unsupported("está en CMYK (cuatro componentes, para imprenta)");
            }

            if (count != 1 && count != 3)
            {
                throw Damaged($"dice tener {count} componentes de color, y un JPEG tiene 1 (gris) o 3 (color)");
            }

            if (content.Length != 6 + (count * 3))
            {
                throw Damaged($"la cabecera de la imagen (SOF) mide {content.Length + 2} bytes y con {count} componentes debería medir {8 + (count * 3)}");
            }

            var components = new JpegComponent[count];
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> item = content.Slice(6 + (i * 3), 3);
                int id = item[0];
                int horizontal = item[1] >> 4;
                int vertical = item[1] & 15;
                int table = item[2];
                if (components.Take(i).Any(c => c.Id == id))
                {
                    throw Damaged($"dos componentes tienen el mismo número ({id})");
                }

                if (horizontal is < 1 or > 4 || vertical is < 1 or > 4)
                {
                    throw Damaged($"el componente {id} dice tener un muestreo de {horizontal} × {vertical}, y va de 1 a 4");
                }

                if (table > 3)
                {
                    throw Damaged($"el componente {id} usa la tabla de cuantización {table}, y van de 0 a 3");
                }

                components[i] = new JpegComponent(id, horizontal, vertical, table);
            }

            // Con una sola muestra de gris, el muestreo no cambia nada (lo dice la norma, A.2.2).
            if (count == 1)
            {
                components[0] = new JpegComponent(components[0].Id, 1, 1, components[0].QuantizationTable);
            }

            int maxH = components.Max(c => c.Horizontal);
            int maxV = components.Max(c => c.Vertical);
            if (components.Any(c => maxH % c.Horizontal != 0 || maxV % c.Vertical != 0))
            {
                throw Unsupported("usa un submuestreo del color que no es una fracción exacta (por ejemplo, 3 a 2)");
            }

            // Antes de reservar memoria: cada bloque necesita al menos un bit (su código DC), así que un archivo pequeño
            // no puede tener muchos bloques. Un archivo de pocos bytes que dice medir 4096 × 4096 se rechaza sin gastar nada.
            long blocks = 0;
            foreach (JpegComponent component in components)
            {
                long wide = JpegFrame.DivideUp(JpegFrame.DivideUp(width * component.Horizontal, maxH), JpegFormat.BlockSize);
                long high = JpegFrame.DivideUp(JpegFrame.DivideUp(height * component.Vertical, maxV), JpegFormat.BlockSize);
                blocks += wide * high;
            }

            if (blocks > 8L * _data.Length)
            {
                throw new ImageFileException(
                    $"El archivo está incompleto: dice medir {width} × {height} píxeles y no tiene datos para tantos.");
            }

            _frame =new JpegFrame(width, height, marker == JpegFormat.ProgressiveFrame, components);
        }

        private void ReadQuantizationTables(ReadOnlySpan<byte> content)
        {
            while (!content.IsEmpty)
            {
                int precision = content[0] >> 4;
                int index = content[0] & 15;
                if (index > 3)
                {
                    throw Damaged($"define la tabla de cuantización {index}, y van de 0 a 3");
                }

                if (precision > 1)
                {
                    throw Damaged($"una tabla de cuantización dice tener una precisión ({precision}) que no existe");
                }

                int size = precision == 0 ? 1 : 2;
                if (content.Length < 1 + (size * JpegFormat.BlockLength))
                {
                    throw Damaged("una tabla de cuantización (DQT) está cortada");
                }

                var table = new ushort[JpegFormat.BlockLength];
                for (int k = 0; k < JpegFormat.BlockLength; k++)
                {
                    int value = size == 1 ? content[1 + k] : (content[1 + (k * 2)] << 8) | content[2 + (k * 2)];
                    if (value == 0)
                    {
                        throw Damaged("una tabla de cuantización tiene un 0, y cada valor es al menos 1");
                    }

                    table[JpegFormat.ZigZag[k]] = (ushort)value;
                }

                _quantization[index] = table;
                content = content[(1 + (size * JpegFormat.BlockLength))..];
            }
        }

        private void ReadHuffmanTables(ReadOnlySpan<byte> content)
        {
            while (!content.IsEmpty)
            {
                if (content.Length < 17)
                {
                    throw Damaged("una tabla Huffman (DHT) está cortada");
                }

                int kind = content[0] >> 4;
                int index = content[0] & 15;
                if (kind > 1 || index > 3)
                {
                    throw Damaged($"define una tabla Huffman de clase {kind} y número {index}: la clase es 0 (DC) o 1 (AC) y el número, de 0 a 3");
                }

                ReadOnlySpan<byte> counts = content.Slice(1, 16);
                int total = 0;
                foreach (byte count in counts)
                {
                    total += count;
                }

                if (total > 256)
                {
                    throw Damaged($"una tabla Huffman dice tener {total} símbolos, y hay como mucho 256");
                }

                if (content.Length < 17 + total)
                {
                    throw Damaged("una tabla Huffman (DHT) está cortada");
                }

                JpegHuffmanTable table = JpegHuffmanTable.Create(counts, content.Slice(17, total));
                (kind == 0 ? _dcTables : _acTables)[index] = table;
                content = content[(17 + total)..];
            }
        }

        private void ReadRestartInterval(ReadOnlySpan<byte> content)
        {
            if (content.Length != 2)
            {
                throw Damaged($"el intervalo de reinicio (DRI) mide {content.Length + 2} bytes y debería medir 4");
            }

            _restartInterval = (content[0] << 8) | content[1];
        }

        // Adobe dice en APP14 si los tres componentes son YCbCr (1) o RGB tal cual (0).
        private void ReadAdobe(ReadOnlySpan<byte> content)
        {
            if (content.Length >= 12 && content.StartsWith("Adobe"u8))
            {
                _adobeTransform = content[11];
            }
        }

        private int ReadScan(ReadOnlySpan<byte> content, int dataStart)
        {
            JpegFrame frame = _frame ?? throw Damaged("los datos de la imagen (SOS) llegan antes que su cabecera (SOF)");
            if (++_scans > JpegFormat.MaxScans)
            {
                throw Unsupported($"tiene más de {JpegFormat.MaxScans} pasadas");
            }

            if (content.Length < 1)
            {
                throw Damaged("la cabecera de una pasada (SOS) está cortada");
            }

            int count = content[0];
            if (count < 1 || count > frame.Components.Length)
            {
                throw Damaged($"una pasada dice traer {count} componentes y la imagen tiene {frame.Components.Length}");
            }

            if (content.Length != 4 + (count * 2))
            {
                throw Damaged($"la cabecera de una pasada (SOS) mide {content.Length + 2} bytes y con {count} componentes debería medir {6 + (count * 2)}");
            }

            int spectralStart = content[1 + (count * 2)];
            int spectralEnd = content[2 + (count * 2)];
            int high = content[3 + (count * 2)] >> 4;
            int low = content[3 + (count * 2)] & 15;
            CheckSpectralSelection(frame, count, spectralStart, spectralEnd, high, low);

            bool needsDc = spectralStart == 0 && high == 0;
            bool needsAc = !frame.Progressive || spectralStart > 0;
            var parts = new JpegScanComponent[count];
            int blocksPerMcu = 0;
            for (int i = 0; i < count; i++)
            {
                int id = content[1 + (i * 2)];
                int dcIndex = content[2 + (i * 2)] >> 4;
                int acIndex = content[2 + (i * 2)] & 15;
                JpegComponent component = frame.Components.FirstOrDefault(c => c.Id == id)
                    ?? throw Damaged($"una pasada trae el componente {id}, que no está en la cabecera");
                if (parts.Take(i).Any(p => p.Component == component))
                {
                    throw Damaged($"una pasada trae dos veces el componente {id}");
                }

                if (dcIndex > 3 || acIndex > 3)
                {
                    throw Damaged($"una pasada usa la tabla Huffman {Math.Max(dcIndex, acIndex)}, y van de 0 a 3");
                }

                JpegHuffmanTable? dc = needsDc ? _dcTables[dcIndex] ?? throw MissingTable("DC", dcIndex) : null;
                JpegHuffmanTable? ac = needsAc ? _acTables[acIndex] ?? throw MissingTable("AC", acIndex) : null;

                // La cuantización que vale es la que había en la primera pasada del componente.
                if (component.Quantization is null)
                {
                    component.Quantization = _quantization[component.QuantizationTable]
                        ?? throw Damaged($"el componente {id} usa la tabla de cuantización {component.QuantizationTable}, que no está definida");
                }

                parts[i] = new JpegScanComponent(component, dc, ac);
                blocksPerMcu += component.Horizontal * component.Vertical;
                _scannedComponents.Add(id);
            }

            if (count > 1 && blocksPerMcu > 10)
            {
                throw Damaged($"una pasada intercalada tiene {blocksPerMcu} bloques por MCU, y la norma admite como mucho 10");
            }

            var scan = new JpegScan(parts, spectralStart, spectralEnd, high, low);
            return JpegScanDecoder.Decode(_data, dataStart, _data.Length, frame, scan, _restartInterval);
        }

        private static void CheckSpectralSelection(JpegFrame frame, int count, int start, int end, int high, int low)
        {
            if (!frame.Progressive)
            {
                if (start != 0 || end != 63 || high != 0 || low != 0)
                {
                    throw Damaged("una pasada de una imagen secuencial no trae todos los coeficientes (de 0 a 63)");
                }

                return;
            }

            if (start > end || end > 63)
            {
                throw Damaged($"una pasada progresiva trae los coeficientes de {start} a {end}, y van de 0 a 63 en orden");
            }

            if (start == 0 && end != 0)
            {
                throw Damaged("una pasada progresiva mezcla el coeficiente DC con los AC");
            }

            if (start > 0 && count != 1)
            {
                throw Damaged("una pasada progresiva de coeficientes AC trae más de un componente");
            }

            if (low > 13 || (high != 0 && high != low + 1))
            {
                throw Damaged($"una pasada progresiva refina del bit {high} al {low}, y se refina de uno en uno");
            }
        }

        // Sin la marca de Adobe, tres componentes son YCbCr (JFIF), salvo que se llamen "R", "G" y "B".
        private bool IsRgb(JpegFrame frame) =>
            frame.Components.Length == 3 &&
            (_adobeTransform == 0 ||
             (_adobeTransform is null && frame.Components[0].Id == 'R' && frame.Components[1].Id == 'G' && frame.Components[2].Id == 'B'));

        private static ImageFileException MissingTable(string kind, int index) =>
            Damaged($"una pasada usa la tabla Huffman {kind} {index}, que no está definida");

        private static ImageFileException Damaged(string detail) => new($"El archivo está dañado: {detail}.");

        private static ImageFileException Unsupported(string detail) =>
            new($"La imagen {detail}, y este lector no lo admite. Se puede guardar de nuevo como JPEG normal o como PNG con cualquier programa de dibujo.");
    }
}
