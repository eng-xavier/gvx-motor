using System.Numerics;
using GVX.Editor.ImGuiBackend;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Scene;
using GVX.Rendering.OpenGL;
using ImGuiNET;

namespace GVX.Editor.Panels;

/// <summary>Datos de solo lectura que muestra la interfaz en cada fotograma.</summary>
internal sealed record EditorUiData(
    FrameStats Frames,
    OrbitCamera Camera,
    int SceneTextureHandle,
    string GpuName,
    string OpenGLVersion,
    int GpuResources,
    int SceneTriangles,
    int SceneLines);

/// <summary>Menú principal, paneles acoplables (escena y estadísticas) y ventana "Acerca de".</summary>
internal sealed class EditorUi
{
    private const string DockSpaceName = "GvxDockSpace";
    private const string SceneTitle = "Escena";
    private const string StatsTitle = "Estadísticas";

    // Parte del ancho que ocupan las estadísticas en la disposición inicial.
    private const float StatsWidthShare = 0.25f;

    private static readonly Vector2 FloatingSceneSize = new(640f, 360f);

    private bool _layoutBuilt;
    private bool _showStats = true;
    private bool _showAbout;

    /// <summary>Se activa cuando el usuario elige Archivo > Salir.</summary>
    public bool ExitRequested { get; private set; }

    /// <summary>Lugar del primer elemento del menú, en píxeles de ventana (esquina superior izquierda y tamaño).</summary>
    public (Vector2 Position, Vector2 Size) FirstMenuRect { get; private set; }

    /// <summary>Lugar del panel de estadísticas en el último fotograma, o <c>null</c> si está oculto.</summary>
    public (Vector2 Position, Vector2 Size)? StatsPanelRect { get; private set; }

    /// <summary>Espacio del panel "Escena" en este fotograma. Vacío si el panel no se ve.</summary>
    public SceneViewport SceneViewport { get; private set; }

    /// <summary>Indica si el cursor está sobre la imagen de la escena, sin nada que la tape.</summary>
    public bool SceneHovered { get; private set; }

    /// <summary>Indica si el panel "Escena" está acoplado.</summary>
    public bool ScenePanelDocked { get; private set; }

    /// <summary>Indica si el panel de estadísticas está acoplado.</summary>
    public bool StatsPanelDocked { get; private set; }

    /// <summary>Declara los elementos de la interfaz para este fotograma.</summary>
    public void Build(EditorUiData data)
    {
        BuildMainMenu();
        BuildDockSpace();
        BuildScenePanel(data);
        BuildStatsPanel(data);
        BuildAboutWindow(data);
    }

    private void BuildMainMenu()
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

        if (ImGui.BeginMenu("Ver"))
        {
            if (ImGui.MenuItem(StatsTitle, string.Empty, _showStats))
            {
                _showStats = !_showStats;
                Log.Info($"Menú Ver > {StatsTitle}: {(_showStats ? "visible" : "oculto")}.");
            }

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
                DockBuilder.SplitLeftRight(dockSpaceId, viewport.WorkSize, SceneTitle, StatsTitle, StatsWidthShare);
            }
            catch (EntryPointNotFoundException ex)
            {
                // Los paneles siguen funcionando: arrancan flotando y se pueden acoplar a mano.
                Log.Warning($"No se pudo crear la disposición inicial de los paneles: {ex.Message}");
            }
        }

        ImGui.DockSpaceOverViewport(dockSpaceId, viewport);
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
            }
        }

        ImGui.End();
    }

    private void BuildStatsPanel(EditorUiData data)
    {
        StatsPanelRect = null;
        StatsPanelDocked = false;
        if (!_showStats)
        {
            return;
        }

        if (ImGui.Begin(StatsTitle, ref _showStats))
        {
            StatsPanelRect = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
            StatsPanelDocked = ImGui.IsWindowDocked();

            // TextUnformatted: el texto se muestra tal cual, sin interpretar ningún "%" como formato.
            // Invariante: punto decimal siempre, igual que en el registro (ver docs/DECISIONS.md, D-028).
            ImGui.TextUnformatted(FormattableString.Invariant($"FPS: {data.Frames.FramesPerSecond:0.0}"));
            ImGui.TextUnformatted(FormattableString.Invariant($"Fotograma: {data.Frames.AverageMilliseconds:0.00} ms"));
            ImGui.Separator();
            ImGui.TextUnformatted($"GPU: {data.GpuName}");
            ImGui.TextUnformatted($"Recursos de GPU: {data.GpuResources}");
            ImGui.Separator();
            ImGui.TextUnformatted($"Escena: {data.SceneTriangles} triángulos, {data.SceneLines} líneas");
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
