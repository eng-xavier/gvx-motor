using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// El mapa de sombras: una imagen que solo guarda profundidad, en la que se dibuja la escena vista desde la luz. Al leerla,
/// la GPU compara (con un "sampler2DShadow") la profundidad guardada con la del punto y mezcla los cuatro píxeles vecinos,
/// lo que suaviza un poco el borde de la sombra. Fuera del mapa, la profundidad es la máxima: nada tapa la luz.
/// </summary>
public sealed class ShadowMap : IDisposable
{
    private readonly int _framebuffer;
    private bool _disposed;

    /// <exception cref="ArgumentOutOfRangeException">Si el tamaño no es positivo.</exception>
    /// <exception cref="FramebufferException">Si el driver no acepta el framebuffer.</exception>
    public ShadowMap(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        Size = size;
        TextureHandle = GL.GenTexture();
        _framebuffer = GL.GenFramebuffer();
        GLResources.OnCreated(2);

        // Profundidad de 32 bits: 4 bytes por píxel (16 MB con 2048 × 2048).
        GpuMemory.Add(GpuMemoryKind.RenderTargets, GpuMemory.TargetBytes(size, size));

        GL.BindTexture(TextureTarget.Texture2D, TextureHandle);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.DepthComponent32f, size, size, 0, PixelFormat.DepthComponent, PixelType.Float, IntPtr.Zero);

        // Lineal + comparación: cada lectura ya mezcla cuatro comparaciones (el PCF de la propia GPU).
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareMode, (int)TextureCompareMode.CompareRefToTexture);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareFunc, (int)All.Lequal);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToBorder);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToBorder);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBorderColor, [1f, 1f, 1f, 1f]);
        GL.BindTexture(TextureTarget.Texture2D, 0);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, TextureHandle, 0);

        // Sin imagen de color: solo profundidad.
        GL.DrawBuffer(DrawBufferMode.None);
        GL.ReadBuffer(ReadBufferMode.None);
        FramebufferErrorCode status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            Dispose();
            throw new FramebufferException(status.ToString(), size, size);
        }
    }

    /// <summary>Lado del mapa, en píxeles.</summary>
    public int Size { get; }

    /// <summary>Identificador de la textura de profundidad.</summary>
    public int TextureHandle { get; }

    /// <summary>Hace que lo próximo que se dibuje vaya al mapa, ocupándolo entero.</summary>
    public void Bind()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        GL.Viewport(0, 0, Size, Size);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteFramebuffer(_framebuffer);
        GL.DeleteTexture(TextureHandle);
        GLResources.OnReleased(2);
        GpuMemory.Remove(GpuMemoryKind.RenderTargets, GpuMemory.TargetBytes(Size, Size));
        _disposed = true;
    }
}
