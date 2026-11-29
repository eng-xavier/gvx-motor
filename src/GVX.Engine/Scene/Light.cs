using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>Las clases de luz.</summary>
public enum LightKind
{
    /// <summary>Como el sol: llega desde muy lejos, con la misma dirección y fuerza a toda la escena.</summary>
    Directional,

    /// <summary>Como una bombilla: sale de un punto en todas direcciones y se apaga al llegar a su alcance.</summary>
    Point,
}

/// <summary>Los valores de una luz en un momento dado, para poder volver a ellos.</summary>
/// <param name="Kind">Direccional o puntual.</param>
/// <param name="Color">Color, de 0 a 1 por componente.</param>
/// <param name="Intensity">Intensidad.</param>
/// <param name="Range">Alcance de una puntual.</param>
/// <param name="CastsShadows">Si da sombra (de momento, solo las direccionales).</param>
public readonly record struct LightState(LightKind Kind, Vector3 Color, float Intensity, float Range, bool CastsShadows = false);

/// <summary>
/// Hace que un objeto ilumine la escena. Una luz direccional apunta hacia donde la gire su objeto; una puntual está donde
/// esté su objeto. Ninguna se ve: el editor dibuja un icono encima.
/// </summary>
public sealed class Light : Component
{
    public const float MaxIntensity = 100f;
    public const float DefaultRange = 10f;
    public const float MaxRange = 10_000f;

    private LightKind _kind;
    private Vector3 _color = Vector3.One;
    private float _intensity = 1f;
    private float _range = DefaultRange;

    public Light(LightKind kind)
    {
        Kind = kind;
    }

    /// <summary>Hacia dónde ilumina una luz direccional cuyo objeto no está girado: hacia abajo.</summary>
    public static Vector3 LocalDirection => -Vector3.UnitY;

    /// <exception cref="ArgumentOutOfRangeException">Si no es una clase de luz conocida.</exception>
    public LightKind Kind
    {
        get => _kind;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Clase de luz desconocida.");
            }

            _kind = value;
        }
    }

    /// <summary>Color de la luz, cada componente de 0 a 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si algún componente no es un número entre 0 y 1.</exception>
    public Vector3 Color
    {
        get => _color;
        set
        {
            if (!Material.IsValidColor(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Cada componente del color debe estar entre 0 y 1.");
            }

            _color = value;
        }
    }

    /// <summary>Cuánto ilumina: 0 apaga la luz y 1 es la fuerza normal. Se admite hasta <see cref="MaxIntensity"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si no es un número entre 0 y <see cref="MaxIntensity"/>.</exception>
    public float Intensity
    {
        get => _intensity;
        set
        {
            if (!(value >= 0f && value <= MaxIntensity))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"La intensidad debe estar entre 0 y {MaxIntensity}.");
            }

            _intensity = value;
        }
    }

    /// <summary>Distancia a la que una luz puntual deja de iluminar. Las direccionales no la usan.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si no es un número mayor que 0 y como mucho <see cref="MaxRange"/>.</exception>
    public float Range
    {
        get => _range;
        set
        {
            if (!(value > 0f && value <= MaxRange))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"El alcance debe ser mayor que 0 y como mucho {MaxRange}.");
            }

            _range = value;
        }
    }

    /// <summary>
    /// Hacia dónde viaja la luz de una direccional, en el mundo: <see cref="LocalDirection"/> girada como su objeto. Si el
    /// objeto está aplastado (escala 0) y no queda dirección, se usa la de sin girar.
    /// </summary>
    public Vector3 WorldDirection
    {
        get
        {
            Vector3 direction = Owner is null ? LocalDirection : Vector3.TransformNormal(LocalDirection, Owner.WorldMatrix);
            return direction.LengthSquared() > 1e-12f ? Vector3.Normalize(direction) : LocalDirection;
        }
    }

    /// <summary>
    /// Si los objetos tapan esta luz y dan sombra. De momento solo cuenta en las direccionales, y solo en una: la primera de
    /// la escena que la tenga (ver <see cref="Shadows"/>). Una luz nueva no da sombra; el editor la activa en las
    /// direccionales que crea.
    /// </summary>
    public bool CastsShadows { get; set; }

    /// <summary>Dónde está la luz, en el mundo. Es lo que importa en una puntual.</summary>
    public Vector3 WorldPosition => Owner?.WorldPosition ?? Vector3.Zero;

    public LightState Capture() => new(_kind, _color, _intensity, _range, CastsShadows);

    /// <exception cref="ArgumentOutOfRangeException">Si algún valor no es válido.</exception>
    public void Restore(LightState state)
    {
        Kind = state.Kind;
        Color = state.Color;
        Intensity = state.Intensity;
        Range = state.Range;
        CastsShadows = state.CastsShadows;
    }
}
