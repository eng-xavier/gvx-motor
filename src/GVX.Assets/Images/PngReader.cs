using System.Buffers.Binary;
using System.Text;
using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>
/// Lee imágenes PNG. Entiende todo lo que el formato permite: gris, color, paleta y transparencia, de 1 a 16 bits por
/// muestra, con entrelazado o sin él. El resultado es siempre el mismo: 4 bytes por píxel (rojo, verde, azul y alfa).
/// <para>
/// Un PNG es una firma de 8 bytes seguida de bloques. Cada bloque tiene una longitud, un nombre de cuatro letras, su
/// contenido y una suma de comprobación. Los que importan son la cabecera (IHDR), la paleta (PLTE), la transparencia
/// (tRNS), los datos comprimidos (IDAT) y el final (IEND).
/// </para>
/// <para>
/// Un archivo de imagen llega de fuera y no es de fiar. La regla del lector: <b>todo lo que decide el color de un píxel
/// tiene que ser correcto, y lo que no se usa se ignora</b>. Por eso un bloque dañado, una paleta incompleta o unos
/// datos que no encajan con el tamaño son un error con su explicación, mientras que los bloques de información extra
/// (fecha, texto, perfil de color...) y los bytes que sobren después del final se pasan por alto. Nunca se reserva más
/// memoria que la del tamaño que admite <see cref="ImageData"/>, diga lo que diga el archivo.
/// </para>
/// <para>
/// Lo que no hace: no aplica la corrección de gamma ni los perfiles de color del archivo (los colores se usan tal cual)
/// y de las imágenes animadas (APNG) solo lee la imagen principal.
/// </para>
/// </summary>
public static class PngReader
{
    /// <summary>Indica si unos bytes empiezan como un PNG. No dice que el resto sea válido.</summary>
    public static bool HasSignature(ReadOnlySpan<byte> file) => file.StartsWith(PngFormat.Signature);

    /// <summary>Convierte el contenido de un archivo PNG en una imagen.</summary>
    /// <param name="file">Todos los bytes del archivo.</param>
    /// <exception cref="ImageFileException">Si no es un PNG, está dañado o incompleto, o es mayor de lo admitido.</exception>
    public static ImageData Decode(ReadOnlyMemory<byte> file)
    {
        PngLayout layout = ReadChunks(file.Span);
        byte[] pixels = PngPixelDecoder.Decode(file, layout);
        return new ImageData(layout.Header.Width, layout.Header.Height, pixels);
    }

    // Recorre los bloques del archivo, comprueba cada uno y apunta lo necesario para descomprimir los píxeles después.
    private static PngLayout ReadChunks(ReadOnlySpan<byte> data)
    {
        CheckSignature(data);

        PngHeader? header = null;
        Rgba32[]? palette = null;
        PngColorKey? colorKey = null;
        bool transparencySeen = false;
        var imageData = new List<(int Offset, int Length)>();
        bool imageDataEnded = false;

        int position = PngFormat.Signature.Length;
        while (true)
        {
            int remaining = data.Length - position;
            if (remaining < PngFormat.ChunkOverhead)
            {
                throw new ImageFileException("El archivo está incompleto: termina antes del bloque que marca el final de la imagen (IEND).");
            }

            uint declaredLength = BinaryPrimitives.ReadUInt32BigEndian(data[position..]);
            ReadOnlySpan<byte> nameBytes = data.Slice(position + 4, 4);
            if (!IsChunkName(nameBytes))
            {
                throw new ImageFileException(
                    $"El archivo está dañado: en el byte {position + 4} debería estar el nombre de un bloque, que son cuatro letras.");
            }

            string name = Encoding.ASCII.GetString(nameBytes);

            // La longitud la dice el archivo: antes de usarla hay que comprobar que cabe en lo que queda.
            if (declaredLength > (uint)(remaining - PngFormat.ChunkOverhead))
            {
                throw new ImageFileException(
                    $"El archivo está incompleto: el bloque '{name}' dice ocupar {declaredLength} bytes y el archivo termina antes.");
            }

            int length = (int)declaredLength;
            ReadOnlySpan<byte> content = data.Slice(position + 8, length);
            uint storedChecksum = BinaryPrimitives.ReadUInt32BigEndian(data[(position + 8 + length)..]);

            // La suma de comprobación cubre el nombre y el contenido, no la longitud.
            if (Crc32.Compute(data.Slice(position + 4, 4 + length)) != storedChecksum)
            {
                throw new ImageFileException(
                    $"El archivo está dañado: el contenido del bloque '{name}' no coincide con su suma de comprobación.");
            }

            uint type = BinaryPrimitives.ReadUInt32BigEndian(nameBytes);
            if (header is null && type != PngFormat.Header)
            {
                throw new ImageFileException(
                    $"El archivo no es un PNG válido: su primer bloque debería ser la cabecera (IHDR) y es '{name}'.");
            }

            if (type == PngFormat.End)
            {
                if (length != 0)
                {
                    throw new ImageFileException($"El archivo está dañado: el bloque final (IEND) debería estar vacío y ocupa {length} bytes.");
                }

                // Lo que haya después del final no es parte de la imagen y no se mira. Hay programas que dejan ahí
                // restos al guardar sobre un archivo anterior, y esos PNG se abren en todas partes.
                break;
            }

            if (type == PngFormat.Header)
            {
                if (header is not null)
                {
                    throw new ImageFileException("El archivo está dañado: tiene dos cabeceras (IHDR).");
                }

                header = ReadHeader(content);
            }
            else if (type == PngFormat.ImageData)
            {
                if (imageDataEnded)
                {
                    throw new ImageFileException(
                        "El archivo está dañado: los datos de la imagen (IDAT) están repartidos en bloques que no van seguidos.");
                }

                imageData.Add((position + 8, length));
            }
            else if (type == PngFormat.Palette && header!.Value.ColorType == PngColorType.Palette)
            {
                // En las imágenes que no usan paleta, este bloque solo es una sugerencia para pantallas de pocos
                // colores: no decide ningún píxel y se ignora.
                if (palette is not null)
                {
                    throw new ImageFileException("El archivo está dañado: tiene dos paletas (PLTE).");
                }

                if (imageData.Count > 0)
                {
                    throw new ImageFileException("El archivo está dañado: la paleta (PLTE) aparece después de los datos de la imagen.");
                }

                palette = ReadPalette(content);
            }
            else if (type == PngFormat.Transparency && HasNoAlphaChannel(header!.Value.ColorType))
            {
                // Con canal alfa propio, cada píxel ya trae su opacidad y este bloque no pinta nada.
                if (transparencySeen)
                {
                    throw new ImageFileException("El archivo está dañado: tiene dos bloques de transparencia (tRNS).");
                }

                if (imageData.Count > 0)
                {
                    throw new ImageFileException("El archivo está dañado: la transparencia (tRNS) aparece después de los datos de la imagen.");
                }

                transparencySeen = true;
                colorKey = ReadTransparency(content, header.Value, palette);
            }
            else if (IsCritical(nameBytes) && !IsKnown(type))
            {
                // El formato marca con mayúscula inicial los bloques sin los que la imagen no se puede interpretar.
                throw new ImageFileException(
                    $"La imagen usa una ampliación del formato PNG que este lector no conoce (el bloque imprescindible '{name}').");
            }

            if (imageData.Count > 0 && type != PngFormat.ImageData)
            {
                imageDataEnded = true;
            }

            position += PngFormat.ChunkOverhead + length;
        }

        // Aquí la cabecera existe: sin ella, el primer bloque ya habría sido un error.
        PngHeader checkedHeader = header!.Value;

        if (imageData.Count == 0)
        {
            throw new ImageFileException("El archivo está incompleto: no contiene los datos de la imagen (ningún bloque IDAT).");
        }

        if (checkedHeader.ColorType == PngColorType.Palette && palette is null)
        {
            throw new ImageFileException("El archivo está dañado: la imagen usa una paleta de colores y no la incluye (falta el bloque PLTE).");
        }

        return new PngLayout(checkedHeader, palette, colorKey, imageData);
    }

    private static void CheckSignature(ReadOnlySpan<byte> data)
    {
        if (HasSignature(data))
        {
            return;
        }

        if (data.IsEmpty)
        {
            throw new ImageFileException("El archivo está vacío.");
        }

        ReadOnlySpan<byte> signature = PngFormat.Signature;
        if (data.Length < signature.Length && signature.StartsWith(data))
        {
            throw new ImageFileException("El archivo está incompleto: solo contiene el principio de un PNG.");
        }

        if (data.StartsWith(signature[..4]))
        {
            // La firma lleva saltos de línea justo para esto: si alguien copia el archivo como si fuera texto, cambian.
            throw new ImageFileException(
                "El archivo empieza como un PNG, pero está dañado: parece que se copió o se descargó como si fuera un archivo de texto.");
        }

        string? other = OtherFormatName(data);
        throw new ImageFileException(other is null
            ? "El archivo no es una imagen PNG."
            : $"El archivo es una imagen {other} y solo se pueden leer imágenes PNG. Se puede convertir con cualquier programa de dibujo.");
    }

    // Reconoce los otros formatos de imagen habituales, para dar un mensaje que ayude: es frecuente que la terminación
    // del archivo diga ".png" y el contenido sea otra cosa.
    private static string? OtherFormatName(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return "JPEG";
        }

        if (data.StartsWith("GIF8"u8))
        {
            return "GIF";
        }

        if (data.StartsWith("BM"u8))
        {
            return "BMP";
        }

        if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return "WebP";
        }

        return null;
    }

    private static PngHeader ReadHeader(ReadOnlySpan<byte> content)
    {
        if (content.Length != PngFormat.HeaderLength)
        {
            throw new ImageFileException(
                $"El archivo está dañado: la cabecera (IHDR) ocupa {content.Length} bytes y debería ocupar {PngFormat.HeaderLength}.");
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(content);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(content[4..]);
        byte bitDepth = content[8];
        byte colorType = content[9];
        byte compression = content[10];
        byte filter = content[11];
        byte interlace = content[12];

        if (width == 0 || height == 0)
        {
            throw new ImageFileException($"El archivo está dañado: dice medir {width} × {height} píxeles, y una imagen mide al menos 1 × 1.");
        }

        // Antes de reservar memoria: el tamaño lo dice el archivo, y puede decir hasta 4000 millones de píxeles de lado.
        if (width > ImageData.MaxSize || height > ImageData.MaxSize)
        {
            throw new ImageFileException(
                $"La imagen mide {width} × {height} píxeles y el máximo es {ImageData.MaxSize} × {ImageData.MaxSize}.");
        }

        if (!PngFormat.IsValidCombination(colorType, bitDepth))
        {
            throw new ImageFileException(
                $"El archivo está dañado: el tipo de color {colorType} con {bitDepth} bits por muestra no existe en el formato PNG.");
        }

        if (compression != 0)
        {
            throw new ImageFileException($"El archivo usa un método de compresión ({compression}) que no existe en el formato PNG.");
        }

        if (filter != 0)
        {
            throw new ImageFileException($"El archivo usa un método de filtrado ({filter}) que no existe en el formato PNG.");
        }

        if (interlace > 1)
        {
            throw new ImageFileException($"El archivo usa un método de entrelazado ({interlace}) que no existe en el formato PNG.");
        }

        return new PngHeader((int)width, (int)height, bitDepth, (PngColorType)colorType, interlace == 1);
    }

    private static Rgba32[] ReadPalette(ReadOnlySpan<byte> content)
    {
        if (content.IsEmpty || content.Length % 3 != 0 || content.Length > PngFormat.MaxPaletteEntries * 3)
        {
            throw new ImageFileException(
                $"El archivo está dañado: la paleta (PLTE) ocupa {content.Length} bytes y debería tener entre 1 y {PngFormat.MaxPaletteEntries} colores de 3 bytes.");
        }

        // No se exige que la paleta quepa en los bits de cada píxel (16 colores con 4 bits, por ejemplo): los colores de
        // más no se pueden nombrar desde ningún píxel, así que sobran pero no estorban.
        var palette = new Rgba32[content.Length / 3];
        for (int i = 0; i < palette.Length; i++)
        {
            palette[i] = new Rgba32(content[i * 3], content[(i * 3) + 1], content[(i * 3) + 2]);
        }

        return palette;
    }

    // En una imagen con paleta, da la opacidad de sus primeros colores (se anota en la propia paleta). En una de gris o
    // RGB, dice qué color exacto es transparente y lo devuelve.
    private static PngColorKey? ReadTransparency(ReadOnlySpan<byte> content, PngHeader header, Rgba32[]? palette)
    {
        if (header.ColorType == PngColorType.Palette)
        {
            if (palette is null)
            {
                throw new ImageFileException("El archivo está dañado: la transparencia (tRNS) aparece antes que la paleta (PLTE).");
            }

            if (content.Length > palette.Length)
            {
                throw new ImageFileException(
                    $"El archivo está dañado: la transparencia (tRNS) da la opacidad de {content.Length} colores y la paleta solo tiene {palette.Length}.");
            }

            for (int i = 0; i < content.Length; i++)
            {
                palette[i] = palette[i] with { A = content[i] };
            }

            return null;
        }

        int samples = header.ColorType == PngColorType.Grayscale ? 1 : 3;
        if (content.Length != samples * 2)
        {
            throw new ImageFileException(
                $"El archivo está dañado: la transparencia (tRNS) ocupa {content.Length} bytes y en esta imagen debería ocupar {samples * 2}.");
        }

        // Cada valor ocupa 2 bytes aunque la imagen use menos bits: solo cuentan los bits que usa la imagen.
        int mask = (1 << header.BitDepth) - 1;
        int red = BinaryPrimitives.ReadUInt16BigEndian(content) & mask;
        if (samples == 1)
        {
            return new PngColorKey(red, red, red);
        }

        int green = BinaryPrimitives.ReadUInt16BigEndian(content[2..]) & mask;
        int blue = BinaryPrimitives.ReadUInt16BigEndian(content[4..]) & mask;
        return new PngColorKey(red, green, blue);
    }

    private static bool HasNoAlphaChannel(PngColorType colorType) =>
        colorType is PngColorType.Grayscale or PngColorType.Rgb or PngColorType.Palette;

    private static bool IsKnown(uint type) =>
        type is PngFormat.Header or PngFormat.Palette or PngFormat.ImageData or PngFormat.End;

    // El bit 5 de la primera letra distingue mayúscula (0: imprescindible) de minúscula (1: información extra).
    private static bool IsCritical(ReadOnlySpan<byte> name) => (name[0] & 0x20) == 0;

    private static bool IsChunkName(ReadOnlySpan<byte> name)
    {
        foreach (byte letter in name)
        {
            if (!char.IsAsciiLetter((char)letter))
            {
                return false;
            }
        }

        return true;
    }
}
