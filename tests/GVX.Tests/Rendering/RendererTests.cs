using System.Numerics;
using GVX.Engine.Geometry;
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

    [Fact]
    public void ColorsMatch_ToleratesByteRounding()
    {
        // La cara roja del cubo (0.91, 0.30, 0.24) leída de la pantalla como bytes.
        Assert.True(Renderer.ColorsMatch(new Vector3(0.91f, 0.30f, 0.24f), new Vector3(232f, 77f, 61f) / 255f));
    }

    [Fact]
    public void ColorsMatch_RejectsDifferentColors()
    {
        Assert.False(Renderer.ColorsMatch(new Vector3(0.91f, 0.30f, 0.24f), new Vector3(0.95f, 0.61f, 0.07f)));
    }

    [Fact]
    public void CubeFaceColors_AreDistinguishableFromEachOtherAndFromTheBackground()
    {
        // La prueba de humo identifica la cara del cubo por su color: no puede haber confusiones.
        IReadOnlyList<Vector3> colors = Primitives.CubeFaceColors;

        for (int i = 0; i < colors.Count; i++)
        {
            Assert.False(Renderer.IsBackgroundColor(colors[i]), $"La cara {i} se confunde con el fondo.");
            for (int j = i + 1; j < colors.Count; j++)
            {
                Assert.False(Renderer.ColorsMatch(colors[i], colors[j]), $"Las caras {i} y {j} se confunden.");
            }
        }
    }

    [Fact]
    public void RequiredUniforms_AreTheThreeMatrices()
    {
        Assert.Equal(new[] { "u_Model", "u_View", "u_Projection" }, Renderer.RequiredUniforms);
    }
}
