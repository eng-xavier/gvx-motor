using System.Numerics;
using GVX.Rendering;

namespace GVX.Tests.Rendering;

// Solo se prueban los métodos estáticos: no necesitan un contexto OpenGL.
public class UiRendererTests
{
    private static readonly Vector2 Display = new(1280f, 720f);

    [Theory]
    [InlineData(0f, 0f, -1f, 1f)]       // arriba a la izquierda
    [InlineData(1280f, 0f, 1f, 1f)]     // arriba a la derecha
    [InlineData(0f, 720f, -1f, -1f)]    // abajo a la izquierda
    [InlineData(1280f, 720f, 1f, -1f)]  // abajo a la derecha
    [InlineData(640f, 360f, 0f, 0f)]    // centro
    public void CreateProjection_MapsWindowPixelsToNormalizedCoordinates(float x, float y, float expectedX, float expectedY)
    {
        Vector3 ndc = TestMath.ToNormalized(new Vector3(x, y, 0f), UiRenderer.CreateProjection(Display));

        Assert.Equal(expectedX, ndc.X, 1e-5f);
        Assert.Equal(expectedY, ndc.Y, 1e-5f);
    }

    [Fact]
    public void CreateProjection_KeepsTheInterfaceInsideTheDepthRange()
    {
        // La profundidad va de 0 a 1 (glClipControl): fuera de ese rango, la GPU recortaría la interfaz.
        Vector3 ndc = TestMath.ToNormalized(new Vector3(640f, 360f, 0f), UiRenderer.CreateProjection(Display));

        Assert.InRange(ndc.Z, 0f, 1f);
    }

    [Fact]
    public void TryGetScissor_FlipsTheVerticalAxis()
    {
        // Izquierda 10, arriba 20, derecha 110, abajo 220: su borde inferior queda a 500 píxeles del fondo.
        bool visible = UiRenderer.TryGetScissor(new Vector4(10f, 20f, 110f, 220f), 720, out ScissorRect scissor);

        Assert.True(visible);
        Assert.Equal(new ScissorRect(10, 500, 100, 200), scissor);
    }

    [Fact]
    public void TryGetScissor_CoversTheWholeImage()
    {
        bool visible = UiRenderer.TryGetScissor(new Vector4(0f, 0f, 1280f, 720f), 720, out ScissorRect scissor);

        Assert.True(visible);
        Assert.Equal(new ScissorRect(0, 0, 1280, 720), scissor);
    }

    [Theory]
    [InlineData(10f, 20f, 10f, 220f)]  // sin ancho
    [InlineData(10f, 20f, 110f, 20f)]  // sin alto
    [InlineData(110f, 20f, 10f, 220f)] // ancho invertido
    [InlineData(10f, 220f, 110f, 20f)] // alto invertido
    public void TryGetScissor_RejectsEmptyRectangles(float left, float top, float right, float bottom)
    {
        Assert.False(UiRenderer.TryGetScissor(new Vector4(left, top, right, bottom), 720, out _));
    }

    [Fact]
    public void RequiredUniforms_AreTheProjectionAndTheTexture()
    {
        Assert.Equal(new[] { "u_Projection", "u_Texture" }, UiRenderer.RequiredUniforms);
    }
}
