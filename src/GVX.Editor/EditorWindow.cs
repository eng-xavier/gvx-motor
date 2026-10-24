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
/// Ventana principal del editor. Gestiona el ciclo de vida de la ventana, el teclado y la escena de prueba;
/// todo el dibujo lo delega en <see cref="Renderer"/>.
/// </summary>
internal sealed class EditorWindow : GameWindow
{
    // El cubo gira alrededor de un eje inclinado para que se vean varias caras, incluida la de arriba.
    private static readonly Vector3 RotationAxis = Vector3.Normalize(new Vector3(0.3f, 1f, 0.1f));
    private const float RotationSpeed = 0.6f; // radianes por segundo (unos 34 grados)

    // En la prueba de humo el tiempo avanza un paso fijo por fotograma: el resultado es siempre el mismo.
    private const double SmokeTestTimeStep = 1.0 / 60.0;

    // Mismo orden que Primitives.CubeFaceColors.
    private static readonly string[] CubeFaceNames = ["+X rojo", "-X naranja", "+Y verde", "-Y amarillo", "+Z azul", "-Z morado"];

    private readonly int? _exitAfterFrames;
    private readonly bool _smokeTest;
    private readonly Transform _cubeTransform = new();
    private readonly Camera _camera = new() { Position = new Vector3(2.4f, 1.8f, 3.2f), Target = Vector3.Zero };
    private Renderer? _renderer;
    private Shader? _shader;
    private GpuMesh? _cube;
    private float _rotationAngle;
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
        _camera.SetViewportSize(FramebufferSize.X, FramebufferSize.Y);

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
        // Invariante: punto decimal siempre, para que no se confunda con las comas que separan las coordenadas.
        Vector3 eye = _camera.Position;
        string cameraPosition = FormattableString.Invariant($"({eye.X}, {eye.Y}, {eye.Z})");
        Log.Info($"Escena: cubo de {cube.VertexCount} vértices y {cube.TriangleCount} triángulos; " +
                 $"cámara en {cameraPosition} mirando al origen.");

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

        double elapsed = _smokeTest ? SmokeTestTimeStep : args.Time;
        _rotationAngle += (float)(RotationSpeed * elapsed);
        _cubeTransform.Rotation = Quaternion.CreateFromAxisAngle(RotationAxis, _rotationAngle);
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Minimizada no hay nada que mostrar; esperar un poco evita gastar CPU en un bucle vacío.
        if (_renderer is null || _shader is null || _cube is null || WindowState == WindowState.Minimized)
        {
            Thread.Sleep(16);
            return;
        }

        _renderer.BeginFrame();
        _renderer.Draw(_cube, _shader, _cubeTransform.LocalMatrix, _camera);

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
        _camera.SetViewportSize(e.Width, e.Height);
    }

    protected override void OnUnload()
    {
        // El contexto OpenGL sigue activo aquí: es el momento de liberar los objetos de GPU.
        _cube?.Dispose();
        _shader?.Dispose();
        base.OnUnload();
    }

    /// <summary>
    /// Comprueba la imagen dibujada: el centro debe tener exactamente el color de una cara del cubo
    /// (cada cara es de un solo color) y la esquina, el color de fondo.
    /// </summary>
    private void RunSmokeTest(Renderer renderer)
    {
        Vector2i size = FramebufferSize;
        Vector3 center = renderer.ReadPixel(size.X / 2, size.Y / 2);
        Vector3 corner = renderer.ReadPixel(4, 4);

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
        SmokeTestPassed = face >= 0 && cornerIsBackground;

        string centerResult = face >= 0 ? $"cara {CubeFaceNames[face]} del cubo" : "NO es ninguna cara del cubo";
        Log.Info($"Prueba de humo: centro {Describe(center)} -> {centerResult}; " +
                 $"esquina {Describe(corner)} -> {(cornerIsBackground ? "fondo" : "NO es el fondo")}.");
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
