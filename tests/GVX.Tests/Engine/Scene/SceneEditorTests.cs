using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class SceneEditorTests
{
    [Theory]
    [InlineData(PrimitiveShape.Cube, "Cubo", 12)]
    [InlineData(PrimitiveShape.Plane, "Plano", 2)]
    [InlineData(PrimitiveShape.Sphere, "Esfera", 960)]
    public void CreatePrimitive_MakesAVisibleObjectAndSelectsIt(PrimitiveShape shape, string name, int triangles)
    {
        var editor = new SceneEditor();

        GameObject created = editor.CreatePrimitive(shape, Vector3.Zero);

        Assert.Equal(name, created.Name);
        Assert.Equal(triangles, created.GetComponent<MeshRenderer>()?.Mesh.TriangleCount);
        Assert.Same(created, editor.Selected);
        Assert.Same(created, Assert.Single(editor.Scene.Objects));
    }

    [Fact]
    public void CreatePrimitive_RejectsAnUnknownShape()
    {
        var editor = new SceneEditor();

        Assert.Throws<ArgumentOutOfRangeException>(() => editor.CreatePrimitive((PrimitiveShape)99, Vector3.Zero));
        Assert.Empty(editor.Scene.Objects);
    }

    [Fact]
    public void CreatePrimitive_NeverPutsAnObjectInsideAnother()
    {
        var editor = new SceneEditor();
        var near = new Vector3(0f, 0.5f, 0f);

        Vector3 first = editor.CreatePrimitive(PrimitiveShape.Cube, near).Transform.Position;
        Vector3 second = editor.CreatePrimitive(PrimitiveShape.Cube, near).Transform.Position;
        Vector3 third = editor.CreatePrimitive(PrimitiveShape.Sphere, near).Transform.Position;

        Assert.Equal(near, first);
        Assert.True(Vector3.Distance(first, second) >= 1f);
        Assert.True(Vector3.Distance(first, third) >= 1f);
        Assert.True(Vector3.Distance(second, third) >= 1f);
    }

    [Fact]
    public void CreatePrimitive_NumbersTheNames()
    {
        var editor = new SceneEditor();

        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        Assert.Equal("Cubo 2", editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero).Name);
    }

    [Fact]
    public void ObjectsOfTheSameShape_ShareTheMesh()
    {
        var first = new SceneEditor().CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);
        var second = new SceneEditor().CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);

        Assert.Same(first.GetComponent<MeshRenderer>()?.Mesh, second.GetComponent<MeshRenderer>()?.Mesh);
    }

    [Fact]
    public void Select_RejectsAnObjectFromAnotherScene()
    {
        var editor = new SceneEditor();
        GameObject foreign = new SceneEditor().CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        Assert.Throws<ArgumentException>(() => editor.Select(foreign));
        Assert.Null(editor.Selected);
    }

    [Fact]
    public void Select_Null_ClearsTheSelection()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        editor.Select(null);

        Assert.Null(editor.Selected);
    }

    [Fact]
    public void DeleteSelected_RemovesItAndClearsTheSelection()
    {
        var editor = new SceneEditor();
        GameObject keep = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject remove = editor.CreatePrimitive(PrimitiveShape.Plane, Vector3.Zero);

        Assert.Same(remove, editor.DeleteSelected());

        Assert.Same(keep, Assert.Single(editor.Scene.Objects));
        Assert.Null(editor.Selected);
    }

    [Fact]
    public void DeleteSelected_WithNothingSelected_DoesNothing()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.Select(null);

        Assert.Null(editor.DeleteSelected());
        Assert.Single(editor.Scene.Objects);
    }

    [Fact]
    public void Selected_ForgetsAnObjectRemovedFromTheScene()
    {
        var editor = new SceneEditor();
        GameObject gameObject = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        editor.Scene.Remove(gameObject);

        Assert.Null(editor.Selected);
    }
}
