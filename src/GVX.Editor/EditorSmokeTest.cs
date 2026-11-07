using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Editor.Panels;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;
using GVX.Rendering;
using GVX.Rendering.OpenGL;
using ImGuiNET;

namespace GVX.Editor;

/// <summary>
/// La prueba de humo: prepara una escena con objetos creados por el mismo camino que el menú y comprueba la imagen
/// en dos pasos. Primero la escena, leyendo directamente de su framebuffer; después, la ventana ya compuesta, con la
/// interfaz y el panel que muestra esa escena.
/// </summary>
internal sealed class EditorSmokeTest
{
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

    // 5 objetos al final (el inicial, cubo, grupo, esfera y plano) y 3 mallas distintas: los cubos comparten la suya.
    private const int ExpectedObjectCount = 5;
    private const int ExpectedMeshCount = 3;

    // Índices de Primitives.CubeFaceColors.
    private const int CubeFaceMinusX = 1;
    private const int CubeFacePlusY = 2;

    // Una línea mide un píxel y el redondeo de la GPU puede moverla un poco: se busca alrededor del punto calculado.
    private const int LineSearchRadius = 2;

    // Con transparencia, las letras ocupan alrededor del 8 % del menú; sin ella, sus rectángulos enteros, el 21 %.
    private const double MaxTextShare = 0.15;

    // Diferencia admitida entre la proporción de la cámara y la del panel.
    private const float AspectRatioTolerance = 0.001f;

    // El color de la esfera se interpola entre vértices, así que solo se parece al exacto de ese punto.
    private const float SphereColorTolerance = 0.03f;

    // Mismo orden que Primitives.CubeFaceColors.
    private static readonly string[] CubeFaceNames = ["+X rojo", "-X naranja", "+Y verde", "-Y amarillo", "+Z azul", "-Z morado"];

    private readonly Renderer _renderer;
    private readonly Camera _camera;
    private readonly EditorUi _ui;
    private readonly SceneEditor _editor;
    private readonly SceneRenderer _sceneRenderer;

    // Píxeles de la escena que después deben verse iguales en el panel.
    private readonly List<(int X, int Y, Vector3 Color)> _sceneSamples = [];
    private GameObject? _createdCube;
    private GameObject? _createdSphere;
    private GameObject? _createdPlane;
    private bool _sceneIsCorrect;
    private bool _reloadIsCorrect;

    public EditorSmokeTest(Renderer renderer, Camera camera, EditorUi ui, SceneEditor editor, SceneRenderer sceneRenderer)
    {
        _renderer = renderer;
        _camera = camera;
        _ui = ui;
        _editor = editor;
        _sceneRenderer = sceneRenderer;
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

        ReloadThroughTheSceneFormat();
        _editor.Select(_createdCube);
    }

    /// <summary>
    /// La escena entera se escribe con el formato de los archivos y se lee en una escena nueva, que pasa a ser la que se
    /// edita. Todo lo que se comprueba después, píxeles incluidos, se comprueba sobre la copia leída: si guardar o abrir
    /// perdiera algo (una escala, un padre, una malla...), la imagen no sería la esperada. Es en memoria, sin tocar el disco;
    /// los archivos los prueban los tests.
    /// </summary>
    private void ReloadThroughTheSceneFormat()
    {
        List<GameObject> original = InHierarchyOrder(_editor.Scene);
        string text = SceneSerializer.Serialize(_editor.Scene);
        SceneLoadResult loaded = SceneSerializer.Deserialize(text);
        List<GameObject> copy = InHierarchyOrder(loaded.Scene);

        // Comparación objeto a objeto, hecha aquí con lo que se ve desde fuera y no con el código que lee y escribe.
        int matches = 0;
        for (int i = 0; i < Math.Min(original.Count, copy.Count); i++)
        {
            GameObject before = original[i];
            GameObject after = copy[i];
            int beforeParent = before.Parent is null ? -1 : original.IndexOf(before.Parent);
            int afterParent = after.Parent is null ? -1 : copy.IndexOf(after.Parent);
            if (before.Name == after.Name && before.Transform.Capture() == after.Transform.Capture() && beforeParent == afterParent &&
                ReferenceEquals(before.GetComponent<MeshRenderer>()?.Mesh, after.GetComponent<MeshRenderer>()?.Mesh))
            {
                matches++;
            }
        }

        _reloadIsCorrect = original.Count == copy.Count && matches == original.Count && loaded.Warnings.Count == 0;
        Log.Info($"Prueba de humo, guardar y abrir: {text.Length} caracteres; {matches} de {original.Count} objetos iguales en la copia " +
                 $"({copy.Count} leídos); {loaded.Warnings.Count} aviso(s) -> {(_reloadIsCorrect ? "correcto" : "NO coinciden")}.");

        GameObject? CopyOf(GameObject? item) =>
            item is not null && original.IndexOf(item) is int index and >= 0 && index < copy.Count ? copy[index] : null;

        _createdCube = CopyOf(_createdCube);
        _createdSphere = CopyOf(_createdSphere);
        _createdPlane = CopyOf(_createdPlane);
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
    /// cosa: en el centro, exactamente el color de una cara del cubo; en los ejes, una línea de su color; bajo el
    /// cubo, nada de eje; en una esquina y en una celda vacía, el color de fondo; y los objetos creados, en su sitio.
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
        bool createdAreCorrect = CheckCreatedObjects(width, height);
        bool highlightIsCorrect = CheckHighlight(width, height);
        bool pickingIsCorrect = CheckPicking(width, height);

        _sceneIsCorrect = face >= 0 && cornerIsBackground && cellIsBackground && axisX && axisZ && !hiddenAxisVisible &&
            aspectIsCorrect && createdAreCorrect && highlightIsCorrect && pickingIsCorrect;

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

        return _reloadIsCorrect && _sceneIsCorrect && interfaceIsCorrect && panelsAreDocked && selectionIsShown && panelShowsScene && gizmoIsShown;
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
            (GizmoAxis.Y, Primitives.CubeFaceColors[CubeFacePlusY]),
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
    /// Cada objeto creado debe verse donde dicen su transformación y la cámara. El cubo está girado 90 grados sobre Y:
    /// hacia +Z, donde sin girar estaría su cara azul, debe mirar su cara -X naranja.
    /// </summary>
    private bool CheckCreatedObjects(int width, int height)
    {
        // Fuera del centro de cada cara: por el centro pasan las asas del manipulador, y aquí se compara lo que se ve debajo.
        Vector3 cubeTopPoint = CreatedCubePosition + new Vector3(0.3f, CreatedCubeScale.Y / 2f, -0.3f);
        bool cubeTop = CheckPoint("cubo creado, arriba", cubeTopPoint, Primitives.CubeFaceColors[CubeFacePlusY], width, height);

        Vector3 cubeSidePoint = CreatedCubePosition + new Vector3(0.4f, -0.7f, CreatedCubeScale.Z / 2f);
        bool cubeSide = CheckPoint("cubo creado, de frente", cubeSidePoint, Primitives.CubeFaceColors[CubeFaceMinusX], width, height);

        bool plane = CheckPoint("plano creado", CreatedPlanePosition, Primitives.PlaneColor, width, height);

        // El punto de la esfera más cercano a la cámara: su color sale de su dirección desde el centro.
        Vector3 direction = Vector3.Normalize(_camera.Position - CreatedSpherePosition);
        Vector3 spherePoint = CreatedSpherePosition + (direction * 0.5f);
        Vector2 spherePixel = _camera.WorldToPixel(spherePoint, width, height);
        Vector3 sphereColor = _renderer.ReadPixel((int)spherePixel.X, (int)spherePixel.Y);
        Vector3 sphereDifference = Vector3.Abs(sphereColor - ((direction + Vector3.One) / 2f));
        bool sphere = sphereDifference.X <= SphereColorTolerance && sphereDifference.Y <= SphereColorTolerance && sphereDifference.Z <= SphereColorTolerance;
        _sceneSamples.Add(((int)spherePixel.X, (int)spherePixel.Y, sphereColor));
        Log.Info($"Prueba de humo, esfera creada: {Describe(sphereColor)} -> {(sphere ? "correcta" : "NO es su color")}.");

        return cubeTop && cubeSide && plane && sphere;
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
        Vector3 toCamera = Vector3.Normalize(_camera.Position - CreatedSpherePosition);
        bool cube = PickAt(new Vector2(width / 2f, height / 2f), width, height) == _editor.Scene.Objects[0];
        bool createdCube = PickAt(_camera.WorldToPixel(CreatedCubePosition + new Vector3(0.4f, -0.7f, 0.5f), width, height), width, height) == _createdCube;
        bool sphere = PickAt(_camera.WorldToPixel(CreatedSpherePosition + (toCamera * 0.5f), width, height), width, height) == _createdSphere;
        bool plane = PickAt(_camera.WorldToPixel(CreatedPlanePosition, width, height), width, height) == _createdPlane;
        bool nothing = PickAt(new Vector2(width - 5, height - 5), width, height) is null;

        bool isCorrect = cube && createdCube && sphere && plane && nothing;
        Log.Info($"Prueba de humo, clic en la escena: {(isCorrect ? "cada punto elige su objeto" : "NO elige el objeto que se ve")} " +
                 $"(cubo {cube}, cubo creado {createdCube}, esfera {sphere}, plano {plane}, nada {nothing}).");

        return isCorrect;
    }

    private GameObject? PickAt(Vector2 pixel, int width, int height) =>
        ScenePicker.Pick(_editor.Scene, _camera.PixelToRay(pixel, width, height));

    private bool CheckPoint(string name, Vector3 point, Vector3 expected, int width, int height)
    {
        Vector2 pixel = _camera.WorldToPixel(point, width, height);
        Vector3 color = _renderer.ReadPixel((int)pixel.X, (int)pixel.Y);
        _sceneSamples.Add(((int)pixel.X, (int)pixel.Y, color));

        bool isCorrect = Renderer.ColorsMatch(color, expected);
        Log.Info($"Prueba de humo, {name}: {Describe(color)} -> {(isCorrect ? "correcto" : $"NO es {Describe(expected)}")}.");
        return isCorrect;
    }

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
