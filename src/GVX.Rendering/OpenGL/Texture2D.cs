using System.Runtime.InteropServices;
using GVX.Engine.Imaging;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>Cómo se ve una textura de cerca y de lejos.</summary>
public enum TextureFilter
{
    /// <summary>
    /// Suave: de cerca mezcla los píxeles vecinos, y de lejos usa versiones reducidas de la imagen (mipmaps) para que no
    /// parpadee. Para las imágenes normales.
    /// </summary>
    Smooth,

    /// <summary>Pixelada: cada píxel se ve como un cuadrado nítido. Para la textura de aviso, que tiene que verse clara.</summary>
    Pixelated,
}

/// <summary>Una imagen en la GPU, con 8 bits por canal (rojo, verde, azul y alfa).</summary>
public sealed class Texture2D : IDisposable
{
    // Lo que ocupa en la GPU, para descontarlo al liberarla (ver GpuMemory).
    private readonly long _bytes;
    private bool _disposed;

    /// <summary>
    /// Una textura para la interfaz: se estira sin repetirse (los bordes no se mezclan con el lado contrario) y sin
    /// mipmaps, porque se dibuja siempre a su tamaño.
    /// </summary>
    /// <param name="pixels">Dirección de los píxeles: 4 bytes por cada uno, fila a fila.</param>
    /// <param name="width">Ancho en píxeles.</param>
    /// <param name="height">Alto en píxeles.</param>
    public Texture2D(IntPtr pixels, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Handle = GL.GenTexture();
        Width = width;
        Height = height;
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
        _bytes = GpuMemory.TextureBytes(width, height, mipmaps: false);
        GpuMemory.Add(GpuMemoryKind.Textures, _bytes);
    }

    private Texture2D(int handle, int width, int height, bool mipmaps)
    {
        Handle = handle;
        Width = width;
        Height = height;
        GLResources.OnCreated();
        _bytes = GpuMemory.TextureBytes(width, height, mipmaps);
        GpuMemory.Add(GpuMemoryKind.Textures, _bytes);
    }

    /// <summary>Identificador de la textura en OpenGL.</summary>
    public int Handle { get; }

    /// <summary>Ancho en píxeles.</summary>
    public int Width { get; }

    /// <summary>Alto en píxeles.</summary>
    public int Height { get; }

    /// <summary>
    /// Sube una imagen para cubrir un objeto. Fuera del rango 0-1 la imagen se repite, como baldosas. La fila de arriba
    /// de la imagen es la coordenada V = 0: la misma convención que las coordenadas de textura de las mallas (ver
    /// <see cref="GVX.Engine.Geometry.Vertex.TexCoord"/>), así que la imagen no se voltea al subirla.
    /// </summary>
    public static Texture2D FromImage(ImageData image, TextureFilter filter = TextureFilter.Smooth)
    {
        bool smooth = filter == TextureFilter.Smooth;
        return Create(
            image,
            smooth ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Nearest,
            smooth ? TextureMagFilter.Linear : TextureMagFilter.Nearest,
            TextureWrapMode.Repeat,
            TextureWrapMode.Repeat,
            mipmaps: smooth);
    }

    /// <summary>
    /// Sube una imagen con la repetición y el filtro que pide un modelo. De lejos siempre se usan versiones reducidas
    /// (mipmaps); de cerca, una imagen "pixelada" deja ver cada píxel como un cuadrado (pixel art), y las demás se suavizan.
    /// </summary>
    public static Texture2D FromImage(ImageData image, TextureSampling sampling) =>
        Create(
            image,
            TextureMinFilter.LinearMipmapLinear,
            sampling.Pixelated ? TextureMagFilter.Nearest : TextureMagFilter.Linear,
            ToGL(sampling.WrapS),
            ToGL(sampling.WrapT),
            mipmaps: true);

    private static TextureWrapMode ToGL(TextureWrap wrap) => wrap switch
    {
        TextureWrap.ClampToEdge => TextureWrapMode.ClampToEdge,
        TextureWrap.MirroredRepeat => TextureWrapMode.MirroredRepeat,
        _ => TextureWrapMode.Repeat,
    };

    private static Texture2D Create(
        ImageData image, TextureMinFilter min, TextureMagFilter mag, TextureWrapMode wrapS, TextureWrapMode wrapT, bool mipmaps)
    {
        ArgumentNullException.ThrowIfNull(image);

        int handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, handle);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)min);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)mag);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrapS);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrapT);
        bool smooth = mipmaps;

        // Cada fila ocupa ancho × 4 bytes, siempre múltiplo de 4: la alineación por defecto de OpenGL sirve.
        GL.TexImage2D(
            TextureTarget.Texture2D,
            0,
            PixelInternalFormat.Rgba8,
            image.Width,
            image.Height,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            ref MemoryMarshal.GetReference(image.Pixels));

        if (smooth)
        {
            // Las versiones reducidas (la mitad, la cuarta parte... hasta 1 × 1) las calcula la GPU a partir de la imagen.
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        }

        GL.BindTexture(TextureTarget.Texture2D, 0);
        return new Texture2D(handle, image.Width, image.Height, mipmaps);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteTexture(Handle);
        GLResources.OnReleased();
        GpuMemory.Remove(GpuMemoryKind.Textures, _bytes);
        _disposed = true;
    }
}
