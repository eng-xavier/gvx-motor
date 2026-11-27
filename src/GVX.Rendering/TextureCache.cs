using GVX.Engine.Core;
using GVX.Engine.Imaging;
using GVX.Rendering.OpenGL;

namespace GVX.Rendering;

/// <summary>
/// Las texturas de los materiales, en la GPU. Cada archivo se lee y se sube una sola vez, la primera vez que hace falta,
/// aunque lo usen cien objetos.
/// </summary>
/// <remarks>
/// Un archivo que falta o está dañado no detiene nada: los objetos que lo usan se dibujan con una textura de aviso (un
/// tablero magenta y negro, que no se confunde con una imagen de verdad), el motivo queda guardado para mostrarlo y se
/// escribe una sola vez en el registro. No se vuelve a intentar en cada fotograma: solo después de <see cref="Forget"/>
/// o <see cref="Clear"/>.
/// </remarks>
public sealed class TextureCache : IDisposable
{
    /// <summary>Lado, en píxeles, del tablero de aviso. Cada píxel es una casilla.</summary>
    public const int WarningSize = 8;

    /// <summary>Color de las casillas claras del tablero de aviso.</summary>
    public static readonly Rgba32 WarningColor = new(255, 0, 255);

    /// <summary>Color de las casillas oscuras del tablero de aviso.</summary>
    public static readonly Rgba32 WarningDarkColor = new(0, 0, 0);

    private readonly ImageLoader _loader;

    // En Windows, "C:\Imagen.png" y "c:\imagen.PNG" son el mismo archivo.
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    /// <param name="loader">Cómo leer una imagen de una ruta (en el editor, <c>ImageFile.TryLoad</c>).</param>
    public TextureCache(ImageLoader loader)
    {
        ArgumentNullException.ThrowIfNull(loader);

        _loader = loader;
        White = Texture2D.FromImage(new ImageData(1, 1, [255, 255, 255, 255]), TextureFilter.Pixelated);
        Warning = Texture2D.FromImage(CreateWarningImage(), TextureFilter.Pixelated);
    }

    /// <summary>
    /// La textura de los materiales sin imagen: un píxel blanco. Multiplicar por blanco deja el color como está, así que
    /// el shader es el mismo para todos los objetos, tengan textura o no.
    /// </summary>
    public Texture2D White { get; }

    /// <summary>La textura de aviso, para las imágenes que no se pudieron leer.</summary>
    public Texture2D Warning { get; }

    /// <summary>Número de rutas que se han intentado leer (con éxito o no) desde la última vez que se vació.</summary>
    public int Count => _entries.Count;

    /// <summary>Número de imágenes leídas y subidas a la GPU.</summary>
    public int LoadedCount => _entries.Values.Count(entry => entry.Texture is not null);

    /// <summary>El tablero de aviso: casillas magenta y negras alternas, con la de arriba a la izquierda negra.</summary>
    public static ImageData CreateWarningImage()
    {
        var pixels = new byte[WarningSize * WarningSize * ImageData.BytesPerPixel];
        for (int y = 0; y < WarningSize; y++)
        {
            for (int x = 0; x < WarningSize; x++)
            {
                Rgba32 color = (x + y) % 2 == 0 ? WarningDarkColor : WarningColor;
                int offset = ((y * WarningSize) + x) * ImageData.BytesPerPixel;
                pixels[offset] = color.R;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.B;
                pixels[offset + 3] = color.A;
            }
        }

        return new ImageData(WarningSize, WarningSize, pixels);
    }

    /// <summary>
    /// La textura de una ruta: la blanca si es <c>null</c>, la imagen si se pudo leer y la de aviso si no. La primera vez
    /// que se pide una ruta se lee el archivo.
    /// </summary>
    public Texture2D Get(string? path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (path is null)
        {
            return White;
        }

        return GetEntry(path).Texture ?? Warning;
    }

    /// <summary>
    /// Por qué no se pudo leer la imagen de una ruta, o <c>null</c> si se leyó. Si la ruta aún no se había pedido, la lee
    /// ahora.
    /// </summary>
    public string? GetProblem(string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return GetEntry(path).Problem;
    }

    /// <summary>
    /// Olvida una ruta y libera su textura: la próxima vez que se pida, se vuelve a leer el archivo (por ejemplo, porque
    /// ahora sí existe o porque se modificó).
    /// </summary>
    public void Forget(string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(path);

        if (_entries.Remove(path, out Entry entry))
        {
            entry.Texture?.Dispose();
        }
    }

    /// <summary>Olvida todas las rutas y libera sus texturas. La blanca y la de aviso se quedan.</summary>
    public void Clear()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        foreach (Entry entry in _entries.Values)
        {
            entry.Texture?.Dispose();
        }

        _entries.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Clear();
        White.Dispose();
        Warning.Dispose();
        _disposed = true;
    }

    private Entry GetEntry(string path)
    {
        if (_entries.TryGetValue(path, out Entry entry))
        {
            return entry;
        }

        ImageLoadResult result = _loader(path);
        if (result.Image is ImageData image)
        {
            entry = new Entry(Texture2D.FromImage(image), null);
        }
        else
        {
            // El motivo ya nombra el archivo (ver ImageLoadResult.Problem).
            string problem = result.Problem ?? $"No se pudo leer la imagen '{path}'.";
            Log.Warning(problem);
            entry = new Entry(null, problem);
        }

        _entries.Add(path, entry);
        return entry;
    }

    /// <summary>Lo que se sabe de una ruta: su textura, o por qué no se pudo leer.</summary>
    private readonly record struct Entry(Texture2D? Texture, string? Problem);
}
