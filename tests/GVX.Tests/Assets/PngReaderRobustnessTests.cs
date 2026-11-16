using System.Buffers.Binary;
using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

/// <summary>
/// Miles de archivos estropeados de todas las maneras. La regla que se comprueba es una sola: el lector devuelve una
/// imagen o lanza <see cref="ImageFileException"/>. Nunca otro error (salirse de un arreglo, quedarse sin memoria...),
/// porque eso sería un fallo del programa provocado por un archivo. Las semillas son fijas: siempre son los mismos casos.
/// </summary>
public class PngReaderRobustnessTests
{
    /// <summary>Una imagen de cada variante del formato, pequeña y con todos los filtros.</summary>
    private static List<PngTestImage> Samples()
    {
        var samples = new List<PngTestImage>();
        int seed = 500;
        foreach (bool interlaced in new[] { false, true })
        {
            foreach ((int colorType, int bitDepth) in PngReaderTests.ValidFormats)
            {
                var image = new PngTestImage(11, 9, colorType, bitDepth, interlaced, seed++) { FilterOfRow = row => row % 5 };
                if (colorType == PngTestImage.Palette)
                {
                    image.Transparency = [0, 128];
                }

                samples.Add(image);
            }
        }

        return samples;
    }

    // Lo único que puede pasar al leer: una imagen o el error del lector. Cualquier otra excepción hace fallar la prueba.
    private static ImageData? DecodeOrReject(byte[] file, string description)
    {
        try
        {
            ImageData image = PngReader.Decode(file);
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
        foreach (PngTestImage sample in Samples())
        {
            byte[] file = sample.ToPng();
            Assert.NotNull(DecodeOrReject(file, sample.Description));

            // Cortado en cualquier punto, falta al menos parte del bloque final.
            for (int length = 0; length < file.Length; length++)
            {
                Assert.True(
                    DecodeOrReject(file[..length], sample.Description) is null,
                    $"{sample.Description}: se leyó un archivo cortado en el byte {length} de {file.Length}.");
            }
        }
    }

    [Fact]
    public void EverySingleBitFlip_IsRejected()
    {
        // El CRC-32 de cada bloque detecta cualquier cambio de un solo bit; los bits de las longitudes y de la firma
        // rompen la estructura. No queda ningún bit que se pueda cambiar sin que se note.
        foreach (PngTestImage sample in Samples())
        {
            byte[] file = sample.ToPng();
            for (int bit = 0; bit < file.Length * 8; bit++)
            {
                file[bit / 8] ^= (byte)(1 << (bit % 8));

                Assert.True(
                    DecodeOrReject(file, sample.Description) is null,
                    $"{sample.Description}: se leyó el archivo con el bit {bit} cambiado.");

                file[bit / 8] ^= (byte)(1 << (bit % 8));
            }
        }
    }

    [Fact]
    public void RandomDamageWithValidChecksums_NeverBreaksTheReader()
    {
        // Con las sumas de comprobación recalculadas, el daño llega hasta dentro: cabecera, paleta y datos comprimidos.
        var random = new Random(20261114);
        int read = 0;
        int rejected = 0;

        foreach (PngTestImage sample in Samples())
        {
            byte[] original = sample.ToPng();
            for (int round = 0; round < 400; round++)
            {
                byte[] file = (byte[])original.Clone();
                int changes = random.Next(1, 4);
                for (int i = 0; i < changes; i++)
                {
                    // Sin tocar la firma ni las longitudes: así los bloques siguen en su sitio y el daño es de contenido.
                    int position = random.Next(8, file.Length);
                    file[position] = random.Next(3) == 0 ? (byte)random.Next(256) : (byte)(file[position] ^ (1 << random.Next(8)));
                }

                RestoreChunkLengths(file, original);
                PngBuilder.FixChecksums(file);

                if (DecodeOrReject(file, $"{sample.Description}, ronda {round}") is null)
                {
                    rejected++;
                }
                else
                {
                    read++;
                }
            }
        }

        // La prueba solo vale si de verdad pasan las dos cosas.
        Assert.True(read > 100, $"Solo se leyeron {read} archivos.");
        Assert.True(rejected > 100, $"Solo se rechazaron {rejected} archivos.");
    }

    [Fact]
    public void RandomDamageInsideTheCompressedData_NeverBreaksTheReader()
    {
        // El daño se hace antes de comprimir: filtros que no existen, filas de más o de menos, números de color fuera
        // de la paleta. zlib lo descomprime sin queja y es el lector quien tiene que darse cuenta.
        var random = new Random(77001);
        int read = 0;
        int rejected = 0;

        foreach (PngTestImage sample in Samples())
        {
            byte[] header = sample.ToPng()[8..33];
            byte[] palette = sample.PaletteColors is null ? [] : PngBuilder.Chunk("PLTE", sample.PaletteColors[..6]);
            byte[] scanlines = sample.Scanlines();

            for (int round = 0; round < 300; round++)
            {
                byte[] damaged = random.Next(4) switch
                {
                    0 => scanlines[..random.Next(scanlines.Length)],
                    1 => PngBuilder.Join(scanlines, new byte[random.Next(1, 50)]),
                    _ => (byte[])scanlines.Clone(),
                };

                for (int i = random.Next(4); i > 0 && damaged.Length > 0; i--)
                {
                    damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
                }

                byte[] file = PngBuilder.File(header, palette, PngBuilder.ImageData(damaged), PngBuilder.End());
                if (DecodeOrReject(file, $"{sample.Description}, ronda {round}") is null)
                {
                    rejected++;
                }
                else
                {
                    read++;
                }
            }
        }

        Assert.True(read > 100, $"Solo se leyeron {read} archivos.");
        Assert.True(rejected > 100, $"Solo se rechazaron {rejected} archivos.");
    }

    [Fact]
    public void RandomHeadersAndRandomData_NeverBreakTheReader()
    {
        var random = new Random(4242);
        uint[] sizes = [0, 1, 2, 3, 7, 8, 9, 31, 64, 4096, 4097, 65536, 0x7FFFFFFF, 0x80000000, 0xFFFFFFFF];
        int[] depths = [0, 1, 2, 3, 4, 8, 16, 17, 255];

        for (int round = 0; round < 20000; round++)
        {
            byte[] header = PngBuilder.Header(
                random.Next(4) == 0 ? sizes[random.Next(sizes.Length)] : (uint)random.Next(1, 20),
                random.Next(4) == 0 ? sizes[random.Next(sizes.Length)] : (uint)random.Next(1, 20),
                depths[random.Next(depths.Length)],
                random.Next(8),
                random.Next(3),
                random.Next(10) == 0 ? 1 : 0,
                random.Next(10) == 0 ? 1 : 0);

            var chunks = new List<byte[]> { header };
            if (random.Next(2) == 0)
            {
                chunks.Add(PngBuilder.Chunk("PLTE", RandomBytes(random, random.Next(0, 40))));
            }

            if (random.Next(3) == 0)
            {
                chunks.Add(PngBuilder.Chunk("tRNS", RandomBytes(random, random.Next(0, 9))));
            }

            // Datos al azar con filtros casi siempre válidos, para que lleguen lejos.
            byte[] scanlines = RandomBytes(random, random.Next(0, 2000));
            for (int i = 0; i < scanlines.Length; i += random.Next(1, 40))
            {
                scanlines[i] = (byte)random.Next(5);
            }

            chunks.Add(random.Next(20) == 0 ? PngBuilder.Chunk("IDAT", scanlines) : PngBuilder.ImageData(scanlines));
            chunks.Add(PngBuilder.End());

            DecodeOrReject(PngBuilder.File([.. chunks]), $"ronda {round}");
        }
    }

    [Fact]
    public void RandomBytesAfterTheSignature_NeverBreakTheReader()
    {
        var random = new Random(99);
        for (int round = 0; round < 20000; round++)
        {
            byte[] file = PngBuilder.Join(PngBuilder.Signature, RandomBytes(random, random.Next(0, 200)));

            // A veces, con un nombre de bloque de verdad al principio, para pasar de la primera comprobación.
            if (file.Length >= 16 && random.Next(2) == 0)
            {
                BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(8), (uint)random.Next(0, 40));
                "IHDR"u8.CopyTo(file.AsSpan(12));
                PngBuilder.FixChecksums(file);
            }

            DecodeOrReject(file, $"ronda {round}");
        }
    }

    private static byte[] RandomBytes(Random random, int length)
    {
        var bytes = new byte[length];
        random.NextBytes(bytes);
        return bytes;
    }

    // Devuelve a su valor original los 4 bytes de longitud de cada bloque, por si el daño al azar cayó en ellos.
    private static void RestoreChunkLengths(byte[] file, byte[] original)
    {
        int position = PngBuilder.Signature.Length;
        while (position + 12 <= original.Length)
        {
            original.AsSpan(position, 4).CopyTo(file.AsSpan(position));
            position += 12 + (int)BinaryPrimitives.ReadUInt32BigEndian(original.AsSpan(position));
        }
    }
}
