using System.Numerics;
using GVX.Editor.ImGuiBackend;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Scene;
using GVX.Rendering.OpenGL;
using ImGuiNET;

namespace GVX.Editor.Panels;

/// <summary>Lo que la interfaz muestra y modifica en cada fotograma.</summary>
internal sealed record EditorUiData(
    FrameStats Frames,
    OrbitCamera Camera,
    SceneEditor Editor,
    int SceneTextureHandle,
    string GpuName,
    string OpenGLVersion,
    int GpuResources,
    int SceneLines);

/// <summary>Lugar de un panel en el último fotograma, en unidades de ventana, y si está acoplado.</summary>
internal readonly record struct PanelState(Vector2 Position, Vector2 Size, bool Docked);

/// <summary>Menú principal, paneles acoplables (jerarquía, escena, inspector y estadísticas) y ventana "Acerca de".</summary>
internal sealed class EditorUi
{
    private const string DockSpaceName = "GvxDockSpace";
    private const string HierarchyTitle = "Jerarquía";
    private const string SceneTitle = "Escena";
    private const string InspectorTitle = "Inspector";
    private const string StatsTitle = "Estadísticas";

    // Tipo de lo que se arrastra en la jerarquía. El objeto en sí se guarda en _draggedObject.
    private const string ObjectPayload = "GVX_OBJECT";

    // Bytes UTF-8 que admite el campo del nombre, incluido el final de la cadena.
    private const uint MaxNameBytes = 128;

    // Límite de los campos numéricos. Un número mayor no sirve para nada y acabaría en infinito al multiplicarlo.
    private const float MaxTransformValue = 1_000_000f;

    private const float PositionDragSpeed = 0.05f;
    private const float RotationDragSpeed = 1f;
    private const float ScaleDragSpeed = 0.02f;

    // Margen vertical de cada fila de la jerarquía, en lugar de la separación entre elementos.
    private const float HierarchyRowPadding = 2f;

    // Altura mínima de la zona vacía bajo la lista, para poder hacer clic en ella aunque la lista llene el panel.
    private const float MinEmptyAreaHeight = 24f;

    private static readonly DockLayout InitialLayout = new(
        HierarchyTitle,
        SceneTitle,
        InspectorTitle,
        StatsTitle,
        LeftWidthShare: 0.18f,
        RightWidthShare: 0.25f,
        BottomRightHeightShare: 0.5f);

    private static readonly Vector2 FloatingSceneSize = new(640f, 360f);

    private bool _layoutBuilt;
    private bool _showHierarchy = true;
    private bool _showInspector = true;
    private bool _showStats = true;
    private bool _showAbout;

    // Un clic que cambia la selección espera al final del fotograma. El nombre que se estaba escribiendo se da por
    // terminado con ese mismo clic y se aplica en este fotograma: debe llegarle al objeto que se estaba editando.
    private bool _selectionPending;
    private GameObject? _pendingSelection;

    // Cambiar un padre altera las listas que recorre la jerarquía, así que también espera al final del fotograma.
    private GameObject? _draggedObject;
    private GameObject? _pendingChild;
    private GameObject? _pendingParent;

    private string _nameBuffer = string.Empty;
    private bool _nameFieldActive;

    /// <summary>Se activa cuando el usuario elige Archivo > Salir.</summary>
    public bool ExitRequested { get; private set; }

    /// <summary>Lugar del primer elemento del menú, en píxeles de ventana (esquina superior izquierda y tamaño).</summary>
    public (Vector2 Position, Vector2 Size) FirstMenuRect { get; private set; }

    /// <summary>Panel de la jerarquía en el último fotograma, o <c>null</c> si no se ve.</summary>
    public PanelState? Hierarchy { get; private set; }

    /// <summary>Panel del inspector en el último fotograma, o <c>null</c> si no se ve.</summary>
    public PanelState? Inspector { get; private set; }

    /// <summary>Panel de estadísticas en el último fotograma, o <c>null</c> si no se ve.</summary>
    public PanelState? Stats { get; private set; }

    /// <summary>Filas de la lista de la jerarquía en el último fotograma.</summary>
    public int HierarchyRowCount { get; private set; }

    /// <summary>Fila del objeto seleccionado en el último fotograma, o <c>null</c> si no hay ninguna.</summary>
    public (Vector2 Position, Vector2 Size)? SelectedRowRect { get; private set; }

    /// <summary>El objeto que mostró el inspector en el último fotograma.</summary>
    public GameObject? InspectedObject { get; private set; }

    /// <summary>Espacio del panel "Escena" en este fotograma. Vacío si el panel no se ve.</summary>
    public SceneViewport SceneViewport { get; private set; }

    /// <summary>Indica si el cursor está sobre la imagen de la escena, sin nada que la tape.</summary>
    public bool SceneHovered { get; private set; }

    /// <summary>Indica si el panel "Escena" está acoplado.</summary>
    public bool ScenePanelDocked { get; private set; }

    /// <summary>Declara los elementos de la interfaz para este fotograma.</summary>
    public void Build(EditorUiData data)
    {
        BuildMainMenu(data);
        HandleDeleteKey(data.Editor);
        BuildDockSpace();
        BuildHierarchyPanel(data.Editor);
        BuildScenePanel(data);
        BuildInspectorPanel(data.Editor);
        BuildStatsPanel(data);
        BuildAboutWindow(data);
        ApplyPendingChanges(data.Editor);
    }

    private void ApplyPendingChanges(SceneEditor editor)
    {
        if (_selectionPending)
        {
            editor.Select(_pendingSelection);
            _selectionPending = false;
            _pendingSelection = null;
            Log.Info(editor.Selected is GameObject selected ? $"Seleccionado: '{selected.Name}'." : "Selección vacía.");
        }

        if (_pendingChild is GameObject child)
        {
            if (!ReferenceEquals(child.Parent, _pendingParent))
            {
                child.SetParent(_pendingParent);
                Log.Info($"Padre de '{child.Name}': {(_pendingParent is GameObject parent ? $"'{parent.Name}'" : "ninguno")}.");
            }

            _pendingChild = null;
            _pendingParent = null;
        }
    }

    private void BuildMainMenu(EditorUiData data)
    {
        if (!ImGui.BeginMainMenuBar())
        {
            return;
        }

        bool fileMenuOpen = ImGui.BeginMenu("Archivo");
        FirstMenuRect = (ImGui.GetItemRectMin(), ImGui.GetItemRectSize());
        if (fileMenuOpen)
        {
            if (ImGui.MenuItem("Salir"))
            {
                ExitRequested = true;
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Editar"))
        {
            if (ImGui.MenuItem("Eliminar", "Supr", false, data.Editor.Selected is not null))
            {
                DeleteSelected(data.Editor);
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Crear"))
        {
            BuildCreateItem(data, "Cubo", PrimitiveShape.Cube);
            BuildCreateItem(data, "Plano", PrimitiveShape.Plane);
            BuildCreateItem(data, "Esfera", PrimitiveShape.Sphere);
            if (ImGui.MenuItem("Objeto vacío"))
            {
                GameObject created = data.Editor.CreateEmpty(data.Camera.Target);
                Log.Info($"Menú Crear > Objeto vacío: '{created.Name}'.");
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Ver"))
        {
            BuildPanelToggle(HierarchyTitle, ref _showHierarchy);
            BuildPanelToggle(InspectorTitle, ref _showInspector);
            BuildPanelToggle(StatsTitle, ref _showStats);
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Ayuda"))
        {
            if (ImGui.MenuItem("Acerca de"))
            {
                _showAbout = true;
                Log.Info("Menú Ayuda > Acerca de.");
            }

            ImGui.EndMenu();
        }

        ImGui.EndMainMenuBar();
    }

    private static void BuildCreateItem(EditorUiData data, string label, PrimitiveShape shape)
    {
        if (ImGui.MenuItem(label))
        {
            // Junto al punto que se está mirando: así lo nuevo queda a la vista.
            GameObject created = data.Editor.CreatePrimitive(shape, data.Camera.Target);
            Vector3 position = created.Transform.Position;
            Log.Info(FormattableString.Invariant(
                $"Menú Crear > {label}: '{created.Name}' en ({position.X:0.00}, {position.Y:0.00}, {position.Z:0.00})."));
        }
    }

    private static void BuildPanelToggle(string title, ref bool isVisible)
    {
        if (ImGui.MenuItem(title, string.Empty, isVisible))
        {
            isVisible = !isVisible;
            Log.Info($"Menú Ver > {title}: {(isVisible ? "visible" : "oculto")}.");
        }
    }

    /// <summary>Supr elimina lo seleccionado, salvo mientras se escribe: ahí borra letras.</summary>
    private static void HandleDeleteKey(SceneEditor editor)
    {
        if (!ImGui.GetIO().WantTextInput && ImGui.IsKeyPressed(ImGuiKey.Delete, false))
        {
            DeleteSelected(editor);
        }
    }

    private static void DeleteSelected(SceneEditor editor)
    {
        if (editor.DeleteSelected() is GameObject deleted)
        {
            int descendants = deleted.Descendants.Count();
            Log.Info(descendants > 0 ? $"Eliminado: '{deleted.Name}' y {descendants} objeto(s) que colgaban de él." : $"Eliminado: '{deleted.Name}'.");
        }
    }

    /// <summary>El espacio de acople ocupa toda la ventana bajo el menú. La disposición inicial se crea una vez.</summary>
    private void BuildDockSpace()
    {
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        uint dockSpaceId = ImGui.GetID(DockSpaceName);

        if (!_layoutBuilt)
        {
            _layoutBuilt = true;
            try
            {
                DockBuilder.Apply(dockSpaceId, viewport.WorkSize, InitialLayout);
            }
            catch (EntryPointNotFoundException ex)
            {
                // Los paneles siguen funcionando: arrancan flotando y se pueden acoplar a mano.
                Log.Warning($"No se pudo crear la disposición inicial de los paneles: {ex.Message}");
            }
        }

        ImGui.DockSpaceOverViewport(dockSpaceId, viewport);
    }

    private void BuildHierarchyPanel(SceneEditor editor)
    {
        Hierarchy = null;
        HierarchyRowCount = 0;
        SelectedRowRect = null;
        if (!_showHierarchy)
        {
            return;
        }

        if (ImGui.Begin(HierarchyTitle, ref _showHierarchy))
        {
            Hierarchy = new PanelState(ImGui.GetWindowPos(), ImGui.GetWindowSize(), ImGui.IsWindowDocked());

            // Filas sin huecos entre ellas: un clic siempre cae en una fila o en la zona vacía.
            ImGuiStylePtr style = ImGui.GetStyle();
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(style.ItemSpacing.X, 0f));
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(style.FramePadding.X, HierarchyRowPadding));

            foreach (GameObject gameObject in editor.Scene.Roots)
            {
                BuildHierarchyRow(editor, gameObject);
            }

            ImGui.PopStyleVar(2);

            BuildHierarchyEmptyArea();
        }

        ImGui.End();
    }

    private void BuildHierarchyRow(SceneEditor editor, GameObject gameObject)
    {
        bool hasChildren = gameObject.Children.Count > 0;

        // Solo la flecha abre o cierra la rama: un clic en el nombre es para seleccionar.
        ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.FramePadding |
            (hasChildren ? ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen);
        bool isSelected = ReferenceEquals(gameObject, editor.Selected);
        if (isSelected)
        {
            flags |= ImGuiTreeNodeFlags.Selected;
        }

        // La fila se identifica por el número del objeto, porque dos objetos pueden llamarse igual. El nombre se
        // duplica el "%" porque ImGui lo trata como un formato de printf, y un nombre como "50%d" lo haría fallar.
        bool isOpen = ImGui.TreeNodeEx(gameObject.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), flags, gameObject.Name.Replace("%", "%%", StringComparison.Ordinal));
        HierarchyRowCount++;

        if (isSelected)
        {
            SelectedRowRect = (ImGui.GetItemRectMin(), ImGui.GetItemRectSize());
        }

        if (ImGui.IsItemClicked() && !ImGui.IsItemToggledOpen())
        {
            RequestSelection(gameObject);
        }

        if (ImGui.BeginDragDropSource())
        {
            _draggedObject = gameObject;
            ImGui.SetDragDropPayload(ObjectPayload, IntPtr.Zero, 0);
            ImGui.TextUnformatted(gameObject.Name);
            ImGui.EndDragDropSource();
        }

        BuildDropTarget(gameObject);

        if (hasChildren && isOpen)
        {
            foreach (GameObject child in gameObject.Children)
            {
                BuildHierarchyRow(editor, child);
            }

            ImGui.TreePop();
        }
    }

    /// <summary>
    /// El último elemento declarado admite que le suelten un objeto, que pasa a ser hijo de <paramref name="newParent"/>
    /// o, con <c>null</c>, a no tener padre. Donde no se puede soltar, ni siquiera se resalta.
    /// </summary>
    private void BuildDropTarget(GameObject? newParent)
    {
        if (!ImGui.BeginDragDropTarget())
        {
            return;
        }

        if (_draggedObject is GameObject dragged && dragged.CanHaveParent(newParent) && WasDelivered(ImGui.AcceptDragDropPayload(ObjectPayload)))
        {
            _pendingChild = dragged;
            _pendingParent = newParent;
        }

        ImGui.EndDragDropTarget();
    }

    // ImGui devuelve un puntero nulo mientras no se suelta, y comprobarlo solo se puede hacer en código no seguro.
    private static unsafe bool WasDelivered(ImGuiPayloadPtr payload) => payload.NativePtr != null;

    /// <summary>Un clic en la zona vacía bajo la lista quita la selección, y soltar ahí un objeto le quita el padre.</summary>
    private void BuildHierarchyEmptyArea()
    {
        Vector2 available = ImGui.GetContentRegionAvail();
        if (available.X <= 0f)
        {
            return;
        }

        ImGui.InvisibleButton("##HierarchyEmptyArea", new Vector2(available.X, MathF.Max(available.Y, MinEmptyAreaHeight)));
        if (ImGui.IsItemClicked())
        {
            RequestSelection(null);
        }

        BuildDropTarget(null);
    }

    private void RequestSelection(GameObject? gameObject)
    {
        _selectionPending = true;
        _pendingSelection = gameObject;
    }

    private void BuildScenePanel(EditorUiData data)
    {
        // Solo se nota si el panel arranca flotando: sin este tamaño, una imagen que se adapta al panel lo dejaría diminuto.
        ImGui.SetNextWindowSize(FloatingSceneSize, ImGuiCond.FirstUseEver);

        // Sin márgenes: la imagen de la escena ocupa todo el panel. El panel no tiene X: la escena siempre existe.
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        bool visible = ImGui.Begin(
            SceneTitle,
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse);
        ImGui.PopStyleVar();

        SceneViewport = default;
        SceneHovered = false;
        ScenePanelDocked = ImGui.IsWindowDocked();

        if (visible)
        {
            var viewport = new SceneViewport(
                ImGui.GetCursorScreenPos(),
                ImGui.GetContentRegionAvail(),
                ImGui.GetIO().DisplayFramebufferScale);

            if (!viewport.IsEmpty)
            {
                SceneViewport = viewport;
                ImGui.Image(
                    data.SceneTextureHandle,
                    viewport.WindowSize,
                    Framebuffer.PanelTopLeftUv,
                    Framebuffer.PanelBottomRightUv);
                SceneHovered = ImGui.IsItemHovered();

                // Un clic en la imagen selecciona lo que se ve bajo el cursor, o nada si ahí no hay ningún objeto.
                if (ImGui.IsItemClicked())
                {
                    Ray ray = data.Camera.Camera.PixelToRay(viewport.WindowToPixel(ImGui.GetMousePos()), viewport.PixelWidth, viewport.PixelHeight);
                    RequestSelection(ScenePicker.Pick(data.Editor.Scene, ray));
                }
            }
        }

        ImGui.End();
    }

    private void BuildInspectorPanel(SceneEditor editor)
    {
        Inspector = null;
        InspectedObject = null;
        if (!_showInspector)
        {
            return;
        }

        if (ImGui.Begin(InspectorTitle, ref _showInspector))
        {
            Inspector = new PanelState(ImGui.GetWindowPos(), ImGui.GetWindowSize(), ImGui.IsWindowDocked());
            InspectedObject = editor.Selected;

            if (editor.Selected is GameObject selected)
            {
                BuildNameField(selected);
                ImGui.Separator();
                BuildTransformFields(selected.Transform);
                BuildComponentList(selected);
                BuildParentInfo(selected);
            }
            else
            {
                ImGui.TextUnformatted("No hay nada seleccionado.");
            }
        }

        ImGui.End();
    }

    /// <summary>
    /// El texto vive aquí mientras se escribe y llega al objeto al terminar: así un nombre a medias no aparece en la
    /// jerarquía, y si se deja vacío, el objeto conserva el que tenía.
    /// </summary>
    private void BuildNameField(GameObject selected)
    {
        if (!_nameFieldActive)
        {
            _nameBuffer = selected.Name;
        }

        ImGui.InputText("Nombre", ref _nameBuffer, MaxNameBytes);
        _nameFieldActive = ImGui.IsItemActive();

        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            string name = _nameBuffer.Trim();
            if (name.Length > 0 && name != selected.Name)
            {
                Log.Info($"Nombre: '{selected.Name}' -> '{name}'.");
                selected.Name = name;
            }
        }
    }

    private static void BuildTransformFields(Transform transform)
    {
        Vector3 position = transform.Position;
        if (DragVector("Posición", ref position, PositionDragSpeed))
        {
            transform.Position = position;
        }

        Vector3 rotation = transform.RotationDegrees;
        if (DragVector("Rotación", ref rotation, RotationDragSpeed))
        {
            transform.RotationDegrees = rotation;
        }

        Vector3 scale = transform.Scale;
        if (DragVector("Escala", ref scale, ScaleDragSpeed))
        {
            transform.Scale = scale;
        }
    }

    // AlwaysClamp: el límite vale también para lo que se escribe a mano, no solo para lo que se arrastra.
    private static bool DragVector(string label, ref Vector3 value, float speed) =>
        ImGui.DragFloat3(label, ref value, speed, -MaxTransformValue, MaxTransformValue, "%.2f", ImGuiSliderFlags.AlwaysClamp);

    private static void BuildComponentList(GameObject selected)
    {
        if (selected.GetComponent<MeshRenderer>() is MeshRenderer meshRenderer)
        {
            ImGui.Separator();
            ImGui.TextUnformatted($"Malla: {meshRenderer.Mesh.VertexCount} vértices, {meshRenderer.Mesh.TriangleCount} triángulos");
        }
    }

    /// <summary>Con padre, los campos son relativos a él: por eso se dice de quién y dónde queda en el mundo.</summary>
    private static void BuildParentInfo(GameObject selected)
    {
        if (selected.Parent is GameObject parent)
        {
            Vector3 world = selected.WorldPosition;
            ImGui.Separator();
            ImGui.TextUnformatted($"Padre: {parent.Name}");
            ImGui.TextUnformatted(FormattableString.Invariant($"En el mundo: ({world.X:0.00}, {world.Y:0.00}, {world.Z:0.00})"));
        }
    }

    private void BuildStatsPanel(EditorUiData data)
    {
        Stats = null;
        if (!_showStats)
        {
            return;
        }

        if (ImGui.Begin(StatsTitle, ref _showStats))
        {
            Stats = new PanelState(ImGui.GetWindowPos(), ImGui.GetWindowSize(), ImGui.IsWindowDocked());

            // TextUnformatted: el texto se muestra tal cual, sin interpretar ningún "%" como formato.
            // Invariante: punto decimal siempre, igual que en el registro (ver docs/DECISIONS.md, D-028).
            ImGui.TextUnformatted(FormattableString.Invariant($"FPS: {data.Frames.FramesPerSecond:0.0}"));
            ImGui.TextUnformatted(FormattableString.Invariant($"Fotograma: {data.Frames.AverageMilliseconds:0.00} ms"));
            ImGui.Separator();
            ImGui.TextUnformatted($"GPU: {data.GpuName}");
            ImGui.TextUnformatted($"Recursos de GPU: {data.GpuResources}");
            ImGui.Separator();
            GameScene scene = data.Editor.Scene;
            ImGui.TextUnformatted($"Objetos: {scene.Objects.Count}");
            ImGui.TextUnformatted($"Escena: {scene.CountTriangles()} triángulos, {data.SceneLines} líneas");
            ImGui.TextUnformatted($"Imagen: {SceneViewport.PixelWidth} x {SceneViewport.PixelHeight} píxeles");
            ImGui.Separator();

            OrbitCamera camera = data.Camera;
            Vector3 target = camera.Target;
            ImGui.TextUnformatted(FormattableString.Invariant($"Azimut: {camera.AzimuthDegrees:0.0}°"));
            ImGui.TextUnformatted(FormattableString.Invariant($"Elevación: {camera.ElevationDegrees:0.0}°"));
            ImGui.TextUnformatted(FormattableString.Invariant($"Distancia: {camera.Distance:0.00}"));
            ImGui.TextUnformatted(FormattableString.Invariant($"Objetivo: ({target.X:0.00}, {target.Y:0.00}, {target.Z:0.00})"));
        }

        ImGui.End();
    }

    private void BuildAboutWindow(EditorUiData data)
    {
        if (!_showAbout)
        {
            return;
        }

        Vector2 center = ImGui.GetIO().DisplaySize / 2f;
        ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
        if (ImGui.Begin("Acerca de", ref _showAbout, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoDocking))
        {
            ImGui.TextUnformatted($"{EngineInfo.Name} {EngineInfo.Version}");
            ImGui.TextUnformatted("Motor gráfico 3D con editor propio.");
            ImGui.Separator();
            ImGui.TextUnformatted($"OpenGL: {data.OpenGLVersion}");
            ImGui.TextUnformatted($"GPU: {data.GpuName}");
            ImGui.TextUnformatted($"Dear ImGui: {ImGui.GetVersion()}");
        }

        ImGui.End();
    }
}
