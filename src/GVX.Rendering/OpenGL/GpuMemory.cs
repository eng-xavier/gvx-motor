using GVX.Engine.Geometry;

namespace GVX.Rendering.OpenGL;

/// <summary>Para qué se usa la memoria de la GPU que cuenta <see cref="GpuMemory"/>.</summary>
public enum GpuMemoryKind
{
    /// <summary>Imágenes de los materiales y de las letras de la interfaz.</summary>
    Textures,

    /// <summary>Vértices e índices de las mallas.</summary>
    Meshes,

    /// <summary>Las imágenes en las que se dibuja: la de la escena, su profundidad, el mapa de sombras y su vista en gris.</summary>
    RenderTargets,
}

/// <summary>
/// Una estimación de la memoria de la GPU que ocupan los objetos del motor, calculada con su tamaño: OpenGL no dice cuánta
/// ocupa cada uno, y el driver puede añadir relleno. No cuenta los búferes de la interfaz, que cambian en cada fotograma y
/// ocupan unos pocos KB.
/// </summary>
public static class GpuMemory
{
    /// <summary>Bytes por píxel de una imagen RGBA de 8 bits por canal, y de una profundidad de 24 o 32 bits.</summary>
    public const int BytesPerPixel = 4;

    private static long s_textures;
    private static long s_meshes;
    private static long s_renderTargets;

    public static long Textures => Interlocked.Read(ref s_textures);

    public static long Meshes => Interlocked.Read(ref s_meshes);

    public static long RenderTargets => Interlocked.Read(ref s_renderTargets);

    public static long Total => Textures + Meshes + RenderTargets;

    /// <summary>
    /// Bytes de una textura RGBA de 8 bits. Con mipmaps se suman todas sus versiones reducidas, cada una de la mitad de ancho
    /// y de alto (nunca menos de 1), hasta 1 × 1: en total, alrededor de un tercio más.
    /// </summary>
    public static long TextureBytes(int width, int height, bool mipmaps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        long total = 0;
        while (true)
        {
            total += (long)width * height * BytesPerPixel;
            if (!mipmaps || (width == 1 && height == 1))
            {
                return total;
            }

            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
    }

    /// <summary>Bytes de una malla en la GPU: sus vértices (de <see cref="Vertex.SizeInBytes"/>) y sus índices de 32 bits.</summary>
    public static long MeshBytes(int vertexCount, int indexCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexCount);
        ArgumentOutOfRangeException.ThrowIfNegative(indexCount);

        return ((long)vertexCount * Vertex.SizeInBytes) + ((long)indexCount * sizeof(uint));
    }

    /// <summary>Bytes de una imagen de dibujo sin mipmaps: color RGBA de 8 bits o profundidad.</summary>
    public static long TargetBytes(int width, int height) => TextureBytes(width, height, mipmaps: false);

    internal static void Add(GpuMemoryKind kind, long bytes) => Interlocked.Add(ref Counter(kind), bytes);

    internal static void Remove(GpuMemoryKind kind, long bytes) => Interlocked.Add(ref Counter(kind), -bytes);

    private static ref long Counter(GpuMemoryKind kind)
    {
        switch (kind)
        {
            case GpuMemoryKind.Textures:
                return ref s_textures;
            case GpuMemoryKind.Meshes:
                return ref s_meshes;
            case GpuMemoryKind.RenderTargets:
                return ref s_renderTargets;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Uso de memoria desconocido.");
        }
    }
}
