using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>Una imagen en la GPU, con 8 bits por canal (rojo, verde, azul y alfa).</summary>
public sealed class Texture2D : IDisposable
{
    private bool _disposed;

    /// <param name="pixels">Dirección de los píxeles: 4 bytes por cada uno, fila a fila.</param>
    /// <param name="width">Ancho en píxeles.</param>
    /// <param name="height">Alto en píxeles.</param>
    public Texture2D(IntPtr pixels, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, Handle);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.TexImage2D(
            TextureTarget.Texture2D,
            0,
            PixelInternalFormat.Rgba8,
            width,
            height,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            pixels);
        GL.BindTexture(TextureTarget.Texture2D, 0);

        GLResources.OnCreated();
    }

    /// <summary>Identificador de la textura en OpenGL.</summary>
    public int Handle { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteTexture(Handle);
        GLResources.OnReleased();
        _disposed = true;
    }
}
