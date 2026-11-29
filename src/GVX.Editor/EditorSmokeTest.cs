using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using GVX.Assets.Images;
using GVX.Assets.Models;
using GVX.Assets.Scenes;
using GVX.Editor.Panels;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
using GVX.Engine.Scene;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using ImGuiNET;

namespace GVX.Editor;

/// <summary>
/// Lo que la prueba de humo necesita de las herramientas de depuración (Fase 11B): las estadísticas, la vista del mapa de
/// sombras, lo que ocupa la imagen de las letras y las mallas de la cuadrícula y del resaltado (para calcular aparte la
/// memoria).
/// </summary>
internal sealed record SmokeTestTools(RenderStatistics Render, ShadowMapView ShadowMapView, long FontTextureBytes, MeshData Grid, MeshData SelectionBox);

/// <summary>
/// La prueba de humo: prepara una escena con objetos creados por el mismo camino que el menú y comprueba la imagen
/// en dos pasos. Primero la escena, leyendo directamente de su framebuffer; después, la ventana ya compuesta, con la
/// interfaz y el panel que muestra esa escena. En el último fotograma, antes, dibuja la escena en cada modo de vista.
/// </summary>
internal sealed class EditorSmokeTest
{
    /// <summary>
    /// Ruta de la textura de la prueba: cuatro cuadrantes de colores. Es inventada: la imagen la da <see cref="LoadImage"/>
    /// desde la memoria, sin tocar el disco.
    /// </summary>
    public const string TexturePath = @"C:\GVX-prueba-de-humo\cuadrantes.png";

    /// <summary>Ruta de una textura que "no existe": sus objetos deben verse con el tablero de aviso.</summary>
    public const string MissingTexturePath = @"C:\GVX-prueba-de-humo\no-existe.png";

    /// <summary>
    /// Ruta del modelo de la prueba: un .gltf con sus datos dentro del texto. También inventada: lo da
    /// <see cref="LoadModel"/> desde la memoria.
    /// </summary>
    public const string ModelPath = @"C:\GVX-prueba-de-humo\modelo.gltf";

    /// <summary>Ruta de un modelo que "no existe": el objeto que lo usa debe verse como un cubo con el tablero de aviso.</summary>
    public const string MissingModelPath = @"C:\GVX-prueba-de-humo\no-existe.glb";

    // Carpeta en la que se "guarda" la escena al escribirla y leerla en memoria: las texturas quedan relativas a ella.
    private const string SceneDirectory = @"C:\GVX-prueba-de-humo";

    // La textura de cuadrantes: 64 x 64 píxeles, cada cuarto de un color. (0, 0) es la esquina de arriba a la izquierda.
    private const int QuadrantImageSize = 64;
    private static readonly Rgba32 TopLeftColor = new(255, 102, 102);
    private static readonly Rgba32 TopRightColor = new(102, 255, 102);
    private static readonly Rgba32 BottomLeftColor = new(102, 102, 255);
    private static readonly Rgba32 BottomRightColor = new(255, 255, 102);

    // Un punto que se comprueba no debe caer cerca del borde entre dos colores de la textura: ahí la GPU mezcla los dos y
    // el resultado no diría nada. Esta es la distancia mínima, en fracciones de una casilla (de un cuadrante o de una
    // casilla del tablero de aviso).
    private const float MinCellMargin = 0.15f;

    // Puntos del suelo que se comprueban. Están a media celda: ahí no los cruza otra línea.
    private static readonly Vector3 AxisXPoint = new(2.5f, 0f, 0f);
    private static readonly Vector3 AxisZPoint = new(0f, 0f, 2.5f);
    private static readonly Vector3 EmptyCellPoint = new(2.5f, 0f, -0.5f);

    // Tramo del eje X que queda debajo del cubo: desde arriba, el cubo debe taparlo.
    private static readonly Vector3 HiddenAxisPoint = new(0.25f, 0f, 0f);

    // Objetos creados por la prueba, en lugares que no tapan a ninguno de los puntos anteriores.
    private static readonly Vector3 CreatedCubePosition = new(-2.5f, 1f, 0f);
    private static readonly Vector3 CreatedCubeScale = new(1f, 2f, 1f);
    private static readonly Vector3 CreatedCubeRotationDegrees = new(0f, 90f, 0f);
    private static readonly Vector3 CreatedSpherePosition = new(-1.5f, 0.5f, 2.5f);
    private static readonly Vector3 CreatedPlanePosition = new(1.5f, 0f, -2.5f);

    // Arista superior delantera de los cubos: el resaltado debe verse en la del seleccionado y no en la del otro.
    private static readonly Vector3 InitialCubeTopEdge = new(0f, 1f, 0.5f);

    // La esfera se aplasta: en una superficie curva y estirada, la luz solo sale bien con la matriz de normales.
    private static readonly Vector3 CreatedSphereScale = new(1f, 0.7f, 1f);

    // Material del cubo creado: tiñe sus caras y le da un reflejo más concentrado que el de por defecto.
    private static readonly Vector3 CreatedCubeMaterialColor = new(1f, 0.75f, 0.75f);
    private const float CreatedCubeGlossiness = 0.6f;

    // Luces de la prueba: una direccional cálida, lejos de los puntos que se comprueban, y una puntual azulada justo encima
    // del plano, cuyo efecto se nota en él. Y una luz ambiente algo azulada.
    private static readonly Vector3 DirectionalLightPosition = new(-4f, 3.5f, -4f);
    private static readonly Vector3 DirectionalLightColor = new(1f, 0.95f, 0.85f);
    private const float DirectionalLightIntensity = 0.8f;
    private static readonly Vector3 PointLightPosition = new(1.5f, 1.2f, -2.5f);
    private static readonly Vector3 PointLightColor = new(0.6f, 0.8f, 1f);
    private const float PointLightIntensity = 0.6f;
    private const float PointLightRange = 4f;
    private static readonly Vector3 TestAmbientColor = new(0.2f, 0.22f, 0.25f);

    // 13 objetos al final (el inicial, cubo, grupo, esfera, plano, dos luces, los 5 del modelo y el del modelo perdido) y 6
    // mallas distintas: los cubos comparten la suya, y el modelo perdido usa la de reserva.
    private const int ExpectedObjectCount = 13;
    private const int ExpectedMeshCount = 6;

    // Dónde está el objeto cuyo modelo se perdió: a la vista, detrás de los puntos del suelo que se comprueban.
    private static readonly Vector3 LostModelSpot = new(2.8f, 0.5f, -1.2f);

    // Dónde se importa el modelo: un sitio libre, cerca de la cámara y lejos de los puntos que se comprueban.
    private static readonly Vector3 ModelSpot = new(1.5f, 0f, 1.5f);

    // Color de los vértices de la rampa del modelo, guardado en bytes normalizados: 51, 153 y 230 de 255.
    private static readonly Vector3 ModelVertexColor = new Vector3(51f, 153f, 230f) / 255f;

    // Texturas distintas en la escena: dos de archivo (la de cuadrantes, que comparten el cubo creado y el plano, y la que
    // falta) y dos del modelo (la JPEG de la rampa y la PNG del cartel); y cuántas de ellas se pueden leer.
    private const int ExpectedTexturePaths = 4;
    private const int ExpectedLoadedTextures = 3;

    // El cartel del modelo: un cuadrado vertical por encima del cubo inicial, que mira hacia -Z (de espaldas a la cámara).
    // Su material es de doble cara, recorta lo transparente, emite un poco de luz y su imagen de 2 × 2 no se suaviza. Sus
    // coordenadas de textura van de 0 a CartelUvRange: a lo ancho la imagen se repite, y a lo alto se queda en el borde.
    // Está delante y a la derecha del cubo, en el mundo en (0,95, 2,4, 1,37): así su sombra, con la luz direccional de la
    // prueba, cae sobre la cara de arriba del cubo, y la cámara ve esa cara por debajo del cartel.
    private static readonly Vector3 CartelOffset = new(-0.55f, 2.4f, -0.13f);
    private const float CartelUvRange = 1.5f;
    private static readonly Vector3 CartelEmission = new(0.15f, 0.1f, 0.05f);
    private static readonly Rgba32 CartelOpaqueColor = new(220, 60, 40);
    private static readonly Rgba32 CartelOtherColor = new(40, 80, 220);
    private static readonly Rgba32 CartelHiddenColor = new(0, 255, 0, 0);

    // La imagen de la rampa: un JPEG de 8 × 8 de un solo color (codificado una vez con el de Windows; el motor lo lee).
    private const string RampJpeg =
        "/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAIAAgDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwD1Ciiivxo/UD//2Q==";

    // Un color iluminado se calcula aquí en C# y en la GPU con otros redondeos: se admite algo más que en un color fijo.
    private const float LitColorTolerance = 3f / 255f;

    // Sombras, en píxeles del mapa de sombras: lo que algo puede estar delante de un punto sin taparlo (la GPU adelanta el
    // punto y retira las caras para que una superficie no se tape a sí misma), y lo lejos que tiene que quedar un borde de
    // sombra (la GPU mezcla 3 x 3 lecturas separadas un píxel, de 4 píxeles vecinos cada una, y adelanta el punto 1,5
    // píxeles según su normal: en total, unos 3 píxeles a cada lado).
    private const float ShadowToleranceTexels = 4f;
    private const float ShadowEdgeTexels = 4f;

    // Diferencia mínima que debe causar la luz puntual en el plano: si fuera menor, la prueba no notaría que falta.
    private const float MinPointLightEffect = 0.05f;

    // Una línea mide un píxel y el redondeo de la GPU puede moverla un poco: se busca alrededor del punto calculado.
    private const int LineSearchRadius = 2;

    // Con transparencia, las letras ocupan alrededor del 8 % del menú; sin ella, sus rectángulos enteros, el 21 %.
    private const double MaxTextShare = 0.15;

    // Diferencia admitida entre la proporción de la cámara y la del panel.
    private const float AspectRatioTolerance = 0.001f;

    // El color y la normal de la esfera se interpolan entre vértices, así que solo se parecen a los exactos de ese punto.
    private const float SphereColorTolerance = 0.03f;

    // Modos de vista: un punto de la cara +Z del cubo inicial, lejos de sus aristas y de la diagonal de cada triángulo (a
    // 0,3 y 0,1 de su centro), y la arista de arriba de esa cara. Alrededor del punto, en el alambre, no debe haber aristas.
    private static readonly Vector3 ViewModeFaceOffset = new(0.3f, 0.1f, 0.5f);
    private const int WireFreeRadius = 3;

    // La vista del mapa de sombras: se mira una rejilla de 16 x 16 de sus píxeles (la escena de la prueba no tiene suelo, y
    // la mayor parte del mapa está vacía). Cada uno se compara con la profundidad calculada en C# con un rayo desde la luz,
    // si los rayos a 3 píxeles del mapa a cada lado tocan el mismo objeto (en el borde de un objeto, la profundidad salta).
    // El gris llega en bytes: se tolera algo más que su redondeo.
    private const int ShadowViewProbes = 16;
    private const float ShadowViewEdgeTexels = 3f;
    private const float ShadowViewTolerance = 3f / 255f;
    private const int MinShadowViewHits = 10;

    // Fotogramas en los que la prueba abre los paneles de depuración, filtra la consola, mira lo que muestran y los cierra:
    // en el último ya no se ven, para no tapar la escena.
    private const int DebugPanelsOpenFrame = 5;
    private const int DebugPanelsCheckFrame = 10;
    private const int ConsoleFilterFrame = 14;
    private const int ConsoleFilterCheckFrame = 15;
    private const int DebugPanelsCloseFrame = 20;
    private const int DebugPanelsClosedCheckFrame = 21;

    // Fotograma en el que la interfaz pide el modo Normales (como Ver → Modo): ese fotograma, el centro del panel Escena debe
    // verse del color de la normal +Z. En el siguiente vuelve a Sombreado.
    private const int ViewModeFrame = 22;

    // Tiempos de GPU que debe tener cada pasada al final (llegan con unos fotogramas de retraso), y un tope: la escena de la
    // prueba es pequeña, y una pasada nunca tarda 100 ms (un tiempo así sería un error de unidades).
    private const int MinGpuSamples = 10;
    private const double MaxGpuMilliseconds = 100.0;

    private readonly Renderer _renderer;
    private readonly Camera _camera;
    private readonly EditorUi _ui;
    private readonly SceneEditor _editor;
    private readonly SceneRenderer _sceneRenderer;
    private readonly TextureCache _textures;
    private readonly ModelLoader _models;
    private readonly SmokeTestTools _tools;

    // Píxeles de la escena que después deben verse iguales en el panel.
    private readonly List<(int X, int Y, Vector3 Color)> _sceneSamples = [];
    private GameObject? _createdCube;
    private GameObject? _createdSphere;
    private GameObject? _createdPlane;
    private GameObject? _modelRamp;
    private GameObject? _lostModel;
    private GameObject? _cartel;
    private int _pointsOnShadowEdges;
    private int _shadowedPoints;
    private int _litPoints;
    private bool _sceneIsCorrect;
    private bool _reloadIsCorrect;
    private bool _viewModesAreCorrect;
    private bool _debugPanelsWereShown;
    private bool _consoleFilterWorked;
    private bool _debugPanelsClosed;
    private bool _uiViewModeIsDrawn;

    public EditorSmokeTest(
        Renderer renderer,
        Camera camera,
        EditorUi ui,
        SceneEditor editor,
        SceneRenderer sceneRenderer,
        TextureCache textures,
        ModelLoader models,
        SmokeTestTools tools)
    {
        _renderer = renderer;
        _camera = camera;
        _ui = ui;
        _editor = editor;
        _sceneRenderer = sceneRenderer;
        _textures = textures;
        _models = models;
        _tools = tools;
    }

    /// <summary>Antes de declarar la interfaz de un fotograma: abre, filtra y cierra los paneles de depuración.</summary>
    public void BeforeInterface(int frame)
    {
        switch (frame)
        {
            case DebugPanelsOpenFrame:
                _ui.ShowDebugPanels(console: true, shadowMap: true);
                break;
            case ConsoleFilterFrame:
                _ui.SetConsoleFilter(new ConsoleFilter(Info: false, Warnings: true, Errors: true));
                break;
            case DebugPanelsCloseFrame:
                _ui.ShowDebugPanels(console: false, shadowMap: false);
                _ui.SetConsoleFilter(ConsoleFilter.All);
                break;
            case ViewModeFrame:
                _ui.SetViewMode(SceneViewMode.Normals);
                break;
            case ViewModeFrame + 1:
                _ui.SetViewMode(SceneViewMode.Shaded);
                break;
        }
    }

    /// <summary>
    /// Con la ventana ya compuesta, antes de presentarla: en el fotograma en que la interfaz pidió Normales, el centro del
    /// panel Escena (la cara +Z del cubo inicial) debe verse del color de esa normal. Así se comprueba que el modo elegido en
    /// el menú llega al dibujo.
    /// </summary>
    public void AfterFrame(int frame, int framebufferHeight)
    {
        if (frame != ViewModeFrame)
        {
            return;
        }

        SceneViewport viewport = _ui.SceneViewport;
        Vector3 color = ReadWindowPixel(viewport.PixelToWindow(viewport.PixelWidth / 2, viewport.PixelHeight / 2), framebufferHeight);
        Vector3 expected = Renderer.NormalToColor(Vector3.UnitZ);
        _uiViewModeIsDrawn = _ui.ViewMode == SceneViewMode.Normals && Renderer.ColorsMatch(color, expected);
        Log.Info($"Prueba de humo, modo elegido en la interfaz (Normales): el centro del panel Escena es {Describe(color)}, " +
                 $"debería ser {Describe(expected)} -> {(_uiViewModeIsDrawn ? "correcto" : "NO llega al dibujo")}.");
    }

    /// <summary>
    /// Después de declarar la interfaz de un fotograma: la consola muestra todas las líneas del registro (o solo los errores,
    /// con ese filtro), el panel del mapa muestra su imagen, y cerrados ya no se ven.
    /// </summary>
    public void AfterInterface(int frame)
    {
        IReadOnlyList<LogEntry> history = Log.History.Snapshot();
        switch (frame)
        {
            case DebugPanelsCheckFrame:
                // Con el panel abierto, cada fotograma se copia el mapa a su imagen gris: debe haber blanco (nada) y gris
                // (objetos). Sin copiar, la imagen estaría sin dibujar.
                (int white, int gray) = ShadowMapViewTones();
                _debugPanelsWereShown = _ui.ConsolePanel is not null && _ui.ConsoleLines.Total == history.Count && _ui.ConsoleLines.Shown == history.Count &&
                    history.Count > 0 && _ui.ShadowMapPanelVisible && _ui.ShadowMapImageShown && white > 0 && gray > 0;
                Log.Info($"Prueba de humo, paneles de depuración abiertos: consola con {_ui.ConsoleLines.Shown} de {_ui.ConsoleLines.Total} líneas " +
                         $"(el registro tiene {history.Count}); mapa de sombras {(_ui.ShadowMapImageShown ? "con su imagen" : "SIN imagen")}, " +
                         $"que tiene {white} píxeles blancos y {gray} grises de {ShadowViewProbes * ShadowViewProbes} -> " +
                         $"{(_debugPanelsWereShown ? "correcto" : "NO es lo esperado")}.");
                break;
            case ConsoleFilterCheckFrame:
                // La prueba siempre avisa de la textura que no existe: al menos una línea pasa el filtro, y las de información no.
                int notices = history.Count(entry => entry.Level != LogLevel.Info);
                _consoleFilterWorked = _ui.ConsoleLines.Total == history.Count && _ui.ConsoleLines.Shown == notices && notices > 0 && notices < history.Count;
                Log.Info($"Prueba de humo, consola filtrada a avisos y errores: muestra {_ui.ConsoleLines.Shown} de {_ui.ConsoleLines.Total} líneas; " +
                         $"el registro tiene {notices} aviso(s) y error(es) -> {(_consoleFilterWorked ? "correcto" : "NO coincide")}.");
                break;
            case DebugPanelsClosedCheckFrame:
                _debugPanelsClosed = _ui.ConsolePanel is null && !_ui.ShadowMapPanelVisible;
                Log.Info($"Prueba de humo, paneles de depuración cerrados: {(_debugPanelsClosed ? "ya no se ven" : "SIGUEN viéndose")}.");
                break;
        }
    }

    /// <summary>
    /// En el último fotograma, antes de la escena normal: la dibuja en cada modo de vista y mira un punto de la cara +Z del
    /// cubo inicial y su arista de arriba. Con luz y con alambre encima, el color calculado en C#; sin luz, el del material
    /// (blanco); en Normales, el de la normal +Z; en Alambre, la cara vacía y la arista del color claro; y la arista negra
    /// solo con alambre encima. Después se dibuja la escena normal, que <see cref="CheckScene"/> comprueba como siempre.
    /// </summary>
    public void CheckViewModes(Func<SceneViewMode, bool> draw)
    {
        GameObject cube = _editor.Scene.Objects[0];
        Vector3 point = cube.WorldPosition + ViewModeFaceOffset;
        Vector3 edge = cube.WorldPosition + new Vector3(0.3f, 0.5f, 0.5f);
        var details = new List<string>();
        bool allCorrect = true;

        foreach (SceneViewMode mode in Enum.GetValues<SceneViewMode>())
        {
            if (!draw(mode))
            {
                details.Add($"{mode}: NO se dibujó");
                allCorrect = false;
                continue;
            }

            int width = _ui.SceneViewport.PixelWidth;
            int height = _ui.SceneViewport.PixelHeight;
            Vector2 pixel = _camera.WorldToPixel(point, width, height);
            Vector3 color = _renderer.ReadPixel((int)pixel.X, (int)pixel.Y);
            bool cubeIsThere = PickAt(new Vector2((int)pixel.X + 0.5f, (int)pixel.Y + 0.5f), width, height) == cube;
            bool whiteEdge = ColorNear(edge, Renderer.WireframeColor, width, height);
            bool blackEdge = ColorNear(edge, Renderer.WireOverlayColor, width, height);

            bool faceIsCorrect;
            bool edgeIsCorrect;
            switch (mode)
            {
                case SceneViewMode.Shaded:
                    faceIsCorrect = CheckLitFace("modo Sombreado, cara +Z del cubo inicial", cube, Vector3.UnitZ, 0.5f, PlusZFaceUv, pixel, width, height, addToPanel: false);
                    edgeIsCorrect = !whiteEdge && !blackEdge;
                    break;
                case SceneViewMode.ShadedWireframe:
                    faceIsCorrect = CheckLitFace("modo Sombreado con alambre, cara +Z del cubo inicial", cube, Vector3.UnitZ, 0.5f, PlusZFaceUv, pixel, width, height, addToPanel: false);
                    edgeIsCorrect = blackEdge && !whiteEdge;
                    break;
                case SceneViewMode.Unlit:
                    faceIsCorrect = Renderer.ColorsMatch(color, Primitives.ShapeColor * cube.GetComponent<MeshRenderer>()!.Material.Color);
                    edgeIsCorrect = !whiteEdge && !blackEdge;
                    break;
                case SceneViewMode.Normals:
                    faceIsCorrect = Renderer.ColorsMatch(color, Renderer.NormalToColor(Vector3.UnitZ));
                    edgeIsCorrect = !whiteEdge && !blackEdge;
                    break;
                default:
                    // Alambre: la cara no se rellena (ni blanca, ni del color claro cerca del punto) y la arista sí se ve.
                    faceIsCorrect = !Renderer.ColorsMatch(color, Primitives.ShapeColor) && !ColorNear(point, Renderer.WireframeColor, width, height, WireFreeRadius);
                    edgeIsCorrect = whiteEdge && !blackEdge;
                    break;
            }

            bool isCorrect = cubeIsThere && faceIsCorrect && edgeIsCorrect;
            allCorrect &= isCorrect;
            details.Add($"{mode}: cara {Describe(color)} {(faceIsCorrect ? "bien" : "MAL")}, arista {(edgeIsCorrect ? "bien" : "MAL")}" +
                        $"{(cubeIsThere ? string.Empty : ", el punto NO cae en el cubo")}");
        }

        _viewModesAreCorrect = allCorrect;
        Log.Info($"Prueba de humo, modos de vista: {string.Join("; ", details)} -> {(allCorrect ? "correcto" : "NO es lo esperado")}.");
    }

    /// <summary>Cuántos píxeles de la rejilla de la vista del mapa son blancos (nada) y cuántos grises (algún objeto).</summary>
    private (int White, int Gray) ShadowMapViewTones()
    {
        int white = 0;
        int gray = 0;
        int step = ShadowMapView.Size / ShadowViewProbes;
        for (int y = step / 2; y < ShadowMapView.Size; y += step)
        {
            for (int x = step / 2; x < ShadowMapView.Size; x += step)
            {
                float value = _tools.ShadowMapView.ReadGray(x, y);
                if (value >= 1f - ShadowViewTolerance)
                {
                    white++;
                }
                else if (value > ShadowViewTolerance)
                {
                    gray++;
                }
            }
        }

        return (white, gray);
    }

    /// <summary>Indica si cerca del píxel de un punto (sin añadirlo a los que se comparan con el panel) hay un color.</summary>
    private bool ColorNear(Vector3 point, Vector3 color, int width, int height, int radius = LineSearchRadius)
    {
        Vector2 pixel = _camera.WorldToPixel(point, width, height);
        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                if (Renderer.ColorsMatch(_renderer.ReadPixel((int)pixel.X + x, (int)pixel.Y + y), color))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// El cargador de imágenes de la prueba: da la textura de cuadrantes para <see cref="TexturePath"/> y un fallo para
    /// cualquier otra ruta. Nunca lee el disco.
    /// </summary>
    public static ImageLoadResult LoadImage(string path) =>
        string.Equals(path, TexturePath, StringComparison.OrdinalIgnoreCase)
            ? ImageLoadResult.Loaded(CreateQuadrantImage())
            : ImageLoadResult.Failed($"'{path}' no es una imagen de la prueba de humo, que no lee archivos.");

    /// <summary>La textura de cuadrantes: cada cuarto de la imagen, de un color.</summary>
    private static ImageData CreateQuadrantImage()
    {
        const int Half = QuadrantImageSize / 2;
        var pixels = new byte[QuadrantImageSize * QuadrantImageSize * ImageData.BytesPerPixel];
        for (int y = 0; y < QuadrantImageSize; y++)
        {
            for (int x = 0; x < QuadrantImageSize; x++)
            {
                Rgba32 color = (x < Half, y < Half) switch
                {
                    (true, true) => TopLeftColor,
                    (false, true) => TopRightColor,
                    (true, false) => BottomLeftColor,
                    _ => BottomRightColor,
                };

                int offset = ((y * QuadrantImageSize) + x) * ImageData.BytesPerPixel;
                pixels[offset] = color.R;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.B;
                pixels[offset + 3] = color.A;
            }
        }

        return new ImageData(QuadrantImageSize, QuadrantImageSize, pixels);
    }

    /// <summary>
    /// El cargador de modelos de la prueba: lee con <see cref="GltfReader"/> el modelo de <see cref="ModelPath"/>, escrito
    /// en memoria, y falla para cualquier otra ruta. Nunca lee el disco.
    /// </summary>
    public static ModelLoadResult LoadModel(string path)
    {
        if (!string.Equals(path, ModelPath, StringComparison.OrdinalIgnoreCase))
        {
            return ModelLoadResult.Failed($"'{path}' no es un modelo de la prueba de humo, que no lee archivos.");
        }

        try
        {
            return ModelLoadResult.Loaded(GltfReader.Decode(System.Text.Encoding.UTF8.GetBytes(CreateModelText()), readResource: null));
        }
        catch (ModelFileException ex)
        {
            return ModelLoadResult.Failed(ex.Message);
        }
    }

    /// <summary>
    /// El modelo de la prueba, en glTF: un nodo "Base" girado 90 grados en Y y escalado, con un hijo "Rampa" colocado con
    /// una matriz, y un segundo nodo de primer nivel, "Marcador", sin malla. La rampa es un cuadrado horizontal con normales,
    /// colores de vértice en bytes normalizados e índices de un byte. Sus datos van dentro del texto, en base64.
    /// </summary>
    private static string CreateModelText()
    {
        var buffer = new byte[256];
        Vector3[] positions = [new(-0.5f, 0f, 0.5f), new(0.5f, 0f, 0.5f), new(0.5f, 0f, -0.5f), new(-0.5f, 0f, -0.5f)];

        // El cartel: un cuadrado en el plano XY que mira hacia -Z. Visto desde -Z, sus triángulos van en sentido antihorario.
        Vector3[] cartel = [new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(0.5f, 0.5f, 0f), new(-0.5f, 0.5f, 0f)];
        for (int i = 0; i < 4; i++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan((i * 12) + (axis * 4)), positions[i][axis]);
                BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(48 + (i * 12) + (axis * 4)), axis == 1 ? 1f : 0f);
                BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(120 + (i * 12) + (axis * 4)), cartel[i][axis]);
                BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(168 + (i * 12) + (axis * 4)), axis == 2 ? -1f : 0f);
            }

            // Coordenadas de textura del cartel: (0, 0) es su esquina de arriba con x = -0,5, y llegan hasta CartelUvRange.
            Vector2 uv = CartelUv(cartel[i].X, cartel[i].Y);
            BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(216 + (i * 8)), uv.X);
            BinaryPrimitives.WriteSingleLittleEndian(buffer.AsSpan(216 + (i * 8) + 4), uv.Y);

            buffer[96 + (i * 4)] = 51;
            buffer[96 + (i * 4) + 1] = 153;
            buffer[96 + (i * 4) + 2] = 230;
            buffer[96 + (i * 4) + 3] = 255;
        }

        byte[] indices = [0, 1, 2, 0, 2, 3];
        indices.CopyTo(buffer, 112);
        byte[] cartelIndices = [0, 3, 2, 0, 2, 1];
        cartelIndices.CopyTo(buffer, 248);
        string data = Convert.ToBase64String(buffer);
        string half = (MathF.Sqrt(0.5f)).ToString("R", CultureInfo.InvariantCulture);
        string png = Convert.ToBase64String(PngWriter.Encode(CreateCartelImage()));
        string offset = FormattableString.Invariant($"{CartelOffset.X}, {CartelOffset.Y}, {CartelOffset.Z}");
        string emission = FormattableString.Invariant($"{CartelEmission.X}, {CartelEmission.Y}, {CartelEmission.Z}");

        return $$"""
            {
              "asset": { "version": "2.0", "generator": "Prueba de humo de GVX Motor" },
              "scene": 0,
              "scenes": [{ "nodes": [0, 2, 3] }],
              "nodes": [
                { "name": "Base", "rotation": [0, {{half}}, 0, {{half}}], "scale": [0.8, 1, 0.8], "children": [1] },
                { "name": "Rampa", "mesh": 0, "matrix": [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0.3, 0, 1] },
                { "name": "Marcador" },
                { "name": "Cartel", "mesh": 1, "translation": [{{offset}}] }
              ],
              "meshes": [
                { "name": "Rampa", "primitives": [{ "attributes": { "POSITION": 0, "NORMAL": 1, "COLOR_0": 2 }, "indices": 3, "material": 0 }] },
                { "name": "Cartel", "primitives": [{ "attributes": { "POSITION": 4, "NORMAL": 5, "TEXCOORD_0": 6 }, "indices": 7, "material": 1 }] }
              ],
              "materials": [
                { "name": "Rampa", "pbrMetallicRoughness": { "baseColorTexture": { "index": 1 }, "roughnessFactor": 0.75 } },
                {
                  "name": "Cartel",
                  "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 }, "roughnessFactor": 0.6 },
                  "emissiveFactor": [{{emission}}],
                  "alphaMode": "MASK",
                  "doubleSided": true
                }
              ],
              "textures": [{ "source": 0, "sampler": 0 }, { "source": 1 }],
              "samplers": [{ "magFilter": 9728, "wrapS": 10497, "wrapT": 33071 }],
              "images": [
                { "name": "cartel", "uri": "data:image/png;base64,{{png}}" },
                { "name": "rampa", "uri": "data:image/jpeg;base64,{{RampJpeg}}" }
              ],
              "buffers": [{ "byteLength": 256, "uri": "data:application/octet-stream;base64,{{data}}" }],
              "bufferViews": [
                { "buffer": 0, "byteOffset": 0, "byteLength": 48 },
                { "buffer": 0, "byteOffset": 48, "byteLength": 48 },
                { "buffer": 0, "byteOffset": 96, "byteLength": 16 },
                { "buffer": 0, "byteOffset": 112, "byteLength": 6 },
                { "buffer": 0, "byteOffset": 120, "byteLength": 48 },
                { "buffer": 0, "byteOffset": 168, "byteLength": 48 },
                { "buffer": 0, "byteOffset": 216, "byteLength": 32 },
                { "buffer": 0, "byteOffset": 248, "byteLength": 6 }
              ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-0.5, 0, -0.5], "max": [0.5, 0, 0.5] },
                { "bufferView": 1, "componentType": 5126, "count": 4, "type": "VEC3" },
                { "bufferView": 2, "componentType": 5121, "normalized": true, "count": 4, "type": "VEC4" },
                { "bufferView": 3, "componentType": 5121, "count": 6, "type": "SCALAR" },
                { "bufferView": 4, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-0.5, -0.5, 0], "max": [0.5, 0.5, 0] },
                { "bufferView": 5, "componentType": 5126, "count": 4, "type": "VEC3" },
                { "bufferView": 6, "componentType": 5126, "count": 4, "type": "VEC2" },
                { "bufferView": 7, "componentType": 5121, "count": 6, "type": "SCALAR" }
              ]
            }
            """;
    }

    // Las coordenadas de textura de un punto del cartel (en su espacio, de -0,5 a 0,5), y al revés.
    private static Vector2 CartelUv(float x, float y) => new((x + 0.5f) * CartelUvRange, (0.5f - y) * CartelUvRange);

    private static Vector3 CartelPoint(Vector2 uv) => new((uv.X / CartelUvRange) - 0.5f, 0.5f - (uv.Y / CartelUvRange), 0f);

    /// <summary>
    /// La imagen del cartel, de 2 × 2: arriba a la izquierda y abajo a la izquierda, dos colores opacos; a la derecha, verde
    /// del todo transparente, que el recorte no debe dibujar.
    /// </summary>
    private static ImageData CreateCartelImage()
    {
        Rgba32[] pixels = [CartelOpaqueColor, CartelHiddenColor, CartelOtherColor, CartelHiddenColor];
        return new ImageData(2, 2, [.. pixels.SelectMany(p => new[] { p.R, p.G, p.B, p.A })]);
    }

    /// <summary>
    /// Importa el modelo por el mismo camino que el menú, y deshace y rehace la importación: si algo se perdiera, la rampa
    /// no estaría en su sitio.
    /// </summary>
    private void PrepareModel()
    {
        ModelLoadResult result = _models(ModelPath);
        if (result.Model is not ModelData model)
        {
            Log.Info($"Prueba de humo, modelo: NO se pudo leer. {result.Problem}");
            return;
        }

        GameObject root = _editor.ImportModel(model, ModelPath, ModelSpot);
        _editor.History.Undo();
        _editor.History.Redo();
        _modelRamp = root.Descendants.FirstOrDefault(o => o.Name == "Rampa");
        _cartel = root.Descendants.FirstOrDefault(o => o.Name == "Cartel");

        // Un objeto de un modelo que ya no está, como el de una escena cuyo archivo se borró: al leer la escena, su malla debe
        // ser la de reserva, conservando la referencia, y verse con el tablero de aviso.
        _lostModel = _editor.Scene.CreateObject("Modelo perdido");
        _lostModel.Transform.Position = LostModelSpot;
        _lostModel.AddComponent(new MeshRenderer(ModelPlaceholder.Mesh, new ModelMeshReference(MissingModelPath, 0, 0)));
        Log.Info($"Prueba de humo, modelo importado como '{root.Name}': {root.Descendants.Count() + 1} objetos, {model.Warnings.Count} aviso(s).");
    }

    /// <summary>
    /// El objeto del modelo perdido: un cubo con el tablero de aviso. Se comprueba un punto de su cara de arriba que cae en
    /// una casilla magenta, lejos de los bordes de las casillas.
    /// </summary>
    private bool CheckLostModel(int width, int height)
    {
        if (_lostModel is null)
        {
            return false;
        }

        Vector2 pixel = _camera.WorldToPixel(Vector3.Transform(new Vector3(-0.19f, 0.5f, -0.31f), _lostModel.WorldMatrix), width, height);
        bool isInside = pixel.X >= 0f && pixel.Y >= 0f && pixel.X < width && pixel.Y < height;
        return isInside && CheckLitFace("modelo perdido (cubo de reserva con el tablero de aviso)", _lostModel, Vector3.UnitY, 0.5f, TopFaceUv, pixel, width, height);
    }

    /// <summary>
    /// La rampa del modelo: cuelga de "Base", que cuelga del objeto del modelo, junto a "Marcador"; está a 0,3 de altura
    /// en el sitio del modelo; y su color es el de sus vértices con la luz.
    /// </summary>
    private bool CheckModel(int width, int height)
    {
        if (_modelRamp is null)
        {
            Log.Info("Prueba de humo, modelo: NO está la rampa.");
            return false;
        }

        GameObject? modelRoot = _modelRamp.Parent?.Parent;
        bool hierarchyIsCorrect = _modelRamp.Parent?.Name == "Base" && modelRoot?.Name == "modelo" && modelRoot.Parent is null &&
            modelRoot.Children.Select(child => child.Name).SequenceEqual(["Base", "Marcador", "Cartel"]);
        bool placeIsCorrect = Vector3.Distance(_modelRamp.WorldPosition, ModelSpot + new Vector3(0f, 0.3f, 0f)) < 1e-4f;
        Log.Info($"Prueba de humo, modelo: jerarquía {(hierarchyIsCorrect ? "correcta" : "NO es la del archivo")}; " +
                 $"rampa {(placeIsCorrect ? "en su sitio" : "FUERA de su sitio")}.");

        // Un poco fuera del centro, hacia la cámara: en el centro empieza el borde de su caja si se selecciona.
        Vector2 pixel = _camera.WorldToPixel(_modelRamp.WorldPosition + new Vector3(0.1f, 0f, 0.1f), width, height);
        bool color = CheckLitFace(
            "modelo importado, rampa (color de sus vértices)", _modelRamp, Vector3.UnitY, 0f, TopFaceUv, pixel, width, height,
            vertexColor: ModelVertexColor);

        return hierarchyIsCorrect && placeIsCorrect && color;
    }

    /// <summary>
    /// Crea un objeto de cada forma con <see cref="SceneEditor"/>, como el menú. El cubo se estira y se gira, para
    /// comprobar que su transformación llega a la imagen. El plano tiene una escala negativa: si no se tuviera en
    /// cuenta que queda reflejado, se descartaría su cara y no se vería. La esfera cuelga de un objeto vacío y su posición
    /// propia es 0: solo estará en su sitio si se tiene en cuenta la de su padre. Otro plano se crea y se elimina justo
    /// sobre la celda que debe verse vacía: si eliminarlo no lo quitara de la imagen, la prueba lo vería.
    /// </summary>
    public void PrepareScene()
    {
        // Deshacer y rehacer cada cambio debe dejarlo todo igual: si algo se perdiera, los píxeles no coincidirían.
        _createdCube = _editor.CreatePrimitive(PrimitiveShape.Cube, CreatedCubePosition);
        _editor.History.Undo();
        _editor.History.Redo();
        TransformState before = _createdCube.Transform.Capture();
        _createdCube.Transform.Scale = CreatedCubeScale;
        _createdCube.Transform.RotationDegrees = CreatedCubeRotationDegrees;
        _editor.RecordTransformChange(_createdCube, before);
        _editor.History.Undo();
        _editor.History.Redo();

        GameObject group = _editor.CreateEmpty(CreatedSpherePosition);
        _createdSphere = _editor.CreatePrimitive(PrimitiveShape.Sphere, CreatedSpherePosition);
        _createdSphere.SetParent(group, keepWorldTransform: false);
        _createdSphere.Transform.Position = Vector3.Zero;

        _createdPlane = _editor.CreatePrimitive(PrimitiveShape.Plane, CreatedPlanePosition - Vector3.UnitX);
        _createdPlane.Transform.Scale = new Vector3(-1f, 1f, 1f);
        MovePlaneWithTheGizmo(_createdPlane);

        _editor.CreatePrimitive(PrimitiveShape.Plane, EmptyCellPoint);
        _editor.DeleteSelected();
        _editor.History.Undo();
        _editor.History.Redo();

        _createdSphere.Transform.Scale = CreatedSphereScale;
        PrepareLighting(_createdCube);
        PrepareTextures(_createdCube, _createdPlane, _createdSphere);
        PrepareModel();

        ReloadThroughTheSceneFormat();
        _editor.Select(_createdCube);
    }

    /// <summary>
    /// Material del cubo creado, una luz de cada clase y la luz ambiente, por el mismo camino que el Inspector. Cada cambio
    /// se deshace y se rehace: si algo se perdiera, los colores no coincidirían.
    /// </summary>
    private void PrepareLighting(GameObject cube)
    {
        Material material = cube.GetComponent<MeshRenderer>()!.Material;
        MaterialState materialBefore = material.Capture();
        material.Color = CreatedCubeMaterialColor;
        material.Glossiness = CreatedCubeGlossiness;
        _editor.RecordMaterialChange(cube, materialBefore);
        _editor.History.Undo();
        _editor.History.Redo();

        AddLight(LightKind.Directional, DirectionalLightPosition, DirectionalLightColor, DirectionalLightIntensity, Light.DefaultRange);
        AddLight(LightKind.Point, PointLightPosition, PointLightColor, PointLightIntensity, PointLightRange);

        Vector3 ambientBefore = _editor.Scene.AmbientColor;
        _editor.Scene.AmbientColor = TestAmbientColor;
        _editor.RecordAmbientChange(ambientBefore);
        _editor.History.Undo();
        _editor.History.Redo();
    }

    /// <summary>
    /// Texturas, por el mismo camino que el Inspector: la de cuadrantes en el cubo creado y en el plano, y una que no se
    /// puede leer en la esfera. El cubo inicial se queda sin textura: debe verse con la blanca, como antes de la Fase 9B.
    /// Cada cambio se deshace y se rehace.
    /// </summary>
    private void PrepareTextures(GameObject cube, GameObject plane, GameObject sphere)
    {
        _editor.SetTexture(cube, TexturePath);
        _editor.History.Undo();
        _editor.History.Redo();

        _editor.SetTexture(plane, TexturePath);

        // Primero una que se puede leer y después la que no: deshacer debe devolver la primera.
        _editor.SetTexture(sphere, TexturePath);
        _editor.SetTexture(sphere, MissingTexturePath);
        _editor.History.Undo();
        _editor.History.Redo();
    }

    private void AddLight(LightKind kind, Vector3 position, Vector3 color, float intensity, float range)
    {
        GameObject gameObject = _editor.CreateLight(kind, position);
        gameObject.Transform.Position = position;
        Light light = gameObject.GetComponent<Light>()!;
        LightState before = light.Capture();
        light.Color = color;
        light.Intensity = intensity;
        light.Range = range;
        _editor.RecordLightChange(gameObject, before);
        _editor.History.Undo();
        _editor.History.Redo();
    }

    /// <summary>
    /// La escena entera se escribe con el formato de los archivos y se lee en una escena nueva, que pasa a ser la que se
    /// edita. Todo lo que se comprueba después, píxeles incluidos, se comprueba sobre la copia leída: si guardar o abrir
    /// perdiera algo (una escala, un padre, una malla, una textura...), la imagen no sería la esperada. Es en memoria, sin
    /// tocar el disco; los archivos los prueban los tests. Se escribe como si la escena estuviera junto a sus texturas:
    /// deben quedar con ruta relativa y volver a su ruta completa al leerla.
    /// </summary>
    private void ReloadThroughTheSceneFormat()
    {
        List<GameObject> original = InHierarchyOrder(_editor.Scene);
        string text = SceneSerializer.Serialize(_editor.Scene, SceneDirectory);
        SceneLoadResult loaded = SceneSerializer.Deserialize(text, SceneDirectory, _models);
        List<GameObject> copy = InHierarchyOrder(loaded.Scene);
        bool texturesAreRelative = text.Contains($"\"texture\": \"{Path.GetFileName(TexturePath)}\"", StringComparison.Ordinal) &&
            text.Contains($"\"model\": \"{Path.GetFileName(ModelPath)}\"", StringComparison.Ordinal) &&
            !text.Contains(SceneDirectory.Replace(@"\", @"\\", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);

        // Comparación objeto a objeto, hecha aquí con lo que se ve desde fuera y no con el código que lee y escribe.
        int matches = 0;
        for (int i = 0; i < Math.Min(original.Count, copy.Count); i++)
        {
            GameObject before = original[i];
            GameObject after = copy[i];
            int beforeParent = before.Parent is null ? -1 : original.IndexOf(before.Parent);
            int afterParent = after.Parent is null ? -1 : copy.IndexOf(after.Parent);
            if (before.Name == after.Name && before.Transform.Capture() == after.Transform.Capture() && beforeParent == afterParent &&
                ReferenceEquals(before.GetComponent<MeshRenderer>()?.Mesh, after.GetComponent<MeshRenderer>()?.Mesh) &&
                before.GetComponent<MeshRenderer>()?.Material.Capture() == after.GetComponent<MeshRenderer>()?.Material.Capture() &&
                before.GetComponent<Light>()?.Capture() == after.GetComponent<Light>()?.Capture())
            {
                matches++;
            }
        }

        bool ambientIsKept = _editor.Scene.AmbientColor == loaded.Scene.AmbientColor;
        // Un solo aviso, el del modelo que no se puede leer.
        bool warningsAreCorrect = loaded.Warnings.Count == 1 &&
            loaded.Warnings[0].Contains(Path.GetFileName(MissingModelPath), StringComparison.Ordinal);
        _reloadIsCorrect = original.Count == copy.Count && matches == original.Count && ambientIsKept && texturesAreRelative &&
            warningsAreCorrect;
        Log.Info($"Prueba de humo, guardar y abrir: {text.Length} caracteres; {matches} de {original.Count} objetos iguales en la copia " +
                 $"({copy.Count} leídos); luz ambiente {(ambientIsKept ? "igual" : "DISTINTA")}; " +
                 $"texturas y modelo {(texturesAreRelative ? "con ruta relativa" : "SIN ruta relativa")}; {loaded.Warnings.Count} aviso(s) -> " +
                 $"{(_reloadIsCorrect ? "correcto" : "NO coinciden")}.");

        GameObject? CopyOf(GameObject? item) =>
            item is not null && original.IndexOf(item) is int index and >= 0 && index < copy.Count ? copy[index] : null;

        _createdCube = CopyOf(_createdCube);
        _createdSphere = CopyOf(_createdSphere);
        _createdPlane = CopyOf(_createdPlane);
        _modelRamp = CopyOf(_modelRamp);
        _lostModel = CopyOf(_lostModel);
        _cartel = CopyOf(_cartel);
        _editor.ReplaceScene(loaded.Scene);
    }

    /// <summary>Los objetos de la escena tal como se ven en la jerarquía: cada padre seguido de sus hijos.</summary>
    private static List<GameObject> InHierarchyOrder(GameScene scene)
    {
        var ordered = new List<GameObject>();
        foreach (GameObject root in scene.Roots)
        {
            ordered.Add(root);
            ordered.AddRange(root.Descendants);
        }

        return ordered;
    }

    /// <summary>
    /// El plano nace un metro antes de su sitio y lo lleva hasta él el asa X del manipulador, con el mismo cálculo que un
    /// arrastre real: si algo fallara, en su punto de la imagen no estaría el plano.
    /// </summary>
    private void MovePlaneWithTheGizmo(GameObject plane)
    {
        const int ImageSize = 1000;
        Ray RayThrough(Vector3 point) => _camera.PixelToRay(_camera.WorldToPixel(point, ImageSize, ImageSize), ImageSize, ImageSize);

        TransformGizmo gizmo = _ui.Gizmo;
        Vector3 start = plane.Transform.Position;
        gizmo.BeginDrag(plane, _camera, GizmoAxis.X, RayThrough(start + (Vector3.UnitX * 0.5f)));
        gizmo.UpdateDrag(RayThrough(start + (Vector3.UnitX * 1.5f)));
        _editor.RecordTransformChange(plane, gizmo.EndDrag());
        _editor.History.Undo();
        _editor.History.Redo();
    }

    /// <summary>
    /// Comprueba la escena con su framebuffer activo, usando la cámara para saber en qué píxel debe verse cada
    /// cosa: en el centro, la cara azul del cubo con el color que le da la luz; en los ejes, una línea de su color; bajo el
    /// cubo, nada de eje; en una esquina y en una celda vacía, el color de fondo; y los objetos creados, en su sitio.
    /// </summary>
    public void CheckScene(int width, int height)
    {
        // El centro de la vista inicial cae en la cara +Z del cubo inicial, el primer objeto de la escena. No tiene textura:
        // se ve blanco, con la luz.
        bool centerIsCorrect = CheckLitFace(
            "centro, cara +Z del cubo inicial (sin textura)",
            _editor.Scene.Objects[0],
            Vector3.UnitZ,
            0.5f,
            PlusZFaceUv,
            new Vector2(width / 2, height / 2),
            width,
            height);

        // Una esquina superior: la vista queda por encima del horizonte y ahí nunca hay cuadrícula.
        Vector3 corner = _renderer.ReadPixel(width - 5, height - 5);
        _sceneSamples.Add((width - 5, height - 5, corner));

        Vector2 cellPixel = _camera.WorldToPixel(EmptyCellPoint, width, height);
        Vector3 cell = _renderer.ReadPixel((int)cellPixel.X, (int)cellPixel.Y);
        _sceneSamples.Add(((int)cellPixel.X, (int)cellPixel.Y, cell));

        bool cornerIsBackground = Renderer.IsBackgroundColor(corner);
        bool cellIsBackground = Renderer.IsBackgroundColor(cell);
        bool axisX = FindLine(AxisXPoint, Primitives.GridAxisXColor, width, height);
        bool axisZ = FindLine(AxisZPoint, Primitives.GridAxisZColor, width, height);
        bool hiddenAxisVisible = FindLine(HiddenAxisPoint, Primitives.GridAxisXColor, width, height);
        bool aspectIsCorrect = MathF.Abs(_camera.AspectRatio - ((float)width / height)) <= AspectRatioTolerance;
        bool createdAreCorrect = CheckCreatedObjects(width, height);
        bool highlightIsCorrect = CheckHighlight(width, height);
        bool pickingIsCorrect = CheckPicking(width, height);
        bool cartelIsCorrect = CheckCartel(width, height) & CheckCartelShadow(width, height);

        bool shadowsAreCheckable = _pointsOnShadowEdges == 0 && _sceneRenderer.LastShadowView is not null;
        Log.Info($"Prueba de humo, sombras: mapa {(_sceneRenderer.LastShadowView is null ? "NO dibujado" : "dibujado")}; " +
                 $"colores calculados con {_shadowedPoints} punto(s) a la sombra y {_litPoints} al sol; {_pointsOnShadowEdges} junto a un borde.");

        _sceneIsCorrect = centerIsCorrect && cornerIsBackground && cellIsBackground && axisX && axisZ && !hiddenAxisVisible &&
            aspectIsCorrect && createdAreCorrect && highlightIsCorrect && pickingIsCorrect && cartelIsCorrect && shadowsAreCheckable;

        Log.Info($"Prueba de humo, escena de {width}x{height}: " +
                 $"esquina {Describe(corner)} -> {(cornerIsBackground ? "fondo" : "NO es el fondo")}; " +
                 $"proporción de la cámara {(aspectIsCorrect ? "correcta" : "DISTINTA de la del panel")}.");
        Log.Info($"Prueba de humo, escena: eje X {(axisX ? "en rojo" : "NO encontrado")}; " +
                 $"eje Z {(axisZ ? "en azul" : "NO encontrado")}; " +
                 $"eje bajo el cubo {(hiddenAxisVisible ? "VISIBLE, falla la profundidad" : "oculto")}; " +
                 $"celda vacía {Describe(cell)} -> {(cellIsBackground ? "fondo" : "NO es el fondo")}.");
    }

    /// <summary>
    /// Comprueba la ventana ya compuesta: la interfaz, que los paneles estén acoplados en su sitio, que la lista y el
    /// inspector muestren el objeto seleccionado y que el panel muestre la escena sin moverla ni invertirla.
    /// </summary>
    /// <returns>El resultado de toda la prueba, escena incluida.</returns>
    public bool CheckWindow(int windowWidth, int framebufferHeight)
    {
        bool interfaceIsCorrect = CheckInterface(windowWidth, framebufferHeight);
        bool panelsAreDocked = CheckDocking();
        bool selectionIsShown = CheckSelection(framebufferHeight);
        bool panelShowsScene = CheckScenePanel(framebufferHeight);
        bool gizmoIsShown = CheckGizmo(framebufferHeight);
        bool texturesAreKept = CheckTextureCache();
        bool statisticsAreCorrect = CheckStatistics();
        bool debugPanelsAreCorrect = _debugPanelsWereShown && _consoleFilterWorked && _debugPanelsClosed && _uiViewModeIsDrawn;

        // La última: dibuja en la imagen de la vista del mapa, y después la ventana vuelve a ser el destino.
        bool shadowMapViewIsCorrect = CheckShadowMapView();
        Vector2 scale = ImGui.GetIO().DisplayFramebufferScale;
        Framebuffer.BindWindow((int)(ImGui.GetIO().DisplaySize.X * scale.X), framebufferHeight);

        return _reloadIsCorrect && _sceneIsCorrect && interfaceIsCorrect && panelsAreDocked && selectionIsShown && panelShowsScene &&
            gizmoIsShown && texturesAreKept && _viewModesAreCorrect && statisticsAreCorrect && debugPanelsAreCorrect && shadowMapViewIsCorrect;
    }

    /// <summary>
    /// Lo que cuentan las estadísticas, calculado aquí aparte: las llamadas de dibujo y los triángulos de cada pasada del
    /// último fotograma (un objeto con malla, una llamada, en el mapa y en la escena; la escena, además, la cuadrícula y el
    /// resaltado), que haya tiempos de GPU de las tres pasadas, y la memoria de la GPU de cada clase, objeto a objeto.
    /// </summary>
    private bool CheckStatistics()
    {
        RenderStatistics render = _tools.Render;
        GameScene scene = _editor.Scene;
        int meshObjects = scene.Objects.Count(gameObject => gameObject.GetComponent<MeshRenderer>() is not null);
        long triangles = scene.CountTriangles();
        int extraLines = 1 + (_editor.Selected?.GetComponent<MeshRenderer>() is not null ? 1 : 0);

        PassCounts shadows = render.Counts(RenderPass.Shadows);
        PassCounts scenePass = render.Counts(RenderPass.Scene);
        PassCounts ui = render.Counts(RenderPass.Interface);
        bool countsAreCorrect = shadows == new PassCounts(meshObjects, triangles) && scenePass == new PassCounts(meshObjects + extraLines, triangles) &&
            ui.DrawCalls > 0 && ui.Triangles > 0;

        bool timesAreThere = Enum.GetValues<RenderPass>().All(pass =>
            render.GpuSamples(pass) >= MinGpuSamples && render.GpuMilliseconds(pass) > 0.0 && render.GpuMilliseconds(pass) < MaxGpuMilliseconds);

        // Cada malla distinta se sube una vez (los cubos comparten la suya), más la cuadrícula y el resaltado.
        long meshes = scene.Objects.Select(gameObject => gameObject.GetComponent<MeshRenderer>()?.Mesh).OfType<MeshData>().Distinct()
            .Append(_tools.Grid).Append(_tools.SelectionBox).Sum(mesh => GpuMemory.MeshBytes(mesh.VertexCount, mesh.IndexCount));

        // La blanca y la de aviso (sin mipmaps), las letras, y las tres que se leyeron: la de cuadrantes, la JPEG de la rampa
        // y la del cartel (con mipmaps).
        long textures = GpuMemory.TextureBytes(1, 1, mipmaps: false) + GpuMemory.TextureBytes(TextureCache.WarningSize, TextureCache.WarningSize, mipmaps: false) +
            _tools.FontTextureBytes + GpuMemory.TextureBytes(QuadrantImageSize, QuadrantImageSize, mipmaps: true) +
            GpuMemory.TextureBytes(8, 8, mipmaps: true) + GpuMemory.TextureBytes(2, 2, mipmaps: true);

        // La imagen de la escena y su profundidad, el mapa de sombras y su vista en gris.
        SceneViewport viewport = _ui.SceneViewport;
        long targets = (2 * GpuMemory.TargetBytes(viewport.PixelWidth, viewport.PixelHeight)) + GpuMemory.TargetBytes(Shadows.MapSize, Shadows.MapSize) +
            GpuMemory.TargetBytes(ShadowMapView.Size, ShadowMapView.Size);

        bool memoryIsCorrect = GpuMemory.Meshes == meshes && GpuMemory.Textures == textures && GpuMemory.RenderTargets == targets;

        Log.Info($"Prueba de humo, estadísticas: sombras {shadows.DrawCalls} llamadas y {shadows.Triangles} triángulos, escena {scenePass.DrawCalls} y " +
                 $"{scenePass.Triangles}, interfaz {ui.DrawCalls} y {ui.Triangles} (calculado: {meshObjects} y {triangles}, {meshObjects + extraLines} y {triangles}) -> " +
                 $"{(countsAreCorrect ? "correcto" : "NO coincide")}.");
        Log.Info(FormattableString.Invariant(
            $"Prueba de humo, tiempos de GPU: sombras {render.GpuMilliseconds(RenderPass.Shadows):0.000} ms ({render.GpuSamples(RenderPass.Shadows)} medidas), ") +
            FormattableString.Invariant(
            $"escena {render.GpuMilliseconds(RenderPass.Scene):0.000} ms ({render.GpuSamples(RenderPass.Scene)}), interfaz {render.GpuMilliseconds(RenderPass.Interface):0.000} ms ") +
            $"({render.GpuSamples(RenderPass.Interface)}) -> {(timesAreThere ? "correcto" : "FALTAN medidas")}.");
        Log.Info($"Prueba de humo, memoria de GPU: mallas {GpuMemory.Meshes} bytes (calculado {meshes}), texturas {GpuMemory.Textures} ({textures}), " +
                 $"escena y sombras {GpuMemory.RenderTargets} ({targets}) -> {(memoryIsCorrect ? "correcto" : "NO coincide")}.");

        return countsAreCorrect && timesAreThere && memoryIsCorrect;
    }

    /// <summary>
    /// La vista en gris del mapa de sombras, comparada con la profundidad calculada aquí: por cada píxel de una rejilla se
    /// lanza un rayo desde la luz (con la inversa de su cámara) y se busca el primer objeto que toca, con las mismas reglas
    /// que el dibujo. La profundidad de ese punto vista por la luz debe ser el gris del píxel; si no toca nada, blanco. Los
    /// píxeles junto al borde de un objeto (la profundidad salta) y los del cartel (su mitad recortada no tapa la luz, y el
    /// rayo no mira las imágenes) no sirven y se saltan.
    /// </summary>
    private bool CheckShadowMapView()
    {
        if (_sceneRenderer.LastShadowView is not ShadowView view || !Matrix4x4.Invert(view.ViewProjection, out Matrix4x4 inverse))
        {
            Log.Info("Prueba de humo, vista del mapa de sombras: NO hay mapa.");
            return false;
        }

        _sceneRenderer.RenderShadowMapView(_tools.ShadowMapView);
        int compared = 0;
        int hits = 0;
        int misses = 0;
        int skipped = 0;
        int wrong = 0;
        float texel = 1f / Shadows.MapSize;
        int step = ShadowMapView.Size / ShadowViewProbes;

        for (int py = step / 2; py < ShadowMapView.Size; py += step)
        {
            for (int px = step / 2; px < ShadowMapView.Size; px += step)
            {
                var uv = new Vector2((px + 0.5f) / ShadowMapView.Size, (py + 0.5f) / ShadowMapView.Size);
                (GameObject? hit, float depth) = DepthSeenByTheLight(uv, view, inverse);
                bool sameAround = true;
                foreach (Vector2 offset in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
                {
                    sameAround &= ReferenceEquals(DepthSeenByTheLight(uv + (offset * texel * ShadowViewEdgeTexels), view, inverse).Object, hit);
                }

                if (!sameAround || hit?.GetComponent<MeshRenderer>()?.Material.AlphaCutoff is not null)
                {
                    skipped++;
                    continue;
                }

                float gray = _tools.ShadowMapView.ReadGray(px, py);
                float expected = hit is null ? 1f : depth;
                compared++;
                if (hit is null)
                {
                    misses++;
                }
                else
                {
                    hits++;
                }

                if (MathF.Abs(gray - expected) > ShadowViewTolerance)
                {
                    wrong++;
                    Log.Info(FormattableString.Invariant(
                        $"Prueba de humo, vista del mapa de sombras: el píxel ({px}, {py}) es {gray:0.000} y debería ser {expected:0.000} ") +
                        $"({(hit is null ? "nada" : $"'{hit.Name}'")}).");
                }
            }
        }

        bool isCorrect = wrong == 0 && hits >= MinShadowViewHits && misses > 0;
        Log.Info($"Prueba de humo, vista del mapa de sombras: {compared} píxeles comparados ({hits} con un objeto y {misses} vacíos), " +
                 $"{skipped} junto a un borde o en el cartel, {wrong} distintos -> {(isCorrect ? "correcto" : "NO es lo esperado")}.");
        return isCorrect;
    }

    /// <summary>
    /// El primer objeto que ve la luz en un punto del mapa de sombras (de 0 a 1, con el origen abajo a la izquierda) y su
    /// profundidad en el mapa; sin objeto, la profundidad es 1.
    /// </summary>
    private (GameObject? Object, float Depth) DepthSeenByTheLight(Vector2 uv, ShadowView view, Matrix4x4 inverse)
    {
        var ndc = new Vector2((uv.X * 2f) - 1f, (uv.Y * 2f) - 1f);
        Vector3 near = Unproject(new Vector4(ndc, 0f, 1f), inverse);
        Vector3 far = Unproject(new Vector4(ndc, 1f, 1f), inverse);
        var ray = new Ray(near, Vector3.Normalize(far - near));
        if (ScenePicker.Raycast(_editor.Scene, ray) is not (GameObject hit, float distance))
        {
            return (null, 1f);
        }

        Vector4 projected = Vector4.Transform(new Vector4(ray.Origin + (ray.Direction * distance), 1f), view.ViewProjection);
        return (hit, projected.Z / projected.W);
    }

    private static Vector3 Unproject(Vector4 clip, Matrix4x4 inverse)
    {
        Vector4 world = Vector4.Transform(clip, inverse);
        return new Vector3(world.X, world.Y, world.Z) / world.W;
    }

    /// <summary>
    /// Cada imagen se leyó una sola vez aunque la usen dos objetos; la que no existe se recuerda con su motivo y se dibuja
    /// con el tablero de aviso.
    /// </summary>
    private bool CheckTextureCache()
    {
        bool countsAreCorrect = _textures.Count == ExpectedTexturePaths && _textures.LoadedCount == ExpectedLoadedTextures;
        bool missingIsReported = _textures.GetProblem(MissingTexturePath) is not null &&
            ReferenceEquals(_textures.Get(MissingTexturePath), _textures.Warning);
        bool loadedIsUsed = _textures.GetProblem(TexturePath) is null && _textures.Get(TexturePath) is { Width: QuadrantImageSize };

        Log.Info($"Prueba de humo, texturas: {_textures.Count} rutas y {_textures.LoadedCount} imágenes leídas -> " +
                 $"{(countsAreCorrect ? "correcto" : "NO es lo esperado")}; la que falta {(missingIsReported ? "usa el tablero de aviso" : "NO usa el tablero de aviso")}; " +
                 $"la de cuadrantes {(loadedIsUsed ? "leída" : "NO leída")}.");

        return countsAreCorrect && missingIsReported && loadedIsUsed;
    }

    /// <summary>
    /// Cada asa del objeto seleccionado se ve sobre la escena con el color de su eje, y un clic en su punta la coge. Las asas
    /// no están en el framebuffer de la escena: se dibujan con la interfaz.
    /// </summary>
    private bool CheckGizmo(int framebufferHeight)
    {
        if (_createdCube is null)
        {
            return false;
        }

        SceneViewport viewport = _ui.SceneViewport;
        TransformGizmo gizmo = _ui.Gizmo;
        int correct = 0;

        // El color esperado y el lugar donde se lee se calculan aquí aparte: con las mismas funciones que dibujan las asas,
        // esta comprobación nunca podría fallar.
        (GizmoAxis Axis, Vector3 Color)[] handles =
        [
            (GizmoAxis.X, Primitives.GridAxisXColor),
            (GizmoAxis.Y, Primitives.AxisYColor),
            (GizmoAxis.Z, Primitives.GridAxisZColor),
        ];

        foreach ((GizmoAxis axis, Vector3 expected) in handles)
        {
            Vector2 tip = _camera.WorldToPixel(gizmo.GetHandle(_createdCube, _camera, axis)[^1], viewport.PixelWidth, viewport.PixelHeight);
            Vector3 color = ReadWindowPixel(viewport.PixelToWindow((int)tip.X, (int)tip.Y), framebufferHeight);
            bool isGrabbable = gizmo.HitTest(_createdCube, _camera, tip, viewport.PixelWidth, viewport.PixelHeight) == axis;

            if (Renderer.ColorsMatch(color, expected) && isGrabbable)
            {
                correct++;
            }
            else
            {
                Log.Info($"Prueba de humo, asa {axis}: {Describe(color)}; {(isGrabbable ? "se puede coger" : "NO se puede coger")}.");
            }
        }

        Log.Info($"Prueba de humo, manipulador: {correct} de 3 asas se ven con su color y se pueden coger.");
        return correct == 3;
    }

    /// <summary>
    /// Cada objeto creado debe verse donde dicen su transformación y la cámara, con el color que le dan su material, su
    /// textura y las luces. El cubo está girado 90 grados sobre Y: hacia +Z mira su cara -X, y la textura debe verse en
    /// ella con la orientación de esa cara. El plano está reflejado en X: sus cuatro cuadrantes se comprueban uno a uno. La
    /// esfera tiene una textura que no se puede leer: debe verse el tablero de aviso. La luz puntual está encima del plano:
    /// si no se tuviera en cuenta, el plano se vería más oscuro.
    /// </summary>
    private bool CheckCreatedObjects(int width, int height)
    {
        if (_createdCube is null || _createdPlane is null || _createdSphere is null)
        {
            return false;
        }

        // Fuera del centro de cada cara: por el centro pasan las asas del manipulador, y aquí se compara lo que se ve debajo.
        Vector3 cubeTopPoint = CreatedCubePosition + new Vector3(0.3f, CreatedCubeScale.Y / 2f, -0.3f);
        bool cubeTop = CheckLitFace(
            "cubo creado, arriba", _createdCube, Vector3.UnitY, 0.5f, TopFaceUv,
            _camera.WorldToPixel(cubeTopPoint, width, height), width, height);

        Vector3 cubeSidePoint = CreatedCubePosition + new Vector3(0.4f, -0.7f, CreatedCubeScale.Z / 2f);
        bool cubeSide = CheckLitFace(
            "cubo creado, de frente (su cara -X)", _createdCube, -Vector3.UnitX, 0.5f, MinusXFaceUv,
            _camera.WorldToPixel(cubeSidePoint, width, height), width, height);

        // El centro de cada cuadrante del plano, en su propio espacio: (±0,25, 0, ±0,25). Estos píxeles no se comparan
        // después en el panel: cerca del plano se dibuja el icono de la luz puntual.
        int planeQuadrants = 0;
        Vector2 firstQuadrantPixel = default;
        foreach ((float x, float z, string quadrant) in (ReadOnlySpan<(float, float, string)>)
            [(-0.25f, -0.25f, "arriba a la izquierda"), (0.25f, -0.25f, "arriba a la derecha"),
             (-0.25f, 0.25f, "abajo a la izquierda"), (0.25f, 0.25f, "abajo a la derecha")])
        {
            Vector2 pixel = _camera.WorldToPixel(Vector3.Transform(new Vector3(x, 0f, z), _createdPlane.WorldMatrix), width, height);
            if (planeQuadrants == 0)
            {
                firstQuadrantPixel = pixel;
            }

            if (CheckLitFace($"plano creado, cuadrante {quadrant}", _createdPlane, Vector3.UnitY, 0f, TopFaceUv, pixel, width, height, addToPanel: false))
            {
                planeQuadrants++;
            }
        }

        bool pointLightMatters = CheckPointLightMatters(firstQuadrantPixel, width, height);
        bool sphere = CheckLitSphere("esfera creada (aplastada, con el tablero de aviso)", _createdSphere, width, height);

        bool model = CheckModel(width, height);
        bool lostModel = CheckLostModel(width, height);

        return cubeTop && cubeSide && planeQuadrants == 4 && pointLightMatters && sphere && model && lostModel;
    }

    // Dónde cae en la imagen cada punto de una cara, calculado aquí aparte de Primitives, a partir de cómo debe verse la
    // imagen: (0, 0) es su esquina de arriba a la izquierda. El punto está en el espacio del objeto (cubo de arista 1 o
    // plano de lado 1).

    // Cara de arriba del cubo y plano: la parte alta de la imagen hacia -Z y su derecha hacia +X.
    private static Vector2 TopFaceUv(Vector3 local) => new(0.5f + local.X, 0.5f + local.Z);

    // Cara -X del cubo: de pie, con su derecha hacia +Z.
    private static Vector2 MinusXFaceUv(Vector3 local) => new(0.5f + local.Z, 0.5f - local.Y);

    // Cara +Z del cubo: de pie, con su derecha hacia +X.
    private static Vector2 PlusZFaceUv(Vector3 local) => new(0.5f + local.X, 0.5f - local.Y);

    /// <summary>
    /// Comprueba un píxel de una cara plana: el de un cubo o el plano. Se lanza el rayo de ese píxel, se corta con la cara y
    /// en el punto exacto se calcula el color con <see cref="Lighting.Shade"/>, el cálculo en C#, con el color que la
    /// textura tiene en ese punto. La GPU lo calcula con el shader: si ambos no coinciden, falla algo del dibujo (la
    /// normal, la matriz de normales, una luz, el material, las coordenadas de textura...).
    /// </summary>
    /// <param name="name">Qué se comprueba, para el registro.</param>
    /// <param name="gameObject">El objeto.</param>
    /// <param name="localNormal">La normal de la cara, en el espacio del objeto.</param>
    /// <param name="faceOffset">A qué distancia del centro del objeto está la cara: 0,5 en el cubo y 0 en el plano.</param>
    /// <param name="faceUv">Dónde cae en la imagen un punto de esa cara (en el espacio del objeto).</param>
    /// <param name="pixel">El píxel, con el origen abajo a la izquierda.</param>
    /// <param name="width">Ancho de la imagen.</param>
    /// <param name="height">Alto de la imagen.</param>
    /// <param name="addToPanel">Si el píxel debe compararse después con el panel Escena.</param>
    /// <param name="vertexColor">El color de los vértices de esa cara; sin él, el de las formas básicas (blanco).</param>
    private bool CheckLitFace(
        string name,
        GameObject gameObject,
        Vector3 localNormal,
        float faceOffset,
        Func<Vector3, Vector2> faceUv,
        Vector2 pixel,
        int width,
        int height,
        bool addToPanel = true,
        Vector3? vertexColor = null)
    {
        int x = (int)pixel.X;
        int y = (int)pixel.Y;

        // El centro del píxel: es donde la GPU calcula su color.
        Ray ray = _camera.PixelToRay(new Vector2(x + 0.5f, y + 0.5f), width, height);
        Matrix4x4 world = gameObject.WorldMatrix;
        if (!Matrix4x4.Invert(world, out Matrix4x4 toLocal))
        {
            return false;
        }

        Vector3 normal = Vector3.Normalize(Vector3.TransformNormal(localNormal, Transform.NormalMatrix(world)));
        Vector3 facePoint = Vector3.Transform(localNormal * faceOffset, world);
        float distance = Vector3.Dot(facePoint - ray.Origin, normal) / Vector3.Dot(ray.Direction, normal);
        Vector3 hit = ray.Origin + (ray.Direction * distance);
        Vector2 uv = faceUv(Vector3.Transform(hit, toLocal));

        if (TextureColorAt(gameObject, uv, out string texel) is not Vector3 textureColor)
        {
            Log.Info($"Prueba de humo, {name}: el punto cae en el borde entre dos colores de la textura ({DescribeUv(uv)}); NO sirve para comprobarla.");
            return false;
        }

        Vector3 expected = ExpectedColor(gameObject, (vertexColor ?? Primitives.ShapeColor) * textureColor, normal, hit, Lighting.Collect(_editor.Scene, out _));
        return CompareLit($"{name}, imagen en {DescribeUv(uv)} ({texel})", x, y, expected, LitColorTolerance, addToPanel);
    }

    /// <summary>
    /// Comprueba el píxel del centro de la esfera aplastada: el rayo se corta con ella en su propio espacio, donde es una
    /// esfera de radio 0,5. Allí la normal es la dirección desde el centro, y de esa dirección sale también el punto de la
    /// imagen, como en un mapamundi: la longitud da el ancho (el centro de la imagen mira a +Z) y la latitud, el alto.
    /// </summary>
    private bool CheckLitSphere(string name, GameObject sphere, int width, int height)
    {
        Vector2 pixel = _camera.WorldToPixel(sphere.WorldPosition, width, height);
        int x = (int)pixel.X;
        int y = (int)pixel.Y;
        Ray ray = _camera.PixelToRay(new Vector2(x + 0.5f, y + 0.5f), width, height);

        Matrix4x4 world = sphere.WorldMatrix;
        if (!Matrix4x4.Invert(world, out Matrix4x4 toLocal))
        {
            return false;
        }

        Vector3 origin = Vector3.Transform(ray.Origin, toLocal);
        Vector3 direction = Vector3.TransformNormal(ray.Direction, toLocal);
        float a = Vector3.Dot(direction, direction);
        float b = 2f * Vector3.Dot(origin, direction);
        float c = Vector3.Dot(origin, origin) - 0.25f;
        float discriminant = (b * b) - (4f * a * c);
        if (discriminant < 0f)
        {
            Log.Info($"Prueba de humo, {name}: el rayo de su centro NO la toca.");
            return false;
        }

        Vector3 localHit = origin + (direction * ((-b - MathF.Sqrt(discriminant)) / (2f * a)));
        Vector3 localNormal = Vector3.Normalize(localHit);
        Vector3 normal = Vector3.Normalize(Vector3.TransformNormal(localNormal, Transform.NormalMatrix(world)));
        var uv = new Vector2(
            (MathF.Atan2(localNormal.X, localNormal.Z) / (2f * MathF.PI)) + 0.5f,
            MathF.Acos(Math.Clamp(localNormal.Y, -1f, 1f)) / MathF.PI);

        if (TextureColorAt(sphere, uv, out string texel) is not Vector3 textureColor)
        {
            Log.Info($"Prueba de humo, {name}: el punto cae en el borde entre dos casillas de la textura ({DescribeUv(uv)}); NO sirve para comprobarla.");
            return false;
        }

        Vector3 expected = ExpectedColor(
            sphere, Primitives.ShapeColor * textureColor, normal, Vector3.Transform(localHit, world), Lighting.Collect(_editor.Scene, out _));
        return CompareLit($"{name}, imagen en {DescribeUv(uv)} ({texel})", x, y, expected, SphereColorTolerance);
    }

    /// <summary>
    /// El color que debe tener la textura de un objeto en un punto de la imagen: blanco si no tiene, el del cuadrante si es
    /// la de cuadrantes y el de la casilla del tablero si es la que no se puede leer. <c>null</c> si el punto está tan cerca
    /// del borde entre dos colores que la GPU podría mezclarlos.
    /// </summary>
    private Vector3? TextureColorAt(GameObject gameObject, Vector2 uv, out string description)
    {
        // El objeto de un modelo que no se pudo leer se dibuja con el tablero de aviso, tenga la textura que tenga.
        MeshRenderer renderer = gameObject.GetComponent<MeshRenderer>()!;
        if (!ModelPlaceholder.Is(renderer.Mesh) && renderer.Material.ModelTexture is ModelTextureReference modelTexture)
        {
            Vector4? texel = ModelTexel(modelTexture, uv, out description);
            return texel is Vector4 value ? new Vector3(value.X, value.Y, value.Z) : null;
        }

        string? path = ModelPlaceholder.Is(renderer.Mesh) ? MissingTexturePath : renderer.Material.TexturePath;
        if (path is null)
        {
            description = "sin textura: blanco";
            return Vector3.One;
        }

        // Cuántas casillas de color tiene la imagen a lo ancho y a lo alto.
        int cells = path == TexturePath ? 2 : TextureCache.WarningSize;
        Vector2 cell = uv * cells;
        Vector2 inCell = cell - new Vector2(MathF.Floor(cell.X), MathF.Floor(cell.Y));
        float margin = MathF.Min(MathF.Min(inCell.X, 1f - inCell.X), MathF.Min(inCell.Y, 1f - inCell.Y));
        if (margin < MinCellMargin || uv.X < 0f || uv.X > 1f || uv.Y < 0f || uv.Y > 1f)
        {
            description = "en un borde";
            return null;
        }

        int column = (int)cell.X;
        int row = (int)cell.Y;
        Rgba32 color;
        if (path == TexturePath)
        {
            (color, description) = (column, row) switch
            {
                (0, 0) => (TopLeftColor, "cuadrante de arriba a la izquierda"),
                (1, 0) => (TopRightColor, "cuadrante de arriba a la derecha"),
                (0, _) => (BottomLeftColor, "cuadrante de abajo a la izquierda"),
                _ => (BottomRightColor, "cuadrante de abajo a la derecha"),
            };
        }
        else
        {
            // El tablero de aviso empieza con una casilla negra arriba a la izquierda.
            bool dark = (column + row) % 2 == 0;
            color = dark ? TextureCache.WarningDarkColor : TextureCache.WarningColor;
            description = $"tablero de aviso, casilla ({column}, {row}) {(dark ? "negra" : "magenta")}";
        }

        return new Vector3(color.R, color.G, color.B) / 255f;
    }

    /// <summary>
    /// El color (con su opacidad) que tiene la imagen de una textura de un modelo en un punto, sacado aquí de los bytes de la
    /// imagen con el lector de PNG o JPEG, aparte de la caché de texturas. Una imagen de un solo color vale en cualquier punto;
    /// en las demás, <c>null</c> si el punto está tan cerca del borde entre dos píxeles que la GPU podría tomar el otro.
    /// </summary>
    private Vector4? ModelTexel(ModelTextureReference reference, Vector2 uv, out string description)
    {
        if (_models(reference.ModelPath).Model is not ModelData model || model.Textures[reference.Texture].Image is not int index)
        {
            description = "NO se pudo leer el modelo";
            return null;
        }

        ImageData image = ImageFile.Decode(model.Images[index].Bytes);
        Rgba32 first = image.GetPixel(0, 0);
        bool uniform = true;
        for (int y = 0; y < image.Height && uniform; y++)
        {
            for (int x = 0; x < image.Width && uniform; x++)
            {
                uniform = image.GetPixel(x, y) == first;
            }
        }

        Rgba32 color = first;
        if (!uniform)
        {
            TextureSampling sampling = model.Textures[reference.Texture].Sampling;
            Vector2 cell = new(TexelCoordinate(uv.X, image.Width, sampling.WrapS), TexelCoordinate(uv.Y, image.Height, sampling.WrapT));
            Vector2 inCell = cell - new Vector2(MathF.Floor(cell.X), MathF.Floor(cell.Y));
            float margin = MathF.Min(MathF.Min(inCell.X, 1f - inCell.X), MathF.Min(inCell.Y, 1f - inCell.Y));
            if (margin < MinCellMargin)
            {
                description = "en un borde";
                return null;
            }

            color = image.GetPixel(Math.Min((int)cell.X, image.Width - 1), Math.Min((int)cell.Y, image.Height - 1));
        }

        description = $"imagen '{model.Images[index].Name}' del modelo, {image.Width}x{image.Height}, píxel RGBA({color.R}, {color.G}, {color.B}, {color.A})";
        return new Vector4(color.R, color.G, color.B, color.A) / 255f;
    }

    /// <summary>
    /// El cartel del modelo, que la cámara ve por detrás. Su material es de doble cara: la cara de atrás se dibuja y se
    /// ilumina con la normal vuelta hacia la cámara, más su emisión, con el píxel exacto de su imagen (no se suaviza, ni
    /// siquiera cerca del borde entre dos píxeles). Fuera de 0 a 1, la imagen se repite a lo ancho y se queda en el borde a lo
    /// alto, como dice su muestreo. Lo transparente de la imagen se recorta: ahí no puede verse el verde que tiene la imagen.
    /// Y un clic por detrás lo elige.
    /// </summary>
    private bool CheckCartel(int width, int height)
    {
        if (_cartel is null)
        {
            Log.Info("Prueba de humo, cartel: NO está en la escena.");
            return false;
        }

        Matrix4x4 world = _cartel.WorldMatrix;
        if (!Matrix4x4.Invert(world, out Matrix4x4 toLocal))
        {
            return false;
        }

        // La cara de atrás, vista desde la cámara: su normal es la contraria a la del modelo (que mira hacia -Z).
        Vector3 normal = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, Transform.NormalMatrix(world)));
        Material material = _cartel.GetComponent<MeshRenderer>()!.Material;

        (Vector2 Pixel, Vector4? Texel, Vector3 Expected, string Description) Sample(Vector2 uv)
        {
            Vector2 pixel = _camera.WorldToPixel(Vector3.Transform(CartelPoint(uv), world), width, height);
            Ray ray = _camera.PixelToRay(new Vector2((int)pixel.X + 0.5f, (int)pixel.Y + 0.5f), width, height);
            Vector3 origin = Vector3.Transform(ray.Origin, toLocal);
            Vector3 direction = Vector3.TransformNormal(ray.Direction, toLocal);
            Vector3 hit = origin + (direction * (-origin.Z / direction.Z));
            Vector2 exactUv = CartelUv(hit.X, hit.Y);
            Vector4? texel = null;
            string description = "el cartel NO tiene la textura del modelo";
            if (material.ModelTexture is ModelTextureReference reference)
            {
                texel = ModelTexel(reference, exactUv, out description);
            }

            Vector3 baseColor = texel is Vector4 t ? new Vector3(t.X, t.Y, t.Z) : Vector3.Zero;
            Vector3 expected = ExpectedColor(_cartel, baseColor, normal, Vector3.Transform(hit, world), Lighting.Collect(_editor.Scene, out _));
            return (pixel, texel, expected, $"imagen en {DescribeUv(exactUv)} ({description})");
        }

        bool Check(string name, Vector2 uv)
        {
            var sample = Sample(uv);
            if (sample.Texel is null)
            {
                Log.Info($"Prueba de humo, {name}: NO se puede comprobar, {sample.Description}.");
                return false;
            }

            return CompareLit($"{name}, {sample.Description}", (int)sample.Pixel.X, (int)sample.Pixel.Y, sample.Expected, LitColorTolerance);
        }

        var opaque = Sample(new Vector2(0.25f, 0.25f));
        bool opaqueIsCorrect = Check("cartel visto por detrás (doble cara, emisión, sin suavizar)", new Vector2(0.25f, 0.25f));

        // Cerca del borde con el píxel de abajo (de otro color): suavizando, ya se mezclaría con él.
        bool sharpIsCorrect = Check("cartel junto al borde entre dos píxeles (sin suavizar)", new Vector2(0.25f, 0.41f));

        // Fuera de 0 a 1: a lo ancho se repite (vuelve el píxel de la izquierda) y a lo alto se queda en el de abajo.
        bool repeatIsCorrect = Check("cartel con la imagen repetida a lo ancho", new Vector2(1.25f, 0.25f));
        bool clampIsCorrect = Check("cartel con la imagen en su borde a lo alto", new Vector2(0.25f, 1.25f));

        var hidden = Sample(new Vector2(0.75f, 0.25f));
        Vector3 seen = _renderer.ReadPixel((int)hidden.Pixel.X, (int)hidden.Pixel.Y);
        Vector3 difference = Vector3.Abs(seen - hidden.Expected);
        bool hiddenIsCut = hidden.Texel is Vector4 { W: 0f } && MathF.Max(difference.X, MathF.Max(difference.Y, difference.Z)) > 0.15f;
        Log.Info($"Prueba de humo, cartel, parte transparente ({hidden.Description}): {Describe(seen)}, si se dibujara {Describe(hidden.Expected)} -> " +
                 $"{(hiddenIsCut ? "recortada" : "NO se recorta")}.");

        bool picked = ReferenceEquals(PickAt(new Vector2((int)opaque.Pixel.X + 0.5f, (int)opaque.Pixel.Y + 0.5f), width, height), _cartel);
        Log.Info($"Prueba de humo, cartel: un clic por detrás {(picked ? "lo elige" : "NO lo elige")}.");
        return opaqueIsCorrect && sharpIsCorrect && repeatIsCorrect && clampIsCorrect && hiddenIsCut && picked;
    }

    /// <summary>
    /// Dónde cae una coordenada de textura dentro de la imagen, en píxeles, con un muestreo sin suavizar: fuera de 0 a 1 se
    /// repite, se refleja o se queda en el borde, según el muestreo. En el borde se usa el centro del píxel del borde, que es
    /// el único que puede tomar la GPU.
    /// </summary>
    private static float TexelCoordinate(float coordinate, int size, TextureWrap wrap)
    {
        switch (wrap)
        {
            case TextureWrap.ClampToEdge:
                return coordinate <= 0f ? 0.5f : coordinate >= 1f ? size - 0.5f : coordinate * size;
            case TextureWrap.MirroredRepeat:
                float period = coordinate - (2f * MathF.Floor(coordinate / 2f));
                return (period <= 1f ? period : 2f - period) * size;
            default:
                return (coordinate - MathF.Floor(coordinate)) * size;
        }
    }

    /// <summary>
    /// La sombra del cartel sobre la cara de arriba del cubo inicial: su parte opaca la da, y su franja recortada (la columna
    /// transparente de su imagen, en el centro) deja pasar la luz, como se ve. <see cref="Shadows.IsLit"/> no mira las
    /// imágenes, así que aquí se comprueba aparte que lo único que hay entre el punto y la luz es el cartel, y se decide con
    /// eso si debe estar a la sombra.
    /// </summary>
    private bool CheckCartelShadow(int width, int height)
    {
        IReadOnlyList<ActiveLight> lights = Lighting.Collect(_editor.Scene, out _);
        if (_cartel is null || Shadows.CasterIndex(lights) is not int index || _sceneRenderer.LastShadowView is null)
        {
            Log.Info("Prueba de humo, sombra del cartel: NO hay cartel o luz con sombra.");
            return false;
        }

        GameObject cube = _editor.Scene.Objects[0];
        Material material = cube.GetComponent<MeshRenderer>()!.Material;
        Vector3 direction = lights[index].Direction;
        float top = cube.WorldPosition.Y + 0.5f;
        bool allCorrect = true;

        // En el espacio del cartel: x de -0,5 a 0,5. La columna transparente de su imagen cae en el tercio del centro.
        foreach ((string name, Vector3 local, bool opaque) in new[]
        {
            ("parte opaca", new Vector3(-0.33f, -0.1f, 0f), true),
            ("franja recortada", new Vector3(0f, -0.1f, 0f), false),
        })
        {
            Vector3 onCartel = Vector3.Transform(local, _cartel.WorldMatrix);
            Vector3 point = onCartel + (direction * ((top - onCartel.Y) / direction.Y));
            Vector3 fromCube = point - cube.WorldPosition;
            (GameObject Object, float Distance)? hit = ScenePicker.Raycast(_editor.Scene, new Ray(point - (direction * 50f), direction), cube);
            if (MathF.Abs(fromCube.X) > 0.4f || MathF.Abs(fromCube.Z) > 0.4f || hit is not { } blocker || !ReferenceEquals(blocker.Object, _cartel))
            {
                Log.Info(
                    $"Prueba de humo, sombra del cartel ({name}): NO cae en la cara de arriba del cubo, o hay algo más entre ella y la luz " +
                    FormattableString.Invariant($"(luz hacia ({direction.X:0.###}, {direction.Y:0.###}, {direction.Z:0.###}); ") +
                    FormattableString.Invariant($"cae en ({point.X:0.###}, {point.Y:0.###}, {point.Z:0.###}); ") +
                    $"lo primero que encuentra la luz: {(hit is { } any ? $"'{any.Object.Name}'" : "nada")}).");
                allCorrect = false;
                continue;
            }

            float[] visibility = [.. Enumerable.Repeat(1f, lights.Count)];
            visibility[index] = opaque ? 0f : 1f;
            Vector3 expected = Lighting.Shade(
                Primitives.ShapeColor * material.Color, Vector3.UnitY, point, _camera.Position, material, _editor.Scene.AmbientColor, lights, material.Emission, visibility);
            Vector2 pixel = _camera.WorldToPixel(point, width, height);
            allCorrect &= CompareLit(
                $"sombra del cartel en el cubo, {name} ({(opaque ? "a la sombra" : "la luz pasa")})", (int)pixel.X, (int)pixel.Y, expected, LitColorTolerance);
        }

        return allCorrect;
    }

    private static string DescribeUv(Vector2 uv) => FormattableString.Invariant($"({uv.X:0.000}, {uv.Y:0.000})");

    /// <summary>
    /// La luz puntual debe notarse en el plano: el color esperado sin ella tiene que ser claramente distinto. Si no, la
    /// prueba no vería que el shader la ignora.
    /// </summary>
    private bool CheckPointLightMatters(Vector2 planePixel, int width, int height)
    {
        if (_createdPlane is null || !Matrix4x4.Invert(_createdPlane.WorldMatrix, out Matrix4x4 toLocal))
        {
            return false;
        }

        IReadOnlyList<ActiveLight> all = Lighting.Collect(_editor.Scene, out _);
        ActiveLight[] withoutPoint = [.. all.Where(light => light.Kind != LightKind.Point)];
        Ray ray = _camera.PixelToRay(new Vector2((int)planePixel.X + 0.5f, (int)planePixel.Y + 0.5f), width, height);
        Vector3 hit = ray.Origin + (ray.Direction * ((_createdPlane.WorldPosition.Y - ray.Origin.Y) / ray.Direction.Y));
        Vector3 textureColor = TextureColorAt(_createdPlane, TopFaceUv(Vector3.Transform(hit, toLocal)), out _) ?? Vector3.One;

        Vector3 with = ExpectedColor(_createdPlane, Primitives.ShapeColor * textureColor, Vector3.UnitY, hit, all);
        Vector3 without = ExpectedColor(_createdPlane, Primitives.ShapeColor * textureColor, Vector3.UnitY, hit, withoutPoint);
        float effect = MathF.Max(MathF.Max(with.X - without.X, with.Y - without.Y), with.Z - without.Z);

        bool isEnough = effect >= MinPointLightEffect;
        Log.Info(FormattableString.Invariant(
            $"Prueba de humo, luz puntual en el plano: añade hasta {effect * 255f:0} en un canal -> {(isEnough ? "se nota" : "NO se nota lo suficiente")}."));
        return isEnough;
    }

    /// <param name="gameObject">El objeto, con su material.</param>
    /// <param name="baseColor">El color del vértice por el de la textura en ese punto.</param>
    /// <param name="normal">La normal en el mundo.</param>
    /// <param name="point">El punto, en el mundo.</param>
    /// <param name="lights">Las luces que se tienen en cuenta.</param>
    private Vector3 ExpectedColor(GameObject gameObject, Vector3 baseColor, Vector3 normal, Vector3 point, IReadOnlyList<ActiveLight> lights)
    {
        Material material = gameObject.GetComponent<MeshRenderer>()!.Material;
        return Lighting.Shade(
            baseColor * material.Color, normal, point, _camera.Position, material, _editor.Scene.AmbientColor, lights, material.Emission,
            Visibility(gameObject, point, lights));
    }

    /// <summary>
    /// Cuánto llega de cada luz a un punto de un objeto, calculado aquí en C# (<see cref="Shadows.IsLit"/>), aparte del mapa
    /// de sombras: 1 o 0 para la luz con sombra, 1 para las demás. El propio objeto no cuenta: todos los que se comprueban
    /// son convexos y no se dan sombra a sí mismos. Junto al borde de una sombra la GPU mezcla, y el color no se puede
    /// calcular con exactitud: si el punto lo está, se dice y la prueba falla (hay que comprobar otro punto).
    /// </summary>
    private float[] Visibility(GameObject receiver, Vector3 point, IReadOnlyList<ActiveLight> lights)
    {
        var visibility = Enumerable.Repeat(1f, lights.Count).ToArray();
        if (Shadows.CasterIndex(lights) is not int index || _sceneRenderer.LastShadowView is not ShadowView view)
        {
            return visibility;
        }

        Vector3 direction = lights[index].Direction;
        float tolerance = view.TexelSize * ShadowToleranceTexels;
        bool lit = Shadows.IsLit(_editor.Scene, point, direction, tolerance, receiver);
        visibility[index] = lit ? 1f : 0f;
        if (lit)
        {
            _litPoints++;
        }
        else
        {
            _shadowedPoints++;
        }

        // Alrededor del punto, en el plano que ve la luz: si cambia, el punto está junto al borde de una sombra.
        Vector3 side = Vector3.Normalize(Vector3.Cross(direction, MathF.Abs(direction.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY));
        Vector3 other = Vector3.Cross(direction, side);
        float reach = view.TexelSize * ShadowEdgeTexels;
        for (int step = 0; step < 8; step++)
        {
            float angle = step * MathF.PI / 4f;
            Vector3 offset = (side * MathF.Cos(angle)) + (other * MathF.Sin(angle));
            if (Shadows.IsLit(_editor.Scene, point + (offset * reach), direction, tolerance, receiver) != lit)
            {
                _pointsOnShadowEdges++;
                Log.Info(FormattableString.Invariant(
                    $"Prueba de humo, el punto ({point.X:0.###}, {point.Y:0.###}, {point.Z:0.###}) está junto al borde de una sombra: NO se puede comprobar su color."));
                break;
            }
        }

        return visibility;
    }

    private bool CompareLit(string name, int x, int y, Vector3 expected, float tolerance, bool addToPanel = true)
    {
        Vector3 color = _renderer.ReadPixel(x, y);
        if (addToPanel)
        {
            _sceneSamples.Add((x, y, color));
        }

        Vector3 difference = Vector3.Abs(color - expected);
        bool isCorrect = difference.X <= tolerance && difference.Y <= tolerance && difference.Z <= tolerance;
        Log.Info($"Prueba de humo, {name}: {Describe(color)}, calculado {Describe(expected)} -> {(isCorrect ? "correcto" : "NO coincide")}.");
        return isCorrect;
    }

    /// <summary>La caja de color del resaltado rodea al objeto seleccionado, y solo a él.</summary>
    private bool CheckHighlight(int width, int height)
    {
        // El cubo seleccionado está estirado: su arista superior delantera está más alta que la de un cubo normal.
        Vector3 selectedEdge = CreatedCubePosition + new Vector3(0f, CreatedCubeScale.Y / 2f, CreatedCubeScale.Z / 2f);
        bool selectedIsHighlighted = FindLine(selectedEdge, Primitives.SelectionColor, width, height);
        bool otherIsHighlighted = FindLine(InitialCubeTopEdge, Primitives.SelectionColor, width, height);

        Log.Info($"Prueba de humo, resaltado: objeto seleccionado {(selectedIsHighlighted ? "resaltado" : "NO resaltado")}; " +
                 $"el otro cubo {(otherIsHighlighted ? "TAMBIÉN resaltado" : "sin resaltar")}.");

        return selectedIsHighlighted && !otherIsHighlighted;
    }

    /// <summary>
    /// Un clic debe elegir lo que se ve en ese píxel. El mismo cálculo que hace la interfaz, comprobado contra lo que la
    /// cámara dice que se ve en cada lugar, incluido el hijo de un padre.
    /// </summary>
    private bool CheckPicking(int width, int height)
    {
        bool cube = PickAt(new Vector2(width / 2f, height / 2f), width, height) == _editor.Scene.Objects[0];
        bool createdCube = PickAt(_camera.WorldToPixel(CreatedCubePosition + new Vector3(0.4f, -0.7f, 0.5f), width, height), width, height) == _createdCube;
        bool sphere = PickAt(_camera.WorldToPixel(CreatedSpherePosition, width, height), width, height) == _createdSphere;
        bool plane = PickAt(_camera.WorldToPixel(CreatedPlanePosition, width, height), width, height) == _createdPlane;
        bool model = _modelRamp is not null &&
            PickAt(_camera.WorldToPixel(_modelRamp.WorldPosition + new Vector3(0.1f, 0f, 0.1f), width, height), width, height) == _modelRamp;
        bool nothing = PickAt(new Vector2(width - 5, height - 5), width, height) is null;

        bool isCorrect = cube && createdCube && sphere && plane && model && nothing;
        Log.Info($"Prueba de humo, clic en la escena: {(isCorrect ? "cada punto elige su objeto" : "NO elige el objeto que se ve")} " +
                 $"(cubo {cube}, cubo creado {createdCube}, esfera {sphere}, plano {plane}, modelo {model}, nada {nothing}).");

        return isCorrect;
    }

    private GameObject? PickAt(Vector2 pixel, int width, int height) =>
        ScenePicker.Pick(_editor.Scene, _camera.PixelToRay(pixel, width, height));

    /// <summary>La barra de menú con su color, letras de verdad en el primer menú y el fondo del panel.</summary>
    private bool CheckInterface(int windowWidth, int framebufferHeight)
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        Vector3 barColor = ToRgb(style.Colors[(int)ImGuiCol.MenuBarBg]);
        Vector3 textColor = ToRgb(style.Colors[(int)ImGuiCol.Text]);

        // El extremo derecho de la barra: ahí no hay ningún menú.
        Vector3 bar = ReadWindowPixel(new Vector2(windowWidth - 10, 4), framebufferHeight);
        bool barIsCorrect = Renderer.ColorsMatch(bar, barColor);

        (Vector2 menuPosition, Vector2 menuSize) = _ui.FirstMenuRect;
        int menuPixels = 0;
        int textPixels = 0;
        for (int y = 0; y < (int)menuSize.Y; y++)
        {
            for (int x = 0; x < (int)menuSize.X; x++)
            {
                menuPixels++;
                if (Renderer.ColorsMatch(ReadWindowPixel(menuPosition + new Vector2(x, y), framebufferHeight), textColor))
                {
                    textPixels++;
                }
            }
        }

        bool textIsCorrect = textPixels > 0 && textPixels < menuPixels * MaxTextShare;

        // Dentro del margen izquierdo del panel, a media altura: ahí no hay texto.
        bool panelIsCorrect = false;
        string panelResult = "NO está visible";
        if (_ui.Stats is PanelState stats)
        {
            Vector3 panel = ReadPanelBackground(stats, framebufferHeight);
            panelIsCorrect = Renderer.ColorsMatch(panel, PanelBackgroundColor());
            panelResult = $"{Describe(panel)} -> {(panelIsCorrect ? "correcto" : "NO es su fondo")}";
        }

        Log.Info($"Prueba de humo, interfaz: barra de menú {Describe(bar)} -> {(barIsCorrect ? "correcta" : "NO es su color")}; " +
                 $"letras del menú: {textPixels} de {menuPixels} píxeles -> {(textIsCorrect ? "correctas" : "NO son letras")}; " +
                 $"panel {panelResult}.");

        return barIsCorrect && textIsCorrect && panelIsCorrect;
    }

    /// <summary>
    /// Disposición inicial: los cuatro paneles acoplados, con la jerarquía a la izquierda de la escena y el inspector y
    /// las estadísticas a su derecha, uno encima del otro.
    /// </summary>
    private bool CheckDocking()
    {
        SceneViewport scene = _ui.SceneViewport;
        float sceneLeft = scene.WindowPosition.X;
        float sceneRight = sceneLeft + scene.WindowSize.X;

        bool allDocked = _ui.ScenePanelDocked && _ui.Hierarchy is { Docked: true } && _ui.Inspector is { Docked: true } && _ui.Stats is { Docked: true };
        bool hierarchyOnTheLeft = _ui.Hierarchy is PanelState hierarchy && hierarchy.Position.X + hierarchy.Size.X <= sceneLeft + 1f;
        bool inspectorOnTheRight = _ui.Inspector is PanelState inspector && inspector.Position.X >= sceneRight - 1f;
        bool statsBelowInspector = _ui.Stats is PanelState stats && _ui.Inspector is PanelState above &&
            stats.Position.X >= sceneRight - 1f && stats.Position.Y >= above.Position.Y + above.Size.Y - 1f;

        Log.Info($"Prueba de humo, paneles: {(allDocked ? "los cuatro acoplados" : "alguno NO acoplado")}; " +
                 $"jerarquía {(hierarchyOnTheLeft ? "a la izquierda" : "NO a la izquierda")}; " +
                 $"inspector {(inspectorOnTheRight ? "a la derecha" : "NO a la derecha")}; " +
                 $"estadísticas {(statsBelowInspector ? "debajo" : "NO debajo")}.");

        return allDocked && hierarchyOnTheLeft && inspectorOnTheRight && statsBelowInspector;
    }

    /// <summary>
    /// La escena y la interfaz coinciden en lo que hay: tantas filas como objetos, una malla por forma y el objeto
    /// seleccionado en el inspector y resaltado en su fila.
    /// </summary>
    private bool CheckSelection(int framebufferHeight)
    {
        int objects = _editor.Scene.Objects.Count;
        bool countsAreCorrect = objects == ExpectedObjectCount && _ui.HierarchyRowCount == objects && _sceneRenderer.MeshCount == ExpectedMeshCount;
        bool inspectorIsCorrect = _createdCube is not null && ReferenceEquals(_editor.Selected, _createdCube) && ReferenceEquals(_ui.InspectedObject, _createdCube);

        // Al final de la fila, donde no llega el texto: el resaltado debe distinguirse del fondo del panel.
        bool rowIsHighlighted = false;
        if (_ui.SelectedRowRect is (Vector2 position, Vector2 size))
        {
            Vector3 row = ReadWindowPixel(position + new Vector2(size.X - 4f, size.Y / 2f), framebufferHeight);
            rowIsHighlighted = !Renderer.ColorsMatch(row, PanelBackgroundColor());
        }

        Log.Info($"Prueba de humo, selección: {objects} objetos, {_ui.HierarchyRowCount} filas y {_sceneRenderer.MeshCount} mallas -> " +
                 $"{(countsAreCorrect ? "correcto" : "NO coinciden")}; " +
                 $"inspector {(inspectorIsCorrect ? "muestra el objeto" : "NO muestra el objeto")}; " +
                 $"fila {(rowIsHighlighted ? "resaltada" : "NO resaltada")}.");

        return countsAreCorrect && inspectorIsCorrect && rowIsHighlighted;
    }

    /// <summary>Cada píxel leído de la escena debe verse igual en el lugar del panel que le corresponde.</summary>
    private bool CheckScenePanel(int framebufferHeight)
    {
        int matches = 0;
        foreach ((int x, int y, Vector3 color) in _sceneSamples)
        {
            if (Renderer.ColorsMatch(ReadWindowPixel(_ui.SceneViewport.PixelToWindow(x, y), framebufferHeight), color))
            {
                matches++;
            }
        }

        bool isCorrect = matches == _sceneSamples.Count && !_ui.SceneViewport.IsEmpty;
        Log.Info($"Prueba de humo, panel Escena: {matches} de {_sceneSamples.Count} píxeles coinciden con la escena.");

        return isCorrect;
    }

    /// <summary>
    /// Busca una línea del color indicado alrededor del píxel donde la cámara dice que se ve el punto. Si la
    /// encuentra, el píxel se añade a los que luego deben verse en el panel.
    /// </summary>
    private bool FindLine(Vector3 point, Vector3 color, int width, int height)
    {
        Vector2 pixel = _camera.WorldToPixel(point, width, height);

        for (int y = -LineSearchRadius; y <= LineSearchRadius; y++)
        {
            for (int x = -LineSearchRadius; x <= LineSearchRadius; x++)
            {
                int pixelX = (int)pixel.X + x;
                int pixelY = (int)pixel.Y + y;
                if (Renderer.ColorsMatch(_renderer.ReadPixel(pixelX, pixelY), color))
                {
                    _sceneSamples.Add((pixelX, pixelY, color));
                    return true;
                }
            }
        }

        return false;
    }

    private Vector3 ReadPanelBackground(PanelState panel, int framebufferHeight) =>
        ReadWindowPixel(panel.Position + new Vector2(3f, panel.Size.Y / 2f), framebufferHeight);

    private static Vector3 PanelBackgroundColor() => ToRgb(ImGui.GetStyle().Colors[(int)ImGuiCol.WindowBg]);

    /// <summary>Lee un píxel de la ventana a partir de una posición con el origen arriba a la izquierda.</summary>
    private Vector3 ReadWindowPixel(Vector2 position, int framebufferHeight)
    {
        Vector2 scale = ImGui.GetIO().DisplayFramebufferScale;
        return _renderer.ReadPixel((int)(position.X * scale.X), framebufferHeight - 1 - (int)(position.Y * scale.Y));
    }

    private static Vector3 ToRgb(Vector4 color) => new(color.X, color.Y, color.Z);

    private static string Describe(Vector3 color) =>
        $"RGB({color.X * 255:0}, {color.Y * 255:0}, {color.Z * 255:0})";
}
