using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Editor.ImGuiBackend;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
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

    // Bytes UTF-8 que admite el campo del nombre, incluido el final de la cadena: lo mismo que un archivo de escena, más uno.
    private const uint MaxNameBytes = SceneSerializer.MaxNameBytes + 1;

    private const string SavePromptTitle = "¿Guardar los cambios?";

    // El título visible cambia; lo que va tras "###" identifica la ventana y no cambia.
    private const string MessageWindowId = "###GvxMessage";

    // Ancho de los textos largos de los mensajes, en letras: así se parten en líneas en lugar de ocupar toda la ventana.
    private const float MessageWrapLetters = 45f;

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

    private static readonly GizmoAxis[] GizmoAxes = [GizmoAxis.X, GizmoAxis.Y, GizmoAxis.Z];

    private static readonly Vector4 GizmoHighlightColor = new(1f, 0.85f, 0.1f, 1f);

    private static readonly Vector2 ToolLabelOffset = new(8f, 6f);

    private const float GizmoLineThickness = 3f;
    private const float GizmoTipRadius = 6f;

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

    // Cómo estaba el objeto antes de empezar a editar sus números: un arrastre entero se deshace de una vez.
    private TransformState _transformBeforeEdit;
    private bool _transformFieldActive;

    private GizmoAxis _hoveredAxis;

    // Lo pedido en el menú Archivo o con un atajo; el editor lo atiende al terminar el fotograma.
    private DocumentCommand? _requestedCommand;

    // "¿Guardar los cambios?": la escena por la que se pregunta, si se debe abrir la ventana y la respuesta que aún no se recogió.
    private string? _savePromptScene;
    private bool _openSavePrompt;
    private SaveChoice? _saveAnswer;

    // Un mensaje para el usuario: un error al guardar o abrir, o avisos al abrir.
    private string? _messageTitle;
    private string? _messageText;
    private bool _openMessage;

    /// <summary>
    /// Indica si hay una ventana que espera respuesta ("¿Guardar los cambios?" o un mensaje). Mientras tanto no actúan los
    /// atajos ni la tecla F.
    /// </summary>
    public bool IsModalOpen => _savePromptScene is not null || _messageText is not null;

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

    /// <summary>El manipulador que se dibuja sobre el objeto seleccionado.</summary>
    public TransformGizmo Gizmo { get; } = new();

    /// <summary>Declara los elementos de la interfaz para este fotograma.</summary>
    public void Build(EditorUiData data)
    {
        BuildMainMenu(data);
        HandleKeyboardShortcuts(data.Editor);
        BuildDockSpace();
        BuildHierarchyPanel(data.Editor);
        BuildScenePanel(data);
        BuildInspectorPanel(data.Editor);
        BuildStatsPanel(data);
        BuildAboutWindow(data);
        BuildSavePrompt();
        BuildMessageWindow();
        ApplyPendingChanges(data.Editor);
    }

    /// <summary>Recoge lo pedido en el menú Archivo o con un atajo, si hay algo, y lo olvida.</summary>
    public DocumentCommand? TakeRequestedCommand()
    {
        DocumentCommand? command = _requestedCommand;
        _requestedCommand = null;
        return command;
    }

    /// <summary>Muestra "¿Guardar los cambios?" hasta que se responda. La respuesta se recoge con <see cref="TakeSaveAnswer"/>.</summary>
    public void AskToSave(string sceneName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sceneName);

        _savePromptScene = sceneName;
        _openSavePrompt = true;
        _saveAnswer = null;
    }

    /// <summary>Recoge la respuesta a "¿Guardar los cambios?", si ya la hay, y la olvida.</summary>
    public SaveChoice? TakeSaveAnswer()
    {
        SaveChoice? answer = _saveAnswer;
        _saveAnswer = null;
        return answer;
    }

    /// <summary>Muestra un mensaje en una ventana que hay que cerrar con Aceptar.</summary>
    public void ShowMessage(string title, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        _messageTitle = title;
        _messageText = text;
        _openMessage = true;
    }

    /// <summary>
    /// Olvida todo lo que apuntaba a objetos de la escena anterior: selección o padre pendientes, arrastres y campos que se
    /// estaban editando. Se llama al abrir otra escena o empezar una nueva.
    /// </summary>
    public void ResetForNewScene()
    {
        _selectionPending = false;
        _pendingSelection = null;
        _draggedObject = null;
        _pendingChild = null;
        _pendingParent = null;
        _nameFieldActive = false;
        _transformFieldActive = false;
        _hoveredAxis = GizmoAxis.None;
        if (Gizmo.IsDragging)
        {
            Gizmo.CancelDrag();
        }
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
                editor.SetParent(child, _pendingParent);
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
            BuildFileItem("Nuevo", "Ctrl+N", DocumentCommand.New);
            BuildFileItem("Abrir...", "Ctrl+O", DocumentCommand.Open);
            ImGui.Separator();
            BuildFileItem("Guardar", "Ctrl+S", DocumentCommand.Save);
            BuildFileItem("Guardar como...", "Ctrl+Mayús+S", DocumentCommand.SaveAs);
            ImGui.Separator();
            BuildFileItem("Salir", string.Empty, DocumentCommand.Exit);
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Editar"))
        {
            EditHistory history = data.Editor.History;
            if (ImGui.MenuItem(HistoryLabel("Deshacer", history.UndoDescription), "Ctrl+Z", false, history.CanUndo))
            {
                Undo(data.Editor);
            }

            if (ImGui.MenuItem(HistoryLabel("Rehacer", history.RedoDescription), "Ctrl+Y", false, history.CanRedo))
            {
                Redo(data.Editor);
            }

            ImGui.Separator();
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

        if (ImGui.BeginMenu("Herramientas"))
        {
            BuildToolItem("Mover", "W", GizmoMode.Move);
            BuildToolItem("Rotar", "E", GizmoMode.Rotate);
            BuildToolItem("Escalar", "R", GizmoMode.Scale);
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

    private void BuildFileItem(string label, string shortcut, DocumentCommand command)
    {
        if (ImGui.MenuItem(label, shortcut))
        {
            RequestCommand(command, $"Menú Archivo > {label}");
        }
    }

    private void RequestCommand(DocumentCommand command, string origin)
    {
        _requestedCommand = command;
        Log.Info($"{origin}.");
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

    private void BuildToolItem(string label, string shortcut, GizmoMode mode)
    {
        if (ImGui.MenuItem(label, shortcut, Gizmo.Mode == mode))
        {
            SetTool(mode);
        }
    }

    private void SetTool(GizmoMode mode)
    {
        if (Gizmo.Mode != mode)
        {
            Gizmo.Mode = mode;
            Log.Info($"Herramienta: {ToolLabel(mode)}.");
        }
    }

    private static string ToolLabel(GizmoMode mode) => mode switch
    {
        GizmoMode.Move => "Mover (W)",
        GizmoMode.Rotate => "Rotar (E)",
        _ => "Escalar (R)",
    };

    private static void BuildPanelToggle(string title, ref bool isVisible)
    {
        if (ImGui.MenuItem(title, string.Empty, isVisible))
        {
            isVisible = !isVisible;
            Log.Info($"Menú Ver > {title}: {(isVisible ? "visible" : "oculto")}.");
        }
    }

    private static string HistoryLabel(string verb, string? description) =>
        description is null ? verb : $"{verb}: {description}";

    /// <summary>
    /// Atajos de teclado. Mientras se escribe, esas teclas son del campo: Supr borra letras y Ctrl+Z deshace lo escrito. Y
    /// mientras se arrastra un valor o un asa, deshacer o guardar cambiaría o se llevaría algo a medias. Con una ventana que
    /// espera respuesta, tampoco: Supr no debe borrar nada detrás de "¿Guardar los cambios?".
    /// </summary>
    private void HandleKeyboardShortcuts(SceneEditor editor)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        if (io.WantTextInput || ImGui.IsAnyItemActive() || Gizmo.IsDragging || IsModalOpen)
        {
            return;
        }

        if (io.KeyCtrl)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.N, false))
            {
                RequestCommand(DocumentCommand.New, "Atajo Ctrl+N: Nuevo");
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.O, false))
            {
                RequestCommand(DocumentCommand.Open, "Atajo Ctrl+O: Abrir");
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.S, false))
            {
                if (io.KeyShift)
                {
                    RequestCommand(DocumentCommand.SaveAs, "Atajo Ctrl+Mayús+S: Guardar como");
                }
                else
                {
                    RequestCommand(DocumentCommand.Save, "Atajo Ctrl+S: Guardar");
                }
            }
        }

        if (ImGui.IsKeyPressed(ImGuiKey.Delete, false))
        {
            DeleteSelected(editor);
        }

        if (!io.KeyCtrl)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.W, false))
            {
                SetTool(GizmoMode.Move);
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.E, false))
            {
                SetTool(GizmoMode.Rotate);
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.R, false))
            {
                SetTool(GizmoMode.Scale);
            }
        }

        if (io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.Z, false))
        {
            if (io.KeyShift)
            {
                Redo(editor);
            }
            else
            {
                Undo(editor);
            }
        }

        if (io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.Y, false))
        {
            Redo(editor);
        }
    }

    private static void Undo(SceneEditor editor)
    {
        string? description = editor.History.UndoDescription;
        if (editor.History.Undo())
        {
            Log.Info($"Deshacer: {description}.");
        }
    }

    private static void Redo(SceneEditor editor)
    {
        string? description = editor.History.RedoDescription;
        if (editor.History.Redo())
        {
            Log.Info($"Rehacer: {description}.");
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
                BuildSceneInteraction(data, viewport);
            }
        }

        ImGui.End();
    }

    /// <summary>
    /// Lo que hace el botón izquierdo sobre la imagen, que debe ser el último elemento declarado: si empieza sobre un asa, la
    /// arrastra; si no, selecciona lo que se ve bajo el cursor, o nada si ahí no hay ningún objeto.
    /// </summary>
    private void BuildSceneInteraction(EditorUiData data, SceneViewport viewport)
    {
        Camera camera = data.Camera.Camera;
        Vector2 pixel = viewport.WindowToPixel(ImGui.GetMousePos());
        Ray ray = camera.PixelToRay(pixel, viewport.PixelWidth, viewport.PixelHeight);

        UpdateGizmoDrag(data.Editor, ray);

        GameObject? selected = data.Editor.Selected;
        _hoveredAxis = selected is not null && SceneHovered && !Gizmo.IsDragging
            ? Gizmo.HitTest(selected, camera, pixel, viewport.PixelWidth, viewport.PixelHeight)
            : GizmoAxis.None;

        if (ImGui.IsItemClicked())
        {
            bool startedDrag = selected is not null && _hoveredAxis != GizmoAxis.None && Gizmo.BeginDrag(selected, camera, _hoveredAxis, ray);
            if (!startedDrag)
            {
                RequestSelection(ScenePicker.Pick(data.Editor.Scene, ray));
            }
        }

        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        if (selected is not null)
        {
            DrawGizmo(drawList, selected, camera, viewport);
        }

        drawList.AddText(viewport.WindowPosition + ToolLabelOffset, ImGui.GetColorU32(ImGuiCol.Text), ToolLabel(Gizmo.Mode));
    }

    /// <summary>
    /// Sigue el arrastre aunque el cursor salga del panel. Al soltar se anota el cambio para poder deshacerlo de una vez; con
    /// Esc se cancela y el objeto vuelve a como estaba.
    /// </summary>
    private void UpdateGizmoDrag(SceneEditor editor, Ray ray)
    {
        if (!Gizmo.IsDragging)
        {
            return;
        }

        if (ImGui.IsKeyPressed(ImGuiKey.Escape, false))
        {
            Gizmo.CancelDrag();
            Log.Info("Arrastre cancelado.");
        }
        else if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            Gizmo.UpdateDrag(ray);
        }
        else if (Gizmo.Target is GameObject target)
        {
            editor.RecordTransformChange(target, Gizmo.EndDrag());
            Log.Info($"Arrastre terminado: '{target.Name}'.");
        }
    }

    /// <summary>
    /// Las asas se dibujan con la interfaz, sobre la imagen de la escena: siempre se ven, aunque otro objeto tape al
    /// seleccionado, y no necesitan nada de OpenGL.
    /// </summary>
    private void DrawGizmo(ImDrawListPtr drawList, GameObject selected, Camera camera, SceneViewport viewport)
    {
        GizmoAxis highlighted = Gizmo.IsDragging ? Gizmo.ActiveAxis : _hoveredAxis;

        foreach (GizmoAxis axis in GizmoAxes)
        {
            IReadOnlyList<Vector3> handle = Gizmo.GetHandle(selected, camera, axis);
            uint color = ImGui.GetColorU32(axis == highlighted ? GizmoHighlightColor : new Vector4(GetGizmoColor(axis), 1f));

            for (int i = 0; i + 1 < handle.Count; i++)
            {
                if (camera.IsInFront(handle[i]) && camera.IsInFront(handle[i + 1]))
                {
                    drawList.AddLine(ToWindow(handle[i], camera, viewport), ToWindow(handle[i + 1], camera, viewport), color, GizmoLineThickness);
                }
            }

            if (Gizmo.Mode != GizmoMode.Rotate && camera.IsInFront(handle[^1]))
            {
                Vector2 tip = ToWindow(handle[^1], camera, viewport);
                if (Gizmo.Mode == GizmoMode.Move)
                {
                    drawList.AddCircleFilled(tip, GizmoTipRadius, color);
                }
                else
                {
                    Vector2 half = new(GizmoTipRadius);
                    drawList.AddRectFilled(tip - half, tip + half, color);
                }
            }
        }
    }

    private static Vector2 ToWindow(Vector3 point, Camera camera, SceneViewport viewport) =>
        viewport.ImagePointToWindow(camera.WorldToPixel(point, viewport.PixelWidth, viewport.PixelHeight));

    /// <summary>El color de un asa: el mismo de ese eje en la cuadrícula y en las caras del cubo.</summary>
    private static Vector3 GetGizmoColor(GizmoAxis axis) => axis switch
    {
        GizmoAxis.X => Primitives.GridAxisXColor,
        GizmoAxis.Y => Primitives.CubeFaceColors[2],
        _ => Primitives.GridAxisZColor,
    };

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
                BuildNameField(editor, selected);
                ImGui.Separator();
                BuildTransformFields(editor, selected);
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
    private void BuildNameField(SceneEditor editor, GameObject selected)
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
                editor.Rename(selected, name);
            }
        }
    }

    private void BuildTransformFields(SceneEditor editor, GameObject selected)
    {
        Transform transform = selected.Transform;
        if (!_transformFieldActive)
        {
            _transformBeforeEdit = transform.Capture();
        }

        bool anyActive = false;

        Vector3 position = transform.Position;
        if (DragVector("Posición", ref position, PositionDragSpeed))
        {
            transform.Position = position;
        }

        anyActive |= TrackTransformField(editor, selected);

        Vector3 rotation = transform.RotationDegrees;
        if (DragVector("Rotación", ref rotation, RotationDragSpeed))
        {
            transform.RotationDegrees = rotation;
        }

        anyActive |= TrackTransformField(editor, selected);

        Vector3 scale = transform.Scale;
        if (DragVector("Escala", ref scale, ScaleDragSpeed))
        {
            transform.Scale = scale;
        }

        anyActive |= TrackTransformField(editor, selected);
        _transformFieldActive = anyActive;
    }

    /// <summary>Al terminar de editar el último campo declarado, anota el cambio para poder deshacerlo.</summary>
    /// <returns><c>true</c> si el campo se está editando.</returns>
    private bool TrackTransformField(SceneEditor editor, GameObject selected)
    {
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            editor.RecordTransformChange(selected, _transformBeforeEdit);
        }

        return ImGui.IsItemActive();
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

    /// <summary>
    /// "¿Guardar los cambios?" con tres botones. Es modal: hasta que se responde no se puede tocar nada más. Esc equivale a
    /// Cancelar, la respuesta que no pierde nada.
    /// </summary>
    private void BuildSavePrompt()
    {
        if (_savePromptScene is null)
        {
            return;
        }

        if (_openSavePrompt)
        {
            ImGui.OpenPopup(SavePromptTitle);
            _openSavePrompt = false;
        }

        ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal(SavePromptTitle))
        {
            // Si la ventana se cerró sin responder, cuenta como Cancelar, lo que no pierde nada. Si no, los atajos
            // quedarían bloqueados esperando una respuesta que no llegará.
            if (!ImGui.IsPopupOpen(SavePromptTitle))
            {
                _saveAnswer = SaveChoice.Cancel;
                _savePromptScene = null;
            }

            return;
        }

        ImGui.TextUnformatted($"La escena '{_savePromptScene}' tiene cambios sin guardar.");
        ImGui.TextUnformatted("¿Quieres guardarlos antes de continuar?");
        ImGui.Separator();

        SaveChoice? choice = null;
        if (ImGui.Button("Guardar"))
        {
            choice = SaveChoice.Save;
        }

        ImGui.SameLine();
        if (ImGui.Button("No guardar"))
        {
            choice = SaveChoice.DontSave;
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancelar") || ImGui.IsKeyPressed(ImGuiKey.Escape, false))
        {
            choice = SaveChoice.Cancel;
        }

        if (choice is SaveChoice answer)
        {
            _saveAnswer = answer;
            _savePromptScene = null;
            ImGui.CloseCurrentPopup();
            Log.Info($"¿Guardar los cambios?: {DescribeChoice(answer)}.");
        }

        ImGui.EndPopup();
    }

    private static string DescribeChoice(SaveChoice choice) => choice switch
    {
        SaveChoice.Save => "Guardar",
        SaveChoice.DontSave => "No guardar",
        _ => "Cancelar",
    };

    /// <summary>Un mensaje con un botón Aceptar. Enter y Esc también lo cierran.</summary>
    private void BuildMessageWindow()
    {
        if (_messageText is null || _messageTitle is null)
        {
            return;
        }

        string id = _messageTitle + MessageWindowId;
        if (_openMessage)
        {
            ImGui.OpenPopup(id);
            _openMessage = false;
        }

        ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal(id))
        {
            if (!ImGui.IsPopupOpen(id))
            {
                _messageTitle = null;
                _messageText = null;
            }

            return;
        }

        ImGui.PushTextWrapPos(ImGui.GetFontSize() * MessageWrapLetters);
        ImGui.TextUnformatted(_messageText);
        ImGui.PopTextWrapPos();
        ImGui.Separator();

        if (ImGui.Button("Aceptar") || ImGui.IsKeyPressed(ImGuiKey.Enter, false) || ImGui.IsKeyPressed(ImGuiKey.Escape, false))
        {
            _messageTitle = null;
            _messageText = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }
}
