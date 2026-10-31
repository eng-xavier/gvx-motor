using System.Numerics;
using GVX.Rendering.OpenGL;

namespace GVX.Tests.Rendering;

// Solo se prueban los valores estáticos: crear un framebuffer de verdad necesita un contexto OpenGL.
public class FramebufferTests
{
    [Fact]
    public void PanelUvs_InvertOnlyTheVerticalAxis()
    {
        // Las texturas de OpenGL empiezan por abajo, y un panel se dibuja desde arriba.
        Assert.Equal(new Vector2(0f, 1f), Framebuffer.PanelTopLeftUv);
        Assert.Equal(new Vector2(1f, 0f), Framebuffer.PanelBottomRightUv);
    }

    [Fact]
    public void Exception_ExplainsTheSizeAndTheStatus()
    {
        var exception = new FramebufferException("FramebufferIncompleteAttachment", 640, 480);

        Assert.Contains("640x480", exception.Message);
        Assert.Contains("FramebufferIncompleteAttachment", exception.Message);
    }
}
