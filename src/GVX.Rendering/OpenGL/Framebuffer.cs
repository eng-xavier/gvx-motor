using System.Numerics;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Un destino de dibujo distinto de la ventana: lo que se dibuja aquí acaba en una textura, que después se puede
/// mostrar como cualquier otra imagen (por ejemplo, dentro de un panel). Tiene su propio búfer de profundidad.
/// </summary>
public sealed class Framebuffer : IDisposable
{
    private readonly int _framebuffer;
    private readonly int _depthBuffer;
    private bool _disposed;

    /// <exception cref="FramebufferException">Si el driver no acepta el framebuffer.</exception>
    public Framebuffer(int width, int height)
    {
        _framebuffer = GL.GenFramebuffer();
        ColorTextureHandle = GL.GenTexture();
        _depthBuffer = GL.GenRenderbuffer();
        GLResources.OnCreated(3);

        // Cada píxel de la textura ocupa un píxel del panel: no hace falta suavizar nada.
        GL.BindTexture(TextureTarget.Texture2D, ColorTextureHandle);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        GL.FramebufferTexture2D(
            FramebufferTarget.Framebuffer,
            FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D,
            ColorTextureHandle,
            0);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthBuffer);
        GL.FramebufferRenderbuffer(
            FramebufferTarget.Framebuffer,
            FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer,
            _depthBuffer);

        Resize(width, height);
    }

    /// <summary>
    /// Coordenadas de textura de la esquina superior izquierda de un panel. OpenGL empieza las texturas por
    /// abajo e ImGui dibuja desde arriba: sin invertir la V, la escena se vería cabeza abajo.
    /// </summary>
    public static Vector2 PanelTopLeftUv { get; } = new(0f, 1f);

    /// <summary>Coordenadas de textura de la esquina inferior derecha de un panel.</summary>
    public static Vector2 PanelBottomRightUv { get; } = new(1f, 0f);

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Lo que ocupan en la GPU su imagen y su profundidad (ver <see cref="GpuMemory"/>); 0 antes de darle tamaño.</summary>
    public long Bytes => Width > 0 ? 2 * GpuMemory.TargetBytes(Width, Height) : 0;

    /// <summary>Identificador de la textura donde queda la imagen dibujada.</summary>
    public int ColorTextureHandle { get; }

    /// <summary>
    /// Cambia el tamaño de la imagen y de la profundidad. Los objetos de OpenGL son los mismos, así que quien
    /// ya tenga el identificador de la textura no tiene que hacer nada.
    /// </summary>
    /// <exception cref="FramebufferException">Si el driver no acepta el nuevo tamaño.</exception>
    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        GL.BindTexture(TextureTarget.Texture2D, ColorTextureHandle);
        GL.TexImage2D(
            TextureTarget.Texture2D,
            0,
            PixelInternalFormat.Rgba8,
            width,
            height,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            IntPtr.Zero);
        GL.BindTexture(TextureTarget.Texture2D, 0);

        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthBuffer);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, width, height);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);

        // La imagen y su profundidad (24 bits, que el driver guarda en 4 bytes): las de antes se liberaron al cambiarlas.
        GpuMemory.Remove(GpuMemoryKind.RenderTargets, Bytes);
        Width = width;
        Height = height;
        GpuMemory.Add(GpuMemoryKind.RenderTargets, Bytes);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        FramebufferErrorCode status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            throw new FramebufferException(status.ToString(), width, height);
        }
    }

    /// <summary>Hace que los próximos dibujos y lecturas de píxeles usen este framebuffer.</summary>
    public void Bind()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        GL.Viewport(0, 0, Width, Height);
    }

    /// <summary>Hace que los próximos dibujos y lecturas de píxeles vuelvan a usar la ventana.</summary>
    public static void BindWindow(int width, int height)
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        GL.Viewport(0, 0, width, height);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteFramebuffer(_framebuffer);
        GL.DeleteTexture(ColorTextureHandle);
        GL.DeleteRenderbuffer(_depthBuffer);
        GLResources.OnReleased(3);
        GpuMemory.Remove(GpuMemoryKind.RenderTargets, Bytes);
        _disposed = true;
    }
}
