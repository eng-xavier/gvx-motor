using System.Numerics;
using GVX.Engine.Imaging;
using GVX.Engine.Models;

namespace GVX.Engine.Scene;

/// <summary>Los valores de un material en un momento dado, para poder volver a ellos.</summary>
/// <param name="Color">Color de la superficie.</param>
/// <param name="Glossiness">Brillo, de 0 a 1.</param>
/// <param name="TexturePath">Ruta completa del archivo de la textura, o <c>null</c> si no tiene (o si es de un modelo).</param>
/// <param name="ModelTexture">La textura, si viene de un modelo; <c>null</c> si no.</param>
/// <param name="Emission">Luz propia, de 0 a 1 por componente.</param>
/// <param name="EmissionTexture">La imagen de la luz propia (solo de modelos), o <c>null</c>.</param>
/// <param name="DoubleSided">Si se ven las dos caras.</param>
/// <param name="AlphaCutoff">Recorte por opacidad, de 0 a 1, o <c>null</c> si es opaco.</param>
public readonly record struct MaterialState(
    Vector3 Color,
    float Glossiness,
    string? TexturePath = null,
    ModelTextureReference? ModelTexture = null,
    Vector3 Emission = default,
    ModelTextureReference? EmissionTexture = null,
    bool DoubleSided = false,
    float? AlphaCutoff = null);

/// <summary>
/// Cómo responde la superficie de un objeto a la luz: su color, su textura, lo pulida que está, si brilla con luz propia
/// (emisión), si se ven sus dos caras y si tiene partes recortadas. Cada <see cref="MeshRenderer"/> tiene el suyo. El color
/// final es el del vértice por el del material por el de la textura, iluminado, más la emisión.
/// </summary>
public sealed class Material
{
    public const float DefaultGlossiness = 0.25f;

    // Exponente del reflejo (Blinn-Phong) con brillo 0 y con brillo 1: de un reflejo amplio y suave a uno pequeño e intenso.
    private const float MinExponentPower = 1f;
    private const float ExponentPowerRange = 7f;

    private Vector3 _color = DefaultColor;
    private float _glossiness = DefaultGlossiness;
    private string? _texturePath;
    private ModelTextureReference? _modelTexture;
    private Vector3 _emission;
    private ModelTextureReference? _emissionTexture;
    private bool _doubleSided;
    private float? _alphaCutoff;

    public static Vector3 DefaultColor => Vector3.One;

    /// <summary>Color de la superficie, cada componente de 0 a 1. Con textura, la tiñe; en blanco, la deja tal cual.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si algún componente no es un número entre 0 y 1.</exception>
    public Vector3 Color
    {
        get => _color;
        set => _color = IsValidColor(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Cada componente del color debe estar entre 0 y 1.");
    }

    /// <summary>
    /// De 0 (mate: sin reflejos) a 1 (pulido: un reflejo pequeño e intenso). Un solo número decide la intensidad y el
    /// tamaño del reflejo: menos realista que separarlos, pero más fácil de ajustar.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si no es un número entre 0 y 1.</exception>
    public float Glossiness
    {
        get => _glossiness;
        set => _glossiness = value >= 0f && value <= 1f
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "El brillo debe estar entre 0 y 1.");
    }

    /// <summary>
    /// La imagen que cubre la superficie, si es un archivo: su ruta completa, o <c>null</c>. El material guarda solo la ruta;
    /// quien dibuja lee el archivo. Si falta o está dañado, la ruta se conserva y el objeto se dibuja con una textura de
    /// aviso. Un material tiene una sola textura: esta o la de un modelo (<see cref="ModelTexture"/>).
    /// </summary>
    /// <exception cref="ArgumentException">Si la ruta no sirve como textura (ver <see cref="TexturePaths"/>) o ya tiene la de un modelo.</exception>
    public string? TexturePath
    {
        get => _texturePath;
        set
        {
            if (value is not null && TexturePaths.DescribeProblem(value) is string problem)
            {
                throw new ArgumentException($"No se puede usar esa textura: {problem}.", nameof(value));
            }

            if (value is not null && _modelTexture is not null)
            {
                throw new ArgumentException("El material ya tiene la textura de un modelo: hay que quitarla antes.", nameof(value));
            }

            _texturePath = value;
        }
    }

    /// <summary>La imagen que cubre la superficie, si viene de un modelo; <c>null</c> si no.</summary>
    /// <exception cref="ArgumentException">Si el material ya tiene una textura de archivo.</exception>
    public ModelTextureReference? ModelTexture
    {
        get => _modelTexture;
        set
        {
            if (value is not null && _texturePath is not null)
            {
                throw new ArgumentException("El material ya tiene una textura de archivo: hay que quitarla antes.", nameof(value));
            }

            _modelTexture = value;
        }
    }

    /// <summary>Si tiene alguna textura, de archivo o de un modelo.</summary>
    public bool HasTexture => _texturePath is not null || _modelTexture is not null;

    /// <summary>
    /// Luz propia, de 0 a 1 por componente: se suma al color iluminado, así que se ve igual con luz o sin ella (un neón, una
    /// pantalla). En negro, no hay.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si algún componente no es un número entre 0 y 1.</exception>
    public Vector3 Emission
    {
        get => _emission;
        set => _emission = IsValidColor(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Cada componente de la emisión debe estar entre 0 y 1.");
    }

    /// <summary>La imagen que multiplica a la emisión (solo de modelos), o <c>null</c>: entonces la emisión es de un solo color.</summary>
    public ModelTextureReference? EmissionTexture
    {
        get => _emissionTexture;
        set => _emissionTexture = value;
    }

    /// <summary>
    /// Si se ven las dos caras de cada triángulo (una hoja, un cartel). Sin esto, la cara de atrás no se dibuja ni se puede
    /// elegir con un clic.
    /// </summary>
    public bool DoubleSided
    {
        get => _doubleSided;
        set => _doubleSided = value;
    }

    /// <summary>
    /// Recorte por opacidad: los puntos cuya imagen tiene menos opacidad que este valor (de 0 a 1) no se dibujan, como el
    /// fondo de una hoja de árbol. <c>null</c>: el objeto es opaco y la opacidad de la imagen se ignora.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si no es <c>null</c> ni un número entre 0 y 1.</exception>
    public float? AlphaCutoff
    {
        get => _alphaCutoff;
        set => _alphaCutoff = value is null or (>= 0f and <= 1f)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "El recorte debe estar entre 0 y 1.");
    }

    /// <summary>Intensidad del reflejo: tanta como el brillo.</summary>
    public float SpecularStrength => _glossiness;

    /// <summary>Exponente del reflejo, de 2 (amplio) a 256 (puntual). Cuanto mayor, más pequeño y concentrado.</summary>
    public float SpecularExponent => MathF.Pow(2f, MinExponentPower + (ExponentPowerRange * _glossiness));

    /// <summary>Indica si un color tiene sus tres componentes entre 0 y 1.</summary>
    public static bool IsValidColor(Vector3 color) =>
        color.X >= 0f && color.X <= 1f && color.Y >= 0f && color.Y <= 1f && color.Z >= 0f && color.Z <= 1f;

    public MaterialState Capture() =>
        new(_color, _glossiness, _texturePath, _modelTexture, _emission, _emissionTexture, _doubleSided, _alphaCutoff);

    /// <summary>Vuelve a unos valores guardados. Si alguno no es válido, el material no cambia.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si el color, el brillo, la emisión o el recorte no son válidos.</exception>
    /// <exception cref="ArgumentException">Si la ruta de la textura no es válida o hay dos texturas.</exception>
    public void Restore(MaterialState state)
    {
        MaterialState previous = Capture();
        try
        {
            _texturePath = null;
            _modelTexture = null;
            Color = state.Color;
            Glossiness = state.Glossiness;
            TexturePath = state.TexturePath;
            ModelTexture = state.ModelTexture;
            Emission = state.Emission;
            EmissionTexture = state.EmissionTexture;
            DoubleSided = state.DoubleSided;
            AlphaCutoff = state.AlphaCutoff;
        }
        catch (ArgumentException)
        {
            _color = previous.Color;
            _glossiness = previous.Glossiness;
            _texturePath = previous.TexturePath;
            _modelTexture = previous.ModelTexture;
            _emission = previous.Emission;
            _emissionTexture = previous.EmissionTexture;
            _doubleSided = previous.DoubleSided;
            _alphaCutoff = previous.AlphaCutoff;
            throw;
        }
    }
}
