namespace GVX.Engine.Geometry;

/// <summary>
/// Una malla en la memoria del procesador: la lista de vértices y la lista de índices que los
/// agrupa de tres en tres para formar triángulos. Rendering la sube a la GPU.
/// </summary>
public sealed class MeshData
{
    private readonly Vertex[] _vertices;
    private readonly uint[] _indices;

    /// <exception cref="ArgumentException">Si la malla no forma triángulos válidos.</exception>
    public MeshData(Vertex[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);

        if (vertices.Length == 0)
        {
            throw new ArgumentException("La malla necesita al menos un vértice.", nameof(vertices));
        }

        if (indices.Length == 0 || indices.Length % 3 != 0)
        {
            throw new ArgumentException(
                $"El número de índices debe ser un múltiplo de 3 mayor que 0 (hay {indices.Length}).",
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
    }

    public ReadOnlySpan<Vertex> Vertices => _vertices;

    public ReadOnlySpan<uint> Indices => _indices;

    public int VertexCount => _vertices.Length;

    public int IndexCount => _indices.Length;

    public int TriangleCount => _indices.Length / 3;
}
