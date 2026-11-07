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
/// Lo que el editor hace con una escena: crear formas, seleccionar, eliminar, cambiar nombres, valores y padres, y
/// deshacerlo. No sabe nada de la interfaz: el menú, las teclas y la prueba de humo usan este mismo camino. Por eso cada
/// cambio que pasa por aquí se puede deshacer.
/// </summary>
public sealed class SceneEditor
{
    // Separación entre un objeto nuevo y los que ya hay: algo más que la arista del cubo.
    private static readonly Vector3 FreeSpotStep = new(1.5f, 0f, 0f);

    private GameObject? _selected;

    /// <summary>La escena que se edita. Cambia con <see cref="ReplaceScene"/>, al abrir otra o empezar una nueva.</summary>
    public GameScene Scene { get; private set; } = new();

    /// <summary>Lo que se puede deshacer y rehacer. Deshacer un cambio selecciona el objeto al que afecta.</summary>
    public EditHistory History { get; } = new();

    /// <summary>El objeto seleccionado. Si se quitó de la escena, deja de estarlo.</summary>
    public GameObject? Selected => _selected?.Scene is null ? null : _selected;

    /// <summary>
    /// Pasa a editar otra escena, ya cargada o recién creada. Lo de la anterior deja de tener sentido: no queda nada
    /// seleccionado ni nada que deshacer, y la nueva cuenta como sin cambios.
    /// </summary>
    public void ReplaceScene(GameScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        Scene = scene;
        _selected = null;
        History.Clear();
    }

    /// <summary>Selecciona un objeto de esta escena, o ninguno con <c>null</c>. Seleccionar no se deshace.</summary>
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
            PrimitiveShape.Cube => ("Cubo", BuiltinMeshes.Cube),
            PrimitiveShape.Plane => ("Plano", BuiltinMeshes.Plane),
            PrimitiveShape.Sphere => ("Esfera", BuiltinMeshes.Sphere),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "Forma desconocida."),
        };

        // El punto se busca antes de crear el objeto: si no, nacería en el origen y podría ocupar el sitio.
        Vector3 position = Scene.FindFreeSpot(near, FreeSpotStep);
        GameObject? previousSelection = Selected;

        GameObject gameObject = Scene.CreateObject(Scene.CreateUniqueName(name));
        gameObject.Transform.Position = position;
        gameObject.AddComponent(new MeshRenderer(mesh));
        RecordCreation(gameObject, previousSelection);
        return gameObject;
    }

    /// <summary>
    /// Crea un objeto sin malla en el punto indicado y lo selecciona. No se ve, pero agrupa: lo que cuelga de él se
    /// mueve con él. Puede coincidir con otro objeto, porque no tapa a nadie.
    /// </summary>
    public GameObject CreateEmpty(Vector3 position)
    {
        GameObject? previousSelection = Selected;

        GameObject gameObject = Scene.CreateObject(Scene.CreateUniqueName("Vacío"));
        gameObject.Transform.Position = position;
        RecordCreation(gameObject, previousSelection);
        return gameObject;
    }

    /// <summary>Elimina el objeto seleccionado, con todo lo que cuelga de él.</summary>
    /// <returns>El objeto eliminado, o <c>null</c> si no había ninguno seleccionado.</returns>
    public GameObject? DeleteSelected()
    {
        GameObject? selected = Selected;
        if (selected is null)
        {
            return null;
        }

        GameObject? parent = selected.Parent;
        int index = selected.SiblingIndex;
        Scene.Remove(selected);

        History.Record(new EditCommand(
            "eliminar",
            apply: () =>
            {
                Scene.Remove(selected);
                _selected = null;
            },
            revert: () =>
            {
                Scene.Restore(selected, parent, index);
                _selected = selected;
            }));
        return selected;
    }

    /// <summary>Cambia el nombre de un objeto. Si es el mismo, no hay nada que deshacer.</summary>
    /// <exception cref="ArgumentException">Si el nombre está vacío o solo tiene espacios.</exception>
    public void Rename(GameObject gameObject, string name)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        string previous = gameObject.Name;
        if (previous == name)
        {
            return;
        }

        gameObject.Name = name;
        History.Record(new EditCommand(
            "cambiar el nombre",
            apply: () =>
            {
                gameObject.Name = name;
                _selected = gameObject;
            },
            revert: () =>
            {
                gameObject.Name = previous;
                _selected = gameObject;
            }));
    }

    /// <summary>
    /// Anota un cambio de posición, rotación o escala que ya se hizo. Se llama al terminar de editar, no en cada paso:
    /// un arrastre entero se deshace de una vez. Si los valores no cambiaron, no hay nada que deshacer.
    /// </summary>
    /// <param name="gameObject">El objeto que cambió.</param>
    /// <param name="before">Sus valores antes de empezar, de <see cref="Transform.Capture"/>.</param>
    public void RecordTransformChange(GameObject gameObject, TransformState before)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        TransformState after = gameObject.Transform.Capture();
        if (after == before)
        {
            return;
        }

        History.Record(new EditCommand(
            "transformar",
            apply: () =>
            {
                gameObject.Transform.Restore(after);
                _selected = gameObject;
            },
            revert: () =>
            {
                gameObject.Transform.Restore(before);
                _selected = gameObject;
            }));
    }

    /// <summary>Cambia el padre de un objeto sin moverlo en el mundo. Si ya es ese, no hay nada que deshacer.</summary>
    /// <exception cref="InvalidOperationException">Si <see cref="GameObject.CanHaveParent"/> dice que no.</exception>
    public void SetParent(GameObject gameObject, GameObject? parent)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        if (ReferenceEquals(gameObject.Parent, parent))
        {
            return;
        }

        GameObject? oldParent = gameObject.Parent;
        int oldIndex = gameObject.SiblingIndex;
        TransformState oldTransform = gameObject.Transform.Capture();

        gameObject.SetParent(parent);

        int newIndex = gameObject.SiblingIndex;
        TransformState newTransform = gameObject.Transform.Capture();

        History.Record(new EditCommand(
            "cambiar el padre",
            apply: () => MoveInHierarchy(gameObject, parent, newIndex, newTransform),
            revert: () => MoveInHierarchy(gameObject, oldParent, oldIndex, oldTransform)));
    }

    private void RecordCreation(GameObject created, GameObject? previousSelection)
    {
        int index = created.SiblingIndex;
        _selected = created;

        History.Record(new EditCommand(
            "crear",
            apply: () =>
            {
                Scene.Restore(created, null, index);
                _selected = created;
            },
            revert: () =>
            {
                Scene.Remove(created);
                _selected = previousSelection;
            }));
    }

    private void MoveInHierarchy(GameObject gameObject, GameObject? parent, int index, TransformState transform)
    {
        gameObject.Detach();
        gameObject.AttachAt(parent, index);
        gameObject.Transform.Restore(transform);
        _selected = gameObject;
    }
}
