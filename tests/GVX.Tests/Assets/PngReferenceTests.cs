using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

/// <summary>
/// El lector frente a archivos PNG que no ha construido el motor: los escribieron dos codificadores de Windows (WIC y
/// GDI+) con el guion <c>Fixtures/generar-png-de-referencia.ps1</c>. Cada muestra sale de una fórmula que aquí se repite.
/// Si el lector y las demás pruebas entendieran mal el formato de la misma manera, estas lo delatarían.
/// </summary>
public class PngReferenceTests
{
    private const int Width = 13;
    private const int Height = 11;

    /// <summary>Nombre del archivo y la variante del formato que debe ser: tipo de color, bits por muestra y entrelazado.</summary>
    public static TheoryData<string, int, int, bool> Files()
    {
        var data = new TheoryData<string, int, int, bool>();
        (string Name, int ColorType, int BitDepth)[] wic =
        [
            ("gray1", 0, 1), ("gray2", 0, 2), ("gray4", 0, 4), ("gray8", 0, 8), ("gray16", 0, 16),
            ("pal1", 3, 1), ("pal2", 3, 2), ("pal4", 3, 4), ("pal8", 3, 8),
            ("rgb8", 2, 8), ("rgb16", 2, 16), ("rgba8", 6, 8), ("rgba16", 6, 16),
        ];

        foreach ((string name, int colorType, int bitDepth) in wic)
        {
            data.Add($"wic-{name}", colorType, bitDepth, false);
            data.Add($"wic-{name}-i", colorType, bitDepth, true);
        }

        data.Add("gdi-rgba8", 6, 8, false);
        data.Add("gdi-rgb8", 2, 8, false);
        data.Add("gdi-pal8", 3, 8, false);
        data.Add("gdi-pal4", 3, 4, false);
        data.Add("gdi-pal1", 3, 1, false);
        return data;
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Decode_FileWrittenByWindows_GivesThePixelsOfTheFormula(string name, int colorType, int bitDepth, bool interlaced)
    {
        byte[] file = Load(name);

        // Primero, que el archivo es la variante que dice su nombre: así se sabe qué se está probando de verdad.
        Assert.Equal(bitDepth, file[24]);
        Assert.Equal(colorType, file[25]);
        Assert.Equal(interlaced ? 1 : 0, file[28]);

        ImageData image = PngReader.Decode(file);

        Assert.Equal(Width, image.Width);
        Assert.Equal(Height, image.Height);
        bool paletteWithAlpha = name.StartsWith("wic", StringComparison.Ordinal);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Rgba32 expected = Expected(colorType, bitDepth, x, y, paletteWithAlpha);
                Rgba32 actual = image.GetPixel(x, y);
                Assert.True(expected == actual, $"{name}, píxel ({x}, {y}): se esperaba {expected} y se leyó {actual}.");
            }
        }
    }

    [Fact]
    public void TheReferenceFiles_AreTheOnesListed()
    {
        string[] embedded = typeof(PngReferenceTests).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Png/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToArray();
        string[] listed = Files().Select(row => $"Png/{row.Data.Item1}.png").Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(listed, embedded);
    }

    private static byte[] Load(string name)
    {
        using Stream stream = typeof(PngReferenceTests).Assembly.GetManifestResourceStream($"Png/{name}.png")
            ?? throw new InvalidOperationException($"Falta el archivo de referencia {name}.png.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    // La fórmula del guion: el valor de la muestra del canal c del píxel (x, y), de 0 a levels - 1.
    private static int Sample(int x, int y, int c, int levels) =>
        ((((x * 31) + (y * 17) + (c * 101) + (((x * y) % 7) * 57)) * 7919) + 11) % levels;

    private static Rgba32 Expected(int colorType, int bitDepth, int x, int y, bool paletteWithAlpha)
    {
        int levels = 1 << bitDepth;
        switch (colorType)
        {
            case 0:
            {
                byte gray = Scale(Sample(x, y, 0, levels), levels);
                return new Rgba32(gray, gray, gray);
            }

            case 3:
            {
                int index = Sample(x, y, 0, levels);
                byte alpha = paletteWithAlpha && index % 3 == 0 ? (byte)(((index * 29) + 7) % 256) : byte.MaxValue;
                return new Rgba32((byte)(((index * 37) + 10) % 256), (byte)(((index * 91) + 20) % 256), (byte)(((index * 53) + 30) % 256), alpha);
            }

            case 2:
                return new Rgba32(
                    Scale(Sample(x, y, 0, levels), levels),
                    Scale(Sample(x, y, 1, levels), levels),
                    Scale(Sample(x, y, 2, levels), levels));

            default:
                return new Rgba32(
                    Scale(Sample(x, y, 0, levels), levels),
                    Scale(Sample(x, y, 1, levels), levels),
                    Scale(Sample(x, y, 2, levels), levels),
                    Scale(Sample(x, y, 3, levels), levels));
        }
    }

    // De los niveles del archivo a los 256 de un byte, conservando la proporción.
    private static byte Scale(int sample, int levels) =>
        (byte)Math.Round(sample * 255.0 / (levels - 1), MidpointRounding.AwayFromZero);
}
