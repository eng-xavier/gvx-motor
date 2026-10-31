using System.Numerics;

namespace GVX.Engine.Geometry;

/// <summary>Generadores de mallas básicas.</summary>
public static class Primitives
{
    /// <summary>
    /// Color de cada cara del cubo, en el orden +X, -X, +Y, -Y, +Z, -Z.
    /// Cada cara tiene un color propio para que se perciba la forma 3D aunque aún no haya iluminación.
    /// </summary>
    public static IReadOnlyList<Vector3> CubeFaceColors { get; } =
    [
        new(0.91f, 0.30f, 0.24f), // +X: rojo
        new(0.95f, 0.61f, 0.07f), // -X: naranja
        new(0.18f, 0.80f, 0.44f), // +Y: verde
        new(0.95f, 0.77f, 0.06f), // -Y: amarillo
        new(0.20f, 0.60f, 0.86f), // +Z: azul
        new(0.61f, 0.35f, 0.71f), // -Z: morado
    ];

    /// <summary>Color de las líneas normales de la cuadrícula: gris.</summary>
    public static Vector3 GridLineColor { get; } = new(0.36f, 0.38f, 0.44f);

    /// <summary>Color del eje X en la cuadrícula: rojo.</summary>
    public static Vector3 GridAxisXColor { get; } = new(0.90f, 0.20f, 0.20f);

    /// <summary>Color del eje Z en la cuadrícula: azul.</summary>
    public static Vector3 GridAxisZColor { get; } = new(0.20f, 0.45f, 0.95f);

    // Cada cara se describe con su dirección hacia fuera (normal) y dos ejes U y V sobre la cara,
    // elegidos de forma que U x V = normal. Así los vértices recorren la cara en sentido antihorario
    // vistos desde fuera, que es lo que OpenGL considera la cara delantera.
    private static readonly (Vector3 Normal, Vector3 U, Vector3 V)[] CubeFaces =
    [
        (Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY),
        (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
        (Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ),
        (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
        (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
        (-Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY),
    ];

    /// <summary>
    /// Triángulo con un vértice rojo, uno verde y uno azul. Las posiciones están en coordenadas
    /// normalizadas de OpenGL (de -1 a 1 en cada eje): con matrices identidad se ve como en la Fase 3A.
    /// Los vértices van en sentido antihorario, que OpenGL considera la cara delantera.
    /// </summary>
    public static MeshData CreateTriangle()
    {
        Vertex[] vertices =
        [
            new(new Vector3(-0.6f, -0.5f, 0f), new Vector3(1f, 0f, 0f)), // abajo a la izquierda: rojo
            new(new Vector3(0.6f, -0.5f, 0f), new Vector3(0f, 1f, 0f)),  // abajo a la derecha: verde
            new(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0f, 1f)),     // arriba: azul
        ];

        uint[] indices = [0, 1, 2];

        return new MeshData(vertices, indices);
    }

    /// <summary>
    /// Cubo centrado en el origen con 24 vértices (4 por cara) y 36 índices (2 triángulos por cara).
    /// Las caras no comparten vértices porque cada una tiene su propio color.
    /// </summary>
    /// <param name="size">Longitud de cada arista.</param>
    public static MeshData CreateCube(float size = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        float half = size / 2f;
        var vertices = new Vertex[CubeFaces.Length * 4];
        var indices = new uint[CubeFaces.Length * 6];

        for (int face = 0; face < CubeFaces.Length; face++)
        {
            (Vector3 normal, Vector3 u, Vector3 v) = CubeFaces[face];
            Vector3 center = normal * half;
            Vector3 color = CubeFaceColors[face];
            int first = face * 4;

            // Esquinas en sentido antihorario: abajo-izquierda, abajo-derecha, arriba-derecha, arriba-izquierda.
            vertices[first + 0] = new Vertex(center + ((-u - v) * half), color);
            vertices[first + 1] = new Vertex(center + ((u - v) * half), color);
            vertices[first + 2] = new Vertex(center + ((u + v) * half), color);
            vertices[first + 3] = new Vertex(center + ((-u + v) * half), color);

            // Dos triángulos por cara: (0, 1, 2) y (0, 2, 3).
            int index = face * 6;
            indices[index + 0] = (uint)first;
            indices[index + 1] = (uint)(first + 1);
            indices[index + 2] = (uint)(first + 2);
            indices[index + 3] = (uint)first;
            indices[index + 4] = (uint)(first + 2);
            indices[index + 5] = (uint)(first + 3);
        }

        return new MeshData(vertices, indices);
    }

    /// <summary>
    /// Cuadrícula en el suelo (plano XZ, con Y = 0) centrada en el origen, hecha de líneas: grises en general,
    /// y roja y azul las que coinciden con los ejes X y Z.
    /// </summary>
    /// <param name="halfSize">Número de celdas desde el origen hasta cada borde.</param>
    /// <param name="spacing">Separación entre líneas.</param>
    public static MeshData CreateGrid(int halfSize = 10, float spacing = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(halfSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacing);

        float extent = halfSize * spacing;
        int lineCount = 2 * ((2 * halfSize) + 1);
        var vertices = new Vertex[lineCount * 2];
        var indices = new uint[lineCount * 2];
        int next = 0;

        void AddLine(Vector3 from, Vector3 to, Vector3 color)
        {
            vertices[next] = new Vertex(from, color);
            indices[next] = (uint)next;
            next++;
            vertices[next] = new Vertex(to, color);
            indices[next] = (uint)next;
            next++;
        }

        // Los ejes van primero: si dos líneas se cruzan con igual profundidad, se conserva la que llegó antes.
        AddLine(new Vector3(-extent, 0f, 0f), new Vector3(extent, 0f, 0f), GridAxisXColor);
        AddLine(new Vector3(0f, 0f, -extent), new Vector3(0f, 0f, extent), GridAxisZColor);

        for (int i = -halfSize; i <= halfSize; i++)
        {
            if (i == 0)
            {
                continue;
            }

            float offset = i * spacing;
            AddLine(new Vector3(-extent, 0f, offset), new Vector3(extent, 0f, offset), GridLineColor);
            AddLine(new Vector3(offset, 0f, -extent), new Vector3(offset, 0f, extent), GridLineColor);
        }

        return new MeshData(vertices, indices, MeshTopology.Lines);
    }
}
