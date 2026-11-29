using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// El mapa de sombras en gris, para verlo en un panel: lo más cerca de la luz se ve oscuro, lo más lejos claro, y donde no
/// hay nada, blanco. El mapa guarda profundidad, no colores, y se lee comparando; aquí se copia a una imagen normal de
/// <see cref="Size"/> × <see cref="Size"/>, leyéndolo sin comparar (con un "sampler" propio que no cambia el mapa).
/// </summary>
public sealed class ShadowMapView : IDisposable
{
    /// <summary>Lado de la imagen, en píxeles.</summary>
    public const int Size = 512;

    /// <summary>Nombre de su shader en la biblioteca de shaders.</summary>
    public const string ShaderName = "shadow_view";

    /// <summary>Uniform del shader con el mapa de sombras.</summary>
    public const string ShadowMapUniform = "u_ShadowMap";

    private const int TextureSlot = 0;

    private readonly Shader _shader;
    private readonly int _framebuffer;
    private readonly int _sampler;
    private readonly int _vertexArray;
    private bool _disposed;

    /// <exception cref="ShaderCompilationException">Si su shader no compila.</exception>
    /// <exception cref="MissingUniformException">Si a su shader le falta el uniform del mapa.</exception>
    /// <exception cref="FramebufferException">Si el driver no acepta su imagen.</exception>
    public ShadowMapView()
    {
        _shader = Shader.FromLibrary(ShaderName);
        try
        {
            _shader.RequireUniforms(ShadowMapUniform);
        }
        catch
        {
            _shader.Dispose();
            throw;
        }

        TextureHandle = GL.GenTexture();
        _framebuffer = GL.GenFramebuffer();
        _sampler = GL.GenSampler();
        _vertexArray = GL.GenVertexArray();
        GLResources.OnCreated(4);
        GpuMemory.Add(GpuMemoryKind.RenderTargets, GpuMemory.TargetBytes(Size, Size));

        GL.BindTexture(TextureTarget.Texture2D, TextureHandle);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, Size, Size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.BindTexture(TextureTarget.Texture2D, 0);

        // Leer el mapa tal cual: sin comparar, y el píxel más cercano (mezclar profundidades no tendría sentido).
        GL.SamplerParameter(_sampler, SamplerParameterName.TextureCompareMode, (int)TextureCompareMode.None);
        GL.SamplerParameter(_sampler, SamplerParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.SamplerParameter(_sampler, SamplerParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.SamplerParameter(_sampler, SamplerParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.SamplerParameter(_sampler, SamplerParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, TextureHandle, 0);
        FramebufferErrorCode status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            Dispose();
            throw new FramebufferException(status.ToString(), Size, Size);
        }
    }

    /// <summary>Identificador de la imagen en gris, para mostrarla en la interfaz.</summary>
    public int TextureHandle { get; }

    /// <summary>
    /// Copia el mapa en la imagen, en gris. Deja activa esa imagen: después hay que activar el destino siguiente (lo hace
    /// <see cref="Framebuffer.Bind"/> o <see cref="Framebuffer.BindWindow"/>).
    /// </summary>
    public void Render(ShadowMap map)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(map);

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        GL.Viewport(0, 0, Size, Size);
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        GL.Disable(EnableCap.Blend);
        GL.Disable(EnableCap.ScissorTest);
        GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);

        _shader.Use();
        GL.ActiveTexture(TextureUnit.Texture0 + TextureSlot);
        GL.BindTexture(TextureTarget.Texture2D, map.TextureHandle);
        GL.BindSampler(TextureSlot, _sampler);
        _shader.SetInt(ShadowMapUniform, TextureSlot);

        GL.BindVertexArray(_vertexArray);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        GL.BindVertexArray(0);

        // Sin esto, el "sampler" seguiría mandando sobre las texturas de la unidad 0 en todo lo que se dibuje después.
        GL.BindSampler(TextureSlot, 0);
    }

    /// <summary>
    /// Lee el gris de un píxel de la imagen (de 0 a 1), con el origen abajo a la izquierda, y deja activo el destino que
    /// estaba. Es para la prueba de humo.
    /// </summary>
    public float ReadGray(int x, int y)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Size);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Size);

        GL.GetInteger(GetPName.ReadFramebufferBinding, out int previous);
        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _framebuffer);
        byte[] rgba = new byte[4];
        GL.ReadPixels(x, y, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, previous);
        return rgba[0] / 255f;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteVertexArray(_vertexArray);
        GL.DeleteSampler(_sampler);
        GL.DeleteFramebuffer(_framebuffer);
        GL.DeleteTexture(TextureHandle);
        GLResources.OnReleased(4);
        GpuMemory.Remove(GpuMemoryKind.RenderTargets, GpuMemory.TargetBytes(Size, Size));
        _shader.Dispose();
        _disposed = true;
    }
}
