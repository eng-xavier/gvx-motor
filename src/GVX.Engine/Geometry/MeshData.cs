using System.Numerics;

namespace GVX.Engine.Geometry;

/// <summary>
/// Una malla en la memoria del procesador: la lista de vértices y la lista de índices que los agrupa
/// en triángulos o en líneas, según su <see cref="Topology"/>. Rendering la sube a la GPU.
/// </summary>
public sealed class MeshData
{
    private readonly Vertex[] _vertices;
    private readonly uint[] _indices;

    /// <exception cref="ArgumentException">Si los índices no forman figuras completas y válidas.</exception>
    public MeshData(Vertex[] vertices, uint[] indices, MeshTopology topology = MeshTopology.Triangles)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);

        int indicesPerFigure = topology switch
        {
            MeshTopology.Triangles => 3,
            MeshTopology.Lines => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(topology), topology, "Tipo de malla desconocido."),
        };

        if (vertices.Length == 0)
        {
            throw new ArgumentException("La malla necesita al menos un vértice.", nameof(vertices));
        }

        if (indices.Length == 0 || indices.Length % indicesPerFigure != 0)
        {
            throw new ArgumentException(
                $"El número de índices debe ser un múltiplo de {indicesPerFigure} mayor que 0 (hay {indices.Length}).",
                nameof(indices));
        }

        foreach (uint index in indices)
        {
            if (index >= vertices.Length)
            {
                throw new ArgumentException(
                    $"El índice {index} apunta fuera de la lista de vértices (hay {vertices.Length}).",
                    nameof(indices));
            }
        }

        // Copias propias: si quien creó la malla modifica sus arreglos después, la malla no cambia.
        _vertices = (Vertex[])vertices.Clone();
        _indices = (uint[])indices.Clone();
        Topology = topology;

        BoundsMin = vertices[0].Position;
        BoundsMax = vertices[0].Position;
        foreach (Vertex vertex in vertices)
        {
            BoundsMin = Vector3.Min(BoundsMin, vertex.Position);
            BoundsMax = Vector3.Max(BoundsMax, vertex.Position);
        }
    }

    public MeshTopology Topology { get; }

    /// <summary>Esquina menor de la caja que envuelve a todos los vértices.</summary>
    public Vector3 BoundsMin { get; }

    /// <summary>Esquina mayor de la caja que envuelve a todos los vértices.</summary>
    public Vector3 BoundsMax { get; }

    public ReadOnlySpan<Vertex> Vertices => _vertices;

    public ReadOnlySpan<uint> Indices => _indices;

    public int VertexCount => _vertices.Length;

    public int IndexCount => _indices.Length;

    /// <summary>Número de triángulos; 0 si la malla es de líneas.</summary>
    public int TriangleCount => Topology == MeshTopology.Triangles ? _indices.Length / 3 : 0;

    /// <summary>Número de líneas; 0 si la malla es de triángulos.</summary>
    public int LineCount => Topology == MeshTopology.Lines ? _indices.Length / 2 : 0;
}
