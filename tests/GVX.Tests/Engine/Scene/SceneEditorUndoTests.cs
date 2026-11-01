using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class SceneEditorUndoTests
{
    [Fact]
    public void UndoCreate_RemovesItAndGoesBackToThePreviousSelection()
    {
        var editor = new SceneEditor();
        GameObject first = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject second = editor.CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);

        editor.History.Undo();

        Assert.Same(first, Assert.Single(editor.Scene.Objects));
        Assert.Null(second.Scene);
        Assert.Same(first, editor.Selected);
    }

    [Fact]
    public void RedoCreate_BringsBackTheSameObject()
    {
        var editor = new SceneEditor();
        GameObject created = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        int id = created.Id;
        editor.History.Undo();

        editor.History.Redo();

        Assert.Same(created, Assert.Single(editor.Scene.Objects));
        Assert.Same(created, Assert.Single(editor.Scene.Roots));
        Assert.Equal(id, created.Id);
        Assert.Same(created, editor.Selected);
    }

    [Fact]
    public void UndoCreateEmpty_RemovesIt()
    {
        var editor = new SceneEditor();
        editor.CreateEmpty(Vector3.Zero);

        editor.History.Undo();

        Assert.Empty(editor.Scene.Objects);
    }

    [Fact]
    public void UndoDelete_BringsItBackSelected()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.DeleteSelected();

        editor.History.Undo();

        Assert.Same(cube, Assert.Single(editor.Scene.Objects));
        Assert.Same(cube, editor.Selected);
    }

    [Fact]
    public void DeleteWithNothingSelected_LeavesNothingToUndo()
    {
        var editor = new SceneEditor();

        editor.DeleteSelected();

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void UndoDelete_RestoresTheWholeBranchInPlace()
    {
        var editor = new SceneEditor();
        GameObject first = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject parent = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject child = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject last = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.SetParent(child, parent);
        editor.Select(parent);
        editor.DeleteSelected();

        Assert.Equal(new[] { first, last }, editor.Scene.Objects);

        editor.History.Undo();

        // Vuelve a su lugar entre las raíces y entre todos los objetos, no al final.
        Assert.Equal(new[] { first, parent, last }, editor.Scene.Roots);
        Assert.Equal(new[] { first, parent, child, last }, editor.Scene.Objects);
        Assert.Same(child, Assert.Single(parent.Children));
        Assert.Same(editor.Scene, child.Scene);
    }

    [Fact]
    public void UndoDelete_OfAChild_PutsItBackBetweenItsSiblings()
    {
        var editor = new SceneEditor();
        GameObject parent = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject a = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject b = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject c = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.SetParent(a, parent);
        editor.SetParent(b, parent);
        editor.SetParent(c, parent);
        editor.Select(b);
        editor.DeleteSelected();

        editor.History.Undo();

        Assert.Equal(new[] { a, b, c }, parent.Children);
        Assert.Same(parent, b.Parent);
    }

    [Fact]
    public void Rename_CanBeUndoneAndRedone()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        editor.Rename(cube, "Silla");
        editor.History.Undo();
        Assert.Equal("Cubo", cube.Name);

        editor.History.Redo();
        Assert.Equal("Silla", cube.Name);
    }

    [Fact]
    public void Rename_ToTheSameName_LeavesNothingToUndo()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();

        editor.Rename(cube, "Cubo");

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void Rename_ToABlankName_IsRejectedAndNotRecorded()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();

        Assert.Throws<ArgumentException>(() => editor.Rename(cube, "  "));

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void TransformChange_CanBeUndoneAndRedoneWithTheExactValues()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        TransformState before = cube.Transform.Capture();

        cube.Transform.Position = new Vector3(1f, 2f, 3f);
        cube.Transform.RotationDegrees = new Vector3(0f, 200f, 0f);
        cube.Transform.Scale = new Vector3(2f);
        editor.RecordTransformChange(cube, before);

        editor.History.Undo();
        Assert.Equal(before, cube.Transform.Capture());

        editor.History.Redo();
        Assert.Equal(new Vector3(1f, 2f, 3f), cube.Transform.Position);
        Assert.Equal(new Vector3(2f), cube.Transform.Scale);

        // Un 200 sigue siendo un 200: no se convierte en -160 al ir y volver.
        Assert.Equal(new Vector3(0f, 200f, 0f), cube.Transform.RotationDegrees);
    }

    [Fact]
    public void TransformChange_WithoutChanges_LeavesNothingToUndo()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();

        editor.RecordTransformChange(cube, cube.Transform.Capture());

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void SetParent_CanBeUndoneAndRedone()
    {
        var editor = new SceneEditor();
        GameObject parent = editor.CreatePrimitive(PrimitiveShape.Cube, new Vector3(5f, 0f, 0f));
        GameObject child = editor.CreatePrimitive(PrimitiveShape.Cube, new Vector3(1f, 2f, 3f));

        editor.SetParent(child, parent);
        TestMath.AssertClose(new Vector3(-4f, 2f, 3f), child.Transform.Position);

        editor.History.Undo();
        Assert.Null(child.Parent);
        Assert.Empty(parent.Children);
        Assert.Equal(new[] { parent, child }, editor.Scene.Roots);
        Assert.Equal(new Vector3(1f, 2f, 3f), child.Transform.Position);

        editor.History.Redo();
        Assert.Same(parent, child.Parent);
        TestMath.AssertClose(new Vector3(-4f, 2f, 3f), child.Transform.Position);
    }

    [Fact]
    public void UndoSetParent_ReturnsItToItsPlaceAmongTheRoots()
    {
        var editor = new SceneEditor();
        GameObject first = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject moved = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject last = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        editor.SetParent(moved, last);
        editor.History.Undo();

        Assert.Equal(new[] { first, moved, last }, editor.Scene.Roots);
    }

    [Fact]
    public void SetParent_ToTheSameParent_LeavesNothingToUndo()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();

        editor.SetParent(cube, null);

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void SetParent_WithACycle_IsRejectedAndNotRecorded()
    {
        var editor = new SceneEditor();
        GameObject parent = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject child = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.SetParent(child, parent);
        editor.History.Clear();

        Assert.Throws<InvalidOperationException>(() => editor.SetParent(parent, child));

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void Undo_SelectsTheObjectItChanged()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.Rename(cube, "Silla");
        editor.Select(null);

        editor.History.Undo();

        Assert.Same(cube, editor.Selected);
    }

    [Fact]
    public void Select_DoesNotCountAsAChange()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();

        editor.Select(null);
        editor.Select(cube);

        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void ALongSession_UndoneAndRedone_EndsTheSameWay()
    {
        var editor = new SceneEditor();
        GameObject a = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject b = editor.CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);
        GameObject c = editor.CreateEmpty(new Vector3(1f, 2f, 3f));
        editor.SetParent(b, c);
        editor.Rename(a, "Mesa");
        TransformState before = c.Transform.Capture();
        c.Transform.Position = new Vector3(4f, 5f, 6f);
        editor.RecordTransformChange(c, before);
        editor.Select(a);
        editor.DeleteSelected();
        string final = Describe(editor);

        int steps = 0;
        while (editor.History.Undo())
        {
            steps++;
        }

        Assert.Empty(editor.Scene.Objects);
        Assert.Equal(7, steps);

        while (editor.History.Redo())
        {
        }

        Assert.Equal(final, Describe(editor));
    }

    // Toda la escena en un texto: nombres, orden, padres y posiciones en el mundo.
    private static string Describe(SceneEditor editor)
    {
        static string Node(GameObject o) =>
            $"{o.Id}:{o.Name}@{o.WorldPosition}[{string.Join(",", o.Children.Select(Node))}]";

        return string.Join(";", editor.Scene.Roots.Select(Node)) + $"|{editor.Scene.Objects.Count}|{editor.Selected?.Name}";
    }
}
