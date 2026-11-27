using System.Numerics;
using GVX.Engine.Imaging;

namespace GVX.Engine.Scene;

/// <summary>Los valores de un material en un momento dado, para poder volver a ellos.</summary>
/// <param name="Color">Color de la superficie.</param>
/// <param name="Glossiness">Brillo, de 0 a 1.</param>
/// <param name="TexturePath">Ruta completa del archivo de la textura, o <c>null</c> si no tiene.</param>
public readonly record struct MaterialState(Vector3 Color, float Glossiness, string? TexturePath = null);

/// <summary>
/// Cómo responde la superficie de un objeto a la luz: su color, su textura y lo pulida que está. Cada
/// <see cref="MeshRenderer"/> tiene el suyo. El color final es el del vértice por el del material por el de la textura:
/// las formas básicas son blancas, así que lo deciden el material y la textura.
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

    public static Vector3 DefaultColor => Vector3.One;

    /// <summary>Color de la superficie, cada componente de 0 a 1. Con textura, la tiñe; en blanco, la deja tal cual.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si algún componente no es un número entre 0 y 1.</exception>
    public Vector3 Color
    {
        get => _color;
        set
        {
            if (!IsValidColor(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Cada componente del color debe estar entre 0 y 1.");
            }

            _color = value;
        }
    }

    /// <summary>
    /// De 0 (mate: sin reflejos) a 1 (pulido: un reflejo pequeño e intenso). Un solo número decide la intensidad y el
    /// tamaño del reflejo: menos realista que separarlos, pero más fácil de ajustar.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si no es un número entre 0 y 1.</exception>
    public float Glossiness
    {
        get => _glossiness;
        set
        {
            if (!(value >= 0f && value <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "El brillo debe estar entre 0 y 1.");
            }

            _glossiness = value;
        }
    }

    /// <summary>
    /// La imagen que cubre la superficie: la ruta completa de su archivo, o <c>null</c> si no tiene. El material guarda
    /// solo la ruta; quien dibuja lee el archivo. Si el archivo falta o está dañado, la ruta se conserva y el objeto se
    /// dibuja con una textura de aviso.
    /// </summary>
    /// <exception cref="ArgumentException">Si la ruta no sirve como textura (ver <see cref="TexturePaths"/>).</exception>
    public string? TexturePath
    {
        get => _texturePath;
        set
        {
            if (value is not null && TexturePaths.DescribeProblem(value) is string problem)
            {
                throw new ArgumentException($"No se puede usar esa textura: {problem}.", nameof(value));
            }

            _texturePath = value;
        }
    }

    /// <summary>Intensidad del reflejo: tanta como el brillo.</summary>
    public float SpecularStrength => _glossiness;

    /// <summary>Exponente del reflejo, de 2 (amplio) a 256 (puntual). Cuanto mayor, más pequeño y concentrado.</summary>
    public float SpecularExponent => MathF.Pow(2f, MinExponentPower + (ExponentPowerRange * _glossiness));

    /// <summary>Indica si un color tiene sus tres componentes entre 0 y 1.</summary>
    public static bool IsValidColor(Vector3 color) =>
        color.X >= 0f && color.X <= 1f && color.Y >= 0f && color.Y <= 1f && color.Z >= 0f && color.Z <= 1f;

    public MaterialState Capture() => new(_color, _glossiness, _texturePath);

    /// <summary>Vuelve a unos valores guardados. Si alguno no es válido, el material no cambia.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si el color o el brillo no son válidos.</exception>
    /// <exception cref="ArgumentException">Si la ruta de la textura no es válida.</exception>
    public void Restore(MaterialState state)
    {
        MaterialState previous = Capture();
        try
        {
            Color = state.Color;
            Glossiness = state.Glossiness;
            TexturePath = state.TexturePath;
        }
        catch (ArgumentException)
        {
            _color = previous.Color;
            _glossiness = previous.Glossiness;
            _texturePath = previous.TexturePath;
            throw;
        }
    }
}
