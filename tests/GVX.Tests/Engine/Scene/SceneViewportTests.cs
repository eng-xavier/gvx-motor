using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class SceneViewportTests
{
    private static readonly Vector2 Position = new(10f, 38f);

    [Theory]
    [InlineData(1f, 0, 0)]
    [InlineData(1f, 957, 681)]
    [InlineData(1f, 100, 200)]
    [InlineData(2f, 100, 200)]
    public void WindowToPixel_GivesTheCenterOfThePixelShownThere(float scale, int x, int y)
    {
        var viewport = new SceneViewport(Position, new Vector2(958f, 682f), new Vector2(scale));

        Vector2 pixel = viewport.WindowToPixel(viewport.PixelToWindow(x, y));

        Assert.Equal(new Vector2(x + 0.5f, y + 0.5f), pixel);
    }

    [Theory]
    [InlineData(1f, 100.5f, 200.5f)]
    [InlineData(1f, 33.25f, 680f)]
    [InlineData(2f, 100.5f, 200.5f)]
    public void ImagePointToWindow_IsTheOppositeOfWindowToPixel(float scale, float x, float y)
    {
        var viewport = new SceneViewport(Position, new Vector2(958f, 682f), new Vector2(scale));
        var point = new Vector2(x, y);

        Assert.Equal(point, viewport.WindowToPixel(viewport.ImagePointToWindow(point)));
    }

    [Fact]
    public void WindowToPixel_TheTopOfThePanelIsTheTopOfTheImage()
    {
        var viewport = new SceneViewport(Position, new Vector2(958f, 682f), Vector2.One);

        // En la ventana, la Y crece hacia abajo; en la imagen, hacia arriba.
        Assert.Equal(681.5f, viewport.WindowToPixel(Position).Y);
    }

    [Fact]
    public void WithScaleOne_PixelsAndWindowUnitsCoincide()
    {
        var viewport = new SceneViewport(Position, new Vector2(958f, 682f), Vector2.One);

        Assert.Equal(958, viewport.PixelWidth);
        Assert.Equal(682, viewport.PixelHeight);
        Assert.Equal(new Vector2(958f, 682f), viewport.WindowSize);
        Assert.False(viewport.IsEmpty);
    }

    [Fact]
    public void WithScaleTwo_ThereAreTwicePixelsPerWindowUnit()
    {
        var viewport = new SceneViewport(Position, new Vector2(100f, 50f), new Vector2(2f, 2f));

        Assert.Equal(200, viewport.PixelWidth);
        Assert.Equal(100, viewport.PixelHeight);
        Assert.Equal(new Vector2(100f, 50f), viewport.WindowSize);
    }

    [Fact]
    public void FractionalSizes_RoundDownSoTheImageNeverOverflows()
    {
        var viewport = new SceneViewport(Position, new Vector2(100.9f, 50.9f), Vector2.One);

        Assert.Equal(100, viewport.PixelWidth);
        Assert.Equal(50, viewport.PixelHeight);
        Assert.Equal(new Vector2(100f, 50f), viewport.WindowSize);
    }

    [Theory]
    [InlineData(0f, 100f)]
    [InlineData(100f, 0f)]
    [InlineData(-5f, 100f)]
    [InlineData(100f, -5f)]
    [InlineData(0.5f, 100f)]
    public void WithoutSpace_ItIsEmpty(float width, float height)
    {
        var viewport = new SceneViewport(Position, new Vector2(width, height), Vector2.One);

        Assert.True(viewport.IsEmpty);
        Assert.Equal(Vector2.Zero, viewport.WindowSize);
    }

    [Fact]
    public void Default_IsEmpty()
    {
        Assert.True(default(SceneViewport).IsEmpty);
    }

    [Fact]
    public void PixelToWindow_TheBottomRowOfTheImageIsAtTheBottomOfThePanel()
    {
        var viewport = new SceneViewport(Position, new Vector2(100f, 50f), Vector2.One);

        Assert.Equal(new Vector2(10f, 87f), viewport.PixelToWindow(0, 0));
    }

    [Fact]
    public void PixelToWindow_TheTopRowOfTheImageIsAtTheTopOfThePanel()
    {
        var viewport = new SceneViewport(Position, new Vector2(100f, 50f), Vector2.One);

        Assert.Equal(new Vector2(109f, 38f), viewport.PixelToWindow(99, 49));
    }

    [Fact]
    public void PixelToWindow_UsesTheScale()
    {
        var viewport = new SceneViewport(Vector2.Zero, new Vector2(100f, 50f), new Vector2(2f, 2f));

        // 200 x 100 píxeles: la fila 99 es la de arriba y la columna 100, la mitad de la imagen.
        Assert.Equal(new Vector2(50f, 0f), viewport.PixelToWindow(100, 99));
    }
}
