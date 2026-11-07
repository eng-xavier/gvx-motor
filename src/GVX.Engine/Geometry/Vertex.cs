using System.Numerics;
using System.Runtime.InteropServices;

namespace GVX.Engine.Geometry;

/// <summary>
/// Un vértice tal como lo recibe la GPU: posición, color y normal, sin huecos entre campos.
/// Rendering copia estos bytes tal cual a la memoria de vídeo, por eso la disposición es fija.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Vertex
{
    /// <summary>Byte donde empieza <see cref="Position"/> dentro del vértice.</summary>
    public const int PositionOffset = 0;

    /// <summary>Byte donde empieza <see cref="Color"/> dentro del vértice (después de 3 floats de 4 bytes).</summary>
    public const int ColorOffset = 12;

    /// <summary>Byte donde empieza <see cref="Normal"/> dentro del vértice (después de otros 3 floats).</summary>
    public const int NormalOffset = 24;

    /// <summary>Tamaño total de un vértice en bytes: tres Vector3 de 12 bytes.</summary>
    public const int SizeInBytes = 36;

    /// <summary>Posición (x, y, z).</summary>
    public readonly Vector3 Position;

    /// <summary>Color (rojo, verde, azul), cada componente de 0 a 1.</summary>
    public readonly Vector3 Color;

    /// <summary>
    /// Dirección hacia la que mira la superficie en este vértice, de longitud 1. La luz depende de ella. Las líneas no
    /// se iluminan y la dejan en cero.
    /// </summary>
    public readonly Vector3 Normal;

    /// <summary>Un vértice sin normal, para lo que no se ilumina: líneas y el triángulo de prueba.</summary>
    public Vertex(Vector3 position, Vector3 color)
        : this(position, color, Vector3.Zero)
    {
    }

    public Vertex(Vector3 position, Vector3 color, Vector3 normal)
    {
        Position = position;
        Color = color;
        Normal = normal;
    }
}
