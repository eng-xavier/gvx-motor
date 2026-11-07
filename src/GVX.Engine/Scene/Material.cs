using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>Los valores de un material en un momento dado, para poder volver a ellos.</summary>
public readonly record struct MaterialState(Vector3 Color, float Glossiness);

/// <summary>
/// Cómo responde la superficie de un objeto a la luz: su color y lo pulida que está. Cada <see cref="MeshRenderer"/> tiene
/// el suyo. El color se multiplica por el de cada vértice: con el blanco por defecto, el cubo conserva sus caras de colores.
/// </summary>
public sealed class Material
{
    public const float DefaultGlossiness = 0.25f;

    // Exponente del reflejo (Blinn-Phong) con brillo 0 y con brillo 1: de un reflejo amplio y suave a uno pequeño e intenso.
    private const float MinExponentPower = 1f;
    private const float ExponentPowerRange = 7f;

    private Vector3 _color = DefaultColor;
    private float _glossiness = DefaultGlossiness;

    public static Vector3 DefaultColor => Vector3.One;

    /// <summary>Color de la superficie, cada componente de 0 a 1.</summary>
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

    /// <summary>Intensidad del reflejo: tanta como el brillo.</summary>
    public float SpecularStrength => _glossiness;

    /// <summary>Exponente del reflejo, de 2 (amplio) a 256 (puntual). Cuanto mayor, más pequeño y concentrado.</summary>
    public float SpecularExponent => MathF.Pow(2f, MinExponentPower + (ExponentPowerRange * _glossiness));

    /// <summary>Indica si un color tiene sus tres componentes entre 0 y 1.</summary>
    public static bool IsValidColor(Vector3 color) =>
        color.X >= 0f && color.X <= 1f && color.Y >= 0f && color.Y <= 1f && color.Z >= 0f && color.Z <= 1f;

    public MaterialState Capture() => new(_color, _glossiness);

    /// <exception cref="ArgumentOutOfRangeException">Si algún valor no es válido.</exception>
    public void Restore(MaterialState state)
    {
        Color = state.Color;
        Glossiness = state.Glossiness;
    }
}
