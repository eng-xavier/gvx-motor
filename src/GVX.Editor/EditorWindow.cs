using System.Numerics;
using GVX.Editor.ImGuiBackend;
using GVX.Editor.Panels;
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
/// Ventana principal del editor. Gestiona el ciclo de vida de la ventana, el ratón, el teclado y la escena;
/// el dibujo lo delega en <see cref="Renderer"/> y la interfaz, en <see cref="EditorUi"/>.
/// </summary>
internal sealed class EditorWindow : GameWindow
{
    // El cubo inicial (de arista 1) se apoya sobre la cuadrícula: su centro queda a media arista por encima del origen.
    private static readonly Vector3 CubePosition = new(0f, 0.5f, 0f);

    // Vista inicial: mira al centro del cubo desde arriba y en diagonal. F usa esta distancia.
    private const float HomeDistance = 6f;
    private const float HomeAzimuthDegrees = 35f;
    private const float HomeElevationDegrees = 25f;

    private readonly int? _exitAfterFrames;
    private readonly bool _smokeTest;
    private readonly SceneEditor _sceneEditor = new();
    private readonly OrbitCamera _orbitCamera = new(CubePosition, HomeDistance, HomeAzimuthDegrees, HomeElevationDegrees);
    private readonly OrbitCameraInput _cameraInput = new();
    private readonly EditorUi _editorUi = new();
    private readonly FrameStats _frameStats = new();
    private Renderer? _renderer;
    private Shader? _shader;
    private SceneRenderer? _sceneRenderer;
    private GpuMesh? _grid;
    private GpuMesh? _selectionBox;
    private Framebuffer? _sceneFramebuffer;
    private ImGuiController? _imGui;
    private EditorSmokeTest? _smokeTestRun;
    private int _sceneLines;
    private int _framesRendered;

    public EditorWindow(EditorOptions options)
        : base(GameWindowSettings.Default, CreateNativeWindowSettings())
    {
        _exitAfterFrames = options.ExitAfterFrames;
        _smokeTest = options.SmokeTest;

        // El editor arranca con un cubo y sin nada seleccionado. Ese cubo es el punto de partida: no se puede deshacer.
        _sceneEditor.CreatePrimitive(PrimitiveShape.Cube, CubePosition);
        _sceneEditor.Select(null);
        _sceneEditor.History.Clear();
    }

    /// <summary>Resultado de la prueba de humo; <c>null</c> si no llegó a ejecutarse.</summary>
    public bool? SmokeTestPassed { get; private set; }

    /// <summary>Indica si hubo que cerrar el editor porque dejó de poder dibujar la escena.</summary>
    public bool RenderingFailed { get; private set; }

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

        try
        {
            _shader = Shader.FromLibrary("vertex_color");
            _shader.RequireUniforms([.. Renderer.RequiredUniforms]);

            // Tamaño provisional: en cuanto se sabe el del panel, el framebuffer se adapta a él.
            _sceneFramebuffer = new Framebuffer(1, 1);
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
        catch (FramebufferException ex)
        {
            Log.Error(ex.Message);
            return false;
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException or InvalidOperationException)
        {
            // La biblioteca nativa cimgui falta, no es de esta arquitectura o no es la versión esperada.
            Log.Error($"No se pudo iniciar la interfaz (Dear ImGui): {ex.Message}");
            return false;
        }

        Log.Info($"Interfaz: Dear ImGui {ImGuiController.Version}");

        _sceneRenderer = new SceneRenderer(_renderer, _shader);
        MeshData grid = Primitives.CreateGrid();
        _grid = new GpuMesh(grid);
        _selectionBox = new GpuMesh(Primitives.CreateWireCube(Primitives.SelectionColor));
        _sceneLines = grid.LineCount;
        Log.Info($"Escena: {_sceneEditor.Scene.Objects.Count} objeto(s) y {_sceneEditor.Scene.CountTriangles()} triángulos; " +
                 $"cuadrícula de {grid.LineCount} líneas.");
        Log.Info($"Cámara inicial: {DescribeCamera()}");

        if (_smokeTest)
        {
            _smokeTestRun = new EditorSmokeTest(_renderer, _orbitCamera.Camera, _editorUi, _sceneEditor, _sceneRenderer);
            _smokeTestRun.PrepareScene();
        }

        VSync = VSyncMode.On;
        Log.Info($"Ventana lista: {ClientSize.X}x{ClientSize.Y}, sincronización vertical activada.");
        return true;
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        // Mientras se escribe en un campo, el teclado es de ese campo: Esc cancela el texto y F es una letra más. Y
        // mientras se arrastra un asa, Esc cancela el arrastre, no cierra el editor.
        if (_imGui is { WantsTextInput: true } || _editorUi.Gizmo.IsDragging)
        {
            return;
        }

        if (KeyboardState.IsKeyPressed(Keys.Escape))
        {
            Log.Info("Tecla Esc: cerrando el editor.");
            Close();
        }

        // F encuadra lo seleccionado (o, si no hay nada, el centro de la vista inicial) sin cambiar el ángulo.
        if (!_smokeTest && KeyboardState.IsKeyPressed(Keys.F))
        {
            _orbitCamera.Frame(_sceneEditor.Selected?.WorldPosition ?? CubePosition, HomeDistance);
            Log.Info($"Tecla F: {DescribeCamera()}");
        }
    }

    protected override void OnKeyDown(KeyboardKeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (!_smokeTest)
        {
            _imGui?.KeyChanged(e.Key, isDown: true, e.Control, e.Shift, e.Alt);
        }
    }

    protected override void OnKeyUp(KeyboardKeyEventArgs e)
    {
        base.OnKeyUp(e);

        if (!_smokeTest)
        {
            _imGui?.KeyChanged(e.Key, isDown: false, e.Control, e.Shift, e.Alt);
        }
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);

        if (!_smokeTest)
        {
            _imGui?.TextEntered(e.Unicode);
        }
    }

    /// <summary>
    /// La interfaz recibe siempre el ratón; la cámara se mueve si el arrastre empezó sobre la escena: con el botón
    /// derecho orbita, y con el central o con Mayús + derecho se desplaza.
    /// </summary>
    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);

        if (_smokeTest || _imGui is null)
        {
            return;
        }

        _imGui.MouseMoved(e.X, e.Y);

        bool shift = KeyboardState.IsKeyDown(Keys.LeftShift) || KeyboardState.IsKeyDown(Keys.RightShift);
        switch (_cameraInput.GetMode(shift))
        {
            case CameraDragMode.Orbit:
                _orbitCamera.OrbitByPixels(e.DeltaX, e.DeltaY);
                break;
            case CameraDragMode.Pan:
                // El ratón se mide en unidades de ventana, así que la altura también.
                _orbitCamera.PanByPixels(e.DeltaX, e.DeltaY, (int)_editorUi.SceneViewport.WindowSize.Y);
                break;
        }
    }

    /// <summary>Rueda: acercar o alejar, si el cursor está sobre la escena.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        if (_smokeTest || _imGui is null)
        {
            return;
        }

        _imGui.MouseWheelMoved(e.OffsetX, e.OffsetY);
        if (_editorUi.SceneHovered)
        {
            _orbitCamera.Zoom(e.OffsetY);
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);

        if (_smokeTest)
        {
            return;
        }

        _imGui?.MouseButtonChanged(e.Button, isDown: true);
        if (ToCameraButton(e.Button) is CameraButton button)
        {
            _cameraInput.ButtonPressed(button, _editorUi.SceneHovered);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);

        if (_smokeTest)
        {
            return;
        }

        _imGui?.MouseButtonChanged(e.Button, isDown: false);
        if (ToCameraButton(e.Button) is CameraButton button)
        {
            _cameraInput.ButtonReleased(button);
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
        if (_renderer is null || _shader is null || _sceneRenderer is null || _grid is null || _selectionBox is null ||
            _imGui is null || _sceneFramebuffer is null || WindowState == WindowState.Minimized)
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
            _sceneEditor,
            _sceneFramebuffer.ColorTextureHandle,
            _renderer.Info.Renderer,
            _renderer.Info.VersionText,
            GLResources.Alive,
            _sceneLines));

        if (_editorUi.ExitRequested)
        {
            Log.Info("Menú Archivo > Salir: cerrando el editor.");
            Close();
        }

        bool isLastFrame = _exitAfterFrames is int limit && _framesRendered + 1 >= limit;
        EditorSmokeTest? smokeTest = isLastFrame ? _smokeTestRun : null;

        // Primero la escena, en su textura. La lectura de píxeles usa el destino activo, que aún es su framebuffer.
        if (TryDrawScene(_renderer, _shader, _sceneRenderer, _grid, _selectionBox, _sceneFramebuffer))
        {
            smokeTest?.CheckScene(_sceneFramebuffer.Width, _sceneFramebuffer.Height);
        }

        // Después, la ventana: solo contiene la interfaz, y uno de sus paneles muestra esa textura.
        Framebuffer.BindWindow(FramebufferSize.X, FramebufferSize.Y);
        _renderer.BeginPass();
        _imGui.Render();

        // Los píxeles se leen antes de SwapBuffers: después, la imagen oculta queda indefinida.
        if (smokeTest is not null)
        {
            SmokeTestPassed = smokeTest.CheckWindow(ClientSize.X, FramebufferSize.Y);
        }

        SwapBuffers();
        _framesRendered++;

        if (isLastFrame)
        {
            Log.Info($"Prueba automática: {_framesRendered} fotogramas dibujados, cerrando.");
            Close();
        }
    }

    protected override void OnUnload()
    {
        Log.Info($"Cámara al cerrar: {DescribeCamera()}");
        SceneViewport viewport = _editorUi.SceneViewport;
        Log.Info($"Imagen de la escena al cerrar: {viewport.PixelWidth}x{viewport.PixelHeight} píxeles.");
        LogScene();

        // El contexto OpenGL sigue activo aquí: es el momento de liberar los objetos de GPU.
        _imGui?.Dispose();
        _sceneFramebuffer?.Dispose();
        _selectionBox?.Dispose();
        _grid?.Dispose();
        _sceneRenderer?.Dispose();
        _shader?.Dispose();
        base.OnUnload();
    }

    /// <summary>
    /// Dibuja la escena en su framebuffer, adaptándolo antes al tamaño del panel. Si el panel no se ve, no dibuja.
    /// </summary>
    /// <returns><c>true</c> si la escena se dibujó y su framebuffer sigue activo.</returns>
    private bool TryDrawScene(Renderer renderer, Shader shader, SceneRenderer sceneRenderer, GpuMesh grid, GpuMesh selectionBox, Framebuffer framebuffer)
    {
        SceneViewport viewport = _editorUi.SceneViewport;
        if (viewport.IsEmpty)
        {
            return false;
        }

        if (viewport.PixelWidth != framebuffer.Width || viewport.PixelHeight != framebuffer.Height)
        {
            try
            {
                framebuffer.Resize(viewport.PixelWidth, viewport.PixelHeight);
            }
            catch (FramebufferException ex)
            {
                Log.Error(ex.Message);
                RenderingFailed = true;
                Close();
                return false;
            }

            _orbitCamera.Camera.SetViewportSize(viewport.PixelWidth, viewport.PixelHeight);
        }

        framebuffer.Bind();
        renderer.BeginPass();

        // La cuadrícula va después de los objetos a propósito: si la profundidad fallara, sus líneas se verían encima
        // de ellos y la prueba de humo lo detectaría.
        sceneRenderer.Draw(_sceneEditor.Scene, _orbitCamera.Camera);
        renderer.Draw(grid, shader, Matrix4x4.Identity, _orbitCamera.Camera);

        // El resaltado respeta la profundidad: lo que tape al objeto, también tapa su caja.
        if (_sceneEditor.Selected?.GetComponent<MeshRenderer>() is MeshRenderer selected)
        {
            renderer.Draw(selectionBox, shader, selected.BoundsMatrix, _orbitCamera.Camera);
        }

        return true;
    }

    /// <summary>Deja en el registro cómo quedó la escena: lo que hay y con qué valores.</summary>
    private void LogScene()
    {
        string selected = _sceneEditor.Selected is GameObject gameObject ? $"'{gameObject.Name}'" : "nada";
        Log.Info($"Escena al cerrar: {_sceneEditor.Scene.Objects.Count} objeto(s), {_sceneEditor.Scene.CountTriangles()} triángulos; seleccionado: {selected}.");

        foreach (GameObject item in _sceneEditor.Scene.Objects)
        {
            Transform transform = item.Transform;
            string parent = item.Parent is GameObject itemParent
                ? $", padre '{itemParent.Name}', en el mundo {DescribeVector(item.WorldPosition)}"
                : string.Empty;
            Log.Info($"  '{item.Name}': posición {DescribeVector(transform.Position)}, " +
                     $"rotación {DescribeVector(transform.RotationDegrees)}, escala {DescribeVector(transform.Scale)}{parent}.");
        }
    }

    private static string DescribeVector(Vector3 value) =>
        FormattableString.Invariant($"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

    private static CameraButton? ToCameraButton(MouseButton button) => button switch
    {
        MouseButton.Right => CameraButton.Right,
        MouseButton.Middle => CameraButton.Middle,
        _ => null,
    };

    // Invariante: punto decimal siempre, para que no se confunda con las comas que separan las coordenadas.
    private string DescribeCamera()
    {
        Vector3 target = _orbitCamera.Target;
        return FormattableString.Invariant(
            $"azimut {_orbitCamera.AzimuthDegrees:0.0}, elevación {_orbitCamera.ElevationDegrees:0.0}, ") +
            FormattableString.Invariant(
            $"distancia {_orbitCamera.Distance:0.00}, objetivo ({target.X:0.00}, {target.Y:0.00}, {target.Z:0.00}).");
    }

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
