using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Geometry;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

// Las mallas de modelos en el archivo de escena (formato versión 4). Solo texto: los modelos los da un cargador en memoria.
public class SceneSerializerModelTests
{
    private const string SceneDirectory = @"C:\proyecto\escenas";
    private const string RobotPath = @"C:\proyecto\escenas\modelos\robot.glb";

    private static ModelData Robot() => new(
        [new ModelMesh("Cuerpo", [Primitives.CreateCube(), Primitives.CreateSphere()])],
        [new ModelNode("Cuerpo", Vector3.UnitY, Quaternion.Identity, Vector3.One, 0, [])],
        [0],
        []);

    private static (GameScene Scene, ModelData Model) SceneWithRobot()
    {
        var editor = new SceneEditor();
        ModelData model = Robot();
        editor.ImportModel(model, RobotPath, Vector3.Zero);
        return (editor.Scene, model);
    }

    private static ModelLoader Only(string path, ModelData model) =>
        requested => string.Equals(requested, path, StringComparison.OrdinalIgnoreCase)
            ? ModelLoadResult.Loaded(model)
            : ModelLoadResult.Failed($"No se pudo leer el modelo '{requested}': el archivo no existe.");

    private static string SceneText(string meshJson) => $$"""
        { "format": "gvx-scene", "version": 4, "objects": [
          { "id": 1, "name": "Pieza", "parent": null, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1],
            "components": [{ "type": "MeshRenderer", {{meshJson}} }] } ] }
        """;

    [Fact]
    public void AModelMesh_IsWrittenWithItsModelRelativeToTheScene()
    {
        (GameScene scene, _) = SceneWithRobot();

        string text = SceneSerializer.Serialize(scene, SceneDirectory);

        Assert.Contains("\"version\": 6", text, StringComparison.Ordinal);
        Assert.Contains("\"model\": \"modelos/robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0", text, StringComparison.Ordinal);
        Assert.Contains("\"model\": \"modelos/robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"mesh\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AModelScene_RoundTrips_WithTheSameMeshes()
    {
        (GameScene scene, ModelData model) = SceneWithRobot();
        string text = SceneSerializer.Serialize(scene, SceneDirectory);

        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory, Only(RobotPath, model));

        Assert.Empty(result.Warnings);
        Assert.Equal(scene.Objects.Select(o => o.Name), result.Scene.Objects.Select(o => o.Name));
        MeshRenderer[] renderers = [.. result.Scene.Objects.Select(o => o.GetComponent<MeshRenderer>()).OfType<MeshRenderer>()];
        Assert.Equal(2, renderers.Length);
        Assert.Same(model.Meshes[0].Primitives[0], renderers[0].Mesh);
        Assert.Same(model.Meshes[0].Primitives[1], renderers[1].Mesh);
        Assert.Equal(new ModelMeshReference(RobotPath, 0, 1), renderers[1].Source);
    }

    [Fact]
    public void AMovedFolder_LooksForTheModelNextToTheScene()
    {
        (GameScene scene, ModelData model) = SceneWithRobot();
        string text = SceneSerializer.Serialize(scene, SceneDirectory);
        var asked = new List<string>();

        SceneSerializer.Deserialize(text, @"E:\copia", path =>
        {
            asked.Add(path);
            return ModelLoadResult.Loaded(model);
        });

        Assert.All(asked, path => Assert.Equal(@"E:\copia\modelos\robot.glb", path));
    }

    [Fact]
    public void AMissingModel_OpensWithPlaceholders_KeepsItsReference_AndWarnsOnce()
    {
        (GameScene scene, _) = SceneWithRobot();
        string text = SceneSerializer.Serialize(scene, SceneDirectory);

        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory, _ => ModelLoadResult.Failed("No se pudo leer el modelo 'robot.glb': el archivo no existe."));

        string warning = Assert.Single(result.Warnings);
        Assert.Contains("el archivo no existe", warning, StringComparison.Ordinal);
        MeshRenderer[] renderers = [.. result.Scene.Objects.Select(o => o.GetComponent<MeshRenderer>()).OfType<MeshRenderer>()];
        Assert.All(renderers, r => Assert.True(ModelPlaceholder.Is(r.Mesh)));
        Assert.Equal([0, 1], renderers.Select(r => r.Source!.Primitive));

        // Guardarla otra vez no pierde lo que había.
        Assert.Equal(text, SceneSerializer.Serialize(result.Scene, SceneDirectory));
    }

    [Fact]
    public void APartTheModelNoLongerHas_IsAPlaceholder_WithAWarning()
    {
        ModelData smaller = new([new ModelMesh("Cuerpo", [Primitives.CreateCube()])], [new ModelNode("Cuerpo", Vector3.Zero, Quaternion.Identity, Vector3.One, 0, [])], [0], []);
        string text = SceneText("\"model\": \"modelos/robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 5");

        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory, Only(RobotPath, smaller));

        Assert.True(ModelPlaceholder.Is(Assert.Single(result.Scene.Objects).GetComponent<MeshRenderer>()!.Mesh));
        Assert.Contains("ya no tiene la parte 5 de su malla 0", Assert.Single(result.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void ASceneWithModels_NeedsAWayToReadThem()
    {
        string text = SceneText("\"model\": \"modelos/robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0");

        SceneFileException exception = Assert.Throws<SceneFileException>(() => SceneSerializer.Deserialize(text, SceneDirectory));

        Assert.Contains("aquí no se pueden leer modelos", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"mesh\": \"cube\", \"model\": \"a.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0", "y solo uno de los dos")]
    [InlineData("\"color\": [1, 1, 1]", "necesita \"mesh\" (una forma básica) o \"model\" (un modelo)")]
    [InlineData("\"mesh\": \"cube\", \"modelMesh\": 0", "solo tienen sentido con \"model\"")]
    [InlineData("\"model\": \"a.glb\", \"modelPrimitive\": 0", "falta la propiedad \"modelMesh\"")]
    [InlineData("\"model\": \"a.glb\", \"modelMesh\": 0", "falta la propiedad \"modelPrimitive\"")]
    [InlineData("\"model\": \"a.glb\", \"modelMesh\": -1, \"modelPrimitive\": 0", "no puede ser negativa")]
    [InlineData("\"model\": \"a.glb\", \"modelMesh\": 0.5, \"modelPrimitive\": 0", "debe ser un número entero")]
    [InlineData("\"model\": \"\\\\\\\\servidor\\\\robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0", "otro equipo de la red")]
    [InlineData("\"model\": \"/robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0", "el modelo \"/robot.glb\" tiene una ruta a medias")]
    [InlineData("\"model\": \"\", \"modelMesh\": 0, \"modelPrimitive\": 0", "la ruta del modelo está vacía")]
    [InlineData("\"model\": \"modelos/CON.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0", "reserva para un dispositivo")]
    public void AnInvalidModelReference_IsRejected(string meshJson, string expectedFragment)
    {
        SceneFileException exception = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(SceneText(meshJson), SceneDirectory, Only(RobotPath, Robot())));

        Assert.Contains(expectedFragment, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AModelPathWithoutSceneFolder_MustBeComplete()
    {
        string text = SceneText("\"model\": \"robot.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0");

        SceneFileException exception = Assert.Throws<SceneFileException>(() => SceneSerializer.Deserialize(text, null, Only(RobotPath, Robot())));

        Assert.Contains("el modelo \"robot.glb\" tiene una ruta relativa", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AMeshThatIsNeitherBuiltinNorFromAModel_CannotBeSaved()
    {
        var scene = new GameScene();
        scene.CreateObject("Suelta").AddComponent(new MeshRenderer(Primitives.CreatePlane()));

        SceneFileException exception = Assert.Throws<SceneFileException>(() => SceneSerializer.Serialize(scene));

        Assert.Contains("no es una forma básica ni sale de un modelo", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABuiltinMesh_IsStillWrittenByItsKey()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);

        Assert.Contains("\"mesh\": \"sphere\"", SceneSerializer.Serialize(editor.Scene), StringComparison.Ordinal);
    }
}
