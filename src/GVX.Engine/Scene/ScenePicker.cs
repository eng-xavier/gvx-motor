using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Engine.Scene;

/// <summary>
/// Averigua qué objeto hay bajo un punto de la imagen, lanzando un rayo contra los triángulos de la escena. Sigue las
/// mismas reglas que el dibujo: se ve lo que está más cerca, y las caras traseras no cuentan (salvo en los materiales de
/// doble cara).
/// </summary>
public static class ScenePicker
{
    // Por debajo de este valor, el rayo va paralelo al triángulo.
    private const float ParallelTolerance = 1e-9f;

    /// <summary>El objeto más cercano que toca el rayo, o <c>null</c> si no toca ninguno.</summary>
    public static GameObject? Pick(GameScene scene, Ray ray) => Raycast(scene, ray)?.Object;

    /// <summary>
    /// El objeto más cercano que toca el rayo y a qué distancia del origen (en unidades del mundo si la dirección mide 1), o
    /// <c>null</c> si no toca ninguno. Con las mismas reglas que <see cref="Pick"/>.
    /// </summary>
    /// <param name="scene">La escena.</param>
    /// <param name="ray">El rayo.</param>
    /// <param name="ignore">Un objeto que no cuenta (por ejemplo, el que recibe una sombra), o <c>null</c>.</param>
    public static (GameObject Object, float Distance)? Raycast(GameScene scene, Ray ray, GameObject? ignore = null)
    {
        ArgumentNullException.ThrowIfNull(scene);

        GameObject? nearest = null;
        float nearestDistance = float.PositiveInfinity;

        foreach (GameObject gameObject in scene.Objects)
        {
            if (!ReferenceEquals(gameObject, ignore) &&
                gameObject.GetComponent<MeshRenderer>() is MeshRenderer meshRenderer &&
                IntersectMesh(meshRenderer.Mesh, gameObject.WorldMatrix, ray, meshRenderer.Material.DoubleSided) is float distance &&
                distance < nearestDistance)
            {
                nearest = gameObject;
                nearestDistance = distance;
            }
        }

        return nearest is null ? null : (nearest, nearestDistance);
    }

    /// <summary>Distancia hasta el triángulo más cercano de una malla, o <c>null</c> si el rayo no toca ninguno.</summary>
    private static float? IntersectMesh(MeshData mesh, Matrix4x4 world, Ray ray, bool doubleSided)
    {
        if (mesh.Topology != MeshTopology.Triangles)
        {
            return null;
        }

        ReadOnlySpan<Vertex> vertices = mesh.Vertices;
        ReadOnlySpan<uint> indices = mesh.Indices;
        bool mirrored = Transform.IsMirrored(world);
        float? nearest = null;

        for (int i = 0; i < indices.Length; i += 3)
        {
            Vector3 a = Vector3.Transform(vertices[(int)indices[i]].Position, world);
            Vector3 b = Vector3.Transform(vertices[(int)indices[i + 1]].Position, world);
            Vector3 c = Vector3.Transform(vertices[(int)indices[i + 2]].Position, world);

            if (Intersect(a, b, c, mirrored, doubleSided, ray) is float distance && (nearest is null || distance < nearest))
            {
                nearest = distance;
            }
        }

        return nearest;
    }

    /// <summary>Algoritmo de Möller-Trumbore, descartando la cara trasera igual que al dibujar (salvo en un material de doble cara).</summary>
    private static float? Intersect(Vector3 a, Vector3 b, Vector3 c, bool mirrored, bool doubleSided, Ray ray)
    {
        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;
        Vector3 p = Vector3.Cross(ray.Direction, edge2);
        float determinant = Vector3.Dot(edge1, p);

        // Positivo: los vértices se ven en sentido antihorario desde el rayo. En un objeto reflejado, al revés.
        float facing = doubleSided ? MathF.Abs(determinant) : mirrored ? -determinant : determinant;
        if (facing < ParallelTolerance)
        {
            return null;
        }

        Vector3 fromA = ray.Origin - a;
        float u = Vector3.Dot(fromA, p) / determinant;
        if (u is < 0f or > 1f)
        {
            return null;
        }

        Vector3 q = Vector3.Cross(fromA, edge1);
        float v = Vector3.Dot(ray.Direction, q) / determinant;
        if (v < 0f || u + v > 1f)
        {
            return null;
        }

        float distance = Vector3.Dot(edge2, q) / determinant;
        return distance > 0f ? distance : null;
    }
}
