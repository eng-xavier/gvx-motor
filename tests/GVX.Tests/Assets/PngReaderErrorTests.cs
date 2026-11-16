using System.Buffers.Binary;
using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

/// <summary>
/// Archivos que no son PNG, están dañados o piden demasiado: el lector tiene que rechazarlos con un mensaje que explique
/// el motivo, y nunca con otro tipo de error.
/// </summary>
public class PngReaderErrorTests
{
    // Lo que va dentro de IDAT para una imagen RGB de 8 bits de 2 × 2: por fila, el filtro (0) y 6 bytes.
    private static readonly byte[] Rgb2x2 = [0, 1, 2, 3, 4, 5, 6, 0, 7, 8, 9, 10, 11, 12];

    private static byte[] RgbHeader => PngBuilder.Header(2, 2, 8, PngTestImage.Rgb);

    private static void AssertRejected(byte[] file, string expectedInMessage)
    {
        ImageFileException ex = Assert.Throws<ImageFileException>(() => PngReader.Decode(file));
        Assert.Contains(expectedInMessage, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBaseFileOfTheseTests_IsValid()
    {
        ImageData image = PngReader.Decode(PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.End()));

        Assert.Equal(new Rgba32(1, 2, 3), image.GetPixel(0, 0));
        Assert.Equal(new Rgba32(10, 11, 12), image.GetPixel(1, 1));
    }

    // ---------------------------------------------------------------- La firma

    [Fact]
    public void EmptyFile() => AssertRejected([], "está vacío");

    [Fact]
    public void OnlyTheBeginningOfTheSignature() => AssertRejected(PngBuilder.Signature[..5], "solo contiene el principio");

    [Fact]
    public void SignatureDamagedByATextModeCopy()
    {
        // Una copia "en modo texto" convierte el salto de línea de Windows (0D 0A) en el de Unix (0A).
        byte[] file = [0x89, 0x50, 0x4E, 0x47, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];

        AssertRejected(file, "como si fuera un archivo de texto");
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 0x4A, 0x46 }, "JPEG")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0 }, "GIF")]
    [InlineData(new byte[] { 0x42, 0x4D, 0x36, 0, 0, 0, 0, 0 }, "BMP")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3, 4, 0x57, 0x45, 0x42, 0x50 }, "WebP")]
    public void AnotherImageFormat_IsNamed(byte[] file, string format) =>
        AssertRejected(file, $"es una imagen {format}");

    [Fact]
    public void SomethingThatIsNotAnImage() => AssertRejected("esto es un texto"u8.ToArray(), "no es una imagen PNG");

    // ---------------------------------------------------------------- Los bloques

    [Fact]
    public void OnlyTheSignature() => AssertRejected(PngBuilder.Signature, "termina antes del bloque que marca el final");

    [Fact]
    public void FileEndsInTheMiddleOfAChunkHeader() =>
        AssertRejected(PngBuilder.Join(PngBuilder.Signature, [0, 0, 0, 13, 0x49]), "termina antes del bloque que marca el final");

    [Fact]
    public void FileEndsWithoutTheEndChunk() =>
        AssertRejected(PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2)), "termina antes del bloque que marca el final");

    [Theory]
    [InlineData(14u)]
    [InlineData(1000u)]
    [InlineData(0x7FFFFFFFu)]
    [InlineData(0x80000000u)]
    [InlineData(0xFFFFFFFFu)]
    public void ChunkLongerThanWhatIsLeftOfTheFile(uint declaredLength)
    {
        byte[] file = PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.End());
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(8), declaredLength);

        // Con 14 la cabecera "se come" el principio del bloque siguiente, pero sigue cabiendo en el archivo.
        string expected = declaredLength == 14 ? "suma de comprobación" : $"dice ocupar {declaredLength} bytes";
        AssertRejected(file, expected);
    }

    [Theory]
    [InlineData("ID4T")]
    [InlineData("I AT")]
    [InlineData("IDA\0")]
    [InlineData("[DAT")]
    public void ChunkNameThatIsNotFourLetters(string name)
    {
        byte[] file = PngBuilder.File(RgbHeader, PngBuilder.Chunk(name, 1, 2, 3), PngBuilder.End());

        AssertRejected(file, "son cuatro letras");
    }

    [Theory]
    [InlineData(8 + 8, "IHDR")]       // un byte del ancho
    [InlineData(8 + 25 + 10, "IDAT")] // un byte de los datos comprimidos
    [InlineData(8 + 25 + 4, "HDAT")]  // la primera letra del nombre: la 'I' pasa a ser una 'H'
    public void DamagedChunk_FailsItsChecksum(int position, string nameInMessage)
    {
        byte[] file = PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.End());
        file[position] ^= 0x01;

        AssertRejected(file, $"el contenido del bloque '{nameInMessage}' no coincide con su suma de comprobación");
    }

    [Fact]
    public void DamagedChecksumOfTheEndChunk()
    {
        byte[] file = PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.End());
        file[^1] ^= 0x80;

        AssertRejected(file, "'IEND' no coincide con su suma de comprobación");
    }

    [Fact]
    public void DamagedExtraInformationChunk_IsAlsoRejected()
    {
        // Aunque el bloque no se use: una suma que no cuadra dice que el archivo está estropeado.
        byte[] text = PngBuilder.Chunk("tEXt", "Title\0x"u8.ToArray());
        text[10] ^= 0x04;

        AssertRejected(PngBuilder.File(RgbHeader, text, PngBuilder.ImageData(Rgb2x2), PngBuilder.End()), "'tEXt'");
    }

    [Theory]
    [InlineData("IDAT")]
    [InlineData("IEND")]
    [InlineData("PLTE")]
    [InlineData("tEXt")]
    public void FirstChunkIsNotTheHeader(string name)
    {
        byte[] file = PngBuilder.File(PngBuilder.Chunk(name), RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.End());

        AssertRejected(file, $"debería ser la cabecera (IHDR) y es '{name}'");
    }

    [Fact]
    public void TwoHeaders() =>
        AssertRejected(PngBuilder.File(RgbHeader, RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.End()), "dos cabeceras");

    [Theory]
    [InlineData("ABCD")]
    [InlineData("IDOT")]
    [InlineData("JHDR")]
    public void UnknownChunkThatTheFormatMarksAsEssential(string name)
    {
        byte[] file = PngBuilder.File(RgbHeader, PngBuilder.Chunk(name, 1, 2), PngBuilder.ImageData(Rgb2x2), PngBuilder.End());

        AssertRejected(file, $"el bloque imprescindible '{name}'");
    }

    [Fact]
    public void EndChunkWithContent() =>
        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.Chunk("IEND", 0)),
            "debería estar vacío y ocupa 1 bytes");

    [Fact]
    public void NoImageData() =>
        AssertRejected(PngBuilder.File(RgbHeader, PngBuilder.End()), "no contiene los datos de la imagen");

    [Fact]
    public void ImageDataChunksSeparatedByAnotherChunk()
    {
        byte[] compressed = PngBuilder.Compress(Rgb2x2);
        byte[] file = PngBuilder.File(
            RgbHeader,
            PngBuilder.Chunk("IDAT", compressed[..5]),
            PngBuilder.Chunk("tEXt", "a\0b"u8.ToArray()),
            PngBuilder.Chunk("IDAT", compressed[5..]),
            PngBuilder.End());

        AssertRejected(file, "bloques que no van seguidos");
    }

    // ---------------------------------------------------------------- La cabecera

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(14)]
    public void HeaderOfTheWrongLength(int length)
    {
        byte[] content = new byte[length];
        if (length >= 10)
        {
            content[3] = 1;
            content[7] = 1;
            content[8] = 8;
            content[9] = 2;
        }

        byte[] file = PngBuilder.File(PngBuilder.Chunk("IHDR", content), PngBuilder.ImageData(Rgb2x2), PngBuilder.End());

        AssertRejected(file, $"ocupa {length} bytes y debería ocupar 13");
    }

    [Theory]
    [InlineData(0u, 5u)]
    [InlineData(5u, 0u)]
    [InlineData(0u, 0u)]
    public void ZeroWidthOrHeight(uint width, uint height) =>
        AssertRejected(
            PngBuilder.File(PngBuilder.Header(width, height, 8, PngTestImage.Rgb), PngBuilder.ImageData(Rgb2x2), PngBuilder.End()),
            $"dice medir {width} × {height} píxeles");

    [Theory]
    [InlineData(4097u, 1u)]
    [InlineData(1u, 4097u)]
    [InlineData(100000u, 100000u)]
    [InlineData(0x7FFFFFFFu, 0x7FFFFFFFu)]
    [InlineData(0x80000000u, 1u)]
    [InlineData(0xFFFFFFFFu, 0xFFFFFFFFu)]
    public void LargerThanTheMaximum(uint width, uint height) =>
        AssertRejected(
            PngBuilder.File(PngBuilder.Header(width, height, 8, PngTestImage.Rgb), PngBuilder.ImageData(Rgb2x2), PngBuilder.End()),
            $"mide {width} × {height} píxeles y el máximo es 4096 × 4096");

    [Fact]
    public void OnlyThe15CombinationsOfTheFormat_AreAccepted()
    {
        (int ColorType, int BitDepth)[] valid =
        [
            (0, 1), (0, 2), (0, 4), (0, 8), (0, 16),
            (2, 8), (2, 16),
            (3, 1), (3, 2), (3, 4), (3, 8),
            (4, 8), (4, 16),
            (6, 8), (6, 16),
        ];
        const string Rejection = "no existe en el formato PNG";
        byte[] imageData = PngBuilder.ImageData(Rgb2x2);
        byte[] end = PngBuilder.End();

        // Las 65 536 parejas posibles de dos bytes. Las válidas fallarán más adelante (estos datos no son los suyos) o
        // se leerán, pero nunca por la combinación.
        for (int colorType = 0; colorType <= 255; colorType++)
        {
            for (int bitDepth = 0; bitDepth <= 255; bitDepth++)
            {
                byte[] file = PngBuilder.File(PngBuilder.Header(2, 2, bitDepth, colorType), imageData, end);
                string? message = null;
                try
                {
                    PngReader.Decode(file);
                }
                catch (ImageFileException ex)
                {
                    message = ex.Message;
                }

                bool rejectedByCombination = message is not null
                    && message.Contains($"el tipo de color {colorType} con {bitDepth} bits por muestra {Rejection}", StringComparison.Ordinal);
                Assert.True(
                    rejectedByCombination != valid.Contains((colorType, bitDepth)),
                    $"Tipo de color {colorType} con {bitDepth} bits: {message ?? "se leyó"}");
            }
        }
    }

    [Fact]
    public void UnknownCompressionMethod() =>
        AssertRejected(
            PngBuilder.File(PngBuilder.Header(2, 2, 8, PngTestImage.Rgb, compression: 1), PngBuilder.ImageData(Rgb2x2), PngBuilder.End()),
            "método de compresión (1)");

    [Fact]
    public void UnknownFilterMethod() =>
        AssertRejected(
            PngBuilder.File(PngBuilder.Header(2, 2, 8, PngTestImage.Rgb, filter: 64), PngBuilder.ImageData(Rgb2x2), PngBuilder.End()),
            "método de filtrado (64)");

    [Theory]
    [InlineData(2)]
    [InlineData(255)]
    public void UnknownInterlaceMethod(int interlace) =>
        AssertRejected(
            PngBuilder.File(PngBuilder.Header(2, 2, 8, PngTestImage.Rgb, interlace), PngBuilder.ImageData(Rgb2x2), PngBuilder.End()),
            $"método de entrelazado ({interlace})");

    // ---------------------------------------------------------------- La paleta

    private static byte[] PaletteHeader => PngBuilder.Header(2, 2, 8, PngTestImage.Palette);

    // Imagen con paleta de 2 × 2: por fila, el filtro (0) y 2 números de color.
    private static readonly byte[] Indexed2x2 = [0, 0, 1, 0, 1, 0];

    private static readonly byte[] TwoColors = [10, 20, 30, 40, 50, 60];

    [Fact]
    public void TheBasePaletteFileOfTheseTests_IsValid()
    {
        byte[] file = PngBuilder.File(
            PaletteHeader,
            PngBuilder.Chunk("PLTE", TwoColors),
            PngBuilder.Chunk("tRNS", 128),
            PngBuilder.ImageData(Indexed2x2),
            PngBuilder.End());

        ImageData image = PngReader.Decode(file);

        Assert.Equal(new Rgba32(10, 20, 30, 128), image.GetPixel(0, 0));
        Assert.Equal(new Rgba32(40, 50, 60), image.GetPixel(1, 0));
    }

    [Fact]
    public void PaletteImageWithoutPalette() =>
        AssertRejected(PngBuilder.File(PaletteHeader, PngBuilder.ImageData(Indexed2x2), PngBuilder.End()), "falta el bloque PLTE");

    [Fact]
    public void PaletteAfterTheImageData() =>
        AssertRejected(
            PngBuilder.File(PaletteHeader, PngBuilder.ImageData(Indexed2x2), PngBuilder.Chunk("PLTE", TwoColors), PngBuilder.End()),
            "la paleta (PLTE) aparece después de los datos");

    [Fact]
    public void TwoPalettes() =>
        AssertRejected(
            PngBuilder.File(
                PaletteHeader,
                PngBuilder.Chunk("PLTE", TwoColors),
                PngBuilder.Chunk("PLTE", TwoColors),
                PngBuilder.ImageData(Indexed2x2),
                PngBuilder.End()),
            "dos paletas");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(769)]
    [InlineData(771)]
    public void PaletteOfTheWrongLength(int length) =>
        AssertRejected(
            PngBuilder.File(PaletteHeader, PngBuilder.Chunk("PLTE", new byte[length]), PngBuilder.ImageData(Indexed2x2), PngBuilder.End()),
            $"la paleta (PLTE) ocupa {length} bytes");

    [Fact]
    public void PaletteOf256Colors_IsTheLargestAccepted()
    {
        byte[] file = PngBuilder.File(
            PaletteHeader,
            PngBuilder.Chunk("PLTE", new byte[768]),
            PngBuilder.ImageData([0, 255, 0, 0, 0, 255]),
            PngBuilder.End());

        Assert.Equal(new Rgba32(0, 0, 0), PngReader.Decode(file).GetPixel(0, 0));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(255)]
    public void PixelUsesAColorThatIsNotInThePalette(byte index) =>
        AssertRejected(
            PngBuilder.File(
                PaletteHeader,
                PngBuilder.Chunk("PLTE", TwoColors),
                PngBuilder.ImageData([0, 0, 1, 0, 1, index]),
                PngBuilder.End()),
            $"usa el color número {index} de la paleta, que solo tiene 2");

    // ---------------------------------------------------------------- La transparencia

    [Fact]
    public void TransparencyBeforeThePalette() =>
        AssertRejected(
            PngBuilder.File(
                PaletteHeader,
                PngBuilder.Chunk("tRNS", 128),
                PngBuilder.Chunk("PLTE", TwoColors),
                PngBuilder.ImageData(Indexed2x2),
                PngBuilder.End()),
            "aparece antes que la paleta");

    [Fact]
    public void TransparencyForMoreColorsThanThePaletteHas() =>
        AssertRejected(
            PngBuilder.File(
                PaletteHeader,
                PngBuilder.Chunk("PLTE", TwoColors),
                PngBuilder.Chunk("tRNS", 1, 2, 3),
                PngBuilder.ImageData(Indexed2x2),
                PngBuilder.End()),
            "da la opacidad de 3 colores y la paleta solo tiene 2");

    [Theory]
    [InlineData(PngTestImage.Grayscale, 0, 2)]
    [InlineData(PngTestImage.Grayscale, 1, 2)]
    [InlineData(PngTestImage.Grayscale, 3, 2)]
    [InlineData(PngTestImage.Grayscale, 6, 2)]
    [InlineData(PngTestImage.Rgb, 0, 6)]
    [InlineData(PngTestImage.Rgb, 2, 6)]
    [InlineData(PngTestImage.Rgb, 5, 6)]
    [InlineData(PngTestImage.Rgb, 7, 6)]
    public void TransparentColorOfTheWrongLength(int colorType, int length, int expected) =>
        AssertRejected(
            PngBuilder.File(
                PngBuilder.Header(2, 2, 8, colorType),
                PngBuilder.Chunk("tRNS", new byte[length]),
                PngBuilder.ImageData(Rgb2x2),
                PngBuilder.End()),
            $"ocupa {length} bytes y en esta imagen debería ocupar {expected}");

    [Fact]
    public void TwoTransparencyChunks() =>
        AssertRejected(
            PngBuilder.File(
                RgbHeader,
                PngBuilder.Chunk("tRNS", new byte[6]),
                PngBuilder.Chunk("tRNS", new byte[6]),
                PngBuilder.ImageData(Rgb2x2),
                PngBuilder.End()),
            "dos bloques de transparencia");

    [Fact]
    public void TransparencyAfterTheImageData() =>
        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2), PngBuilder.Chunk("tRNS", new byte[6]), PngBuilder.End()),
            "la transparencia (tRNS) aparece después de los datos");

    // ---------------------------------------------------------------- Los datos de la imagen

    private const string CannotDecompress = "los datos comprimidos de la imagen no se pueden descomprimir";
    private const string Incomplete = "los datos de la imagen se acaban antes de completarla";
    private const string TooMuch = "más datos de los que caben en una imagen de su tamaño";

    [Fact]
    public void ImageDataThatIsNotCompressedData() =>
        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.Chunk("IDAT", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16), PngBuilder.End()),
            CannotDecompress);

    [Fact]
    public void EmptyImageData() =>
        AssertRejected(PngBuilder.File(RgbHeader, PngBuilder.Chunk("IDAT"), PngBuilder.End()), Incomplete);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(13)]
    public void FewerBytesThanTheSizeNeeds(int length) =>
        AssertRejected(PngBuilder.File(RgbHeader, PngBuilder.ImageData(Rgb2x2[..length]), PngBuilder.End()), Incomplete);

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(5000)]
    public void MoreBytesThanTheSizeNeeds(int extra) =>
        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.ImageData(PngBuilder.Join(Rgb2x2, new byte[extra])), PngBuilder.End()),
            TooMuch);

    [Theory]
    [InlineData(5)]
    [InlineData(64)]
    [InlineData(255)]
    public void RowWithAFilterThatDoesNotExist(byte filter)
    {
        byte[] scanlines = (byte[])Rgb2x2.Clone();
        scanlines[7] = filter;

        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.ImageData(scanlines), PngBuilder.End()),
            $"una fila usa el filtro {filter}, y solo existen del 0 al 4");
    }

    [Fact]
    public void CompressedDataCutShort()
    {
        // Datos que no se dejan comprimir, para que el corte caiga en mitad de ellos.
        var scanlines = new byte[40 * (1 + (40 * 3))];
        new Random(8).NextBytes(scanlines);
        for (int row = 0; row < 40; row++)
        {
            scanlines[row * 121] = 0;
        }

        byte[] compressed = PngBuilder.Compress(scanlines);
        byte[] file = PngBuilder.File(
            PngBuilder.Header(40, 40, 8, PngTestImage.Rgb),
            PngBuilder.Chunk("IDAT", compressed[..(compressed.Length / 2)]),
            PngBuilder.End());

        ImageFileException ex = Assert.Throws<ImageFileException>(() => PngReader.Decode(file));
        Assert.True(
            ex.Message.Contains(Incomplete, StringComparison.Ordinal) || ex.Message.Contains(CannotDecompress, StringComparison.Ordinal),
            ex.Message);
    }

    [Fact]
    public void CompressedDataWithAWrongInternalChecksum()
    {
        // Los 4 últimos bytes de zlib son su propia suma de comprobación (Adler-32) de los datos descomprimidos.
        byte[] compressed = PngBuilder.Compress(Rgb2x2);
        compressed[^1] ^= 0x01;

        AssertRejected(PngBuilder.File(RgbHeader, PngBuilder.Chunk("IDAT", compressed), PngBuilder.End()), CannotDecompress);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void CompressedDataWithoutAllOfItsInternalChecksum(int missingBytes)
    {
        // Todas las filas se llegan a descomprimir; lo que falta es el final de zlib, y .NET no avisa de ello.
        byte[] compressed = PngBuilder.Compress(Rgb2x2);

        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.Chunk("IDAT", compressed[..^missingBytes]), PngBuilder.End()),
            Incomplete);
    }

    [Fact]
    public void CompressedDataWithoutItsInternalChecksum_InEveryVariantOfTheFormat()
    {
        foreach (bool interlaced in new[] { false, true })
        {
            foreach ((int colorType, int bitDepth) in PngReaderTests.ValidFormats)
            {
                var image = new PngTestImage(9, 7, colorType, bitDepth, interlaced, seed: 3);
                byte[] compressed = PngBuilder.Compress(image.Scanlines());
                byte[] palette = image.PaletteColors is null ? [] : PngBuilder.Chunk("PLTE", image.PaletteColors);
                byte[] header = image.ToPng()[8..33];

                // En dos bloques, para que los 4 bytes que se miran no estén en el mismo.
                AssertRejected(
                    PngBuilder.File(
                        header,
                        palette,
                        PngBuilder.Chunk("IDAT", compressed[..^6]),
                        PngBuilder.Chunk("IDAT", compressed[^6..^4]),
                        PngBuilder.End()),
                    Incomplete);
            }
        }
    }

    [Fact]
    public void CompressedDataThatAsksForAPresetDictionary()
    {
        // zlib permite depender de un diccionario externo; un PNG no. 78 20 es una cabecera de zlib con esa marca.
        AssertRejected(
            PngBuilder.File(RgbHeader, PngBuilder.Chunk("IDAT", 0x78, 0x20, 0, 0, 0, 1, 0x63, 0, 0, 0, 1, 0, 1), PngBuilder.End()),
            CannotDecompress);
    }

    [Fact]
    public void DecompressionBomb_IsRejectedWithoutDecompressingIt()
    {
        // 100 MB de ceros caben comprimidos en unos 100 KB. La imagen dice medir 2 × 2: el lector pide los 14 bytes que
        // le corresponden, ve que hay más y lo deja ahí.
        byte[] bomb = PngBuilder.Compress(new byte[100 * 1024 * 1024]);
        byte[] file = PngBuilder.File(RgbHeader, PngBuilder.Chunk("IDAT", bomb), PngBuilder.End());

        long before = GC.GetAllocatedBytesForCurrentThread();
        AssertRejected(file, TooMuch);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < 1024 * 1024, $"El lector reservó {allocated} bytes.");
    }

    [Fact]
    public void TinyFileThatAnnouncesAHugeImage_IsRejectedWithoutReservingItsMemory()
    {
        // 4096 × 4096 con 64 bits por píxel son 134 MB de datos: no caben en 14 bytes comprimidos, se compriman como se compriman.
        byte[] file = PngBuilder.File(PngBuilder.Header(4096, 4096, 16, PngTestImage.Rgba), PngBuilder.ImageData(Rgb2x2), PngBuilder.End());

        long before = GC.GetAllocatedBytesForCurrentThread();
        AssertRejected(file, Incomplete);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < 1024 * 1024, $"El lector reservó {allocated} bytes.");
    }
}
