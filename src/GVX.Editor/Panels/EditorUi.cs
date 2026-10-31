using System.Numerics;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Scene;
using ImGuiNET;

namespace GVX.Editor.Panels;

/// <summary>Datos de solo lectura que muestra la interfaz en cada fotograma.</summary>
internal sealed record EditorUiData(
    FrameStats Frames,
    OrbitCamera Camera,
    string GpuName,
    string OpenGLVersion,
    int GpuResources,
    int SceneTriangles,
    int SceneLines);

/// <summary>Menú principal, panel de estadísticas y ventana "Acerca de".</summary>
internal sealed class EditorUi
{
    private const float PanelMargin = 10f;
    private const string StatsTitle = "Estadísticas";

    private bool _showStats = true;
    private bool _showAbout;

    /// <summary>Se activa cuando el usuario elige Archivo > Salir.</summary>
    public bool ExitRequested { get; private set; }

    /// <summary>Lugar del primer elemento del menú, en píxeles de ventana (esquina superior izquierda y tamaño).</summary>
    public (Vector2 Position, Vector2 Size) FirstMenuRect { get; private set; }

    /// <summary>Lugar del panel de estadísticas en el último fotograma, o <c>null</c> si está oculto.</summary>
    public (Vector2 Position, Vector2 Size)? StatsPanelRect { get; private set; }

    /// <summary>Declara los elementos de la interfaz para este fotograma.</summary>
    public void Build(EditorUiData data)
    {
        BuildMainMenu();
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

    private void BuildStatsPanel(EditorUiData data)
    {
        StatsPanelRect = null;
        if (!_showStats)
        {
            return;
        }

        ImGui.SetNextWindowPos(new Vector2(PanelMargin, ImGui.GetFrameHeight() + PanelMargin), ImGuiCond.FirstUseEver);
        if (ImGui.Begin(StatsTitle, ref _showStats, ImGuiWindowFlags.AlwaysAutoResize))
        {
            StatsPanelRect = (ImGui.GetWindowPos(), ImGui.GetWindowSize());

            // TextUnformatted: el texto se muestra tal cual, sin interpretar ningún "%" como formato.
            // Invariante: punto decimal siempre, igual que en el registro (ver docs/DECISIONS.md, D-028).
            ImGui.TextUnformatted(FormattableString.Invariant($"FPS: {data.Frames.FramesPerSecond:0.0}"));
            ImGui.TextUnformatted(FormattableString.Invariant($"Fotograma: {data.Frames.AverageMilliseconds:0.00} ms"));
            ImGui.Separator();
            ImGui.TextUnformatted($"GPU: {data.GpuName}");
            ImGui.TextUnformatted($"Recursos de GPU: {data.GpuResources}");
            ImGui.Separator();
            ImGui.TextUnformatted($"Escena: {data.SceneTriangles} triángulos, {data.SceneLines} líneas");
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
        if (ImGui.Begin("Acerca de", ref _showAbout, ImGuiWindowFlags.AlwaysAutoResize))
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
