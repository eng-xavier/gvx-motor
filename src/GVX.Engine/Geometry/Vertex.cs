using System.Numerics;
using System.Runtime.InteropServices;

namespace GVX.Engine.Geometry;

/// <summary>
/// Un vértice tal como lo recibe la GPU: posición seguida de color, sin huecos entre campos.
/// Rendering copia estos bytes tal cual a la memoria de vídeo, por eso la disposición es fija.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Vertex
{
    /// <summary>Byte donde empieza <see cref="Position"/> dentro del vértice.</summary>
    public const int PositionOffset = 0;

    /// <summary>Byte donde empieza <see cref="Color"/> dentro del vértice (después de 3 floats de 4 bytes).</summary>
    public const int ColorOffset = 12;

    /// <summary>Tamaño total de un vértice en bytes: dos Vector3 de 12 bytes.</summary>
    public const int SizeInBytes = 24;

    /// <summary>Posición (x, y, z).</summary>
    public readonly Vector3 Position;

    /// <summary>Color (rojo, verde, azul), cada componente de 0 a 1.</summary>
    public readonly Vector3 Color;

    public Vertex(Vector3 position, Vector3 color)
    {
        Position = position;
        Color = color;
    }
}
