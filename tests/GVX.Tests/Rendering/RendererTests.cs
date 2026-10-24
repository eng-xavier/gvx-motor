using System.Numerics;
using GVX.Rendering;

namespace GVX.Tests.Rendering;

// Solo se prueban los métodos estáticos: no necesitan un contexto OpenGL.
public class RendererTests
{
    [Fact]
    public void IsBackgroundColor_AcceptsExactBackground()
    {
        Vector4 background = Renderer.BackgroundColor;
        Assert.True(Renderer.IsBackgroundColor(new Vector3(background.X, background.Y, background.Z)));
    }

    [Fact]
    public void IsBackgroundColor_AcceptsBackgroundReadAsBytes()
    {
        // Así llega el fondo (0.11, 0.12, 0.15) al leerlo de la pantalla: redondeado a bytes.
        Assert.True(Renderer.IsBackgroundColor(new Vector3(28f, 31f, 38f) / 255f));
    }

    [Theory]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0.33f, 0.33f, 0.33f)]
    [InlineData(0.13f, 0.12f, 0.15f)]
    public void IsBackgroundColor_RejectsOtherColors(float r, float g, float b)
    {
        Assert.False(Renderer.IsBackgroundColor(new Vector3(r, g, b)));
    }
}
