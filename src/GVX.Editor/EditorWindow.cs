using System.ComponentModel;
using System.Numerics;
using GVX.Assets.Images;
using GVX.Assets.Models;
using GVX.Assets.Scenes;
using GVX.Editor.ImGuiBackend;
using GVX.Editor.Panels;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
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
/// el dibujo lo delega en <see cref="Renderer"/> y la interfaz, en <see cref="EditorUi"/>. Como
/// <see cref="ISceneDocumentHost"/>, elige, lee y escribe los archivos de escena por <see cref="SceneDocument"/>.
/// </summary>
internal sealed class EditorWindow : GameWindow, ISceneDocumentHost
{
    // El cubo inicial (de arista 1) se apoya sobre la cuadrícula: su centro queda a media arista por encima del origen.
    private static readonly Vector3 CubePosition = new(0f, 0.5f, 0f);

    // Vista inicial: mira al centro del cubo desde arriba y en diagonal. F usa esta distancia.
    private const float HomeDistance = 6f;
    private const float HomeAzimuthDegrees = 35f;
    private const float HomeElevationDegrees = 25f;

    // Tipos de archivo de los diálogos: pares de descripción y patrón, separados por \0.
    private const string SceneFilter = "Escenas de GVX Motor (*.gvxscene)\0*.gvxscene\0";
    private const string OpenFilter = SceneFilter + "Todos los archivos (*.*)\0*.*\0";
    private const string ImageDialogFilter = "Imágenes PNG y JPEG (*.png;*.jpg;*.jpeg)\0*.png;*.jpg;*.jpeg\0Todos los archivos (*.*)\0*.*\0";
    private const string ModelDialogFilter = "Modelos glTF (*.gltf, *.glb)\0*.gltf;*.glb\0Todos los archivos (*.*)\0*.*\0";

    // Nombre que se propone al guardar por primera vez.
    private const string SuggestedFileName = "Escena" + SceneFile.Extension;

    private readonly int? _exitAfterFrames;
    private readonly bool _smokeTest;
    private readonly string? _startupScenePath;
    private readonly SceneEditor _sceneEditor = new();
    private readonly SceneDocument _document;

    // Los modelos leídos: cada archivo se lee una vez y sus objetos comparten las mallas. Se vacía al cambiar de escena.
    private readonly ModelLibrary _models;
    private readonly OrbitCamera _orbitCamera = new(CubePosition, HomeDistance, HomeAzimuthDegrees, HomeElevationDegrees);
    private readonly OrbitCameraInput _cameraInput = new();
    private readonly EditorUi _editorUi = new();
    private readonly FrameStats _frameStats = new();
    private readonly RenderStatistics _renderStats = new();
    private Renderer? _renderer;
    // Sin luz, para la cuadrícula y el resaltado; con luz, para los objetos.
    private Shader? _shader;
    private Shader? _litShader;
    private Shader? _shadowShader;
    private TextureCache? _textures;
    private SceneRenderer? _sceneRenderer;
    private GpuMesh? _grid;
    private GpuMesh? _selectionBox;
    private Framebuffer? _sceneFramebuffer;
    private ShadowMapView? _shadowMapView;
    private GpuTimer? _gpuTimer;
    private ImGuiController? _imGui;
    private EditorSmokeTest? _smokeTestRun;
    private int _sceneLines;
    private int _framesRendered;

    // Salir ya está decidido: cerrar la ventana no debe volver a preguntar.
    private bool _exitConfirmed;

    // La X de la ventana con cambios sin guardar: se atiende al terminar el fotograma, como el menú.
    private bool _exitRequestedByWindow;

    private string _shownTitle = string.Empty;

    public EditorWindow(EditorOptions options)
        : base(GameWindowSettings.Default, CreateNativeWindowSettings())
    {
        _exitAfterFrames = options.ExitAfterFrames;
        _smokeTest = options.SmokeTest;
        _startupScenePath = options.ScenePath;
        _document = new SceneDocument(_sceneEditor.History, this);

        // La prueba de humo no lee modelos del disco: el suyo se crea en memoria.
        _models = new ModelLibrary(_smokeTest ? EditorSmokeTest.LoadModel : ModelFile.TryLoad);
        PutStartScene();
        UpdateTitle();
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
            _shader = Shader.FromLibrary(Renderer.UnlitShaderName);
            _shader.RequireUniforms([.. Renderer.RequiredUniforms]);
            _litShader = Shader.FromLibrary(Renderer.LitShaderName);
            _litShader.RequireUniforms([.. Renderer.LitUniforms]);
            _shadowShader = Shader.FromLibrary(Renderer.ShadowShaderName);
            _shadowShader.RequireUniforms([.. Renderer.ShadowUniforms]);

            // Tamaño provisional: en cuanto se sabe el del panel, el framebuffer se adapta a él.
            _sceneFramebuffer = new Framebuffer(1, 1);
            _imGui = new ImGuiController();
            _shadowMapView = new ShadowMapView();
            _gpuTimer = new GpuTimer();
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
            _litShader?.Dispose();
            _litShader = null;
            _shadowShader?.Dispose();
            _shadowShader = null;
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

        // La prueba de humo no lee imágenes del disco: las suyas se crean en memoria.
        _textures = new TextureCache(_smokeTest ? EditorSmokeTest.LoadImage : ImageFile.TryLoad, _models.LoadTexture);
        try
        {
            _sceneRenderer = new SceneRenderer(_renderer, _litShader!, _shadowShader!, _textures);
        }
        catch (FramebufferException ex)
        {
            // El mapa de sombras es un framebuffer más: si el driver no lo acepta, es un fallo de arranque, como el de la escena.
            Log.Error(ex.Message);
            return false;
        }

        MeshData grid = Primitives.CreateGrid();
        MeshData selectionBox = Primitives.CreateWireCube(Primitives.SelectionColor);
        _grid = new GpuMesh(grid);
        _selectionBox = new GpuMesh(selectionBox);
        _sceneLines = grid.LineCount;

        // Una escena indicada al arrancar que no se puede abrir es un fallo de arranque: quien la pidió espera verla.
        if (_startupScenePath is not null && !_document.OpenWithoutAsking(_startupScenePath))
        {
            Log.Error($"No se pudo abrir la escena indicada con {EditorOptions.SceneFlag}.");
            return false;
        }

        Log.Info($"Escena: {_sceneEditor.Scene.Objects.Count} objeto(s) y {_sceneEditor.Scene.CountTriangles()} triángulos; " +
                 $"cuadrícula de {grid.LineCount} líneas.");
        Log.Info($"Cámara inicial: {DescribeCamera()}");

        if (_smokeTest)
        {
            _smokeTestRun = new EditorSmokeTest(
                _renderer, _orbitCamera.Camera, _editorUi, _sceneEditor, _sceneRenderer, _textures, _models.Get,
                new SmokeTestTools(_renderStats, _shadowMapView!, _imGui!.FontTextureBytes, grid, selectionBox));
            _smokeTestRun.PrepareScene();
        }

        VSync = VSyncMode.On;
        Log.Info($"Ventana lista: {ClientSize.X}x{ClientSize.Y}, sincronización vertical activada.");
        return true;
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        // Mientras se escribe en un campo, el teclado es de ese campo: F es una letra más. Mientras se arrastra un asa o una
        // ventana espera respuesta, F tampoco actúa. Esc ya no cierra el editor: con escenas que guardar, cerrar sin querer
        // perdería trabajo. Solo cancela lo que se esté haciendo (un texto, un arrastre, una pregunta).
        if (_imGui is { WantsTextInput: true } || _editorUi.Gizmo.IsDragging || _editorUi.IsModalOpen)
        {
            return;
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
        if (_renderer is null || _shader is null || _sceneRenderer is null || _textures is null || _grid is null || _selectionBox is null ||
            _imGui is null || _sceneFramebuffer is null || _shadowMapView is null || _gpuTimer is null || WindowState == WindowState.Minimized)
        {
            Thread.Sleep(16);
            return;
        }

        _frameStats.AddFrame(args.Time);

        // Los tiempos de GPU que ya llegaron (de fotogramas anteriores) van a las estadísticas.
        _gpuTimer.BeginFrame(_renderStats.AddGpuTime);

        _smokeTestRun?.BeforeInterface(_framesRendered);
        _imGui.BeginFrame(
            args.Time,
            new Vector2(ClientSize.X, ClientSize.Y),
            new Vector2(FramebufferSize.X, FramebufferSize.Y));
        _editorUi.Build(new EditorUiData(
            _frameStats,
            _orbitCamera,
            _sceneEditor,
            _sceneFramebuffer.ColorTextureHandle,
            _textures,
            _renderer.Info.Renderer,
            _renderer.Info.VersionText,
            GLResources.Alive,
            _sceneLines,
            _renderStats,
            _shadowMapView.TextureHandle,
            _sceneRenderer.LastShadowView));
        _smokeTestRun?.AfterInterface(_framesRendered);

        bool isLastFrame = _exitAfterFrames is int limit && _framesRendered + 1 >= limit;
        EditorSmokeTest? smokeTest = isLastFrame ? _smokeTestRun : null;

        // La prueba de humo dibuja antes la escena en cada modo de vista y mira algunos píxeles de cada uno.
        smokeTest?.CheckViewModes(mode => TryDrawScene(_renderer, _shader, _sceneRenderer, _grid, _selectionBox, _sceneFramebuffer, mode));

        // Primero la escena, en su textura. La lectura de píxeles usa el destino activo, que aún es su framebuffer.
        DrawCounter.Take();
        if (TryDrawScene(_renderer, _shader, _sceneRenderer, _grid, _selectionBox, _sceneFramebuffer, _editorUi.ViewMode))
        {
            smokeTest?.CheckScene(_sceneFramebuffer.Width, _sceneFramebuffer.Height);
        }

        // Después, la ventana: solo contiene la interfaz, y uno de sus paneles muestra esa textura.
        Framebuffer.BindWindow(FramebufferSize.X, FramebufferSize.Y);
        _gpuTimer.Begin(RenderPass.Interface);
        _renderer.BeginPass();
        _imGui.Render();
        _gpuTimer.End();
        _renderStats.SetCounts(RenderPass.Interface, DrawCounter.Take());

        // Los píxeles se leen antes de SwapBuffers: después, la imagen oculta queda indefinida.
        _smokeTestRun?.AfterFrame(_framesRendered, FramebufferSize.Y);
        if (smokeTest is not null)
        {
            SmokeTestPassed = smokeTest.CheckWindow(ClientSize.X, FramebufferSize.Y);
        }

        SwapBuffers();
        _framesRendered++;

        // Fuera del fotograma de la interfaz: los diálogos de Windows detienen el bucle hasta que se cierran.
        HandleDocumentRequests();
        UpdateTitle();

        if (isLastFrame)
        {
            Log.Info($"Prueba automática: {_framesRendered} fotogramas dibujados, cerrando.");
            Close();
        }
    }

    /// <summary>
    /// La X de la ventana, Alt+F4 o Archivo > Salir. Con cambios sin guardar, no se cierra todavía: primero se pregunta
    /// (ver <see cref="SceneDocument"/>). Las pruebas automáticas y un fallo del dibujo cierran sin preguntar.
    /// </summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);

        if (_exitConfirmed || _exitAfterFrames is not null || !_document.HasUnsavedChanges)
        {
            return;
        }

        if (RenderingFailed)
        {
            Log.Warning("El editor se cierra por un fallo del dibujo y la escena tenía cambios sin guardar.");
            return;
        }

        e.Cancel = true;
        _exitRequestedByWindow = true;
    }

    /// <summary>
    /// Atiende lo pedido en este fotograma: una orden del menú Archivo, la X de la ventana, una respuesta o elegir una
    /// textura.
    /// </summary>
    private void HandleDocumentRequests()
    {
        if (_editorUi.TakeSaveAnswer() is SaveChoice answer)
        {
            _document.Answer(answer);
        }

        if (_editorUi.TakeTextureRequest() is GameObject textureTarget)
        {
            ChooseTexture(textureTarget);
        }

        if (_editorUi.TakeImportRequest())
        {
            ImportModel();
        }

        if (_editorUi.TakeRequestedCommand() is DocumentCommand command)
        {
            _document.Execute(command);
        }

        if (_exitRequestedByWindow)
        {
            _exitRequestedByWindow = false;
            Log.Info("Cerrar la ventana con cambios sin guardar.");
            _document.Execute(DocumentCommand.Exit);
        }
    }

    /// <summary>
    /// "Elegir..." del campo Textura: pregunta qué imagen usar y, solo si se puede leer, se la pone al material (se puede
    /// deshacer). Si no se puede, lo explica y el material se queda como estaba.
    /// </summary>
    private void ChooseTexture(GameObject target)
    {
        // El diálogo se pidió en el fotograma anterior: el objeto puede haber dejado de existir o de tener malla.
        if (_textures is null || !_sceneEditor.Scene.Objects.Contains(target) || target.GetComponent<MeshRenderer>() is null)
        {
            return;
        }

        if (FileDialogs.ChooseOpenPath("Elegir textura", ImageDialogFilter) is not string path)
        {
            return;
        }

        if (TexturePaths.DescribeProblem(path) is string pathProblem)
        {
            Log.Warning($"No se puede usar '{path}' como textura: {pathProblem}.");
            _editorUi.ShowMessage("No se puede usar esa textura", $"No se puede usar '{path}' como textura: {pathProblem}.");
            return;
        }

        // Se vuelve a leer aunque ya estuviera en la caché: quizá el archivo cambió desde entonces.
        _textures.Forget(path);
        if (_textures.GetProblem(path) is string imageProblem)
        {
            _editorUi.ShowMessage("No se pudo leer la imagen", imageProblem);
            return;
        }

        _sceneEditor.SetTexture(target, path);
        Texture2D texture = _textures.Get(path);
        Log.Info($"Textura de '{target.Name}': '{path}' ({texture.Width}x{texture.Height} píxeles).");
    }

    /// <summary>
    /// Archivo > Importar modelo: pregunta qué modelo, lo lee (de nuevo, por si cambió) y lo convierte en objetos, junto a lo
    /// que se mira. Si no se puede leer, lo explica y la escena no cambia; si se ignoró algo del modelo, también lo dice.
    /// </summary>
    private void ImportModel()
    {
        if (FileDialogs.ChooseOpenPath("Importar modelo", ModelDialogFilter) is not string path)
        {
            return;
        }

        if (ModelPaths.DescribeProblem(path) is string pathProblem)
        {
            Log.Warning($"No se puede importar '{path}': {pathProblem}.");
            _editorUi.ShowMessage("No se puede importar ese modelo", $"No se puede importar '{path}': {pathProblem}.");
            return;
        }

        _models.Forget(path);
        _textures?.ForgetModel(path);
        ModelLoadResult result = _models.Get(path);
        if (result.Model is not ModelData model)
        {
            Log.Warning(result.Problem!);
            _editorUi.ShowMessage("No se pudo importar el modelo", result.Problem!);
            return;
        }

        GameObject root = _sceneEditor.ImportModel(model, path, _orbitCamera.Target);
        int objects = root.Descendants.Count() + 1;
        Log.Info($"Modelo importado: '{path}' como '{root.Name}': {objects} objeto(s), {model.TriangleCount} triángulos.");
        foreach (string warning in model.Warnings)
        {
            Log.Warning(warning);
        }

        if (model.Warnings.Count > 0)
        {
            _editorUi.ShowMessage("El modelo se importó con avisos", string.Join(Environment.NewLine, model.Warnings));
        }
    }

    private void UpdateTitle()
    {
        string title = _document.Title;
        if (title != _shownTitle)
        {
            Title = title;
            _shownTitle = title;
        }
    }

    /// <summary>La escena de partida: un cubo y nada seleccionado. Ese cubo no se puede deshacer y no cuenta como cambio.</summary>
    private void PutStartScene()
    {
        _sceneEditor.ReplaceScene(new GameScene());
        _sceneEditor.CreatePrimitive(PrimitiveShape.Cube, CubePosition);
        _sceneEditor.Select(null);
        _sceneEditor.History.Clear();
    }

    /// <summary>
    /// Tras cambiar de escena: nada de la anterior queda pendiente, sus texturas se liberan (y las de la nueva se leen de
    /// nuevo: quizá los archivos cambiaron) y la cámara vuelve a la vista inicial.
    /// </summary>
    private void AfterSceneChanged()
    {
        _editorUi.ResetForNewScene();
        _textures?.Clear();
        _sceneRenderer?.ForgetMeshes();
        _orbitCamera.Frame(CubePosition, HomeDistance);
        _orbitCamera.Orbit(HomeAzimuthDegrees - _orbitCamera.AzimuthDegrees, HomeElevationDegrees - _orbitCamera.ElevationDegrees);
    }

    string? ISceneDocumentHost.ChooseSavePath(string? currentPath) =>
        FileDialogs.ChooseSavePath("Guardar escena", SceneFilter, SceneFile.Extension.TrimStart('.'), currentPath ?? SuggestedFileName);

    string? ISceneDocumentHost.ChooseOpenPath() => FileDialogs.ChooseOpenPath("Abrir escena", OpenFilter);

    bool ISceneDocumentHost.TrySave(string path)
    {
        try
        {
            SceneFile.Save(_sceneEditor.Scene, path);
        }
        catch (SceneFileException ex)
        {
            ReportFileProblem("No se pudo guardar", ex);
            return false;
        }

        Log.Info($"Escena guardada en '{path}': {_sceneEditor.Scene.Objects.Count} objeto(s).");
        return true;
    }

    bool ISceneDocumentHost.TryOpen(string path)
    {
        SceneLoadResult result;
        try
        {
            // Los modelos se vuelven a leer: quizá cambiaron desde la última vez.
            _models.Clear();
            result = SceneFile.Load(path, _models.Get);
        }
        catch (SceneFileException ex)
        {
            ReportFileProblem("No se pudo abrir", ex);
            return false;
        }

        // La escena se cargó entera en memoria aparte: solo ahora sustituye a la actual.
        _sceneEditor.ReplaceScene(result.Scene);
        AfterSceneChanged();
        Log.Info($"Escena abierta: '{path}': {result.Scene.Objects.Count} objeto(s).");

        foreach (string warning in result.Warnings)
        {
            Log.Warning(warning);
        }

        // Una textura que falta no impide abrir la escena (sus objetos se ven con el tablero de aviso), pero se dice.
        List<string> warnings = [.. result.Warnings, .. DescribeTextureProblems()];
        if (warnings.Count > 0)
        {
            _editorUi.ShowMessage("La escena se abrió con avisos", string.Join(Environment.NewLine, warnings));
        }

        return true;
    }

    /// <summary>
    /// Lee ya las texturas de la escena y explica las que no se pudieron leer: una vez cada imagen, con los objetos que la
    /// usan.
    /// </summary>
    private List<string> DescribeTextureProblems()
    {
        var problems = new List<string>();
        if (_textures is null)
        {
            return problems;
        }

        var users = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (GameObject gameObject in _sceneEditor.Scene.Objects)
        {
            if (gameObject.GetComponent<MeshRenderer>()?.Material.TexturePath is string texturePath)
            {
                if (!users.TryGetValue(texturePath, out List<string>? names))
                {
                    names = [];
                    users.Add(texturePath, names);
                    order.Add(texturePath);
                }

                names.Add($"'{gameObject.Name}'");
            }
        }

        foreach (string texturePath in order)
        {
            if (_textures.GetProblem(texturePath) is string problem)
            {
                problems.Add($"Textura de {JoinNames(users[texturePath])}: {problem}");
            }
        }

        return problems;
    }

    /// <summary>"'Cubo'", "'Cubo' y 'Esfera'", "'Cubo', 'Esfera' y 'Plano'" o "'Cubo', 'Esfera', 'Plano' y 4 más".</summary>
    private static string JoinNames(List<string> names)
    {
        const int MaxNames = 3;
        if (names.Count > MaxNames)
        {
            return $"{string.Join(", ", names.Take(MaxNames))} y {names.Count - MaxNames} más";
        }

        return names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} y {names[^1]}";
    }

    void ISceneDocumentHost.StartNewScene()
    {
        _models.Clear();
        PutStartScene();
        AfterSceneChanged();
        Log.Info("Escena nueva.");
    }

    void ISceneDocumentHost.Exit()
    {
        _exitConfirmed = true;
        Log.Info("Cerrando el editor.");
        Close();
    }

    void ISceneDocumentHost.AskToSave(string sceneName)
    {
        _editorUi.AskToSave(sceneName);
        Log.Info($"La escena '{sceneName}' tiene cambios sin guardar: se pregunta si se guardan.");
    }

    /// <summary>
    /// Un archivo que no se pudo guardar o abrir es algo que le pasa al usuario, no un fallo del editor: se avisa y se
    /// explica en una ventana, y la escena sigue como estaba.
    /// </summary>
    private void ReportFileProblem(string title, SceneFileException ex)
    {
        Log.Warning(ex.InnerException is null ? ex.Message : $"{ex.Message} ({ex.InnerException.Message})");
        _editorUi.ShowMessage(title, ex.Message);
    }

    protected override void OnUnload()
    {
        Log.Info($"Cámara al cerrar: {DescribeCamera()}");
        SceneViewport viewport = _editorUi.SceneViewport;
        Log.Info($"Imagen de la escena al cerrar: {viewport.PixelWidth}x{viewport.PixelHeight} píxeles.");
        LogRenderStatistics();
        LogScene();

        // El contexto OpenGL sigue activo aquí: es el momento de liberar los objetos de GPU.
        _imGui?.Dispose();
        _gpuTimer?.Dispose();
        _shadowMapView?.Dispose();
        _sceneFramebuffer?.Dispose();
        _selectionBox?.Dispose();
        _grid?.Dispose();
        _sceneRenderer?.Dispose();
        _textures?.Dispose();
        _litShader?.Dispose();
        _shadowShader?.Dispose();
        _shader?.Dispose();
        base.OnUnload();
    }

    /// <summary>
    /// Dibuja la escena en su framebuffer, en un modo de vista, adaptándolo antes al tamaño del panel. Si el panel no se ve,
    /// no dibuja. Anota en las estadísticas lo que dibujó cada pasada y mide su tiempo de GPU.
    /// </summary>
    /// <returns><c>true</c> si la escena se dibujó y su framebuffer sigue activo.</returns>
    private bool TryDrawScene(
        Renderer renderer, Shader shader, SceneRenderer sceneRenderer, GpuMesh grid, GpuMesh selectionBox, Framebuffer framebuffer, SceneViewMode mode)
    {
        SceneViewport viewport = _editorUi.SceneViewport;
        if (viewport.IsEmpty || _gpuTimer is null || _shadowMapView is null)
        {
            // Sin dibujar, estas pasadas no cuestan nada: así la media no se queda con lo de antes.
            _renderStats.SetCounts(RenderPass.Shadows, default);
            _renderStats.SetCounts(RenderPass.Scene, default);
            _renderStats.AddGpuTime(RenderPass.Shadows, 0);
            _renderStats.AddGpuTime(RenderPass.Scene, 0);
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

        // Primero el mapa de sombras, con su propio destino (y su vista en gris, si el panel se ve); después, la escena en el suyo.
        _gpuTimer.Begin(RenderPass.Shadows);
        sceneRenderer.RenderShadows(_sceneEditor.Scene);
        if (_editorUi.ShadowMapPanelVisible)
        {
            sceneRenderer.RenderShadowMapView(_shadowMapView);
        }

        _gpuTimer.End();
        _renderStats.SetCounts(RenderPass.Shadows, DrawCounter.Take());

        _gpuTimer.Begin(RenderPass.Scene);
        framebuffer.Bind();
        renderer.BeginPass();

        // La cuadrícula va después de los objetos a propósito: si la profundidad fallara, sus líneas se verían encima
        // de ellos y la prueba de humo lo detectaría.
        sceneRenderer.Draw(_sceneEditor.Scene, _orbitCamera.Camera, mode);
        renderer.Draw(grid, shader, Matrix4x4.Identity, _orbitCamera.Camera);

        // El resaltado respeta la profundidad: lo que tape al objeto, también tapa su caja.
        if (_sceneEditor.Selected?.GetComponent<MeshRenderer>() is MeshRenderer selected)
        {
            renderer.Draw(selectionBox, shader, selected.BoundsMatrix, _orbitCamera.Camera);
        }

        _gpuTimer.End();
        _renderStats.SetCounts(RenderPass.Scene, DrawCounter.Take());
        return true;
    }

    /// <summary>Deja en el registro lo mismo que el panel Estadísticas: la memoria de la GPU y cada pasada del último fotograma.</summary>
    private void LogRenderStatistics()
    {
        static string Megabytes(long bytes) => FormattableString.Invariant($"{bytes / (1024.0 * 1024.0):0.0} MB");

        Log.Info($"Memoria de GPU al cerrar (estimada): {Megabytes(GpuMemory.Total)}: texturas {Megabytes(GpuMemory.Textures)}, " +
                 $"mallas {Megabytes(GpuMemory.Meshes)}, escena y sombras {Megabytes(GpuMemory.RenderTargets)}.");
        foreach ((RenderPass pass, string name) in new[] { (RenderPass.Shadows, "sombras"), (RenderPass.Scene, "escena"), (RenderPass.Interface, "interfaz") })
        {
            PassCounts counts = _renderStats.Counts(pass);
            Log.Info(FormattableString.Invariant(
                $"Pasada de {name} al cerrar: {counts.DrawCalls} llamadas, {counts.Triangles} triángulos; GPU {_renderStats.GpuMilliseconds(pass):0.00} ms ") +
                $"(media de {_renderStats.GpuSamples(pass)} fotogramas).");
        }

        if (_gpuTimer is { Missed: > 0 } timer)
        {
            Log.Info($"Medidas de tiempo de GPU que llegaron tarde y se perdieron: {timer.Missed}.");
        }
    }

    /// <summary>Deja en el registro cómo quedó la escena: lo que hay y con qué valores.</summary>
    private void LogScene()
    {
        string selected = _sceneEditor.Selected is GameObject gameObject ? $"'{gameObject.Name}'" : "nada";
        string file = _document.FilePath is string path ? $"'{path}'" : "ninguno";
        Log.Info($"Escena al cerrar: {_sceneEditor.Scene.Objects.Count} objeto(s), {_sceneEditor.Scene.CountTriangles()} triángulos; seleccionado: {selected}; " +
                 $"archivo: {file}; cambios sin guardar: {(_document.HasUnsavedChanges ? "sí" : "no")}.");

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
