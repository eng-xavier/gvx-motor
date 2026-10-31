using System.Numerics;
using GVX.Editor.Panels;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using ImGuiNET;

namespace GVX.Editor;

/// <summary>
/// La prueba de humo: comprueba la imagen dibujada en dos pasos. Primero la escena, leyendo directamente de su
/// framebuffer; después, la ventana ya compuesta, con la interfaz y el panel que muestra esa escena.
/// </summary>
internal sealed class EditorSmokeTest
{
    // Puntos del suelo que se comprueban. Están a media celda: ahí no los cruza otra línea.
    private static readonly Vector3 AxisXPoint = new(2.5f, 0f, 0f);
    private static readonly Vector3 AxisZPoint = new(0f, 0f, 2.5f);
    private static readonly Vector3 EmptyCellPoint = new(2.5f, 0f, -0.5f);

    // Tramo del eje X que queda debajo del cubo: desde arriba, el cubo debe taparlo.
    private static readonly Vector3 HiddenAxisPoint = new(0.25f, 0f, 0f);

    // Una línea mide un píxel y el redondeo de la GPU puede moverla un poco: se busca alrededor del punto calculado.
    private const int LineSearchRadius = 2;

    // Con transparencia, las letras ocupan alrededor del 8 % del menú; sin ella, sus rectángulos enteros, el 21 %.
    private const double MaxTextShare = 0.15;

    // Diferencia admitida entre la proporción de la cámara y la del panel.
    private const float AspectRatioTolerance = 0.001f;

    // Mismo orden que Primitives.CubeFaceColors.
    private static readonly string[] CubeFaceNames = ["+X rojo", "-X naranja", "+Y verde", "-Y amarillo", "+Z azul", "-Z morado"];

    private readonly Renderer _renderer;
    private readonly Camera _camera;
    private readonly EditorUi _ui;

    // Píxeles de la escena que después deben verse iguales en el panel.
    private readonly List<(int X, int Y, Vector3 Color)> _sceneSamples = [];
    private bool _sceneIsCorrect;

    public EditorSmokeTest(Renderer renderer, Camera camera, EditorUi ui)
    {
        _renderer = renderer;
        _camera = camera;
        _ui = ui;
    }

    /// <summary>
    /// Comprueba la escena con su framebuffer activo, usando la cámara para saber en qué píxel debe verse cada
    /// cosa: en el centro, exactamente el color de una cara del cubo; en los ejes, una línea de su color; bajo el
    /// cubo, nada de eje; y en una esquina y en una celda vacía, el color de fondo.
    /// </summary>
    public void CheckScene(int width, int height)
    {
        Vector3 center = _renderer.ReadPixel(width / 2, height / 2);
        _sceneSamples.Add((width / 2, height / 2, center));

        // Una esquina superior: la vista queda por encima del horizonte y ahí nunca hay cuadrícula.
        Vector3 corner = _renderer.ReadPixel(width - 5, height - 5);
        _sceneSamples.Add((width - 5, height - 5, corner));

        Vector2 cellPixel = _camera.WorldToPixel(EmptyCellPoint, width, height);
        Vector3 cell = _renderer.ReadPixel((int)cellPixel.X, (int)cellPixel.Y);
        _sceneSamples.Add(((int)cellPixel.X, (int)cellPixel.Y, cell));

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
        bool axisX = FindLine(AxisXPoint, Primitives.GridAxisXColor, width, height);
        bool axisZ = FindLine(AxisZPoint, Primitives.GridAxisZColor, width, height);
        bool hiddenAxisVisible = FindLine(HiddenAxisPoint, Primitives.GridAxisXColor, width, height);
        bool aspectIsCorrect = MathF.Abs(_camera.AspectRatio - ((float)width / height)) <= AspectRatioTolerance;

        _sceneIsCorrect = face >= 0 && cornerIsBackground && cellIsBackground && axisX && axisZ && !hiddenAxisVisible && aspectIsCorrect;

        string centerResult = face >= 0 ? $"cara {CubeFaceNames[face]} del cubo" : "NO es ninguna cara del cubo";
        Log.Info($"Prueba de humo, escena de {width}x{height}: centro {Describe(center)} -> {centerResult}; " +
                 $"esquina {Describe(corner)} -> {(cornerIsBackground ? "fondo" : "NO es el fondo")}; " +
                 $"proporción de la cámara {(aspectIsCorrect ? "correcta" : "DISTINTA de la del panel")}.");
        Log.Info($"Prueba de humo, escena: eje X {(axisX ? "en rojo" : "NO encontrado")}; " +
                 $"eje Z {(axisZ ? "en azul" : "NO encontrado")}; " +
                 $"eje bajo el cubo {(hiddenAxisVisible ? "VISIBLE, falla la profundidad" : "oculto")}; " +
                 $"celda vacía {Describe(cell)} -> {(cellIsBackground ? "fondo" : "NO es el fondo")}.");
    }

    /// <summary>
    /// Comprueba la ventana ya compuesta: la interfaz, que los paneles estén acoplados en su sitio y que el panel
    /// muestre la escena sin moverla ni invertirla.
    /// </summary>
    /// <returns>El resultado de toda la prueba, escena incluida.</returns>
    public bool CheckWindow(int windowWidth, int framebufferHeight)
    {
        bool interfaceIsCorrect = CheckInterface(windowWidth, framebufferHeight);
        bool panelsAreDocked = CheckDocking();
        bool panelShowsScene = CheckScenePanel(framebufferHeight);

        return _sceneIsCorrect && interfaceIsCorrect && panelsAreDocked && panelShowsScene;
    }

    /// <summary>La barra de menú con su color, letras de verdad en el primer menú y el fondo del panel.</summary>
    private bool CheckInterface(int windowWidth, int framebufferHeight)
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        Vector3 barColor = ToRgb(style.Colors[(int)ImGuiCol.MenuBarBg]);
        Vector3 textColor = ToRgb(style.Colors[(int)ImGuiCol.Text]);
        Vector3 panelColor = ToRgb(style.Colors[(int)ImGuiCol.WindowBg]);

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
        if (_ui.StatsPanelRect is (Vector2 panelPosition, Vector2 panelSize))
        {
            Vector3 panel = ReadWindowPixel(panelPosition + new Vector2(3f, panelSize.Y / 2f), framebufferHeight);
            panelIsCorrect = Renderer.ColorsMatch(panel, panelColor);
            panelResult = $"{Describe(panel)} -> {(panelIsCorrect ? "correcto" : "NO es su fondo")}";
        }

        Log.Info($"Prueba de humo, interfaz: barra de menú {Describe(bar)} -> {(barIsCorrect ? "correcta" : "NO es su color")}; " +
                 $"letras del menú: {textPixels} de {menuPixels} píxeles -> {(textIsCorrect ? "correctas" : "NO son letras")}; " +
                 $"panel {panelResult}.");

        return barIsCorrect && textIsCorrect && panelIsCorrect;
    }

    /// <summary>Disposición inicial: los dos paneles acoplados, con las estadísticas a la derecha de la escena.</summary>
    private bool CheckDocking()
    {
        SceneViewport scene = _ui.SceneViewport;
        bool statsOnTheRight = _ui.StatsPanelRect is (Vector2 position, Vector2 _) &&
            position.X >= scene.WindowPosition.X + scene.WindowSize.X - 1f;
        bool isCorrect = _ui.ScenePanelDocked && _ui.StatsPanelDocked && statsOnTheRight;

        Log.Info($"Prueba de humo, paneles: escena {(_ui.ScenePanelDocked ? "acoplada" : "NO acoplada")}; " +
                 $"estadísticas {(_ui.StatsPanelDocked ? "acopladas" : "NO acopladas")} " +
                 $"{(statsOnTheRight ? "a su derecha" : "y NO a su derecha")}.");

        return isCorrect;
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
