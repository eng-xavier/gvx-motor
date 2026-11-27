using System.Numerics;
using System.Text;
using GVX.Engine.Geometry;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class ModelDataTests
{
    private static ModelNode Node(string name, int? mesh = null, params int[] children) =>
        new(name, Vector3.Zero, Quaternion.Identity, Vector3.One, mesh, children);

    [Fact]
    public void AValidTree_IsAccepted_AndCountsItsTriangles()
    {
        var mesh = new ModelMesh("Malla", [Primitives.CreateCube(), null, Primitives.CreatePlane()]);

        var model = new ModelData([mesh], [Node("A", 0, 1), Node("B"), Node("C", 0)], [0, 2], ["aviso"]);

        Assert.Equal(14, model.TriangleCount);
        Assert.Equal(["aviso"], model.Warnings);
    }

    [Theory]
    [InlineData(new[] { 5 }, "no existe")]
    [InlineData(new[] { 0 }, "es él mismo")]
    public void AnInvalidChild_IsRejected(int[] children, string fragment)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ModelData([], [Node("A", null, children)], [0], []));

        Assert.Contains(fragment, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANodeWithTwoParents_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new ModelData([], [Node("A", null, 2), Node("B", null, 2), Node("C")], [0, 1], []));
    }

    [Fact]
    public void ARootWithAParent_OrARepeatedRoot_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new ModelData([], [Node("A", null, 1), Node("B")], [0, 1], []));
        Assert.Throws<ArgumentException>(() => new ModelData([], [Node("A")], [0, 0], []));
    }

    [Fact]
    public void AMeshThatDoesNotExist_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new ModelData([], [Node("A", 0)], [0], []));
    }

    [Fact]
    public void TheModel_KeepsItsOwnCopyOfTheLists()
    {
        var nodes = new List<ModelNode> { Node("A") };
        var model = new ModelData([], nodes, [0], []);

        nodes.Add(Node("B"));

        Assert.Single(model.Nodes);
    }
}

public class ObjectNamesTests
{
    [Theory]
    [InlineData("Cubo", "Cubo")]
    [InlineData("  Cubo  ", "Cubo")]
    [InlineData("Cubo\trojo", "Cubo rojo")]
    [InlineData("\n\t", "Reserva")]
    [InlineData("", "Reserva")]
    [InlineData(null, "Reserva")]
    public void Fit_CleansTheName(string? name, string expected)
    {
        Assert.Equal(expected, ObjectNames.Fit(name, "Reserva"));
    }

    [Fact]
    public void Fit_CutsAtTheMaximumWithoutSplittingCharacters()
    {
        string emojis = string.Concat(Enumerable.Repeat("\U0001F600", 40)); // 4 bytes cada uno

        string fitted = ObjectNames.Fit(emojis, "Reserva");

        Assert.Equal(31 * 2, fitted.Length);
        Assert.True(Encoding.UTF8.GetByteCount(fitted) <= ObjectNames.MaxBytes);
    }

    [Fact]
    public void Fit_ReplacesHalfCharacters()
    {
        Assert.Equal("a\uFFFDb", ObjectNames.Fit("a\uD800b", "Reserva"));
    }
}

public class ModelPathsTests
{
    [Fact]
    public void AModelPath_FollowsTheSameRulesAsATexture_WithItsOwnWords()
    {
        Assert.Null(ModelPaths.DescribeProblem(@"C:\modelos\robot.glb"));
        Assert.Equal("la ruta del modelo está vacía", ModelPaths.DescribeProblem(""));
        Assert.Contains("el modelo tiene que estar en un disco de este equipo", ModelPaths.DescribeProblem(@"\\servidor\robot.glb"), StringComparison.Ordinal);
        Assert.Contains(@"como C:\carpeta\modelo.glb", ModelPaths.DescribeProblem("robot.glb"), StringComparison.Ordinal);
    }

    [Fact]
    public void AReference_ChecksItsPathAndIndices()
    {
        var reference = new ModelMeshReference(@"C:\modelos\robot.glb", 2, 1);

        Assert.Equal((@"C:\modelos\robot.glb", 2, 1), (reference.ModelPath, reference.Mesh, reference.Primitive));
        Assert.Equal(reference, new ModelMeshReference(@"C:\modelos\robot.glb", 2, 1));
        Assert.Throws<ArgumentException>(() => new ModelMeshReference("robot.glb", 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMeshReference(@"C:\robot.glb", -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelMeshReference(@"C:\robot.glb", 0, -1));
    }

    [Fact]
    public void ThePlaceholder_IsACubeThatIsNotTheBuiltinOne()
    {
        Assert.True(ModelPlaceholder.Is(ModelPlaceholder.Mesh));
        Assert.False(ModelPlaceholder.Is(BuiltinMeshes.Cube));
        Assert.False(BuiltinMeshes.TryGetKey(ModelPlaceholder.Mesh, out _));
        Assert.Equal(12, ModelPlaceholder.Mesh.TriangleCount);
    }
}

public class SceneEditorImportTests
{
    private const string RobotPath = @"C:\modelos\Robot.glb";

    private static ModelNode Node(string name, Vector3 position, int? mesh = null, params int[] children) =>
        new(name, position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f), new Vector3(1f, 2f, 1f), mesh, children);

    /// <summary>Dos raíces: "Cuerpo" (con la malla 0 de una parte y un hijo "Brazo" con la malla 1, de dos partes) y "Luz".</summary>
    private static ModelData Robot()
    {
        var single = new ModelMesh("Cuerpo", [Primitives.CreateCube()]);
        var several = new ModelMesh("Brazo", [Primitives.CreatePlane(), null, Primitives.CreateSphere()]);
        return new ModelData(
            [single, several],
            [Node("Cuerpo", new Vector3(0f, 1f, 0f), 0, 1), Node("Brazo", new Vector3(1f, 0f, 0f), 1), Node("Luz", Vector3.Zero)],
            [0, 2],
            []);
    }

    [Fact]
    public void ImportModel_CreatesTheHierarchyUnderAnObjectNamedAfterTheFile_AndSelectsIt()
    {
        var editor = new SceneEditor();

        GameObject root = editor.ImportModel(Robot(), RobotPath, new Vector3(5f, 0f, 0f));

        Assert.Equal("Robot", root.Name);
        Assert.Null(root.Parent);
        Assert.Equal(new Vector3(5f, 0f, 0f), root.Transform.Position);
        Assert.Same(root, editor.Selected);
        Assert.Equal(["Cuerpo", "Luz"], root.Children.Select(c => c.Name));

        GameObject body = root.Children[0];
        Assert.Equal(new Vector3(0f, 1f, 0f), body.Transform.Position);
        Assert.Equal(new Vector3(1f, 2f, 1f), body.Transform.Scale);
        Assert.Equal(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f), body.Transform.Rotation);
        Assert.Equal(EulerAngles.FromQuaternion(body.Transform.Rotation), body.Transform.RotationDegrees);
    }

    [Fact]
    public void AMeshWithOnePart_GoesOnTheNode_AndOneWithSeveral_GetsAChildPerPart()
    {
        var editor = new SceneEditor();
        ModelData model = Robot();

        GameObject root = editor.ImportModel(model, RobotPath, Vector3.Zero);
        GameObject body = root.Children[0];
        GameObject arm = Assert.Single(body.Children);

        MeshRenderer bodyRenderer = body.GetComponent<MeshRenderer>()!;
        Assert.Same(model.Meshes[0].Primitives[0], bodyRenderer.Mesh);
        Assert.Equal(new ModelMeshReference(RobotPath, 0, 0), bodyRenderer.Source);

        // La parte 1 se descartó al leer: no crea nada, y la 2 conserva su número.
        Assert.Null(arm.GetComponent<MeshRenderer>());
        Assert.Equal(["Brazo 1", "Brazo 3"], arm.Children.Select(c => c.Name));
        Assert.Equal(new ModelMeshReference(RobotPath, 1, 2), arm.Children[1].GetComponent<MeshRenderer>()!.Source);
        Assert.Same(model.Meshes[1].Primitives[2], arm.Children[1].GetComponent<MeshRenderer>()!.Mesh);
    }

    [Fact]
    public void ImportingTheSameModelTwice_SharesTheMeshes_AndNamesTheRootsApart()
    {
        var editor = new SceneEditor();
        ModelData model = Robot();

        GameObject first = editor.ImportModel(model, RobotPath, Vector3.Zero);
        GameObject second = editor.ImportModel(model, RobotPath, Vector3.Zero);

        Assert.Equal("Robot 2", second.Name);
        Assert.NotEqual(first.Transform.Position, second.Transform.Position);
        Assert.Same(first.Children[0].GetComponent<MeshRenderer>()!.Mesh, second.Children[0].GetComponent<MeshRenderer>()!.Mesh);
    }

    [Fact]
    public void TheChildrenOfANode_KeepTheOrderOfTheFile()
    {
        // Lo encontró un error provocado: con un solo hijo por nodo, crearlos al revés no se notaba.
        ModelNode Leaf(string name) => new(name, Vector3.Zero, Quaternion.Identity, Vector3.One, null, []);
        var model = new ModelData(
            [],
            [new ModelNode("Padre", Vector3.Zero, Quaternion.Identity, Vector3.One, null, [3, 1, 2]), Leaf("B"), Leaf("C"), Leaf("A")],
            [0],
            []);
        var editor = new SceneEditor();

        GameObject root = editor.ImportModel(model, RobotPath, Vector3.Zero);

        Assert.Equal(["A", "B", "C"], Assert.Single(root.Children).Children.Select(c => c.Name));
    }

    [Fact]
    public void ImportModel_IsUndoneAndRedoneInOneStep()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject cube = editor.Selected!;
        editor.History.Clear();

        GameObject root = editor.ImportModel(Robot(), RobotPath, Vector3.Zero);
        int withModel = editor.Scene.Objects.Count;

        // El menú Editar lo nombra: "Deshacer importar el modelo", no un "crear" que no dice qué.
        Assert.Equal("importar el modelo", editor.History.UndoDescription);
        editor.History.Undo();
        Assert.Equal("importar el modelo", editor.History.RedoDescription);
        Assert.Single(editor.Scene.Objects);
        Assert.Same(cube, editor.Selected);
        Assert.False(editor.History.CanUndo);

        editor.History.Redo();
        Assert.Equal(withModel, editor.Scene.Objects.Count);
        Assert.Same(root, editor.Selected);
        Assert.Equal(["Cuerpo", "Luz"], root.Children.Select(c => c.Name));
    }

    [Fact]
    public void ImportModel_RejectsAPathThatCannotBeSaved()
    {
        var editor = new SceneEditor();

        Assert.Throws<ArgumentException>(() => editor.ImportModel(Robot(), "Robot.glb", Vector3.Zero));
        Assert.Empty(editor.Scene.Objects);
        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void ADeepModel_IsImportedWithoutRecursion()
    {
        const int Depth = 255;
        var nodes = new List<ModelNode>();
        for (int i = 0; i < Depth; i++)
        {
            nodes.Add(new ModelNode($"N{i}", Vector3.UnitY, Quaternion.Identity, Vector3.One, null, i + 1 < Depth ? [i + 1] : []));
        }

        var editor = new SceneEditor();
        GameObject root = editor.ImportModel(new ModelData([], nodes, [0], []), RobotPath, Vector3.Zero);

        Assert.Equal(Depth + 1, editor.Scene.Objects.Count);
        Assert.Equal(Depth, root.Descendants.Count());
    }
}
