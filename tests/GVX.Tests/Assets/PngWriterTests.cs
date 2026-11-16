using System.Buffers.Binary;
using System.Text;
using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

public class PngWriterTests
{
    private static ImageData RandomImage(int width, int height, int seed)
    {
        var pixels = new byte[width * height * ImageData.BytesPerPixel];
        new Random(seed).NextBytes(pixels);
        return new ImageData(width, height, pixels);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 9)]
    [InlineData(9, 1)]
    [InlineData(64, 48)]
    [InlineData(257, 3)]
    public void Encode_ThenDecode_GivesBackEveryPixel(int width, int height)
    {
        ImageData image = RandomImage(width, height, seed: width + height);

        ImageData decoded = PngReader.Decode(PngWriter.Encode(image));

        Assert.Equal(width, decoded.Width);
        Assert.Equal(height, decoded.Height);
        Assert.True(image.Pixels.SequenceEqual(decoded.Pixels));
    }

    [Fact]
    public void Encode_WritesTheStructureOfTheFormat()
    {
        byte[] file = PngWriter.Encode(RandomImage(5, 3, seed: 1));

        // Firma, cabecera de 13 bytes y, al final, el bloque IEND, que es siempre igual byte a byte en todo PNG.
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, file[..8]);
        Assert.Equal(13u, BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(8)));
        Assert.Equal("IHDR", Encoding.ASCII.GetString(file, 12, 4));
        Assert.Equal(5u, BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(16)));
        Assert.Equal(3u, BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(20)));
        Assert.Equal(new byte[] { 8, 6, 0, 0, 0 }, file[24..29]);
        Assert.Equal("IDAT", Encoding.ASCII.GetString(file, 37, 4));
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }, file[^12..]);
    }

    [Fact]
    public void Encode_ChecksumsMatchAnIndependentCalculation()
    {
        byte[] file = PngWriter.Encode(RandomImage(20, 20, seed: 2));

        int position = 8;
        int chunks = 0;
        while (position < file.Length)
        {
            int length = (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position));
            uint stored = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position + 8 + length));
            Assert.Equal(PngBuilder.Crc(file.AsSpan(position + 4, 4 + length)), stored);
            position += 12 + length;
            chunks++;
        }

        Assert.Equal(file.Length, position);
        Assert.Equal(3, chunks);
    }

    [Fact]
    public void Encode_IsDeterministic()
    {
        ImageData image = RandomImage(30, 20, seed: 3);

        Assert.Equal(PngWriter.Encode(image), PngWriter.Encode(image));
    }

    [Fact]
    public void Encode_LargestImage_RoundTrips()
    {
        // 4096 × 4096: 64 MB de píxeles. Un degradado, para que la compresión tenga trabajo sin tardar.
        var pixels = new byte[ImageData.MaxSize * ImageData.MaxSize * ImageData.BytesPerPixel];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (byte)((i >> 4) ^ (i >> 14));
        }

        var image = new ImageData(ImageData.MaxSize, ImageData.MaxSize, pixels);

        ImageData decoded = PngReader.Decode(PngWriter.Encode(image));

        Assert.True(image.Pixels.SequenceEqual(decoded.Pixels));
    }

    [Fact]
    public void Encode_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => PngWriter.Encode(null!));
    }
}

public class Adler32Tests
{
    [Fact]
    public void Compute_GivesTheKnownValueOfAKnownText()
    {
        // El ejemplo que acompaña a todas las descripciones del Adler-32.
        Assert.Equal(0x11E60398u, Adler32.Compute("Wikipedia"u8));
    }

    [Fact]
    public void Compute_OfNothing_IsOne()
    {
        Assert.Equal(1u, Adler32.Compute([]));
        Assert.Equal(1u, Adler32.Initial);
    }

    [Fact]
    public void Update_InParts_IsTheSameAsInOne()
    {
        var data = new byte[20000];
        new Random(4).NextBytes(data);
        uint whole = Adler32.Compute(data);

        foreach (int split in new[] { 0, 1, 5551, 5552, 5553, 11104, 19999, 20000 })
        {
            Assert.Equal(whole, Adler32.Update(Adler32.Compute(data.AsSpan(0, split)), data.AsSpan(split)));
        }
    }

    [Fact]
    public void Compute_DoesNotOverflowWithTheLargestBytes()
    {
        // El caso peor para las sumas: un millón de bytes con el valor máximo. Se compara con la cuenta hecha con
        // números de 64 bits y el resto en cada paso.
        var data = new byte[1_000_000];
        Array.Fill(data, (byte)255);

        ulong low = 1;
        ulong high = 0;
        foreach (byte value in data)
        {
            low = (low + value) % 65521;
            high = (high + low) % 65521;
        }

        Assert.Equal((uint)((high << 16) | low), Adler32.Compute(data));
    }

    [Fact]
    public void Compute_MatchesTheChecksumThatZlibWrites()
    {
        var data = new byte[5000];
        new Random(6).NextBytes(data);

        byte[] compressed = PngBuilder.Compress(data);

        Assert.Equal(BinaryPrimitives.ReadUInt32BigEndian(compressed.AsSpan(compressed.Length - 4)), Adler32.Compute(data));
    }
}

public class Crc32Tests
{
    [Fact]
    public void Compute_GivesTheStandardCheckValue()
    {
        // El valor de comprobación que publican todas las descripciones del CRC-32: el de los caracteres "123456789".
        Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));
    }

    [Fact]
    public void Compute_OfNothing_IsZero()
    {
        Assert.Equal(0u, Crc32.Compute([]));
    }

    [Fact]
    public void Compute_OfTheEndChunkName_IsTheOneInEveryPngFile()
    {
        Assert.Equal(0xAE426082u, Crc32.Compute("IEND"u8));
    }

    [Fact]
    public void Compute_InTwoParts_IsTheSameAsInOne()
    {
        var data = new byte[1000];
        new Random(1).NextBytes(data);

        for (int split = 0; split <= data.Length; split += 37)
        {
            Assert.Equal(Crc32.Compute(data), Crc32.Compute(data.AsSpan(0, split), data.AsSpan(split)));
        }
    }

    [Fact]
    public void Compute_MatchesTheBitByBitCalculation()
    {
        var random = new Random(2);
        for (int length = 0; length < 300; length++)
        {
            var data = new byte[length];
            random.NextBytes(data);

            Assert.Equal(PngBuilder.Crc(data), Crc32.Compute(data));
        }
    }

    [Fact]
    public void Compute_ChangesWithAnySingleBit()
    {
        var data = new byte[64];
        new Random(3).NextBytes(data);
        uint original = Crc32.Compute(data);

        for (int bit = 0; bit < data.Length * 8; bit++)
        {
            data[bit / 8] ^= (byte)(1 << (bit % 8));
            Assert.NotEqual(original, Crc32.Compute(data));
            data[bit / 8] ^= (byte)(1 << (bit % 8));
        }
    }
}
