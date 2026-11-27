using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;

namespace GVX.Engine.Models;

/// <summary>
/// Qué rutas sirven como archivo de modelo: las mismas reglas que una textura (ver <see cref="LocalFilePaths"/>), porque
/// también llegan dentro de archivos de escena que pudo escribir cualquiera.
/// </summary>
public static class ModelPaths
{
    private static readonly FileSubject Subject = new("el modelo", "del modelo", "modelo.glb");

    /// <summary>Explica por qué una ruta no sirve como modelo, o devuelve <c>null</c> si sirve.</summary>
    public static string? DescribeProblem(string? path) => LocalFilePaths.DescribeProblem(path, Subject);
}

/// <summary>
/// De dónde sale la malla de un objeto importado: el archivo del modelo y qué parte de qué malla. Es lo que guarda la
/// escena en lugar de los vértices; al abrirla, el modelo se vuelve a leer.
/// </summary>
public sealed record ModelMeshReference
{
    /// <param name="modelPath">Ruta completa del archivo del modelo.</param>
    /// <param name="mesh">Índice de la malla en el modelo.</param>
    /// <param name="primitive">Índice de la parte dentro de esa malla.</param>
    /// <exception cref="ArgumentException">Si la ruta no sirve (ver <see cref="ModelPaths"/>).</exception>
    /// <exception cref="ArgumentOutOfRangeException">Si algún índice es negativo.</exception>
    public ModelMeshReference(string modelPath, int mesh, int primitive)
    {
        if (ModelPaths.DescribeProblem(modelPath) is string problem)
        {
            throw new ArgumentException($"No se puede usar ese modelo: {problem}.", nameof(modelPath));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(mesh);
        ArgumentOutOfRangeException.ThrowIfNegative(primitive);

        ModelPath = modelPath;
        Mesh = mesh;
        Primitive = primitive;
    }

    public string ModelPath { get; }

    public int Mesh { get; }

    public int Primitive { get; }
}

/// <summary>
/// Una textura de un modelo: el archivo del modelo y el número de la textura dentro de él. Es lo que guarda un material
/// cuya imagen viene del modelo (una imagen dentro de un .glb no tiene ruta propia).
/// </summary>
public sealed record ModelTextureReference
{
    /// <param name="modelPath">Ruta completa del archivo del modelo.</param>
    /// <param name="texture">Índice de la textura en el modelo.</param>
    /// <exception cref="ArgumentException">Si la ruta no sirve (ver <see cref="ModelPaths"/>).</exception>
    /// <exception cref="ArgumentOutOfRangeException">Si el índice es negativo.</exception>
    public ModelTextureReference(string modelPath, int texture)
    {
        if (ModelPaths.DescribeProblem(modelPath) is string problem)
        {
            throw new ArgumentException($"No se puede usar ese modelo: {problem}.", nameof(modelPath));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(texture);
        ModelPath = modelPath;
        Texture = texture;
    }

    public string ModelPath { get; }

    public int Texture { get; }

    // En Windows, "C:\Robot.glb" y "c:\robot.GLB" son el mismo archivo.
    public bool Equals(ModelTextureReference? other) =>
        other is not null && Texture == other.Texture && string.Equals(ModelPath, other.ModelPath, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(ModelPath), Texture);
}

/// <summary>Lo que da un intento de leer la textura de un modelo: la imagen y cómo se lee, o por qué no se pudo.</summary>
/// <param name="Image">La imagen, o <c>null</c> si no se pudo leer.</param>
/// <param name="Problem">Por qué no se pudo leer, en español, o <c>null</c> si se leyó.</param>
/// <param name="Sampling">Repetición y filtro que pide el modelo.</param>
public readonly record struct ModelTextureLoadResult(ImageData? Image, string? Problem, TextureSampling Sampling)
{
    public static ModelTextureLoadResult Loaded(ImageData image, TextureSampling sampling)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new ModelTextureLoadResult(image, null, sampling);
    }

    public static ModelTextureLoadResult Failed(string problem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(problem);
        return new ModelTextureLoadResult(null, problem, TextureSampling.Default);
    }
}

/// <summary>Lee la imagen de una textura de un modelo. Como <see cref="ModelLoader"/>: un fallo es un resultado, no una excepción.</summary>
public delegate ModelTextureLoadResult ModelTextureLoader(ModelTextureReference texture);

/// <summary>Lo que da un intento de leer un modelo: el modelo, o la explicación de por qué no se pudo. Nunca las dos.</summary>
/// <param name="Model">El modelo, o <c>null</c> si no se pudo leer.</param>
/// <param name="Problem">Por qué no se pudo leer, en español y nombrando el archivo, o <c>null</c> si se leyó.</param>
public readonly record struct ModelLoadResult(ModelData? Model, string? Problem)
{
    public static ModelLoadResult Loaded(ModelData model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new ModelLoadResult(model, null);
    }

    public static ModelLoadResult Failed(string problem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(problem);
        return new ModelLoadResult(null, problem);
    }
}

/// <summary>
/// Lee el modelo de una ruta. El Engine no sabe leer archivos (eso es de Assets): quien lo necesita recibe una función de
/// este tipo. Un archivo que falta o está dañado no es una excepción, es un resultado.
/// </summary>
public delegate ModelLoadResult ModelLoader(string path);

/// <summary>
/// La malla con la que se ve un objeto cuyo modelo no se pudo leer al abrir la escena: un cubo de arista 1, que se dibuja
/// con la textura de aviso. El objeto conserva su referencia al modelo, así que guardar la escena no la pierde.
/// </summary>
public static class ModelPlaceholder
{
    public static MeshData Mesh { get; } = Primitives.CreateCube();

    /// <summary>Indica si una malla es la de un modelo que no se pudo leer.</summary>
    public static bool Is(MeshData mesh) => ReferenceEquals(mesh, Mesh);
}
