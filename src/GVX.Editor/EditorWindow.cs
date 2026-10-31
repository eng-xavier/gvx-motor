using System.Numerics;
using GVX.Editor.ImGuiBackend;
using GVX.Editor.Panels;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using ImGuiNET;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Vector2i = OpenTK.Mathematics.Vector2i;

namespace GVX.Editor;

/// <summary>
/// Ventana principal del editor. Gestiona el ciclo de vida de la ventana, el ratón, el teclado y la escena de
/// prueba; el dibujo lo delega en <see cref="Renderer"/> y la interfaz, en <see cref="EditorUi"/>.
/// </summary>
internal sealed class EditorWindow : GameWindow
{
    // El cubo (de arista 1) se apoya sobre la cuadrícula: su centro queda a media arista por encima del origen.
    private static readonly Vector3 CubePosition = new(0f, 0.5f, 0f);

    // Vista inicial: mira al centro del cubo desde arriba y en diagonal. F vuelve a este punto y esta distancia.
    private const float HomeDistance = 6f;
    private const float HomeAzimuthDegrees = 35f;
    private const float HomeElevationDegrees = 25f;

    // Puntos del suelo que comprueba la prueba de humo. Están a media celda: ahí no los cruza otra línea.
    private static readonly Vector3 SmokeAxisXPoint = new(2.5f, 0f, 0f);
    private static readonly Vector3 SmokeAxisZPoint = new(0f, 0f, 2.5f);
    private static readonly Vector3 SmokeEmptyCellPoint = new(2.5f, 0f, -0.5f);

    // Una línea mide un píxel y el redondeo de la GPU puede moverla un poco: se busca alrededor del punto calculado.
    private const int SmokeLineSearchRadius = 2;

    // Tramo del eje X que queda debajo del cubo: desde arriba, el cubo debe taparlo.
    private static readonly Vector3 SmokeHiddenAxisPoint = new(0.25f, 0f, 0f);

    // Con transparencia, las letras ocupan alrededor del 8 % del menú; sin ella, sus rectángulos enteros, el 21 %.
    private const double SmokeMaxTextShare = 0.15;

    // Mismo orden que Primitives.CubeFaceColors.
    private static readonly string[] CubeFaceNames = ["+X rojo", "-X naranja", "+Y verde", "-Y amarillo", "+Z azul", "-Z morado"];

    private readonly int? _exitAfterFrames;
    private readonly bool _smokeTest;
    private readonly Transform _cubeTransform = new() { Position = CubePosition };
    private readonly OrbitCamera _orbitCamera = new(CubePosition, HomeDistance, HomeAzimuthDegrees, HomeElevationDegrees);
    private readonly EditorUi _editorUi = new();
    private readonly FrameStats _frameStats = new();
    private Renderer? _renderer;
    private Shader? _shader;
    private GpuMesh? _cube;
    private GpuMesh? _grid;
    private ImGuiController? _imGui;
    private int _sceneTriangles;
    private int _sceneLines;
    private int _framesRendered;

    public EditorWindow(EditorOptions options)
        : base(GameWindowSettings.Default, CreateNativeWindowSettings())
    {
        _exitAfterFrames = options.ExitAfterFrames;
        _smokeTest = options.SmokeTest;
    }

    /// <summary>Resultado de la prueba de humo; <c>null</c> si no llegó a ejecutarse.</summary>
    public bool? SmokeTestPassed { get; private set; }

    /// <summary>
    /// Comprueba OpenGL y prepara el renderizado. La ventana sigue oculta mientras tanto,
    /// para no mostrar nada si el equipo no es compatible.
    /// </summary>
    public bool TryInitializeGraphics()
    {
#if DEBUG
        GLDebug.Enable();
#endif

        GLInfo info = GLInfo.Query();
        Log.Info($"OpenGL {info.VersionText}");
        Log.Info($"GPU: {info.Renderer} ({info.Vendor})");
        Log.Info($"GLSL: {info.ShadingLanguageVersion}");
        Log.Info($"Búfer de profundidad: {info.DepthBits} bits");

        if (!info.MeetsRequirement)
        {
            string found = info.Version?.ToString() ?? $"desconocida ('{info.VersionText}')";
            Log.Error($"GVX Motor necesita OpenGL {GLVersion.Required} o superior; este equipo ofrece la versión {found}.");
            return false;
        }

        if (!info.HasRequiredDepthBuffer)
        {
            Log.Error($"La ventana necesita un búfer de profundidad de {GLInfo.RequiredDepthBits} bits; el driver dio {info.DepthBits}.");
            return false;
        }

        _renderer = new Renderer(info);
        _renderer.Resize(FramebufferSize.X, FramebufferSize.Y);
        _orbitCamera.Camera.SetViewportSize(FramebufferSize.X, FramebufferSize.Y);

        try
        {
            _shader = Shader.FromLibrary("vertex_color");
            _shader.RequireUniforms([.. Renderer.RequiredUniforms]);
            _imGui = new ImGuiController();
        }
        catch (ShaderCompilationException ex)
        {
            Log.Error(ex.Message);
            return false;
        }
        catch (MissingUniformException ex)
        {
            Log.Error(ex.Message);
            _shader?.Dispose();
            _shader = null;
            return false;
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException or InvalidOperationException)
        {
            // La biblioteca nativa cimgui falta, no es de esta arquitectura o no es la versión esperada.
            Log.Error($"No se pudo iniciar la interfaz (Dear ImGui): {ex.Message}");
            return false;
        }

        Log.Info($"Interfaz: Dear ImGui {ImGuiController.Version}");

        MeshData cube = Primitives.CreateCube();
        _cube = new GpuMesh(cube);
        MeshData grid = Primitives.CreateGrid();
        _grid = new GpuMesh(grid);
        _sceneTriangles = cube.TriangleCount;
        _sceneLines = grid.LineCount;
        Log.Info($"Escena: cubo de {cube.VertexCount} vértices y {cube.TriangleCount} triángulos; " +
                 $"cuadrícula de {grid.LineCount} líneas.");
        Log.Info($"Cámara inicial: {DescribeCamera()}");

        VSync = VSyncMode.On;
        Log.Info($"Ventana lista: {ClientSize.X}x{ClientSize.Y}, sincronización vertical activada.");
        return true;
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        if (KeyboardState.IsKeyPressed(Keys.Escape))
        {
            Log.Info("Tecla Esc: cerrando el editor.");
            Close();
        }

        // F encuadra de nuevo el cubo sin cambiar el ángulo de la vista.
        if (!_smokeTest && KeyboardState.IsKeyPressed(Keys.F))
        {
            _orbitCamera.Frame(CubePosition, HomeDistance);
            Log.Info($"Tecla F: {DescribeCamera()}");
        }
    }

    /// <summary>
    /// Arrastrar con el botón derecho: orbitar. Con el central o con Mayús + derecho: desplazar.
    /// La interfaz recibe el ratón primero; si lo está usando, la cámara no reacciona.
    /// </summary>
    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);

        if (_smokeTest || _imGui is null)
        {
            return;
        }

        _imGui.MouseMoved(e.X, e.Y);
        if (_imGui.WantCaptureMouse)
        {
            return;
        }

        bool rightButton = MouseState.IsButtonDown(MouseButton.Right);
        bool shift = KeyboardState.IsKeyDown(Keys.LeftShift) || KeyboardState.IsKeyDown(Keys.RightShift);

        if (MouseState.IsButtonDown(MouseButton.Middle) || (rightButton && shift))
        {
            _orbitCamera.PanByPixels(e.DeltaX, e.DeltaY, ClientSize.Y);
        }
        else if (rightButton)
        {
            _orbitCamera.OrbitByPixels(e.DeltaX, e.DeltaY);
        }
    }

    /// <summary>Rueda: acercar o alejar, salvo que el cursor esté sobre la interfaz.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        if (_smokeTest || _imGui is null)
        {
            return;
        }

        _imGui.MouseWheelMoved(e.OffsetX, e.OffsetY);
        if (!_imGui.WantCaptureMouse)
        {
            _orbitCamera.Zoom(e.OffsetY);
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);

        if (!_smokeTest)
        {
            _imGui?.MouseButtonChanged(e.Button, isDown: true);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);

        if (!_smokeTest)
        {
            _imGui?.MouseButtonChanged(e.Button, isDown: false);
        }
    }

    protected override void OnMouseLeave()
    {
        base.OnMouseLeave();

        if (!_smokeTest)
        {
            _imGui?.MouseLeft();
        }
    }

    protected override void OnFocusedChanged(FocusedChangedEventArgs e)
    {
        base.OnFocusedChanged(e);

        if (!_smokeTest)
        {
            _imGui?.FocusChanged(e.IsFocused);
        }
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Minimizada no hay nada que mostrar; esperar un poco evita gastar CPU en un bucle vacío.
        if (_renderer is null || _shader is null || _cube is null || _grid is null || _imGui is null ||
            WindowState == WindowState.Minimized)
        {
            Thread.Sleep(16);
            return;
        }

        _frameStats.AddFrame(args.Time);

        _imGui.BeginFrame(
            args.Time,
            new Vector2(ClientSize.X, ClientSize.Y),
            new Vector2(FramebufferSize.X, FramebufferSize.Y));
        _editorUi.Build(new EditorUiData(
            _frameStats,
            _orbitCamera,
            _renderer.Info.Renderer,
            _renderer.Info.VersionText,
            GLResources.Alive,
            _sceneTriangles,
            _sceneLines));

        if (_editorUi.ExitRequested)
        {
            Log.Info("Menú Archivo > Salir: cerrando el editor.");
            Close();
        }

        // La cuadrícula va después del cubo a propósito: si la profundidad fallara, sus líneas se verían encima
        // de él y la prueba de humo lo detectaría.
        _renderer.BeginFrame();
        _renderer.Draw(_cube, _shader, _cubeTransform.LocalMatrix, _orbitCamera.Camera);
        _renderer.Draw(_grid, _shader, Matrix4x4.Identity, _orbitCamera.Camera);
        _imGui.Render();

        bool isLastFrame = _exitAfterFrames is int limit && _framesRendered + 1 >= limit;

        // Los píxeles se leen antes de SwapBuffers: después, la imagen oculta queda indefinida.
        if (isLastFrame && _smokeTest)
        {
            RunSmokeTest(_renderer);
        }

        SwapBuffers();
        _framesRendered++;

        if (isLastFrame)
        {
            Log.Info($"Prueba automática: {_framesRendered} fotogramas dibujados, cerrando.");
            Close();
        }
    }

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        base.OnFramebufferResize(e);
        _renderer?.Resize(e.Width, e.Height);
        _orbitCamera.Camera.SetViewportSize(e.Width, e.Height);
    }

    protected override void OnUnload()
    {
        Log.Info($"Cámara al cerrar: {DescribeCamera()}");

        // El contexto OpenGL sigue activo aquí: es el momento de liberar los objetos de GPU.
        _imGui?.Dispose();
        _grid?.Dispose();
        _cube?.Dispose();
        _shader?.Dispose();
        base.OnUnload();
    }

    /// <summary>
    /// Comprueba la imagen dibujada, usando la cámara para saber en qué píxel debe verse cada cosa:
    /// en el centro, exactamente el color de una cara del cubo (cada cara es de un solo color); en los ejes, una
    /// línea de su color; y en una esquina y en una celda de la cuadrícula, el color de fondo. Después comprueba
    /// la interfaz.
    /// </summary>
    private void RunSmokeTest(Renderer renderer)
    {
        Vector2i size = FramebufferSize;
        Vector3 center = renderer.ReadPixel(size.X / 2, size.Y / 2);

        // A la derecha y justo debajo de la barra de menú: la vista queda por encima del horizonte y ahí nunca
        // hay cuadrícula ni interfaz.
        Vector3 corner = renderer.ReadPixel(size.X - 5, size.Y - 40);

        Vector2 cellPixel = _orbitCamera.Camera.WorldToPixel(SmokeEmptyCellPoint, size.X, size.Y);
        Vector3 cell = renderer.ReadPixel((int)cellPixel.X, (int)cellPixel.Y);

        int face = -1;
        for (int i = 0; i < Primitives.CubeFaceColors.Count; i++)
        {
            if (Renderer.ColorsMatch(center, Primitives.CubeFaceColors[i]))
            {
                face = i;
                break;
            }
        }

        bool cornerIsBackground = Renderer.IsBackgroundColor(corner);
        bool cellIsBackground = Renderer.IsBackgroundColor(cell);
        bool axisX = IsLineNear(renderer, SmokeAxisXPoint, Primitives.GridAxisXColor);
        bool axisZ = IsLineNear(renderer, SmokeAxisZPoint, Primitives.GridAxisZColor);
        bool hiddenAxisVisible = IsLineNear(renderer, SmokeHiddenAxisPoint, Primitives.GridAxisXColor);
        bool uiIsCorrect = CheckUiPixels(renderer);
        SmokeTestPassed = face >= 0 && cornerIsBackground && cellIsBackground && axisX && axisZ && !hiddenAxisVisible && uiIsCorrect;

        string centerResult = face >= 0 ? $"cara {CubeFaceNames[face]} del cubo" : "NO es ninguna cara del cubo";
        Log.Info($"Prueba de humo: centro {Describe(center)} -> {centerResult}; " +
                 $"esquina {Describe(corner)} -> {(cornerIsBackground ? "fondo" : "NO es el fondo")}.");
        Log.Info($"Prueba de humo: eje X {(axisX ? "en rojo" : "NO encontrado")}; " +
                 $"eje Z {(axisZ ? "en azul" : "NO encontrado")}; " +
                 $"eje bajo el cubo {(hiddenAxisVisible ? "VISIBLE, falla la profundidad" : "oculto")}; " +
                 $"celda vacía {Describe(cell)} -> {(cellIsBackground ? "fondo" : "NO es el fondo")}.");
    }

    /// <summary>Busca una línea del color indicado alrededor del píxel donde la cámara dice que se ve el punto.</summary>
    private bool IsLineNear(Renderer renderer, Vector3 point, Vector3 color)
    {
        Vector2 pixel = _orbitCamera.Camera.WorldToPixel(point, FramebufferSize.X, FramebufferSize.Y);

        for (int y = -SmokeLineSearchRadius; y <= SmokeLineSearchRadius; y++)
        {
            for (int x = -SmokeLineSearchRadius; x <= SmokeLineSearchRadius; x++)
            {
                if (Renderer.ColorsMatch(renderer.ReadPixel((int)pixel.X + x, (int)pixel.Y + y), color))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Comprueba la interfaz: la barra de menú con su color, letras de verdad en el primer menú (necesitan la
    /// textura, el shader y la transparencia) y el panel de estadísticas con su fondo sobre la escena.
    /// </summary>
    private bool CheckUiPixels(Renderer renderer)
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        Vector4 barStyle = style.Colors[(int)ImGuiCol.MenuBarBg];
        Vector4 textStyle = style.Colors[(int)ImGuiCol.Text];
        Vector4 panelStyle = style.Colors[(int)ImGuiCol.WindowBg];

        // El extremo derecho de la barra: ahí no hay ningún menú.
        Vector3 bar = ReadWindowPixel(renderer, new Vector2(ClientSize.X - 10, 4));
        bool barIsCorrect = Renderer.ColorsMatch(bar, Renderer.BlendOverBackground(barStyle));

        var textColor = new Vector3(textStyle.X, textStyle.Y, textStyle.Z);
        (Vector2 menuPosition, Vector2 menuSize) = _editorUi.FirstMenuRect;
        int menuPixels = 0;
        int textPixels = 0;
        for (int y = 0; y < (int)menuSize.Y; y++)
        {
            for (int x = 0; x < (int)menuSize.X; x++)
            {
                menuPixels++;
                if (Renderer.ColorsMatch(ReadWindowPixel(renderer, menuPosition + new Vector2(x, y)), textColor))
                {
                    textPixels++;
                }
            }
        }

        bool textIsCorrect = textPixels > 0 && textPixels < menuPixels * SmokeMaxTextShare;

        // Dentro del margen izquierdo del panel, a media altura: ahí no hay texto, y detrás solo hay fondo.
        bool panelIsCorrect = false;
        string panelResult = "NO está visible";
        if (_editorUi.StatsPanelRect is (Vector2 panelPosition, Vector2 panelSize))
        {
            Vector3 panel = ReadWindowPixel(renderer, panelPosition + new Vector2(3f, panelSize.Y / 2f));
            panelIsCorrect = Renderer.ColorsMatch(panel, Renderer.BlendOverBackground(panelStyle));
            panelResult = $"{Describe(panel)} -> {(panelIsCorrect ? "correcto" : "NO es su fondo")}";
        }

        Log.Info($"Prueba de humo: barra de menú {Describe(bar)} -> {(barIsCorrect ? "correcta" : "NO es su color")}; " +
                 $"letras del menú: {textPixels} de {menuPixels} píxeles -> {(textIsCorrect ? "correctas" : "NO son letras")}; " +
                 $"panel {panelResult}.");

        return barIsCorrect && textIsCorrect && panelIsCorrect;
    }

    /// <summary>Lee un píxel a partir de una posición de ventana, con el origen arriba a la izquierda.</summary>
    private Vector3 ReadWindowPixel(Renderer renderer, Vector2 position)
    {
        float scaleX = (float)FramebufferSize.X / ClientSize.X;
        float scaleY = (float)FramebufferSize.Y / ClientSize.Y;
        return renderer.ReadPixel((int)(position.X * scaleX), FramebufferSize.Y - 1 - (int)(position.Y * scaleY));
    }

    // Invariante: punto decimal siempre, para que no se confunda con las comas que separan las coordenadas.
    private string DescribeCamera()
    {
        Vector3 target = _orbitCamera.Target;
        return FormattableString.Invariant(
            $"azimut {_orbitCamera.AzimuthDegrees:0.0}, elevación {_orbitCamera.ElevationDegrees:0.0}, ") +
            FormattableString.Invariant(
            $"distancia {_orbitCamera.Distance:0.00}, objetivo ({target.X:0.00}, {target.Y:0.00}, {target.Z:0.00}).");
    }

    private static string Describe(Vector3 color) =>
        $"RGB({color.X * 255:0}, {color.Y * 255:0}, {color.Z * 255:0})";

    private static NativeWindowSettings CreateNativeWindowSettings() => new()
    {
        Title = EngineInfo.Name,
        ClientSize = new Vector2i(1280, 720),
        API = ContextAPI.OpenGL,
        APIVersion = new Version(GLVersion.Required.Major, GLVersion.Required.Minor),
        Profile = ContextProfile.Core,
#if DEBUG
        // El contexto de depuración permite que el driver envíe mensajes a GLDebug.
        Flags = ContextFlags.ForwardCompatible | ContextFlags.Debug,
#else
        Flags = ContextFlags.ForwardCompatible,
#endif
        DepthBits = GLInfo.RequiredDepthBits,
        StartVisible = false,
    };
}
