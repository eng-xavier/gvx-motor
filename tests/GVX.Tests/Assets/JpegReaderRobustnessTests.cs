using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

/// <summary>
/// Miles de JPEG estropeados de todas las maneras. La regla que se comprueba es la del PNG: el lector devuelve una imagen o
/// lanza <see cref="ImageFileException"/>, nunca otro error. A diferencia del PNG, un JPEG no tiene sumas de
/// comprobación: un bit cambiado en los datos puede dar otra imagen válida, así que solo los cortes tienen que rechazarse.
/// Las semillas son fijas: siempre son los mismos casos.
/// </summary>
public class JpegReaderRobustnessTests
{
    /// <summary>Una muestra de cada variante, pequeña: secuencial, progresiva, con reinicios, en gris y en RGB.</summary>
    private static List<(string Name, byte[] File)> Samples()
    {
        byte[] busy = JpegReaderTests.Busy(19, 13, seed: 11);
        int[] luma = JpegBuilder.StandardQuantization(false, 80);
        int[] chroma = JpegBuilder.StandardQuantization(true, 80);
        return
        [
            ("secuencial 4:2:0 con reinicios", new JpegBuilder(19, 13, busy) { Sampling = [(2, 2), (1, 1), (1, 1)], LumaQuantization = luma, ChromaQuantization = chroma, RestartInterval = 1 }.Encode()),
            ("progresiva", new JpegBuilder(19, 13, busy) { LumaQuantization = luma, ChromaQuantization = chroma, ProgressiveScans = JpegBuilder.LibjpegColorScript() }.Encode()),
            ("progresiva con reinicios", new JpegBuilder(19, 13, busy) { Sampling = [(2, 1), (1, 1), (1, 1)], LumaQuantization = luma, ChromaQuantization = chroma, ProgressiveScans = JpegBuilder.DeepRefinementScript(3), RestartInterval = 2 }.Encode()),
            ("gris", new JpegBuilder(19, 13, busy) { Mode = JpegBuilder.Color.Gray, LumaQuantization = luma }.Encode()),
            ("RGB por pasadas", new JpegBuilder(19, 13, busy) { Mode = JpegBuilder.Color.Rgb, SeparateScans = true }.Encode()),
        ];
    }

    // Lo único que puede pasar al leer: una imagen o el error del lector. Cualquier otra excepción hace fallar la prueba.
    private static ImageData? DecodeOrReject(byte[] file, string description)
    {
        try
        {
            ImageData image = JpegReader.Decode(file);
            Assert.True(ImageData.IsValidSize(image.Width, image.Height), description);
            Assert.Equal(image.Width * image.Height * ImageData.BytesPerPixel, image.Pixels.Length);
            return image;
        }
        catch (ImageFileException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Assert.Fail($"{description}: el lector lanzó {ex.GetType().Name} ({ex.Message}).");
            return null;
        }
    }

    [Fact]
    public void EveryTruncatedFile_IsRejected()
    {
        foreach ((string name, byte[] file) in Samples())
        {
            Assert.NotNull(DecodeOrReject(file, name));

            // Cortado en cualquier punto, falta al menos la marca de final.
            for (int length = 0; length < file.Length; length++)
            {
                Assert.True(
                    DecodeOrReject(file[..length], name) is null,
                    $"{name}: se leyó un archivo cortado en el byte {length} de {file.Length}.");
            }
        }
    }

    [Fact]
    public void EverySingleBitFlip_NeverBreaksTheReader()
    {
        foreach ((string name, byte[] file) in Samples())
        {
            for (int bit = 0; bit < file.Length * 8; bit++)
            {
                file[bit / 8] ^= (byte)(1 << (bit % 8));
                DecodeOrReject(file, $"{name}, bit {bit}");
                file[bit / 8] ^= (byte)(1 << (bit % 8));
            }
        }
    }

    [Fact]
    public void RandomDamage_NeverBreaksTheReader()
    {
        var random = new Random(20261127);
        int read = 0;
        int rejected = 0;
        foreach ((string name, byte[] original) in Samples())
        {
            for (int round = 0; round < 600; round++)
            {
                byte[] file = (byte[])original.Clone();
                int changes = random.Next(1, 6);
                for (int i = 0; i < changes; i++)
                {
                    int position = random.Next(2, file.Length);
                    file[position] = random.Next(4) switch
                    {
                        0 => (byte)random.Next(256),
                        1 => 0xFF,
                        2 => 0x00,
                        _ => (byte)(file[position] ^ (1 << random.Next(8))),
                    };
                }

                if (DecodeOrReject(file, $"{name}, ronda {round}") is null)
                {
                    rejected++;
                }
                else
                {
                    read++;
                }
            }
        }

        // Las dos cosas pasan: hay daños que se notan y daños que solo cambian píxeles.
        Assert.True(read > 0 && rejected > 0, $"leídos {read}, rechazados {rejected}");
    }

    [Fact]
    public void ExtremeNumbersInTheHeaders_NeverBreakTheReader()
    {
        // Cada byte de las cabeceras (lo que va antes de los datos de cada pasada) cambiado por valores límite.
        byte[][] extremes = [[0x00], [0x01], [0x7F], [0x80], [0xFE], [0xFF]];
        foreach ((string name, byte[] original) in Samples())
        {
            int headerEnd = MarkerIndex(original, 0xDA) + 12;
            for (int position = 2; position < Math.Min(headerEnd, original.Length); position++)
            {
                foreach (byte[] value in extremes)
                {
                    byte[] file = (byte[])original.Clone();
                    file[position] = value[0];
                    DecodeOrReject(file, $"{name}, byte {position} = {value[0]}");
                }
            }
        }
    }

    [Fact]
    public void ATinyFileThatClaimsTheLargestSize_IsRejectedAtOnce()
    {
        // 4096 × 4096 en un archivo de pocos bytes: se rechaza antes de reservar los coeficientes.
        byte[] file = JpegBuilder.TinyGray();
        int sof = MarkerIndex(file, 0xC0) + 1;
        file[sof + 4] = 0x10;
        file[sof + 5] = 0x00;
        file[sof + 6] = 0x10;
        file[sof + 7] = 0x00;
        long before = GC.GetAllocatedBytesForCurrentThread();

        string message = Assert.Throws<ImageFileException>(() => JpegReader.Decode(file)).Message;

        Assert.Contains("no tiene datos para tantos", message, StringComparison.Ordinal);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1024 * 1024);
    }

    // Dónde está la marca (0xFF seguido de ese byte); en las tablas Huffman también aparecen esos bytes sueltos.
    private static int MarkerIndex(byte[] file, byte marker)
    {
        for (int i = 0; i + 1 < file.Length; i++)
        {
            if (file[i] == 0xFF && file[i + 1] == marker)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No está la marca 0xFF{marker:X2}.");
    }
}
