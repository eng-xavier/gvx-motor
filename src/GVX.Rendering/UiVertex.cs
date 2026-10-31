using System.Numerics;
using System.Runtime.InteropServices;

namespace GVX.Rendering;

/// <summary>
/// Un vértice de la interfaz tal como lo recibe la GPU: posición en píxeles, coordenada de textura y color.
/// Quien genere la interfaz debe entregar sus vértices con esta misma disposición de bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiVertex
{
    /// <summary>Byte donde empieza <see cref="Position"/> dentro del vértice.</summary>
    public const int PositionOffset = 0;

    /// <summary>Byte donde empieza <see cref="TexCoord"/> (después de 2 floats de 4 bytes).</summary>
    public const int TexCoordOffset = 8;

    /// <summary>Byte donde empieza <see cref="Color"/> (después de 4 floats de 4 bytes).</summary>
    public const int ColorOffset = 16;

    /// <summary>Tamaño total de un vértice en bytes: dos Vector2 de 8 bytes y un color de 4.</summary>
    public const int SizeInBytes = 20;

    /// <summary>Posición en píxeles de ventana, con el origen arriba a la izquierda.</summary>
    public readonly Vector2 Position;

    /// <summary>Coordenada de textura, de 0 a 1.</summary>
    public readonly Vector2 TexCoord;

    /// <summary>Color con un byte por canal, en el orden rojo, verde, azul y alfa.</summary>
    public readonly uint Color;

    public UiVertex(Vector2 position, Vector2 texCoord, uint color)
    {
        Position = position;
        TexCoord = texCoord;
        Color = color;
    }
}
