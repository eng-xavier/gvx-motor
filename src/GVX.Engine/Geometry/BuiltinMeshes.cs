using System.Diagnostics.CodeAnalysis;

namespace GVX.Engine.Geometry;

/// <summary>
/// Las mallas de las formas básicas: una de cada, compartida por todos los objetos que la usan. Cada una tiene una clave
/// fija, que es lo que se escribe al guardar una escena: el archivo dice "cube" en lugar de copiar sus vértices.
/// </summary>
public static class BuiltinMeshes
{
    public const string CubeKey = "cube";
    public const string PlaneKey = "plane";
    public const string SphereKey = "sphere";

    // Los objetos solo leen su malla, así que todos pueden compartir la misma.
    public static MeshData Cube { get; } = Primitives.CreateCube();

    public static MeshData Plane { get; } = Primitives.CreatePlane();

    public static MeshData Sphere { get; } = Primitives.CreateSphere();

    /// <summary>Todas las claves, en el orden del menú Crear.</summary>
    public static IReadOnlyList<string> Keys { get; } = [CubeKey, PlaneKey, SphereKey];

    /// <summary>La malla de una clave. Distingue mayúsculas: "Cube" no es una clave.</summary>
    /// <returns><c>false</c> si la clave no es de ninguna forma básica.</returns>
    public static bool TryGet(string key, [NotNullWhen(true)] out MeshData? mesh)
    {
        mesh = key switch
        {
            CubeKey => Cube,
            PlaneKey => Plane,
            SphereKey => Sphere,
            _ => null,
        };

        return mesh is not null;
    }

    /// <summary>
    /// La clave de una malla. Solo la tienen estas mismas instancias: una malla creada aparte, aunque sea un cubo igual,
    /// no es una forma básica.
    /// </summary>
    /// <returns><c>false</c> si la malla no es una de las formas básicas.</returns>
    public static bool TryGetKey(MeshData mesh, [NotNullWhen(true)] out string? key)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        key = ReferenceEquals(mesh, Cube) ? CubeKey
            : ReferenceEquals(mesh, Plane) ? PlaneKey
            : ReferenceEquals(mesh, Sphere) ? SphereKey
            : null;

        return key is not null;
    }
}
