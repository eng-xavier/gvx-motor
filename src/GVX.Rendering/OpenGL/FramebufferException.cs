namespace GVX.Rendering.OpenGL;

/// <summary>El driver no acepta la combinación de imágenes de un framebuffer, así que no se puede dibujar en él.</summary>
public sealed class FramebufferException : Exception
{
    public FramebufferException(string status, int width, int height)
        : base($"El framebuffer de {width}x{height} no está completo (estado del driver: {status}).")
    {
    }
}
