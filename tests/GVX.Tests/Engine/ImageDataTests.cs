using GVX.Engine.Imaging;

namespace GVX.Tests.Engine;

public class ImageDataTests
{
    [Fact]
    public void Constructor_KeepsSizeAndPixels()
    {
        byte[] pixels = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24];

        var image = new ImageData(3, 2, pixels);

        Assert.Equal(3, image.Width);
        Assert.Equal(2, image.Height);
        Assert.True(image.Pixels.SequenceEqual(pixels));
    }

    [Fact]
    public void GetPixel_CountsColumnsFromTheLeftAndRowsFromTheTop()
    {
        byte[] pixels = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24];
        var image = new ImageData(3, 2, pixels);

        Assert.Equal(new Rgba32(1, 2, 3, 4), image.GetPixel(0, 0));
        Assert.Equal(new Rgba32(9, 10, 11, 12), image.GetPixel(2, 0));
        Assert.Equal(new Rgba32(13, 14, 15, 16), image.GetPixel(0, 1));
        Assert.Equal(new Rgba32(21, 22, 23, 24), image.GetPixel(2, 1));
    }

    [Fact]
    public void Constructor_CopiesThePixels()
    {
        byte[] pixels = [10, 20, 30, 40];
        var image = new ImageData(1, 1, pixels);

        pixels[0] = 99;

        Assert.Equal(new Rgba32(10, 20, 30, 40), image.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(ImageData.MaxSize + 1, 1)]
    [InlineData(1, ImageData.MaxSize + 1)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(int.MinValue, int.MinValue)]
    public void Constructor_RejectsSizesOutOfRange(int width, int height)
    {
        Assert.False(ImageData.IsValidSize(width, height));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageData(width, height, new byte[4]));
    }

    [Theory]
    [InlineData(2, 2, 0)]
    [InlineData(2, 2, 15)]
    [InlineData(2, 2, 17)]
    [InlineData(1, 1, 3)]
    public void Constructor_RejectsTheWrongNumberOfBytes(int width, int height, int bytes)
    {
        Assert.Throws<ArgumentException>(() => new ImageData(width, height, new byte[bytes]));
    }

    [Fact]
    public void LargestSize_IsAccepted()
    {
        Assert.True(ImageData.IsValidSize(ImageData.MaxSize, ImageData.MaxSize));

        var image = new ImageData(ImageData.MaxSize, 1, new byte[ImageData.MaxSize * ImageData.BytesPerPixel]);

        Assert.Equal(ImageData.MaxSize, image.Width);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(3, 0)]
    [InlineData(0, 2)]
    [InlineData(int.MaxValue, 0)]
    public void GetPixel_RejectsPositionsOutsideTheImage(int x, int y)
    {
        var image = new ImageData(3, 2, new byte[24]);

        Assert.Throws<ArgumentOutOfRangeException>(() => image.GetPixel(x, y));
    }

    [Fact]
    public void Rgba32_WithoutAlpha_IsOpaque()
    {
        Assert.Equal(new Rgba32(1, 2, 3, 255), new Rgba32(1, 2, 3));
    }
}
