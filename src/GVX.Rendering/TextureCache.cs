using GVX.Engine.Core;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
using GVX.Rendering.OpenGL;

namespace GVX.Rendering;

/// <summary>
/// Las texturas de los materiales, en la GPU: las de archivo y las de los modelos. Cada una se lee y se sube una sola vez,
/// la primera vez que hace falta, aunque la usen cien objetos. Una imagen de más de <see cref="MaxTextureSize"/> píxeles de
/// lado se reduce a la mitad las veces que haga falta antes de subirla, como hace Unity por omisión: una de 4096 × 4096
/// ocuparía 85 MB en la GPU, y en un modelo puede haber muchas.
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

    /// <summary>Lado máximo, en píxeles, de una textura en la GPU.</summary>
    public const int MaxTextureSize = 2048;

    private readonly ImageLoader _loader;
    private readonly ModelTextureLoader? _modelTextures;
    private readonly Dictionary<ModelTextureReference, Entry> _modelEntries = [];

    // En Windows, "C:\Imagen.png" y "c:\imagen.PNG" son el mismo archivo.
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    /// <param name="loader">Cómo leer una imagen de una ruta (en el editor, <c>ImageFile.TryLoad</c>).</param>
    /// <param name="modelTextures">Cómo leer la imagen de una textura de un modelo; sin él, esas texturas se ven con la de aviso.</param>
    public TextureCache(ImageLoader loader, ModelTextureLoader? modelTextures = null)
    {
        ArgumentNullException.ThrowIfNull(loader);

        _loader = loader;
        _modelTextures = modelTextures;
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

    /// <summary>
    /// Número de texturas (rutas de archivos y texturas de modelos) que se han intentado leer, con éxito o no, desde la última
    /// vez que se vació.
    /// </summary>
    public int Count => _entries.Count + _modelEntries.Count;

    /// <summary>Número de imágenes leídas y subidas a la GPU.</summary>
    public int LoadedCount => _entries.Values.Concat(_modelEntries.Values).Count(entry => entry.Texture is not null);

    /// <summary>Número de imágenes que se redujeron al subirlas, por pasar de <see cref="MaxTextureSize"/>.</summary>
    public int ReducedCount { get; private set; }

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

        foreach (Entry entry in _modelEntries.Values)
        {
            entry.Texture?.Dispose();
        }

        _modelEntries.Clear();
        ReducedCount = 0;
    }

    /// <summary>Olvida las texturas de un modelo (por ejemplo, al importarlo otra vez, porque el archivo pudo cambiar).</summary>
    public void ForgetModel(string modelPath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(modelPath);

        foreach (ModelTextureReference reference in _modelEntries.Keys.Where(r => string.Equals(r.ModelPath, modelPath, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            _modelEntries[reference].Texture?.Dispose();
            _modelEntries.Remove(reference);
        }
    }

    /// <summary>La textura de un modelo: la blanca si es <c>null</c>, su imagen si se pudo leer y la de aviso si no.</summary>
    public Texture2D Get(ModelTextureReference? reference)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return reference is null ? White : GetModelEntry(reference).Texture ?? Warning;
    }

    /// <summary>Por qué no se pudo leer la imagen de una textura de un modelo, o <c>null</c> si se leyó.</summary>
    public string? GetProblem(ModelTextureReference reference)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reference);
        return GetModelEntry(reference).Problem;
    }

    private Entry GetModelEntry(ModelTextureReference reference)
    {
        if (_modelEntries.TryGetValue(reference, out Entry entry))
        {
            return entry;
        }

        ModelTextureLoadResult result = _modelTextures?.Invoke(reference)
            ?? ModelTextureLoadResult.Failed($"No se pudo leer la textura {reference.Texture} del modelo '{reference.ModelPath}'.");
        if (result.Image is ImageData image)
        {
            entry = new Entry(Texture2D.FromImage(Reduce(image), result.Sampling), null);
        }
        else
        {
            string problem = result.Problem ?? $"No se pudo leer la textura {reference.Texture} del modelo '{reference.ModelPath}'.";
            Log.Warning(problem);
            entry = new Entry(null, problem);
        }

        _modelEntries.Add(reference, entry);
        return entry;
    }

    // Reduce a la mitad hasta que quepa en MaxTextureSize (y lo apunta).
    private ImageData Reduce(ImageData image)
    {
        ImageData fitted = image.FitWithin(MaxTextureSize);
        if (!ReferenceEquals(fitted, image))
        {
            ReducedCount++;
        }

        return fitted;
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
            entry = new Entry(Texture2D.FromImage(Reduce(image)), null);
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
