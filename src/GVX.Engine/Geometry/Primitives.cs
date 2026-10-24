using System.Numerics;

namespace GVX.Engine.Geometry;

/// <summary>Generadores de mallas básicas.</summary>
public static class Primitives
{
    /// <summary>
    /// Triángulo con un vértice rojo, uno verde y uno azul. Las posiciones están en coordenadas
    /// normalizadas de OpenGL (de -1 a 1 en cada eje), así que se dibuja sin cámara ni matrices.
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
}
