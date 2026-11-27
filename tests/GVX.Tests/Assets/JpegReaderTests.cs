using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

// El lector de JPEG con archivos que escribe JpegBuilder, un codificador aparte hecho a partir de la norma.
public class JpegReaderTests
{
    // Una imagen RGBA de un tamaño, con el color que diga la función en cada píxel.
    internal static byte[] Pixels(int width, int height, Func<int, int, (int R, int G, int B)> color)
    {
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                (int r, int g, int b) = color(x, y);
                int o = ((y * width) + x) * 4;
                rgba[o] = (byte)Math.Clamp(r, 0, 255);
                rgba[o + 1] = (byte)Math.Clamp(g, 0, 255);
                rgba[o + 2] = (byte)Math.Clamp(b, 0, 255);
                rgba[o + 3] = 255;
            }
        }

        return rgba;
    }

    // Un dibujo con detalle en todas las frecuencias: degradados, rayas y ruido fijo. Así hay coeficientes AC de todos los
    // tamaños y las pasadas progresivas tienen trabajo.
    internal static byte[] Busy(int width, int height, int seed = 7)
    {
        var random = new Random(seed);
        return Pixels(width, height, (x, y) =>
        (
            (x * 255 / width) + random.Next(-40, 40),
            ((x + y) % 7 * 30) + random.Next(-20, 20),
            (y * 255 / height) ^ (x * 5 % 64)));
    }

    private static int MaxDifference(ImageData image, byte[] rgba)
    {
        int max = 0;
        ReadOnlySpan<byte> pixels = image.Pixels;
        for (int i = 0; i < rgba.Length; i++)
        {
            max = Math.Max(max, Math.Abs(pixels[i] - rgba[i]));
        }

        return max;
    }

    [Fact]
    public void FlatGrayBlocks_AreExact()
    {
        // Un bloque de un solo valor solo tiene DC, y su IDCT es exacta.
        byte[] rgba = Pixels(16, 16, (x, y) => (x < 8 ? (y < 8 ? 0 : 64) : (y < 8 ? 200 : 255), 0, 0));
        ImageData image = JpegReader.Decode(new JpegBuilder(16, 16, rgba) { Mode = JpegBuilder.Color.Gray }.Encode());

        Assert.Equal(16, image.Width);
        Assert.Equal(16, image.Height);
        Assert.Equal(new Rgba32(0, 0, 0), image.GetPixel(3, 3));
        Assert.Equal(new Rgba32(64, 64, 64), image.GetPixel(4, 12));
        Assert.Equal(new Rgba32(200, 200, 200), image.GetPixel(12, 2));
        Assert.Equal(new Rgba32(255, 255, 255), image.GetPixel(15, 15));
    }

    [Fact]
    public void FlatRgbBlocks_AreExact()
    {
        // Con la marca de Adobe, los tres componentes son R, G y B tal cual: sin convertir, un bloque plano es exacto.
        byte[] rgba = Pixels(16, 8, (x, _) => x < 8 ? (250, 20, 90) : (3, 128, 254));
        ImageData image = JpegReader.Decode(new JpegBuilder(16, 8, rgba) { Mode = JpegBuilder.Color.Rgb }.Encode());

        Assert.Equal(new Rgba32(250, 20, 90), image.GetPixel(2, 5));
        Assert.Equal(new Rgba32(3, 128, 254), image.GetPixel(13, 1));
    }

    [Fact]
    public void ComponentsNamedRGB_WithoutTheAdobeMark_AreRgb()
    {
        byte[] rgba = Pixels(8, 8, (_, _) => (250, 20, 90));
        byte[] file = new JpegBuilder(8, 8, rgba) { Mode = JpegBuilder.Color.Rgb, ComponentIds = ['R', 'G', 'B'] }.Encode();

        Assert.Equal(new Rgba32(250, 20, 90), JpegReader.Decode(RemoveSegment(file, 0xEE)).GetPixel(4, 4));
    }

    [Fact]
    public void FlatColorBlocks_InYCbCr_AreWithinRounding()
    {
        // De RGB a YCbCr y vuelta hay redondeos: uno o dos niveles.
        byte[] rgba = Pixels(16, 8, (x, _) => x < 8 ? (250, 20, 90) : (3, 128, 254));
        ImageData image = JpegReader.Decode(new JpegBuilder(16, 8, rgba).Encode());

        Assert.True(MaxDifference(image, rgba) <= 2, $"diferencia {MaxDifference(image, rgba)}");
    }

    [Fact]
    public void AGrayGradient_SurvivesTheRoundTrip()
    {
        byte[] rgba = Pixels(37, 23, (x, y) => ((x * 6) + (y * 3), 0, 0));
        ImageData image = JpegReader.Decode(new JpegBuilder(37, 23, rgba) { Mode = JpegBuilder.Color.Gray }.Encode());

        byte[] expected = Pixels(37, 23, (x, y) => ((x * 6) + (y * 3), (x * 6) + (y * 3), (x * 6) + (y * 3)));
        Assert.True(MaxDifference(image, expected) <= 1, $"diferencia {MaxDifference(image, expected)}");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(4, 1)]
    [InlineData(4, 2)]
    [InlineData(1, 4)]
    public void EverySubsampling_KeepsTheImage(int h, int v)
    {
        // El brillo con su muestreo y el color con 1 × 1: el color tiene h × v veces menos muestras. Con un color que
        // cambia despacio, ampliarlo de nuevo apenas se nota. Tamaño impar a propósito.
        byte[] rgba = Pixels(45, 37, (x, y) => (60 + x, 100 + y, 160 - x + y));
        ImageData image = JpegReader.Decode(new JpegBuilder(45, 37, rgba) { Sampling = [(h, v), (1, 1), (1, 1)] }.Encode());

        Assert.Equal(45, image.Width);
        Assert.Equal(37, image.Height);
        Assert.True(MaxDifference(image, rgba) <= 6, $"{h}x{v}: diferencia {MaxDifference(image, rgba)}");
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(9, 17)]
    [InlineData(33, 31)]
    public void OddSizes_AreRead(int width, int height)
    {
        byte[] rgba = Pixels(width, height, (x, y) => (90 + x, 90 + y, 90));
        ImageData image = JpegReader.Decode(new JpegBuilder(width, height, rgba) { Sampling = [(2, 2), (1, 1), (1, 1)] }.Encode());

        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
        Assert.True(MaxDifference(image, rgba) <= 4, $"diferencia {MaxDifference(image, rgba)}");
    }

    public static TheoryData<string> Variants() =>
    [
        "progresiva como libjpeg",
        "progresiva solo por bandas",
        "progresiva con refinamientos de 3 bits",
        "progresiva con reinicios",
        "pasadas separadas",
        "reinicio cada MCU",
        "reinicio cada 5",
        "tabla con todos los símbolos",
        "cuantización de 16 bits",
        "con la marca de Adobe",
        "con EXIF, comentario y relleno",
    ];

    [Theory]
    [MemberData(nameof(Variants))]
    public void EveryVariant_GivesTheSamePixelsAsTheSequentialFile(string variant)
    {
        // Mismas tablas de cuantización, mismos coeficientes: la imagen tiene que ser idéntica, píxel a píxel.
        byte[] rgba = Busy(40, 24);
        int[] luma = JpegBuilder.StandardQuantization(false, 75);
        int[] chroma = JpegBuilder.StandardQuantization(true, 75);
        (int, int)[] sampling = [(2, 2), (1, 1), (1, 1)];
        byte[] reference = new JpegBuilder(40, 24, rgba) { Sampling = sampling, LumaQuantization = luma, ChromaQuantization = chroma }.Encode();

        JpegBuilder builder = variant switch
        {
            "progresiva como libjpeg" => new(40, 24, rgba) { ProgressiveScans = JpegBuilder.LibjpegColorScript() },
            "progresiva solo por bandas" => new(40, 24, rgba) { ProgressiveScans = JpegBuilder.SpectralOnlyScript(3) },
            "progresiva con refinamientos de 3 bits" => new(40, 24, rgba) { ProgressiveScans = JpegBuilder.DeepRefinementScript(3) },
            "progresiva con reinicios" => new(40, 24, rgba) { ProgressiveScans = JpegBuilder.LibjpegColorScript(), RestartInterval = 2 },
            "pasadas separadas" => new(40, 24, rgba) { SeparateScans = true },
            "reinicio cada MCU" => new(40, 24, rgba) { RestartInterval = 1 },
            "reinicio cada 5" => new(40, 24, rgba) { RestartInterval = 5, SeparateScans = true },
            "tabla con todos los símbolos" => new(40, 24, rgba) { StandardTables = false },
            "cuantización de 16 bits" => new(40, 24, rgba) { SixteenBitQuantization = true },
            "con la marca de Adobe" => new(40, 24, rgba) { AdobeMarker = true },
            _ => new(40, 24, rgba)
            {
                ExtraSegments =
                [
                    JpegBuilder.Segment(0xE1, [.. "Exif"u8, 0, 0, 1, 2, 3, 0xFF, 0xD9]),
                    JpegBuilder.Segment(0xFE, [.. "comentario"u8]),
                    [0xFF, 0xFF, 0xFF],
                    JpegBuilder.Segment(0xE2, [.. "ICC_PROFILE"u8, 0, 1, 1]),
                ],
            },
        };

        builder = new JpegBuilder(40, 24, rgba)
        {
            Sampling = sampling,
            LumaQuantization = luma,
            ChromaQuantization = chroma,
            ProgressiveScans = builder.ProgressiveScans,
            RestartInterval = builder.RestartInterval,
            SeparateScans = builder.SeparateScans,
            StandardTables = builder.StandardTables,
            SixteenBitQuantization = builder.SixteenBitQuantization,
            AdobeMarker = builder.AdobeMarker,
            ExtraSegments = builder.ExtraSegments,
        };

        Assert.True(
            JpegReader.Decode(reference).Pixels.SequenceEqual(JpegReader.Decode(builder.Encode()).Pixels),
            $"{variant}: los píxeles no coinciden con los del archivo secuencial.");
    }

    [Fact]
    public void AGrayProgressiveFile_GivesTheSamePixelsAsTheSequentialOne()
    {
        byte[] rgba = Busy(29, 21, seed: 3);
        int[] luma = JpegBuilder.StandardQuantization(false, 90);
        byte[] sequential = new JpegBuilder(29, 21, rgba) { Mode = JpegBuilder.Color.Gray, LumaQuantization = luma }.Encode();
        byte[] progressive = new JpegBuilder(29, 21, rgba)
        {
            Mode = JpegBuilder.Color.Gray,
            LumaQuantization = luma,
            ProgressiveScans = JpegBuilder.DeepRefinementScript(1),
        }.Encode();

        Assert.True(JpegReader.Decode(sequential).Pixels.SequenceEqual(JpegReader.Decode(progressive).Pixels));
    }

    [Theory]
    [InlineData(25)]
    [InlineData(75)]
    [InlineData(100)]
    public void TheInverseTransform_IsWithinOneLevelOfTheExactOne(int quality)
    {
        byte[] rgba = Busy(40, 32, seed: quality);
        var builder = new JpegBuilder(40, 32, rgba) { Mode = JpegBuilder.Color.Gray, LumaQuantization = JpegBuilder.StandardQuantization(false, quality) };
        ImageData image = JpegReader.Decode(builder.Encode());
        byte[] exact = builder.ExactGraySamples();

        int max = 0;
        int differing = 0;
        long signed = 0;
        for (int i = 0; i < exact.Length; i++)
        {
            int difference = image.Pixels[i * 4] - exact[i];
            max = Math.Max(max, Math.Abs(difference));
            differing += difference != 0 ? 1 : 0;
            signed += difference;
        }

        // Como pide la norma IEEE 1180 a una IDCT entera: nunca más de un nivel, casi nunca distinta y sin desviarse
        // hacia un lado (un redondeo mal hecho la desviaría).
        double mean = (double)signed / exact.Length;
        double fraction = (double)differing / exact.Length;
        Assert.True(max <= 1, $"calidad {quality}: diferencia {max}");
        Assert.True(Math.Abs(mean) <= 0.015, $"calidad {quality}: desviación media {mean:0.0000}");
        Assert.True(fraction <= 0.02, $"calidad {quality}: {fraction:P2} de los píxeles distintos");
    }

    [Fact]
    public void EveryScan_StartsItsDcFromZero()
    {
        // Dos pasadas seguidas del mismo componente: la segunda no sigue sumando a partir de la primera.
        byte[] file = JpegBuilder.TinyGray(200);
        int scan = MarkerIndex(file, 0xDA);
        byte[] twice = [.. file[..^2], .. file[scan..^2], 0xFF, 0xD9];

        Assert.Equal(new Rgba32(200, 200, 200), JpegReader.Decode(twice).GetPixel(2, 2));
    }

    [Fact]
    public void ARestart_EndsARunOfEndsOfBand()
    {
        // Gris de 16 × 8, progresivo, con un reinicio en cada bloque. En la pasada AC, el primer bloque dice "fin de banda
        // para 2 bloques" (EOB1 con un 0), pero detrás llega la marca de reinicio: el segundo bloque lee sus propios datos
        // (un coeficiente de valor 31). Así lo hace libjpeg.
        byte[] file =
        [
            0xFF, 0xD8,
            .. JpegBuilder.QuantizationSegment(0, JpegBuilder.Ones()),
            .. JpegBuilder.FrameSegment(0xC2, 16, 8, [1], [(1, 1)], [0]),
            .. JpegBuilder.HuffmanSegment(0, 0, JpegBuilder.Generic(true)),
            .. JpegBuilder.HuffmanSegment(1, 0, JpegBuilder.Generic(false)),
            .. JpegBuilder.Segment(0xDD, [0, 1]),
            .. JpegBuilder.ScanSegment([1], [0x00], 0, 0, 0, 0), 0x0F, 0xFF, 0xD0, 0x0F,
            .. JpegBuilder.ScanSegment([1], [0x00], 1, 63, 0, 0), 0x10, 0x7F, 0xFF, 0xD0, 0x05, 0xF8, 0x07,
            0xFF, 0xD9,
        ];

        ImageData image = JpegReader.Decode(file);

        Assert.Equal(image.GetPixel(0, 0), image.GetPixel(7, 0));
        Assert.NotEqual(image.GetPixel(8, 0), image.GetPixel(15, 0));
    }

    [Fact]
    public void AQuantizationTableRedefinedBetweenProgressiveScans_DoesNotChangeIt()
    {
        byte[] rgba = Busy(16, 16, seed: 5);
        byte[] file = new JpegBuilder(16, 16, rgba)
        {
            Mode = JpegBuilder.Color.Gray,
            LumaQuantization = JpegBuilder.StandardQuantization(false, 60),
            ProgressiveScans = JpegBuilder.DeepRefinementScript(1),
        }.Encode();
        int secondScan = MarkerIndex(file, 0xDA, from: MarkerIndex(file, 0xDA) + 2);
        byte[] changed = [.. file[..secondScan], .. JpegBuilder.QuantizationSegment(0, [.. Enumerable.Repeat(9, 64)]), .. file[secondScan..]];

        Assert.True(JpegReader.Decode(file).Pixels.SequenceEqual(JpegReader.Decode(changed).Pixels));
    }

    [Fact]
    public void AQuantizationTableRedefinedAfterTheScan_DoesNotChangeIt()
    {
        // La que vale es la que había en la primera pasada del componente (como en libjpeg).
        byte[] file = JpegBuilder.TinyGray(200);
        byte[] twos = JpegBuilder.QuantizationSegment(0, [.. Enumerable.Repeat(2, 64)]);
        byte[] changed = [.. file[..^2], .. twos, 0xFF, 0xD9];

        Assert.Equal(new Rgba32(200, 200, 200), JpegReader.Decode(changed).GetPixel(3, 3));
    }

    [Fact]
    public void TrailingBytesAfterTheEnd_AreIgnored()
    {
        byte[] file = JpegBuilder.TinyGray(77);

        byte[] padded = [.. file, 0x12, 0x34, 0xFF, 0x00];
        ImageData image = JpegReader.Decode(padded);

        Assert.Equal(new Rgba32(77, 77, 77), image.GetPixel(0, 0));
    }

    [Fact]
    public void AGrayImageWithSamplingFactors_IsReadAsOneToOne()
    {
        // Con un solo componente, la norma dice que el muestreo no cuenta.
        byte[] rgba = Pixels(20, 12, (x, y) => (x * 10, 0, 0));
        byte[] file = new JpegBuilder(20, 12, rgba) { Mode = JpegBuilder.Color.Gray, Sampling = [(2, 2)] }.Encode();

        ImageData image = JpegReader.Decode(file);

        Assert.True(MaxDifference(image, Pixels(20, 12, (x, y) => (x * 10, x * 10, x * 10))) <= 1);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    public void HalvedColor_IsWidenedSmoothly(int h, int v)
    {
        // Mitad roja y mitad azul. El color tiene la mitad de muestras: al ampliarlo, el píxel junto al borde mezcla 3/4
        // de su muestra y 1/4 de la vecina (como libjpeg). Repetir la muestra daría un borde seco.
        bool vertical = h == 1;
        byte[] rgba = Pixels(16, 16, (x, y) => (vertical ? y : x) < 8 ? (220, 0, 0) : (0, 0, 220));
        ImageData image = JpegReader.Decode(new JpegBuilder(16, 16, rgba) { Sampling = [(h, v), (1, 1), (1, 1)] }.Encode());

        int Blue(int i) => vertical ? image.GetPixel(4, i).B : image.GetPixel(i, 4).B;

        Assert.True(Blue(6) < Blue(7) && Blue(7) < Blue(8) && Blue(8) < Blue(9), $"{Blue(6)} {Blue(7)} {Blue(8)} {Blue(9)}");

        if (h == 2 && v == 2)
        {
            // En 2 × 2 también se mezcla en vertical: arriba rojo y abajo azul.
            byte[] rows = Pixels(16, 16, (x, y) => y < 8 ? (220, 0, 0) : (0, 0, 220));
            ImageData stacked = JpegReader.Decode(new JpegBuilder(16, 16, rows) { Sampling = [(2, 2), (1, 1), (1, 1)] }.Encode());
            int[] blue = [.. Enumerable.Range(6, 4).Select(y => (int)stacked.GetPixel(4, y).B)];
            Assert.True(blue[0] < blue[1] && blue[1] < blue[2] && blue[2] < blue[3], string.Join(" ", blue));
        }
    }

    [Fact]
    public void TheLargestWidth_IsRead()
    {
        byte[] rgba = Pixels(ImageData.MaxSize, 8, (x, _) => (x % 256, 0, 0));
        ImageData image = JpegReader.Decode(new JpegBuilder(ImageData.MaxSize, 8, rgba) { Mode = JpegBuilder.Color.Gray }.Encode());

        Assert.Equal(ImageData.MaxSize, image.Width);
    }

    [Fact]
    public void HasSignature_LooksAtTheFirstThreeBytes()
    {
        Assert.True(JpegReader.HasSignature([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.False(JpegReader.HasSignature([0xFF, 0xD8]));
        Assert.False(JpegReader.HasSignature([0x89, 0x50, 0x4E, 0x47]));
    }

    [Fact]
    public void ImageFile_ReadsAJpeg_WhateverItsName()
    {
        string folder = Path.Combine(Path.GetTempPath(), "GVX.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "foto.png");
            File.WriteAllBytes(path, JpegBuilder.TinyGray(30));

            Assert.Equal(new Rgba32(30, 30, 30), ImageFile.Load(path).GetPixel(7, 7));
            Assert.Contains(".jpg", ImageFile.Extensions);
            Assert.Contains(".jpeg", ImageFile.Extensions);
            Assert.Contains(".png", ImageFile.Extensions);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0 }, "es una imagen GIF y solo se pueden leer imágenes PNG y JPEG")]
    [InlineData(new byte[] { 0x42, 0x4D, 0x36, 0, 0, 0 }, "es una imagen BMP")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "es una imagen WebP")]
    [InlineData(new byte[] { 0x68, 0x6F, 0x6C, 0x61 }, "no es una imagen PNG ni JPEG")]
    [InlineData(new byte[] { 0xFF, 0xD8 }, "solo contiene el principio de un JPEG")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E }, "solo contiene el principio de un PNG")]
    public void ImageFile_NamesWhatItCannotRead(byte[] file, string expected)
    {
        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Decode(file));

        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ImageFile_StillReadsPng()
    {
        var image = new ImageData(1, 1, [1, 2, 3, 255]);

        Assert.Equal(new Rgba32(1, 2, 3), ImageFile.Decode(PngWriter.Encode(image)).GetPixel(0, 0));
    }

    // Dónde está la marca (0xFF seguido de ese byte) a partir de una posición.
    internal static int MarkerIndex(byte[] file, byte marker, int from = 0)
    {
        for (int i = from; i + 1 < file.Length; i++)
        {
            if (file[i] == 0xFF && file[i + 1] == marker)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No está la marca 0xFF{marker:X2}.");
    }

    // Quita del archivo el primer segmento con esa marca.
    internal static byte[] RemoveSegment(byte[] file, byte marker)
    {
        for (int i = 2; i + 3 < file.Length; i++)
        {
            if (file[i] == 0xFF && file[i + 1] == marker)
            {
                int length = (file[i + 2] << 8) | file[i + 3];
                return [.. file[..i], .. file[(i + 2 + length)..]];
            }
        }

        throw new InvalidOperationException($"El archivo no tiene el segmento 0xFF{marker:X2}.");
    }
}
