using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Engine.Scene;

/// <summary>Las formas básicas que se pueden crear desde el editor.</summary>
public enum PrimitiveShape
{
    Cube,
    Plane,
    Sphere,
}

/// <summary>
/// Lo que el editor hace con una escena: crear formas, seleccionar y eliminar. No sabe nada de la interfaz: el menú,
/// la tecla Supr y la prueba de humo usan este mismo camino.
/// </summary>
public sealed class SceneEditor
{
    // Separación entre un objeto nuevo y los que ya hay: algo más que la arista del cubo.
    private static readonly Vector3 FreeSpotStep = new(1.5f, 0f, 0f);

    // Una sola malla por forma: los objetos solo las leen, así que todos pueden compartirla.
    private static readonly MeshData CubeMesh = Primitives.CreateCube();
    private static readonly MeshData PlaneMesh = Primitives.CreatePlane();
    private static readonly MeshData SphereMesh = Primitives.CreateSphere();

    private GameObject? _selected;

    public GameScene Scene { get; } = new();

    /// <summary>El objeto seleccionado. Si se quitó de la escena, deja de estarlo.</summary>
    public GameObject? Selected => _selected?.Scene is null ? null : _selected;

    /// <summary>Selecciona un objeto de esta escena, o ninguno con <c>null</c>.</summary>
    /// <exception cref="ArgumentException">Si el objeto no está en esta escena.</exception>
    public void Select(GameObject? gameObject)
    {
        if (gameObject is not null && !ReferenceEquals(gameObject.Scene, Scene))
        {
            throw new ArgumentException($"El objeto '{gameObject.Name}' no está en esta escena.", nameof(gameObject));
        }

        _selected = gameObject;
    }

    /// <summary>Crea una forma básica en el primer punto libre desde <paramref name="near"/> y la selecciona.</summary>
    public GameObject CreatePrimitive(PrimitiveShape shape, Vector3 near)
    {
        (string name, MeshData mesh) = shape switch
        {
            PrimitiveShape.Cube => ("Cubo", CubeMesh),
            PrimitiveShape.Plane => ("Plano", PlaneMesh),
            PrimitiveShape.Sphere => ("Esfera", SphereMesh),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "Forma desconocida."),
        };

        // El punto se busca antes de crear el objeto: si no, nacería en el origen y podría ocupar el sitio.
        Vector3 position = Scene.FindFreeSpot(near, FreeSpotStep);

        GameObject gameObject = Scene.CreateObject(Scene.CreateUniqueName(name));
        gameObject.Transform.Position = position;
        gameObject.AddComponent(new MeshRenderer(mesh));
        _selected = gameObject;
        return gameObject;
    }

    /// <summary>
    /// Crea un objeto sin malla en el punto indicado y lo selecciona. No se ve, pero agrupa: lo que cuelga de él se
    /// mueve con él. Puede coincidir con otro objeto, porque no tapa a nadie.
    /// </summary>
    public GameObject CreateEmpty(Vector3 position)
    {
        GameObject gameObject = Scene.CreateObject(Scene.CreateUniqueName("Vacío"));
        gameObject.Transform.Position = position;
        _selected = gameObject;
        return gameObject;
    }

    /// <summary>Elimina el objeto seleccionado, con todo lo que cuelga de él.</summary>
    /// <returns>El objeto eliminado, o <c>null</c> si no había ninguno seleccionado.</returns>
    public GameObject? DeleteSelected()
    {
        GameObject? selected = Selected;
        if (selected is not null)
        {
            Scene.Remove(selected);
        }

        return selected;
    }
}
