using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Editor.ImGuiBackend;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Models;
using GVX.Engine.Scene;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using ImGuiNET;

namespace GVX.Editor.Panels;

/// <summary>Lo que la interfaz muestra y modifica en cada fotograma.</summary>
internal sealed record EditorUiData(
    FrameStats Frames,
    OrbitCamera Camera,
    SceneEditor Editor,
    int SceneTextureHandle,
    TextureCache Textures,
    string GpuName,
    string OpenGLVersion,
    int GpuResources,
    int SceneLines,
    RenderStatistics Render,
    int ShadowMapViewHandle,
    ShadowView? ShadowView);

/// <summary>Lugar de un panel en el último fotograma, en unidades de ventana, y si está acoplado.</summary>
internal readonly record struct PanelState(Vector2 Position, Vector2 Size, bool Docked);

/// <summary>
/// Menú principal, paneles acoplables (jerarquía, escena, inspector y estadísticas), dos paneles de depuración que se abren
/// desde Ver (Consola y Mapa de sombras) y ventana "Acerca de".
/// </summary>
internal sealed class EditorUi
{
    private const string DockSpaceName = "GvxDockSpace";
    private const string HierarchyTitle = "Jerarquía";
    private const string SceneTitle = "Escena";
    private const string InspectorTitle = "Inspector";
    private const string StatsTitle = "Estadísticas";
    private const string ConsoleTitle = "Consola";
    private const string ShadowMapTitle = "Mapa de sombras";

    // En el mismo orden que SceneViewMode.
    private static readonly string[] ViewModeLabels = ["Sombreado", "Alambre", "Sombreado con alambre", "Sin luz", "Normales"];

    // Tamaño y lugar de los paneles de depuración la primera vez que se abren: flotando sobre la escena, sin tapar los demás.
    private static readonly Vector2 ConsoleFirstSize = new(640f, 220f);
    private static readonly Vector2 ConsoleFirstPosition = new(250f, 470f);
    private static readonly Vector2 ShadowMapFirstSize = new(300f, 380f);
    private static readonly Vector2 ShadowMapFirstPosition = new(640f, 60f);

    private static readonly Vector4 ErrorTextColor = new(1f, 0.4f, 0.4f, 1f);

    // Los números grandes se separan de tres en tres con un espacio: la coma y el punto ya significan decimales.
    private static readonly System.Globalization.NumberFormatInfo Thousands = new() { NumberGroupSeparator = " ", NumberGroupSizes = [3] };

    // Tipo de lo que se arrastra en la jerarquía. El objeto en sí se guarda en _draggedObject.
    private const string ObjectPayload = "GVX_OBJECT";

    // Bytes UTF-8 que admite el campo del nombre, incluido el final de la cadena: lo mismo que un archivo de escena, más uno.
    private const uint MaxNameBytes = SceneSerializer.MaxNameBytes + 1;

    private const string SavePromptTitle = "¿Guardar los cambios?";

    // El título visible cambia; lo que va tras "###" identifica la ventana y no cambia.
    private const string MessageWindowId = "###GvxMessage";

    // Ancho de los textos largos de los mensajes, en letras: así se parten en líneas en lugar de ocupar toda la ventana.
    // El recorte con el que empieza un material al marcar la casilla: la mitad de opacidad, como en glTF.
    private const float DefaultAlphaCutoff = 0.5f;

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

    // En el mismo orden que LightKind.
    private static readonly string[] LightKindLabels = ["Direccional", "Puntual"];

    private const float LightIntensityDragSpeed = 0.02f;
    private const float LightRangeDragSpeed = 0.1f;
    private const float MinLightRange = 0.01f;

    // Icono de una luz en la escena: un círculo de este radio, que también se puede pulsar para elegirla.
    private const float LightIconRadius = 7f;
    private const float LightIconPickRadius = 10f;

    // Largo de la flecha de una luz direccional, como parte de la altura visible a su distancia: se ve siempre igual de larga.
    private const float LightArrowScreenFraction = 0.12f;

    // Lado de la vista previa de la textura en el Inspector, en letras: crece con el tamaño del texto.
    private const float TexturePreviewLetters = 6f;

    // Ancho de los avisos del Inspector, en letras.
    private const float InspectorWrapLetters = 22f;

    private static readonly Vector4 WarningTextColor = new(1f, 0.75f, 0.3f, 1f);

    private enum PropertyKind
    {
        None,
        Material,
        Light,
        Ambient,
    }

    private bool _layoutBuilt;
    private bool _showHierarchy = true;
    private bool _showInspector = true;
    private bool _showStats = true;
    private bool _showConsole;
    private bool _showShadowMap;
    private bool _showAbout;

    // Panel Consola: qué gravedades se muestran y la copia de las líneas, que solo se rehace cuando el registro cambia.
    private ConsoleFilter _consoleFilter = ConsoleFilter.All;
    private long _consoleVersion = -1;
    private IReadOnlyList<LogEntry> _consoleEntries = [];
    private int _consoleInfo;
    private int _consoleWarnings;
    private int _consoleErrors;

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

    // Una edición de material, de luz o de luz ambiente en curso: qué se edita, de qué objeto y cómo estaba al empezar.
    private PropertyKind _propertyEdit;
    private GameObject? _propertyEditTarget;
    private MaterialState? _materialBefore;
    private LightState? _lightBefore;
    private Vector3? _ambientBefore;

    // Lo pedido en el menú Archivo o con un atajo; el editor lo atiende al terminar el fotograma.
    private DocumentCommand? _requestedCommand;

    // El objeto al que se le quiere elegir textura con "Elegir...": también espera al final del fotograma, porque el
    // diálogo de Windows detiene el programa hasta que se cierra.
    private GameObject? _textureRequest;

    // "Importar modelo..." del menú Archivo, por el mismo motivo.
    private bool _importRequested;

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

    /// <summary>Cómo se dibuja la escena (Ver → Modo).</summary>
    public SceneViewMode ViewMode { get; private set; } = SceneViewMode.Shaded;

    /// <summary>Indica si el panel "Mapa de sombras" se ve en este fotograma: solo entonces hace falta dibujar su imagen.</summary>
    public bool ShadowMapPanelVisible { get; private set; }

    /// <summary>Indica si el panel "Mapa de sombras" mostró la imagen del mapa en el último fotograma.</summary>
    public bool ShadowMapImageShown { get; private set; }

    /// <summary>Panel Consola en el último fotograma, o <c>null</c> si no se ve.</summary>
    public PanelState? ConsolePanel { get; private set; }

    /// <summary>Líneas del registro que tenía la consola en el último fotograma, y cuántas de ellas mostró con su filtro.</summary>
    public (int Total, int Shown) ConsoleLines { get; private set; }

    /// <summary>
    /// Abre o cierra los paneles de depuración, como Ver → Consola y Ver → Mapa de sombras. Es para la prueba de humo, que
    /// no usa el ratón.
    /// </summary>
    public void ShowDebugPanels(bool console, bool shadowMap)
    {
        _showConsole = console;
        _showShadowMap = shadowMap;
    }

    /// <summary>Cambia qué gravedades muestra la consola, como sus casillas. Es para la prueba de humo.</summary>
    public void SetConsoleFilter(ConsoleFilter filter) => _consoleFilter = filter;

    /// <summary>Cambia el modo de vista, como Ver → Modo. Es para la prueba de humo.</summary>
    public void SetViewMode(SceneViewMode mode) => ViewMode = Enum.IsDefined(mode) ? mode : throw new ArgumentOutOfRangeException(nameof(mode), mode, null);

    /// <summary>Declara los elementos de la interfaz para este fotograma.</summary>
    public void Build(EditorUiData data)
    {
        BuildMainMenu(data);
        HandleKeyboardShortcuts(data.Editor);
        BuildDockSpace();
        BuildHierarchyPanel(data.Editor);
        BuildScenePanel(data);
        BuildInspectorPanel(data.Editor, data.Textures);
        BuildStatsPanel(data);
        BuildConsolePanel();
        BuildShadowMapPanel(data);
        BuildAboutWindow(data);
        BuildSavePrompt();
        BuildMessageWindow();
        ApplyPendingChanges(data.Editor);
        FinishPropertyEditWhenIdle(data.Editor);
    }

    /// <summary>Recoge lo pedido en el menú Archivo o con un atajo, si hay algo, y lo olvida.</summary>
    public DocumentCommand? TakeRequestedCommand()
    {
        DocumentCommand? command = _requestedCommand;
        _requestedCommand = null;
        return command;
    }

    /// <summary>Indica si se pidió importar un modelo en este fotograma, y lo olvida.</summary>
    public bool TakeImportRequest()
    {
        bool requested = _importRequested;
        _importRequested = false;
        return requested;
    }

    /// <summary>Recoge el objeto al que se pidió elegir una textura, si lo hay, y lo olvida.</summary>
    public GameObject? TakeTextureRequest()
    {
        GameObject? target = _textureRequest;
        _textureRequest = null;
        return target;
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
        _textureRequest = null;
        _importRequested = false;
        _nameFieldActive = false;
        _transformFieldActive = false;
        _hoveredAxis = GizmoAxis.None;
        ForgetPropertyEdit();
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
            if (ImGui.MenuItem("Importar modelo..."))
            {
                _importRequested = true;
                Log.Info("Menú Archivo > Importar modelo.");
            }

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

            ImGui.Separator();
            BuildCreateLightItem(data, "Luz direccional", LightKind.Directional);
            BuildCreateLightItem(data, "Luz puntual", LightKind.Point);

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Ver"))
        {
            BuildPanelToggle(HierarchyTitle, ref _showHierarchy);
            BuildPanelToggle(InspectorTitle, ref _showInspector);
            BuildPanelToggle(StatsTitle, ref _showStats);
            BuildPanelToggle(ConsoleTitle, ref _showConsole);
            BuildPanelToggle(ShadowMapTitle, ref _showShadowMap);
            ImGui.Separator();
            if (ImGui.BeginMenu("Modo"))
            {
                foreach (SceneViewMode mode in Enum.GetValues<SceneViewMode>())
                {
                    if (ImGui.MenuItem(ViewModeLabels[(int)mode], string.Empty, ViewMode == mode) && ViewMode != mode)
                    {
                        ViewMode = mode;
                        Log.Info($"Menú Ver > Modo: {ViewModeLabels[(int)mode]}.");
                    }
                }

                ImGui.EndMenu();
            }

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

    private static void BuildCreateLightItem(EditorUiData data, string label, LightKind kind)
    {
        if (ImGui.MenuItem(label))
        {
            // Por encima de lo que se mira: así la luz no tapa nada y su icono se ve.
            GameObject created = data.Editor.CreateLight(kind, data.Camera.Target);
            Vector3 position = created.Transform.Position;
            Log.Info(FormattableString.Invariant(
                $"Menú Crear > {label}: '{created.Name}' en ({position.X:0.00}, {position.Y:0.00}, {position.Z:0.00})."));
        }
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
        if (io.WantTextInput || ImGui.IsAnyItemActive() || Gizmo.IsDragging || IsModalOpen || _propertyEdit != PropertyKind.None)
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
                // El icono de una luz gana a lo que hay detrás: sin malla, una luz no se podría elegir de otro modo en la escena.
                RequestSelection(PickLightIcon(data.Editor.Scene, camera, viewport, ImGui.GetMousePos()) ?? ScenePicker.Pick(data.Editor.Scene, ray));
            }
        }

        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        DrawLightIcons(drawList, data.Editor.Scene, selected, camera, viewport);
        if (selected is not null)
        {
            DrawGizmo(drawList, selected, camera, viewport);
        }

        // Fuera del modo normal, se dice cuál: si no, alguien podría creer que la escena perdió sus luces.
        string label = ViewMode == SceneViewMode.Shaded ? ToolLabel(Gizmo.Mode) : $"{ToolLabel(Gizmo.Mode)} · Modo: {ViewModeLabels[(int)ViewMode]}";
        drawList.AddText(viewport.WindowPosition + ToolLabelOffset, ImGui.GetColorU32(ImGuiCol.Text), label);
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

    /// <summary>La luz cuyo icono está bajo el cursor (la más cercana a él), o <c>null</c> si no hay ninguno.</summary>
    private static GameObject? PickLightIcon(GameScene scene, Camera camera, SceneViewport viewport, Vector2 mouse)
    {
        GameObject? nearest = null;
        float nearestDistance = LightIconPickRadius;
        foreach (GameObject gameObject in scene.Objects)
        {
            if (gameObject.GetComponent<Light>() is not Light light || !camera.IsInFront(light.WorldPosition))
            {
                continue;
            }

            float distance = Vector2.Distance(ToWindow(light.WorldPosition, camera, viewport), mouse);
            if (distance <= nearestDistance)
            {
                nearest = gameObject;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>
    /// Cada luz se marca con un círculo de su color; una direccional, además, con una flecha hacia donde ilumina. La
    /// seleccionada lleva el borde amarillo, como el asa que se arrastra.
    /// </summary>
    private static void DrawLightIcons(ImDrawListPtr drawList, GameScene scene, GameObject? selected, Camera camera, SceneViewport viewport)
    {
        foreach (GameObject gameObject in scene.Objects)
        {
            if (gameObject.GetComponent<Light>() is not Light light || !camera.IsInFront(light.WorldPosition))
            {
                continue;
            }

            Vector2 center = ToWindow(light.WorldPosition, camera, viewport);
            uint outline = ImGui.GetColorU32(ReferenceEquals(gameObject, selected) ? GizmoHighlightColor : Vector4.One);
            drawList.AddCircleFilled(center, LightIconRadius * 0.6f, ImGui.GetColorU32(new Vector4(light.Color, 1f)));
            drawList.AddCircle(center, LightIconRadius, outline, 16, 2f);

            if (light.Kind == LightKind.Directional)
            {
                float distance = Vector3.Distance(camera.Position, light.WorldPosition);
                float visibleHeight = 2f * distance * MathF.Tan(float.DegreesToRadians(camera.FieldOfViewDegrees) / 2f);
                Vector3 tip = light.WorldPosition + (light.WorldDirection * visibleHeight * LightArrowScreenFraction);
                if (camera.IsInFront(tip))
                {
                    Vector2 end = ToWindow(tip, camera, viewport);
                    drawList.AddLine(center, end, outline, 2f);
                    drawList.AddCircleFilled(end, 3f, outline);
                }
            }
        }
    }

    private static Vector2 ToWindow(Vector3 point, Camera camera, SceneViewport viewport) =>
        viewport.ImagePointToWindow(camera.WorldToPixel(point, viewport.PixelWidth, viewport.PixelHeight));

    /// <summary>El color de un asa: rojo, verde y azul para X, Y y Z, los mismos de los ejes de la cuadrícula.</summary>
    private static Vector3 GetGizmoColor(GizmoAxis axis) => axis switch
    {
        GizmoAxis.X => Primitives.GridAxisXColor,
        GizmoAxis.Y => Primitives.AxisYColor,
        _ => Primitives.GridAxisZColor,
    };

    private void BuildInspectorPanel(SceneEditor editor, TextureCache textures)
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
                if (selected.GetComponent<MeshRenderer>() is MeshRenderer meshRenderer)
                {
                    BuildMaterialSection(editor, selected, meshRenderer, textures);
                }

                if (selected.GetComponent<Light>() is Light light)
                {
                    BuildLightSection(editor, selected, light);
                }

                BuildParentInfo(selected);
            }
            else
            {
                ImGui.TextUnformatted("No hay nada seleccionado.");
                BuildSceneSection(editor);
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

    /// <summary>
    /// Color, brillo y textura del material. Cada edición entera (un arrastre, una vez el selector de color, elegir o
    /// quitar la textura) se deshace de una vez.
    /// </summary>
    private void BuildMaterialSection(SceneEditor editor, GameObject selected, MeshRenderer meshRenderer, TextureCache textures)
    {
        Material material = meshRenderer.Material;
        MaterialState before = material.Capture();
        bool changed = false;

        ImGui.Separator();
        ImGui.TextUnformatted("Material");

        Vector3 color = material.Color;
        if (ImGui.ColorEdit3("Color##material", ref color))
        {
            material.Color = Vector3.Clamp(color, Vector3.Zero, Vector3.One);
            changed = true;
        }

        float glossiness = material.Glossiness;
        if (ImGui.SliderFloat("Brillo", ref glossiness, 0f, 1f, "%.2f", ImGuiSliderFlags.AlwaysClamp))
        {
            material.Glossiness = Math.Clamp(glossiness, 0f, 1f);
            changed = true;
        }

        // Luz propia: se suma al color iluminado (un neón, una pantalla). En negro, no hay.
        Vector3 emission = material.Emission;
        if (ImGui.ColorEdit3("Emisión", ref emission))
        {
            material.Emission = Vector3.Clamp(emission, Vector3.Zero, Vector3.One);
            changed = true;
        }

        if (material.AlphaCutoff is float cutoff &&
            ImGui.SliderFloat("Recorte", ref cutoff, 0f, 1f, "%.2f", ImGuiSliderFlags.AlwaysClamp))
        {
            material.AlphaCutoff = Math.Clamp(cutoff, 0f, 1f);
            changed = true;
        }

        if (changed)
        {
            BeginPropertyEdit(editor, PropertyKind.Material, selected);
            _materialBefore ??= before;
        }

        BuildMaterialSwitches(editor, selected, material);
        BuildTextureField(editor, selected, material, textures);
        ImGui.TextUnformatted($"Malla: {meshRenderer.Mesh.VertexCount} vértices, {meshRenderer.Mesh.TriangleCount} triángulos");
    }

    /// <summary>
    /// El nombre del archivo de la textura (la ruta entera, al pasar el ratón), los botones para elegirla y quitarla, una
    /// vista previa y, si la imagen no se pudo leer, el motivo. "Elegir..." no abre aquí el diálogo: lo pide, y el editor
    /// lo abre al terminar el fotograma.
    /// </summary>
    private void BuildTextureField(SceneEditor editor, GameObject selected, Material material, TextureCache textures)
    {
        string? path = material.TexturePath;
        ModelTextureReference? modelTexture = material.ModelTexture;
        string? fullPath = path ?? modelTexture?.ModelPath;
        ImGui.TextUnformatted(
            path is not null ? $"Textura: {Path.GetFileName(path)}"
            : modelTexture is not null ? $"Textura: la {modelTexture.Texture} del modelo {Path.GetFileName(modelTexture.ModelPath)}"
            : "Textura: ninguna");
        if (fullPath is not null && ImGui.IsItemHovered())
        {
            // Un tooltip con TextUnformatted, no SetTooltip: un "%" en la ruta no debe tomarse como formato.
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(fullPath);
            ImGui.EndTooltip();
        }

        if (ImGui.Button("Elegir...##textura"))
        {
            _textureRequest = selected;
        }

        if (fullPath is null)
        {
            return;
        }

        ImGui.SameLine();
        if (ImGui.Button("Quitar##textura"))
        {
            // Si había una edición del material sin anotar, primero esa: cada una se deshace por separado.
            if (_propertyEdit != PropertyKind.None)
            {
                FinishPropertyEdit(editor);
            }

            editor.SetTexture(selected, null);
            Log.Info($"Textura de '{selected.Name}' quitada.");
            return;
        }

        Texture2D texture = modelTexture is not null ? textures.Get(modelTexture) : textures.Get(path);
        float side = ImGui.GetFontSize() * TexturePreviewLetters;
        float scale = side / Math.Max(texture.Width, texture.Height);
        ImGui.Image(texture.Handle, new Vector2(texture.Width * scale, texture.Height * scale));

        if ((modelTexture is not null ? textures.GetProblem(modelTexture) : textures.GetProblem(path!)) is string problem)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, WarningTextColor);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + (ImGui.GetFontSize() * InspectorWrapLetters));
            // La ruta entera está en el nombre (al pasar el ratón): aquí basta el nombre del archivo.
            string shortProblem = problem.Replace(fullPath, Path.GetFileName(fullPath), StringComparison.OrdinalIgnoreCase);
            ImGui.TextUnformatted($"Se ve un tablero magenta en su lugar. {shortProblem}");
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
        }
    }

    /// <summary>
    /// Las casillas del material (doble cara y recorte) y la imagen de la emisión de un modelo, que se puede quitar. Cada
    /// cambio se deshace por separado.
    /// </summary>
    private void BuildMaterialSwitches(SceneEditor editor, GameObject selected, Material material)
    {
        void Change(MaterialState state, string what)
        {
            // Si había una edición del material sin anotar, primero esa: cada una se deshace por separado.
            if (_propertyEdit != PropertyKind.None)
            {
                FinishPropertyEdit(editor);
            }

            editor.SetMaterial(selected, state);
            Log.Info($"Material de '{selected.Name}': {what}.");
        }

        bool doubleSided = material.DoubleSided;
        if (ImGui.Checkbox("Doble cara", ref doubleSided))
        {
            Change(material.Capture() with { DoubleSided = doubleSided }, doubleSided ? "doble cara" : "una sola cara");
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Se ven las dos caras de cada triángulo (una hoja, un cartel).");
        }

        bool cut = material.AlphaCutoff is not null;
        if (ImGui.Checkbox("Recortar lo transparente", ref cut))
        {
            Change(material.Capture() with { AlphaCutoff = cut ? DefaultAlphaCutoff : null }, cut ? "con recorte" : "sin recorte");
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Lo que en la imagen tenga menos opacidad que el recorte no se dibuja (el fondo de una hoja).");
        }

        if (material.EmissionTexture is ModelTextureReference emissionTexture)
        {
            ImGui.TextUnformatted($"Emisión con la imagen {emissionTexture.Texture} del modelo");
            ImGui.SameLine();
            if (ImGui.Button("Quitar##emision"))
            {
                Change(material.Capture() with { EmissionTexture = null }, "sin imagen de emisión");
            }
        }
    }

    /// <summary>Clase, color, intensidad y alcance de la luz. La dirección de una direccional se cambia girando el objeto.</summary>
    private void BuildLightSection(SceneEditor editor, GameObject selected, Light light)
    {
        LightState before = light.Capture();
        bool changed = false;

        ImGui.Separator();
        ImGui.TextUnformatted("Luz");

        int kind = (int)light.Kind;
        if (ImGui.Combo("Tipo", ref kind, LightKindLabels, LightKindLabels.Length) && Enum.IsDefined((LightKind)kind))
        {
            light.Kind = (LightKind)kind;
            changed = true;
        }

        Vector3 color = light.Color;
        if (ImGui.ColorEdit3("Color##luz", ref color))
        {
            light.Color = Vector3.Clamp(color, Vector3.Zero, Vector3.One);
            changed = true;
        }

        float intensity = light.Intensity;
        if (ImGui.DragFloat("Intensidad", ref intensity, LightIntensityDragSpeed, 0f, Light.MaxIntensity, "%.2f", ImGuiSliderFlags.AlwaysClamp))
        {
            light.Intensity = Math.Clamp(intensity, 0f, Light.MaxIntensity);
            changed = true;
        }

        if (light.Kind == LightKind.Point)
        {
            float range = light.Range;
            if (ImGui.DragFloat("Alcance", ref range, LightRangeDragSpeed, MinLightRange, Light.MaxRange, "%.2f", ImGuiSliderFlags.AlwaysClamp))
            {
                light.Range = Math.Clamp(range, MinLightRange, Light.MaxRange);
                changed = true;
            }
        }
        else
        {
            ImGui.TextUnformatted("Ilumina hacia donde apunta: gírala con E.");
        }

        if (changed)
        {
            BeginPropertyEdit(editor, PropertyKind.Light, selected);
            _lightBefore ??= before;
        }

        BuildShadowSwitch(editor, selected, light);
    }

    /// <summary>
    /// La casilla Sombras: un cambio de una vez, que se deshace por separado. Las puntuales todavía no dan sombra, y solo da
    /// sombra la primera direccional que la tenga: el Inspector lo dice.
    /// </summary>
    private void BuildShadowSwitch(SceneEditor editor, GameObject selected, Light light)
    {
        if (light.Kind == LightKind.Point)
        {
            ImGui.TextUnformatted("Las luces puntuales todavía no dan sombra.");
            return;
        }

        bool shadows = light.CastsShadows;
        if (ImGui.Checkbox("Sombras", ref shadows))
        {
            // Si había una edición de la luz sin anotar, primero esa: cada una se deshace por separado.
            if (_propertyEdit != PropertyKind.None)
            {
                FinishPropertyEdit(editor);
            }

            LightState before = light.Capture();
            light.CastsShadows = shadows;
            editor.RecordLightChange(selected, before);
            Log.Info($"Luz '{selected.Name}': {(shadows ? "con sombras" : "sin sombras")}.");
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Los objetos tapan esta luz y dan sombra. Solo da sombra la primera luz direccional que la tenga.");
        }

        if (shadows && Shadows.CasterIndex(Lighting.Collect(editor.Scene, out _)) is int index &&
            !ReferenceEquals(ShadowCaster(editor.Scene, index), light))
        {
            ImGui.TextUnformatted("Ya da sombra otra luz direccional: esta, no.");
        }
    }

    // La luz de la escena que ocupa el puesto "index" en la lista de Lighting.Collect (el mismo orden: la jerarquía).
    private static Light? ShadowCaster(GameScene scene, int index) =>
        scene.Roots.SelectMany(root => root.Descendants.Prepend(root))
            .Select(gameObject => gameObject.GetComponent<Light>())
            .OfType<Light>()
            .ElementAtOrDefault(index);

    /// <summary>Sin nada seleccionado, el Inspector muestra lo que es de toda la escena: la luz ambiente y cuántas luces hay.</summary>
    private void BuildSceneSection(SceneEditor editor)
    {
        GameScene scene = editor.Scene;
        ImGui.Separator();
        ImGui.TextUnformatted("Escena");

        Vector3 before = scene.AmbientColor;
        Vector3 ambient = before;
        if (ImGui.ColorEdit3("Luz ambiente", ref ambient))
        {
            scene.AmbientColor = Vector3.Clamp(ambient, Vector3.Zero, Vector3.One);
            BeginPropertyEdit(editor, PropertyKind.Ambient, null);
            _ambientBefore ??= before;
        }

        ImGui.TextUnformatted(DescribeLights(scene));
    }

    private static string DescribeLights(GameScene scene)
    {
        Lighting.Collect(scene, out int count);
        return count switch
        {
            0 => "Luces: ninguna (se usa la luz por defecto)",
            > Lighting.MaxLights => $"Luces: {count} (solo se usan las {Lighting.MaxLights} primeras)",
            _ => $"Luces: {count}",
        };
    }

    /// <summary>
    /// Empieza a seguir una edición de propiedades. Si había otra de algo distinto (otro objeto u otra sección), se anota
    /// antes esa: cada una se deshace por separado.
    /// </summary>
    private void BeginPropertyEdit(SceneEditor editor, PropertyKind kind, GameObject? target)
    {
        if (_propertyEdit != PropertyKind.None && (_propertyEdit != kind || !ReferenceEquals(_propertyEditTarget, target)))
        {
            FinishPropertyEdit(editor);
        }

        _propertyEdit = kind;
        _propertyEditTarget = target;
    }

    /// <summary>
    /// Anota la edición de propiedades en curso cuando ya terminó: el ratón está suelto y no se está escribiendo en ningún
    /// campo. Así un arrastre del selector de color, por largo que sea, es un solo paso de deshacer.
    /// </summary>
    private void FinishPropertyEditWhenIdle(SceneEditor editor)
    {
        if (_propertyEdit != PropertyKind.None && !ImGui.IsMouseDown(ImGuiMouseButton.Left) && !ImGui.IsAnyItemActive())
        {
            FinishPropertyEdit(editor);
        }
    }

    private void FinishPropertyEdit(SceneEditor editor)
    {
        GameObject? target = _propertyEditTarget;
        switch (_propertyEdit)
        {
            case PropertyKind.Material when target?.GetComponent<MeshRenderer>() is not null && _materialBefore is MaterialState material:
                editor.RecordMaterialChange(target, material);
                Log.Info($"Material de '{target.Name}' cambiado.");
                break;

            case PropertyKind.Light when target?.GetComponent<Light>() is not null && _lightBefore is LightState light:
                editor.RecordLightChange(target, light);
                Log.Info($"Luz '{target.Name}' cambiada.");
                break;

            case PropertyKind.Ambient when _ambientBefore is Vector3 ambient:
                editor.RecordAmbientChange(ambient);
                Log.Info("Luz ambiente cambiada.");
                break;
        }

        ForgetPropertyEdit();
    }

    private void ForgetPropertyEdit()
    {
        _propertyEdit = PropertyKind.None;
        _propertyEditTarget = null;
        _materialBefore = null;
        _lightBefore = null;
        _ambientBefore = null;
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
            BuildGpuMemory();
            ImGui.Separator();
            BuildPassTable(data.Render);
            ImGui.Separator();
            GameScene scene = data.Editor.Scene;
            ImGui.TextUnformatted($"Objetos: {scene.Objects.Count}");
            ImGui.TextUnformatted(DescribeLights(scene));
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

    /// <summary>La memoria de la GPU que ocupa lo del motor, estimada por su tamaño (ver <see cref="GpuMemory"/>).</summary>
    private static void BuildGpuMemory()
    {
        ImGui.TextUnformatted($"Memoria de GPU (estimada): {Megabytes(GpuMemory.Total)}");
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Calculada con el tamaño de cada objeto: el driver puede usar algo más. No cuenta la interfaz.");
        }

        ImGui.TextUnformatted($"  texturas {Megabytes(GpuMemory.Textures)}, mallas {Megabytes(GpuMemory.Meshes)}");
        ImGui.TextUnformatted($"  escena y sombras {Megabytes(GpuMemory.RenderTargets)}");
    }

    /// <summary>
    /// Cada pasada del último fotograma: llamadas de dibujo, triángulos y tiempo de GPU (media de los últimos fotogramas). La
    /// escena se dibuja antes que la interfaz, así que lo de la interfaz es del fotograma anterior.
    /// </summary>
    private static void BuildPassTable(RenderStatistics render)
    {
        if (!ImGui.BeginTable("##Pasadas", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.RowBg))
        {
            return;
        }

        ImGui.TableSetupColumn("Pasada");
        ImGui.TableSetupColumn("Llamadas");
        ImGui.TableSetupColumn("Triángulos");
        ImGui.TableSetupColumn("GPU");
        ImGui.TableHeadersRow();

        foreach ((RenderPass pass, string name) in new[] { (RenderPass.Shadows, "Sombras"), (RenderPass.Scene, "Escena"), (RenderPass.Interface, "Interfaz") })
        {
            PassCounts counts = render.Counts(pass);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(name);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(counts.DrawCalls.ToString("#,0", Thousands));
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(counts.Triangles.ToString("#,0", Thousands));
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(render.GpuSamples(pass) > 0 ? FormattableString.Invariant($"{render.GpuMilliseconds(pass):0.00} ms") : "-");
        }

        ImGui.EndTable();
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Llamadas de dibujo y triángulos del último fotograma; tiempo de GPU, media de los últimos 60.");
        }
    }

    // Megabytes con un decimal y punto decimal, como el resto de cifras del panel (ver D-028).
    private static string Megabytes(long bytes) => FormattableString.Invariant($"{bytes / (1024.0 * 1024.0):0.0} MB");

    /// <summary>
    /// Las últimas líneas del registro, con casillas para elegir qué gravedades se ven, y botones para copiarlas y vaciarlas.
    /// Si se estaba viendo el final, sigue al final cuando llegan líneas nuevas.
    /// </summary>
    private void BuildConsolePanel()
    {
        ConsolePanel = null;
        ConsoleLines = default;
        if (!_showConsole)
        {
            return;
        }

        ImGui.SetNextWindowPos(ConsoleFirstPosition, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(ConsoleFirstSize, ImGuiCond.FirstUseEver);
        if (ImGui.Begin(ConsoleTitle, ref _showConsole))
        {
            ConsolePanel = new PanelState(ImGui.GetWindowPos(), ImGui.GetWindowSize(), ImGui.IsWindowDocked());
            RefreshConsoleEntries();

            bool info = _consoleFilter.Info;
            bool warnings = _consoleFilter.Warnings;
            bool errors = _consoleFilter.Errors;
            // Lo que va tras "###" identifica la casilla: así no cambia aunque cambie la cuenta.
            ImGui.Checkbox($"Información ({_consoleInfo})###ConsolaInfo", ref info);
            ImGui.SameLine();
            ImGui.Checkbox($"Avisos ({_consoleWarnings})###ConsolaAvisos", ref warnings);
            ImGui.SameLine();
            ImGui.Checkbox($"Errores ({_consoleErrors})###ConsolaErrores", ref errors);
            _consoleFilter = new ConsoleFilter(info, warnings, errors);

            IReadOnlyList<LogEntry> shown = _consoleFilter.Apply(_consoleEntries);
            ImGui.SameLine();
            if (ImGui.Button("Copiar"))
            {
                ImGui.SetClipboardText(string.Join(Environment.NewLine, shown.Select(entry => Log.Format(entry.Time, entry.Level, entry.Message))));
                Log.Info($"Consola: {shown.Count} línea(s) copiadas.");
            }

            ImGui.SameLine();
            if (ImGui.Button("Limpiar"))
            {
                Log.History.Clear();
                RefreshConsoleEntries();
                shown = [];
            }

            long dropped = Log.History.Dropped;
            if (dropped > 0)
            {
                ImGui.TextDisabled($"Se guardan las últimas {Log.History.Capacity} líneas; las {dropped} anteriores siguen en el terminal.");
            }

            ConsoleLines = (_consoleEntries.Count, shown.Count);
            BuildConsoleLines(shown);
        }

        ImGui.End();
    }

    private void RefreshConsoleEntries()
    {
        long version = Log.History.Version;
        if (version == _consoleVersion)
        {
            return;
        }

        _consoleVersion = version;
        _consoleEntries = Log.History.Snapshot();
        _consoleInfo = _consoleEntries.Count(entry => entry.Level == LogLevel.Info);
        _consoleWarnings = _consoleEntries.Count(entry => entry.Level == LogLevel.Warning);
        _consoleErrors = _consoleEntries.Count(entry => entry.Level == LogLevel.Error);
    }

    private static void BuildConsoleLines(IReadOnlyList<LogEntry> shown)
    {
        if (!ImGui.BeginChild("##LineasConsola", Vector2.Zero, ImGuiChildFlags.Borders, ImGuiWindowFlags.HorizontalScrollbar))
        {
            ImGui.EndChild();
            return;
        }

        // Se mira antes de añadir las líneas: si se estaba al final, se sigue al final.
        bool atBottom = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 1f;
        foreach (LogEntry entry in shown)
        {
            string text = $"{entry.Time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)}  {entry.Message}";
            switch (entry.Level)
            {
                case LogLevel.Warning:
                    ImGui.PushStyleColor(ImGuiCol.Text, WarningTextColor);
                    ImGui.TextUnformatted(text);
                    ImGui.PopStyleColor();
                    break;
                case LogLevel.Error:
                    ImGui.PushStyleColor(ImGuiCol.Text, ErrorTextColor);
                    ImGui.TextUnformatted(text);
                    ImGui.PopStyleColor();
                    break;
                default:
                    ImGui.TextUnformatted(text);
                    break;
            }
        }

        if (atBottom)
        {
            ImGui.SetScrollHereY(1f);
        }

        ImGui.EndChild();
    }

    /// <summary>
    /// Lo que ve la luz que da sombra: el mapa en gris (oscuro, cerca de la luz; blanco, nada), qué luz es y cuánto mide
    /// cada píxel del mapa en la escena. Así se entiende por qué una sombra sale borrosa en una escena grande.
    /// </summary>
    private void BuildShadowMapPanel(EditorUiData data)
    {
        ShadowMapPanelVisible = false;
        ShadowMapImageShown = false;
        if (!_showShadowMap)
        {
            return;
        }

        ImGui.SetNextWindowPos(ShadowMapFirstPosition, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(ShadowMapFirstSize, ImGuiCond.FirstUseEver);
        if (ImGui.Begin(ShadowMapTitle, ref _showShadowMap))
        {
            ShadowMapPanelVisible = true;
            GameScene scene = data.Editor.Scene;
            int? index = Shadows.CasterIndex(Lighting.Collect(scene, out int lightCount));
            if (index is null || data.ShadowView is not ShadowView view)
            {
                ImGui.PushTextWrapPos(0f);
                ImGui.TextUnformatted(index is null
                    ? "Ninguna luz da sombra. Marca Sombras en una luz direccional."
                    : "No hay objetos que den sombra.");
                ImGui.PopTextWrapPos();
            }
            else
            {
                string light = lightCount == 0 ? "la luz por defecto" : $"'{ShadowCasterObject(scene, index.Value)?.Name}'";
                float side = view.TexelSize * Shadows.MapSize;
                ImGui.TextUnformatted($"Luz: {light}");
                ImGui.TextUnformatted(FormattableString.Invariant($"Abarca {side:0.##} x {side:0.##} unidades"));
                ImGui.TextUnformatted(FormattableString.Invariant($"Cada píxel del mapa: {view.TexelSize:0.####} unidades"));

                float width = MathF.Max(ImGui.GetContentRegionAvail().X, 1f);
                float height = MathF.Max(ImGui.GetContentRegionAvail().Y - ImGui.GetTextLineHeightWithSpacing(), 1f);
                float size = MathF.Min(width, height);
                ImGui.Image(data.ShadowMapViewHandle, new Vector2(size, size), Framebuffer.PanelTopLeftUv, Framebuffer.PanelBottomRightUv);
                ShadowMapImageShown = true;
                ImGui.TextDisabled("Oscuro: cerca de la luz. Blanco: nada.");
            }
        }

        ImGui.End();
    }

    // El objeto de la luz que ocupa el puesto "index" en la lista de Lighting.Collect (el mismo orden: la jerarquía).
    private static GameObject? ShadowCasterObject(GameScene scene, int index) =>
        scene.Roots.SelectMany(root => root.Descendants.Prepend(root))
            .Where(gameObject => gameObject.GetComponent<Light>() is not null)
            .ElementAtOrDefault(index);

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
