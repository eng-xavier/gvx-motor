using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

/// <summary>Imágenes PNG válidas, en todas las variantes del formato: el lector tiene que dar los píxeles exactos.</summary>
public class PngReaderTests
{
    private static readonly (int Width, int Height)[] Sizes =
    [
        (1, 1), (1, 5), (5, 1), (2, 2), (3, 3), (4, 4), (5, 5), (7, 5), (8, 8), (9, 9), (13, 7), (16, 16), (17, 33), (33, 17),
    ];

    /// <summary>Las 15 combinaciones de tipo de color y bits por muestra que permite el formato.</summary>
    internal static readonly (int ColorType, int BitDepth)[] ValidFormats =
    [
        (PngTestImage.Grayscale, 1), (PngTestImage.Grayscale, 2), (PngTestImage.Grayscale, 4), (PngTestImage.Grayscale, 8),
        (PngTestImage.Grayscale, 16),
        (PngTestImage.Rgb, 8), (PngTestImage.Rgb, 16),
        (PngTestImage.Palette, 1), (PngTestImage.Palette, 2), (PngTestImage.Palette, 4), (PngTestImage.Palette, 8),
        (PngTestImage.GrayscaleAlpha, 8), (PngTestImage.GrayscaleAlpha, 16),
        (PngTestImage.Rgba, 8), (PngTestImage.Rgba, 16),
    ];

    /// <summary>Todas las combinaciones, con entrelazado y sin él.</summary>
    public static TheoryData<int, int, bool> Formats()
    {
        var data = new TheoryData<int, int, bool>();
        foreach (bool interlaced in new[] { false, true })
        {
            foreach ((int colorType, int bitDepth) in ValidFormats)
            {
                data.Add(colorType, bitDepth, interlaced);
            }
        }

        return data;
    }

    private static void AssertDecodes(PngTestImage image, byte[]? file = null)
    {
        ImageData decoded = PngReader.Decode(file ?? image.ToPng());

        Assert.True(image.Width == decoded.Width && image.Height == decoded.Height, $"Tamaño distinto ({image.Description}).");
        Assert.True(image.ExpectedRgba().AsSpan().SequenceEqual(decoded.Pixels), $"Píxeles distintos ({image.Description}).");
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void Decode_GivesTheExactPixels_WithEveryFilter(int colorType, int bitDepth, bool interlaced)
    {
        int seed = 1;
        foreach ((int width, int height) in Sizes)
        {
            // Los cinco filtros, cada uno en todas las filas, y después mezclados.
            for (int filter = 0; filter <= 5; filter++)
            {
                var image = new PngTestImage(width, height, colorType, bitDepth, interlaced, seed++);
                int chosen = filter;
                image.FilterOfRow = chosen == 5 ? row => (row * 3) % 5 : _ => chosen;

                AssertDecodes(image);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void Decode_ImageDataSplitInManyChunks(int colorType, int bitDepth, bool interlaced)
    {
        var image = new PngTestImage(13, 7, colorType, bitDepth, interlaced, seed: 77) { FilterOfRow = row => row % 5 };

        // Trozos de un byte: zlib tiene que recibirlos como si fueran un solo tramo.
        byte[] file = image.ToPng(imageDataChunks: 1000);

        Assert.True(file.Length > image.ToPng().Length + 100, "El archivo debería tener muchos bloques IDAT.");
        AssertDecodes(image, file);
    }

    [Fact]
    public void Decode_LargestAllowedWidthAndHeight()
    {
        var wide = new PngTestImage(ImageData.MaxSize, 1, PngTestImage.Grayscale, 1, interlaced: false, seed: 3);
        var tall = new PngTestImage(1, ImageData.MaxSize, PngTestImage.Rgba, 16, interlaced: true, seed: 4);

        AssertDecodes(wide);
        AssertDecodes(tall);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void Decode_GrayscaleBelow16Bits_SpreadsTheLevelsFromBlackToWhite(int bitDepth)
    {
        // Una fila con todos los niveles: el menor es negro, el mayor es blanco y los demás se reparten por igual.
        int levels = 1 << bitDepth;
        var image = new PngTestImage(levels, 1, PngTestImage.Grayscale, bitDepth, interlaced: false, seed: 1);
        for (int x = 0; x < levels; x++)
        {
            image.SetSample(x, 0, 0, x);
        }

        ImageData decoded = PngReader.Decode(image.ToPng());

        for (int x = 0; x < levels; x++)
        {
            byte expected = (byte)(x * 255 / (levels - 1));
            Assert.Equal(new Rgba32(expected, expected, expected), decoded.GetPixel(x, 0));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(128, 0)]   // 128 / 257 = 0,498: hacia abajo.
    [InlineData(129, 1)]   // 129 / 257 = 0,502: hacia arriba.
    [InlineData(255, 1)]
    [InlineData(256, 1)]
    [InlineData(257, 1)]
    [InlineData(32767, 127)]
    [InlineData(32768, 128)]
    [InlineData(65406, 254)]
    [InlineData(65407, 255)]
    [InlineData(65535, 255)]
    public void Decode_16Bits_RoundsToTheNearest8BitValue(int sample, int expected)
    {
        var image = new PngTestImage(1, 1, PngTestImage.GrayscaleAlpha, 16, interlaced: false, seed: 1);
        image.SetSample(0, 0, 0, sample);
        image.SetSample(0, 0, 1, 65535 - sample);

        Rgba32 pixel = PngReader.Decode(image.ToPng()).GetPixel(0, 0);

        Assert.Equal((byte)expected, pixel.R);
        Assert.Equal((byte)Math.Round((65535 - sample) / 257.0), pixel.A);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void Decode_GrayscaleWithTransparentLevel(int bitDepth)
    {
        foreach (bool interlaced in new[] { false, true })
        {
            var image = new PngTestImage(9, 6, PngTestImage.Grayscale, bitDepth, interlaced, seed: bitDepth);
            int key = image.Sample(4, 3, 0);
            image.Transparency = [(byte)(key >> 8), (byte)key];

            AssertDecodes(image);
            ImageData decoded = PngReader.Decode(image.ToPng());
            Assert.Equal(0, decoded.GetPixel(4, 3).A);
        }
    }

    [Fact]
    public void Decode_16BitTransparentLevel_ComparesAll16Bits()
    {
        // Dos niveles que al pasar a 8 bits dan el mismo gris: solo el que coincide entero es transparente.
        var image = new PngTestImage(2, 1, PngTestImage.Grayscale, 16, interlaced: false, seed: 1);
        image.SetSample(0, 0, 0, 0x1234);
        image.SetSample(1, 0, 0, 0x1235);
        image.Transparency = [0x12, 0x34];

        ImageData decoded = PngReader.Decode(image.ToPng());

        Assert.Equal(decoded.GetPixel(0, 0).R, decoded.GetPixel(1, 0).R);
        Assert.Equal(0, decoded.GetPixel(0, 0).A);
        Assert.Equal(255, decoded.GetPixel(1, 0).A);
    }

    [Fact]
    public void Decode_TransparentLevel_UsesOnlyTheBitsOfTheImage()
    {
        // Con 4 bits por muestra solo cuentan los 4 bits bajos del valor; los de más se ignoran.
        var image = new PngTestImage(2, 1, PngTestImage.Grayscale, 4, interlaced: false, seed: 1);
        image.SetSample(0, 0, 0, 0x5);
        image.SetSample(1, 0, 0, 0x6);
        image.Transparency = [0xAB, 0xF5];

        ImageData decoded = PngReader.Decode(image.ToPng());

        Assert.Equal(0, decoded.GetPixel(0, 0).A);
        Assert.Equal(255, decoded.GetPixel(1, 0).A);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    public void Decode_RgbWithTransparentColor(int bitDepth)
    {
        foreach (bool interlaced in new[] { false, true })
        {
            var image = new PngTestImage(7, 9, PngTestImage.Rgb, bitDepth, interlaced, seed: 40 + bitDepth);
            int red = image.Sample(2, 5, 0);
            int green = image.Sample(2, 5, 1);
            int blue = image.Sample(2, 5, 2);
            image.Transparency = [(byte)(red >> 8), (byte)red, (byte)(green >> 8), (byte)green, (byte)(blue >> 8), (byte)blue];

            // Otro píxel con el mismo rojo y el mismo verde, pero distinto azul: sigue opaco.
            image.SetSample(3, 5, 0, red);
            image.SetSample(3, 5, 1, green);
            image.SetSample(3, 5, 2, blue ^ 1);

            AssertDecodes(image);
            ImageData decoded = PngReader.Decode(image.ToPng());
            Assert.Equal(0, decoded.GetPixel(2, 5).A);
            Assert.Equal(255, decoded.GetPixel(3, 5).A);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void Decode_PaletteWithOpacityForItsFirstColors(int bitDepth)
    {
        foreach (bool interlaced in new[] { false, true })
        {
            var image = new PngTestImage(11, 6, PngTestImage.Palette, bitDepth, interlaced, seed: 60 + bitDepth);

            // Opacidad solo para la primera mitad de la paleta: el resto es opaco.
            image.Transparency = new byte[Math.Max(1, (1 << bitDepth) / 2)];
            new Random(5).NextBytes(image.Transparency);

            AssertDecodes(image);
        }
    }

    [Fact]
    public void Decode_PaletteWithEmptyTransparency_IsOpaque()
    {
        var image = new PngTestImage(4, 4, PngTestImage.Palette, 2, interlaced: false, seed: 9) { Transparency = [] };

        AssertDecodes(image);
    }

    [Fact]
    public void Decode_PaletteShorterThanTheBitsAllow_WhenNoPixelUsesTheMissingColors()
    {
        var image = new PngTestImage(3, 1, PngTestImage.Palette, 8, interlaced: false, seed: 1);
        image.PaletteColors = [10, 20, 30, 40, 50, 60];
        image.SetSample(0, 0, 0, 0);
        image.SetSample(1, 0, 0, 1);
        image.SetSample(2, 0, 0, 0);

        ImageData decoded = PngReader.Decode(image.ToPng());

        Assert.Equal(new Rgba32(10, 20, 30), decoded.GetPixel(0, 0));
        Assert.Equal(new Rgba32(40, 50, 60), decoded.GetPixel(1, 0));
        Assert.Equal(new Rgba32(10, 20, 30), decoded.GetPixel(2, 0));
    }

    [Fact]
    public void Decode_PaletteLongerThanTheBitsAllow_IgnoresTheExtraColors()
    {
        // 1 bit por píxel solo puede nombrar 2 colores; una paleta de 5 es un exceso inofensivo que hay en archivos reales.
        var image = new PngTestImage(2, 1, PngTestImage.Palette, 1, interlaced: false, seed: 1);
        image.PaletteColors = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];
        image.SetSample(0, 0, 0, 0);
        image.SetSample(1, 0, 0, 1);

        ImageData decoded = PngReader.Decode(image.ToPng());

        Assert.Equal(new Rgba32(1, 2, 3), decoded.GetPixel(0, 0));
        Assert.Equal(new Rgba32(4, 5, 6), decoded.GetPixel(1, 0));
    }

    [Fact]
    public void Decode_IgnoresExtraInformationChunks()
    {
        var image = new PngTestImage(5, 4, PngTestImage.Rgb, 8, interlaced: false, seed: 12);
        byte[] plain = image.ToPng();
        byte[] header = plain[8..33];
        byte[] rest = plain[33..^12];

        // Gamma, texto y fecha antes de los datos; texto y un bloque privado después.
        byte[] file = PngBuilder.File(
            header,
            PngBuilder.Chunk("gAMA", 0, 0, 0xB1, 0x8F),
            PngBuilder.Chunk("tEXt", "Software\0GVX"u8.ToArray()),
            PngBuilder.Chunk("tIME", 7, 0xEA, 11, 14, 10, 30, 0),
            rest,
            PngBuilder.Chunk("tEXt", "Comment\0hola"u8.ToArray()),
            PngBuilder.Chunk("prVt", 1, 2, 3),
            PngBuilder.End());

        AssertDecodes(image, file);
    }

    [Theory]
    [InlineData(PngTestImage.Grayscale, 8)]
    [InlineData(PngTestImage.GrayscaleAlpha, 8)]
    [InlineData(PngTestImage.Rgb, 8)]
    [InlineData(PngTestImage.Rgba, 16)]
    public void Decode_IgnoresAPaletteInImagesThatDoNotUseIt(int colorType, int bitDepth)
    {
        // En color es una sugerencia para pantallas de pocos colores; en gris no debería estar. En ningún caso decide
        // un píxel, así que ni siquiera se mira su contenido (aquí, 4 bytes: no son colores de 3).
        var image = new PngTestImage(4, 3, colorType, bitDepth, interlaced: false, seed: 21);
        byte[] plain = image.ToPng();
        byte[] file = PngBuilder.File(plain[8..33], PngBuilder.Chunk("PLTE", 1, 2, 3, 4), plain[33..]);

        AssertDecodes(image, file);
    }

    [Theory]
    [InlineData(PngTestImage.GrayscaleAlpha)]
    [InlineData(PngTestImage.Rgba)]
    public void Decode_IgnoresTransparencyChunkInImagesWithTheirOwnAlpha(int colorType)
    {
        var image = new PngTestImage(4, 3, colorType, 8, interlaced: false, seed: 22);
        byte[] plain = image.ToPng();
        byte[] file = PngBuilder.File(plain[8..33], PngBuilder.Chunk("tRNS", 0, 1, 0, 2, 0, 3, 9), plain[33..]);

        AssertDecodes(image, file);
    }

    [Fact]
    public void Decode_IgnoresBytesAfterTheEnd()
    {
        // Pasa con capturas recortadas y guardadas encima de otra más grande: el final viejo se queda detrás.
        var image = new PngTestImage(6, 6, PngTestImage.Rgba, 8, interlaced: false, seed: 30);
        byte[] file = PngBuilder.Join(image.ToPng(), [0xDE, 0xAD, 0xBE, 0xEF, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52]);

        AssertDecodes(image, file);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(300)]
    [InlineData(20000)]
    public void Decode_IgnoresBytesAfterTheEndOfTheCompressedData(int extraBytes)
    {
        // Los datos comprimidos dicen ellos mismos dónde terminan. Hay programas que dejan relleno detrás, dentro del
        // bloque IDAT o en otro bloque: no son datos de la imagen.
        var image = new PngTestImage(9, 7, PngTestImage.Rgb, 8, interlaced: false, seed: 33) { FilterOfRow = row => row % 5 };
        byte[] header = image.ToPng()[8..33];
        byte[] compressed = PngBuilder.Compress(image.Scanlines());
        var padding = new byte[extraBytes];
        new Random(extraBytes).NextBytes(padding);

        byte[] sameChunk = PngBuilder.File(header, PngBuilder.Chunk("IDAT", PngBuilder.Join(compressed, padding)), PngBuilder.End());
        byte[] anotherChunk = PngBuilder.File(header, PngBuilder.Chunk("IDAT", compressed), PngBuilder.Chunk("IDAT", padding), PngBuilder.End());

        AssertDecodes(image, sameChunk);
        AssertDecodes(image, anotherChunk);
    }

    [Fact]
    public void Decode_TheInternalChecksumCanBeSplitBetweenChunks()
    {
        var image = new PngTestImage(9, 7, PngTestImage.GrayscaleAlpha, 16, interlaced: true, seed: 34);
        byte[] header = image.ToPng()[8..33];
        byte[] compressed = PngBuilder.Compress(image.Scanlines());

        for (int split = 1; split <= 4; split++)
        {
            byte[] file = PngBuilder.File(
                header,
                PngBuilder.Chunk("IDAT", compressed[..^split]),
                PngBuilder.Chunk("IDAT"),
                PngBuilder.Chunk("IDAT", compressed[^split..]),
                PngBuilder.End());

            AssertDecodes(image, file);
        }
    }

    [Fact]
    public void Decode_AcceptsEmptyImageDataChunksBetweenTheOthers()
    {
        var image = new PngTestImage(6, 6, PngTestImage.Rgb, 8, interlaced: true, seed: 31);
        byte[] plain = image.ToPng(imageDataChunks: 2);
        byte[] header = plain[8..33];
        byte[] rest = plain[33..];
        byte[] file = PngBuilder.File(header, PngBuilder.Chunk("IDAT"), rest[..^12], PngBuilder.Chunk("IDAT"), PngBuilder.End());

        AssertDecodes(image, file);
    }

    [Fact]
    public void Decode_ReadsFromAnyPositionOfALargerBuffer()
    {
        var image = new PngTestImage(5, 5, PngTestImage.Rgb, 8, interlaced: false, seed: 32);
        byte[] file = image.ToPng();
        byte[] padded = PngBuilder.Join(new byte[100], file, new byte[100]);

        ImageData decoded = PngReader.Decode(padded.AsMemory(100, file.Length));

        Assert.True(image.ExpectedRgba().AsSpan().SequenceEqual(decoded.Pixels));
    }

    [Fact]
    public void HasSignature_OnlyLooksAtTheFirstEightBytes()
    {
        Assert.True(PngReader.HasSignature(PngBuilder.Signature));
        Assert.True(PngReader.HasSignature(PngBuilder.Join(PngBuilder.Signature, [1, 2, 3])));
        Assert.False(PngReader.HasSignature(PngBuilder.Signature[..7]));
        Assert.False(PngReader.HasSignature([]));
        Assert.False(PngReader.HasSignature([0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0]));
    }
}
