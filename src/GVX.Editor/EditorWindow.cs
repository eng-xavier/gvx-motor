using System.Numerics;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Vector2i = OpenTK.Mathematics.Vector2i;

namespace GVX.Editor;

/// <summary>
/// Ventana principal del editor. Gestiona el ciclo de vida de la ventana, el ratón, el teclado y la escena de
/// prueba; todo el dibujo lo delega en <see cref="Renderer"/>.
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

    // Mismo orden que Primitives.CubeFaceColors.
    private static readonly string[] CubeFaceNames = ["+X rojo", "-X naranja", "+Y verde", "-Y amarillo", "+Z azul", "-Z morado"];

    private readonly int? _exitAfterFrames;
    private readonly bool _smokeTest;
    private readonly Transform _cubeTransform = new() { Position = CubePosition };
    private readonly OrbitCamera _orbitCamera = new(CubePosition, HomeDistance, HomeAzimuthDegrees, HomeElevationDegrees);
    private Renderer? _renderer;
    private Shader? _shader;
    private GpuMesh? _cube;
    private GpuMesh? _grid;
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

        MeshData cube = Primitives.CreateCube();
        _cube = new GpuMesh(cube);
        MeshData grid = Primitives.CreateGrid();
        _grid = new GpuMesh(grid);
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

    /// <summary>Arrastrar con el botón derecho: orbitar. Con el central o con Mayús + derecho: desplazar.</summary>
    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);

        if (_smokeTest)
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

    /// <summary>Rueda: acercar o alejar.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        if (!_smokeTest)
        {
            _orbitCamera.Zoom(e.OffsetY);
        }
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Minimizada no hay nada que mostrar; esperar un poco evita gastar CPU en un bucle vacío.
        if (_renderer is null || _shader is null || _cube is null || _grid is null || WindowState == WindowState.Minimized)
        {
            Thread.Sleep(16);
            return;
        }

        _renderer.BeginFrame();
        _renderer.Draw(_grid, _shader, Matrix4x4.Identity, _orbitCamera.Camera);
        _renderer.Draw(_cube, _shader, _cubeTransform.LocalMatrix, _orbitCamera.Camera);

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
        _grid?.Dispose();
        _cube?.Dispose();
        _shader?.Dispose();
        base.OnUnload();
    }

    /// <summary>
    /// Comprueba la imagen dibujada, usando la cámara para saber en qué píxel debe verse cada cosa:
    /// en el centro, exactamente el color de una cara del cubo (cada cara es de un solo color); en los ejes, una
    /// línea de su color; y en una esquina y en una celda de la cuadrícula, el color de fondo.
    /// </summary>
    private void RunSmokeTest(Renderer renderer)
    {
        Vector2i size = FramebufferSize;
        Vector3 center = renderer.ReadPixel(size.X / 2, size.Y / 2);

        // Una esquina superior: la vista queda por encima del horizonte y ahí nunca hay cuadrícula.
        Vector3 corner = renderer.ReadPixel(4, size.Y - 5);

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
        SmokeTestPassed = face >= 0 && cornerIsBackground && cellIsBackground && axisX && axisZ;

        string centerResult = face >= 0 ? $"cara {CubeFaceNames[face]} del cubo" : "NO es ninguna cara del cubo";
        Log.Info($"Prueba de humo: centro {Describe(center)} -> {centerResult}; " +
                 $"esquina {Describe(corner)} -> {(cornerIsBackground ? "fondo" : "NO es el fondo")}.");
        Log.Info($"Prueba de humo: eje X {(axisX ? "en rojo" : "NO encontrado")}; " +
                 $"eje Z {(axisZ ? "en azul" : "NO encontrado")}; " +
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
