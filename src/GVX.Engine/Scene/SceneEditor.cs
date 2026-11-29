using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Models;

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

    // Una luz nueva aparece por encima de lo que se mira, donde no tapa nada.
    private static readonly Vector3 LightHeight = new(0f, 2.5f, 0f);

    // Una luz direccional nueva baja inclinada desde el lado de la vista inicial: ilumina las caras que se ven.
    private static readonly Vector3 DirectionalLightDegrees = new(50f, 35f, 0f);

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

    /// <summary>
    /// Convierte un modelo en objetos de la escena y selecciona el de arriba. Ese objeto lleva el nombre del archivo y
    /// queda en el primer punto libre desde <paramref name="near"/>; de él cuelgan los nodos del modelo, con sus
    /// posiciones, rotaciones y escalas. Un nodo cuya malla tiene varias partes recibe un hijo por parte. Todo se deshace
    /// de una vez.
    /// </summary>
    /// <param name="model">El modelo leído.</param>
    /// <param name="modelPath">Ruta completa de su archivo: cada malla la recuerda, para guardarla en la escena.</param>
    /// <param name="near">Desde dónde buscar el sitio.</param>
    /// <exception cref="ArgumentException">Si la ruta no sirve como modelo (ver <see cref="ModelPaths"/>).</exception>
    public GameObject ImportModel(ModelData model, string modelPath, Vector3 near)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (ModelPaths.DescribeProblem(modelPath) is string problem)
        {
            throw new ArgumentException($"No se puede usar ese modelo: {problem}.", nameof(modelPath));
        }

        Vector3 position = Scene.FindFreeSpot(near, FreeSpotStep);
        GameObject? previousSelection = Selected;

        string rootName = ObjectNames.Fit(Path.GetFileNameWithoutExtension(modelPath), "Modelo");
        GameObject root = Scene.CreateObject(Scene.CreateUniqueName(rootName));
        root.Transform.Position = position;

        // Sin recursión: un modelo puede tener una jerarquía muy honda. Los hijos se apilan al revés para crearlos en orden.
        var pending = new Stack<(int Node, GameObject Parent)>();
        for (int i = model.Roots.Count - 1; i >= 0; i--)
        {
            pending.Push((model.Roots[i], root));
        }

        while (pending.Count > 0)
        {
            (int index, GameObject parent) = pending.Pop();
            ModelNode node = model.Nodes[index];
            GameObject gameObject = Scene.CreateObject(node.Name);
            gameObject.SetParent(parent, keepWorldTransform: false);
            gameObject.Transform.Restore(
                new TransformState(node.Position, node.Rotation, EulerAngles.FromQuaternion(node.Rotation), node.Scale));

            if (node.Mesh is int meshIndex)
            {
                AddModelMesh(gameObject, model, meshIndex, modelPath);
            }

            for (int i = node.Children.Count - 1; i >= 0; i--)
            {
                pending.Push((node.Children[i], gameObject));
            }
        }

        RecordCreation(root, previousSelection, "importar el modelo");
        return root;
    }

    /// <summary>
    /// Crea un objeto con una luz por encima de <paramref name="near"/> y lo selecciona. Una direccional nace inclinada,
    /// para que ilumine lo que se ve desde la vista inicial, y con sombras, como en Unity.
    /// </summary>
    public GameObject CreateLight(LightKind kind, Vector3 near)
    {
        string name = kind switch
        {
            LightKind.Directional => "Luz direccional",
            LightKind.Point => "Luz puntual",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Clase de luz desconocida."),
        };

        Vector3 position = Scene.FindFreeSpot(near + LightHeight, FreeSpotStep);
        GameObject? previousSelection = Selected;

        GameObject gameObject = Scene.CreateObject(Scene.CreateUniqueName(name));
        gameObject.Transform.Position = position;
        if (kind == LightKind.Directional)
        {
            gameObject.Transform.RotationDegrees = DirectionalLightDegrees;
        }

        gameObject.AddComponent(new Light(kind) { CastsShadows = kind == LightKind.Directional });
        RecordCreation(gameObject, previousSelection);
        return gameObject;
    }

    /// <summary>Anota un cambio del material que ya se hizo. Si no cambió nada, no hay nada que deshacer.</summary>
    /// <param name="gameObject">El objeto, que debe tener un <see cref="MeshRenderer"/>.</param>
    /// <param name="before">Su material antes de empezar, de <see cref="Material.Capture"/>.</param>
    /// <exception cref="ArgumentException">Si el objeto no tiene <see cref="MeshRenderer"/>.</exception>
    public void RecordMaterialChange(GameObject gameObject, MaterialState before)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        Material material = gameObject.GetComponent<MeshRenderer>()?.Material
            ?? throw new ArgumentException($"El objeto '{gameObject.Name}' no tiene malla ni material.", nameof(gameObject));
        MaterialState after = material.Capture();
        if (after == before)
        {
            return;
        }

        History.Record(new EditCommand(
            "cambiar el material",
            apply: () =>
            {
                material.Restore(after);
                _selected = gameObject;
            },
            revert: () =>
            {
                material.Restore(before);
                _selected = gameObject;
            }));
    }

    /// <summary>Pone o quita la textura del material de un objeto, de modo que se pueda deshacer. Si ya era esa, no hace nada.</summary>
    /// <param name="gameObject">El objeto, que debe tener un <see cref="MeshRenderer"/>.</param>
    /// <param name="texturePath">La ruta completa del archivo de la imagen, o <c>null</c> para quitarla.</param>
    /// <exception cref="ArgumentException">Si el objeto no tiene <see cref="MeshRenderer"/> o la ruta no sirve como textura.</exception>
    public void SetTexture(GameObject gameObject, string? texturePath)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        Material material = gameObject.GetComponent<MeshRenderer>()?.Material
            ?? throw new ArgumentException($"El objeto '{gameObject.Name}' no tiene malla ni material.", nameof(gameObject));
        MaterialState before = material.Capture();

        // Un material tiene una sola textura: la de archivo sustituye a la del modelo, y quitar quita la que haya. Restore
        // cambia todo o nada: con una ruta que no sirve, el material se queda como estaba.
        material.Restore(before with { TexturePath = texturePath, ModelTexture = null });
        RecordMaterialChange(gameObject, before);
    }

    /// <summary>Cambia todo el material de un objeto de una vez (por ejemplo, la doble cara) y lo anota para deshacerlo.</summary>
    /// <exception cref="ArgumentException">Si el objeto no tiene <see cref="MeshRenderer"/> o los valores no son válidos.</exception>
    public void SetMaterial(GameObject gameObject, MaterialState state)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        Material material = gameObject.GetComponent<MeshRenderer>()?.Material
            ?? throw new ArgumentException($"El objeto '{gameObject.Name}' no tiene malla ni material.", nameof(gameObject));
        MaterialState before = material.Capture();
        material.Restore(state);
        RecordMaterialChange(gameObject, before);
    }

    /// <summary>Anota un cambio de una luz que ya se hizo. Si no cambió nada, no hay nada que deshacer.</summary>
    /// <param name="gameObject">El objeto, que debe tener una <see cref="Light"/>.</param>
    /// <param name="before">La luz antes de empezar, de <see cref="Light.Capture"/>.</param>
    /// <exception cref="ArgumentException">Si el objeto no tiene <see cref="Light"/>.</exception>
    public void RecordLightChange(GameObject gameObject, LightState before)
    {
        ArgumentNullException.ThrowIfNull(gameObject);

        Light light = gameObject.GetComponent<Light>()
            ?? throw new ArgumentException($"El objeto '{gameObject.Name}' no tiene luz.", nameof(gameObject));
        LightState after = light.Capture();
        if (after == before)
        {
            return;
        }

        History.Record(new EditCommand(
            "cambiar la luz",
            apply: () =>
            {
                light.Restore(after);
                _selected = gameObject;
            },
            revert: () =>
            {
                light.Restore(before);
                _selected = gameObject;
            }));
    }

    /// <summary>
    /// Anota un cambio de la luz ambiente que ya se hizo. Deshacerlo no deja nada seleccionado, porque la luz ambiente se
    /// edita así, con el Inspector sin objeto.
    /// </summary>
    /// <param name="before">La luz ambiente antes de empezar.</param>
    public void RecordAmbientChange(Vector3 before)
    {
        GameScene scene = Scene;
        Vector3 after = scene.AmbientColor;
        if (after == before)
        {
            return;
        }

        History.Record(new EditCommand(
            "cambiar la luz ambiente",
            apply: () =>
            {
                scene.AmbientColor = after;
                _selected = null;
            },
            revert: () =>
            {
                scene.AmbientColor = before;
                _selected = null;
            }));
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

    /// <summary>
    /// Una parte: la malla va en el propio objeto. Varias: cada una en un hijo, porque un objeto dibuja una sola malla.
    /// Las partes que se descartaron al leer el modelo no crean nada, pero las demás conservan su número.
    /// </summary>
    private void AddModelMesh(GameObject gameObject, ModelData model, int meshIndex, string modelPath)
    {
        ModelMesh mesh = model.Meshes[meshIndex];
        List<(MeshData Data, int Index)> parts = [];
        for (int i = 0; i < mesh.Primitives.Count; i++)
        {
            if (mesh.Primitives[i] is MeshData data)
            {
                parts.Add((data, i));
            }
        }

        MeshRenderer Renderer(MeshData data, int index)
        {
            var renderer = new MeshRenderer(data, new ModelMeshReference(modelPath, meshIndex, index));
            renderer.Material.Restore(MaterialFromModel(model, mesh.MaterialOf(index), modelPath));
            return renderer;
        }

        if (parts.Count == 1)
        {
            gameObject.AddComponent(Renderer(parts[0].Data, parts[0].Index));
            return;
        }

        foreach ((MeshData data, int index) in parts)
        {
            GameObject part = Scene.CreateObject(ObjectNames.Fit($"{mesh.Name} {index + 1}", $"Parte {index + 1}"));
            part.SetParent(gameObject, keepWorldTransform: false);
            part.AddComponent(Renderer(data, index));
        }
    }

    /// <summary>
    /// El material del motor para una parte de un modelo: el del modelo, con sus texturas como referencias al archivo del
    /// modelo. Una parte sin material usa el de siempre (blanco y un poco brillante).
    /// </summary>
    public static MaterialState MaterialFromModel(ModelData model, int? materialIndex, string modelPath)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (materialIndex is not int index)
        {
            return new Material().Capture();
        }

        ModelMaterial source = model.Materials[index];
        return new MaterialState(
            source.Color,
            source.Glossiness,
            ModelTexture: source.Texture is int texture ? new ModelTextureReference(modelPath, texture) : null,
            Emission: source.Emission,
            EmissionTexture: source.EmissionTexture is int emission ? new ModelTextureReference(modelPath, emission) : null,
            DoubleSided: source.DoubleSided,
            AlphaCutoff: source.AlphaCutoff);
    }

    private void RecordCreation(GameObject created, GameObject? previousSelection, string description = "crear")
    {
        int index = created.SiblingIndex;
        _selected = created;

        History.Record(new EditCommand(
            description,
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
