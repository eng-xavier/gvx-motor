using GVX.Engine.Imaging;
using GVX.Rendering;

namespace GVX.Tests.Rendering;

// Solo la imagen de aviso: el resto de la caché sube texturas a la GPU y lo comprueba la prueba de humo del editor.
public class TextureCacheTests
{
    [Fact]
    public void TheWarningImage_IsAMagentaAndBlackBoard_StartingWithBlack()
    {
        ImageData image = TextureCache.CreateWarningImage();

        Assert.Equal(TextureCache.WarningSize, image.Width);
        Assert.Equal(TextureCache.WarningSize, image.Height);
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Rgba32 expected = (x + y) % 2 == 0 ? new Rgba32(0, 0, 0) : new Rgba32(255, 0, 255);
                Assert.Equal(expected, image.GetPixel(x, y));
            }
        }
    }

    [Fact]
    public void TheWarningColors_AreOpaqueMagentaAndBlack()
    {
        Assert.Equal(new Rgba32(255, 0, 255, 255), TextureCache.WarningColor);
        Assert.Equal(new Rgba32(0, 0, 0, 255), TextureCache.WarningDarkColor);
    }
}
