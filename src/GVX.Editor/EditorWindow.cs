using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace GVX.Editor;

/// <summary>
/// Ventana principal del editor. Gestiona el ciclo de vida de la ventana y el teclado;
/// todo el dibujo lo delega en <see cref="Renderer"/>.
/// </summary>
internal sealed class EditorWindow : GameWindow
{
    private readonly int? _exitAfterFrames;
    private readonly bool _smokeTest;
    private Renderer? _renderer;
    private Shader? _shader;
    private GpuMesh? _triangle;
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

        if (!info.MeetsRequirement)
        {
            string found = info.Version?.ToString() ?? $"desconocida ('{info.VersionText}')";
            Log.Error($"GVX Motor necesita OpenGL {GLVersion.Required} o superior; este equipo ofrece la versión {found}.");
            return false;
        }

        _renderer = new Renderer(info);
        _renderer.Resize(FramebufferSize.X, FramebufferSize.Y);

        try
        {
            _shader = Shader.FromLibrary("vertex_color");
        }
        catch (ShaderCompilationException ex)
        {
            Log.Error(ex.Message);
            return false;
        }

        _triangle = new GpuMesh(Primitives.CreateTriangle());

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
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Minimizada no hay nada que mostrar; esperar un poco evita gastar CPU en un bucle vacío.
        if (_renderer is null || _shader is null || _triangle is null || WindowState == WindowState.Minimized)
        {
            Thread.Sleep(16);
            return;
        }

        _renderer.BeginFrame();
        _renderer.Draw(_triangle, _shader);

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
    }

    protected override void OnUnload()
    {
        // El contexto OpenGL sigue activo aquí: es el momento de liberar los objetos de GPU.
        _triangle?.Dispose();
        _shader?.Dispose();
        base.OnUnload();
    }

    /// <summary>
    /// Comprueba la imagen dibujada: el centro debe tener la escena y la esquina, el color de fondo.
    /// </summary>
    private void RunSmokeTest(Renderer renderer)
    {
        Vector2i size = FramebufferSize;
        System.Numerics.Vector3 center = renderer.ReadPixel(size.X / 2, size.Y / 2);
        System.Numerics.Vector3 corner = renderer.ReadPixel(4, 4);

        bool centerDrawn = !Renderer.IsBackgroundColor(center);
        bool cornerIsBackground = Renderer.IsBackgroundColor(corner);
        SmokeTestPassed = centerDrawn && cornerIsBackground;

        Log.Info($"Prueba de humo: centro {Describe(center)} -> {(centerDrawn ? "escena dibujada" : "SIN escena")}; " +
                 $"esquina {Describe(corner)} -> {(cornerIsBackground ? "fondo" : "NO es el fondo")}.");
    }

    private static string Describe(System.Numerics.Vector3 color) =>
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
        StartVisible = false,
    };
}
