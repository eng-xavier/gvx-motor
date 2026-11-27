using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class MaterialTextureTests
{
    private const string Brick = @"C:\texturas\ladrillo.png";
    private const string Wood = @"C:\texturas\madera.png";

    [Fact]
    public void ANewMaterial_HasNoTexture()
    {
        Assert.Null(new Material().TexturePath);
        Assert.Null(new Material().Capture().TexturePath);
    }

    [Fact]
    public void TheTexture_CanBeSetAndRemoved()
    {
        var material = new Material { TexturePath = Brick };
        Assert.Equal(Brick, material.TexturePath);

        material.TexturePath = null;
        Assert.Null(material.TexturePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ladrillo.png")]
    [InlineData(@"\\servidor\ladrillo.png")]
    [InlineData(@"C:\texturas\COM1.png")]
    [InlineData(@"C:\texturas\")]
    public void AnInvalidPath_IsRejected_AndTheTextureStaysAsItWas(string path)
    {
        var material = new Material { TexturePath = Brick };

        ArgumentException exception = Assert.Throws<ArgumentException>(() => material.TexturePath = path);

        Assert.Contains("No se puede usar esa textura", exception.Message, StringComparison.Ordinal);
        Assert.Equal(Brick, material.TexturePath);
    }

    [Fact]
    public void Capture_AndRestore_IncludeTheTexture()
    {
        var material = new Material { Color = new Vector3(0.5f, 0.6f, 0.7f), Glossiness = 0.8f, TexturePath = Brick };
        MaterialState state = material.Capture();

        var other = new Material();
        other.Restore(state);

        Assert.Equal(new MaterialState(new Vector3(0.5f, 0.6f, 0.7f), 0.8f, Brick), state);
        Assert.Equal(state, other.Capture());
    }

    [Fact]
    public void Restore_WithAnInvalidTexture_LeavesTheWholeMaterialAsItWas()
    {
        var material = new Material { Color = new Vector3(0.1f, 0.2f, 0.3f), Glossiness = 0.4f, TexturePath = Wood };
        MaterialState before = material.Capture();

        Assert.Throws<ArgumentException>(() => material.Restore(new MaterialState(Vector3.One, 1f, "madera.png")));

        Assert.Equal(before, material.Capture());
    }

    [Fact]
    public void AStateWithoutTexture_IsTheSameAsOneWithANullTexture()
    {
        // Así las escenas de antes de las texturas (versión 2) se leen con el mismo estado que tenían.
        Assert.Equal(new MaterialState(Vector3.One, 0.25f), new MaterialState(Vector3.One, 0.25f, null));
        Assert.NotEqual(new MaterialState(Vector3.One, 0.25f), new MaterialState(Vector3.One, 0.25f, Brick));
    }
}

public class SceneEditorTextureTests
{
    private const string Brick = @"C:\texturas\ladrillo.png";
    private const string Wood = @"C:\texturas\madera.png";

    private static (SceneEditor Editor, GameObject Cube) EditorWithACube()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();
        return (editor, cube);
    }

    private static string? TextureOf(GameObject gameObject) => gameObject.GetComponent<MeshRenderer>()!.Material.TexturePath;

    [Fact]
    public void SetTexture_PutsTheTexture_AndCanBeUndoneAndRedone()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();

        editor.SetTexture(cube, Brick);
        Assert.Equal(Brick, TextureOf(cube));
        Assert.Equal("cambiar el material", editor.History.UndoDescription);

        editor.History.Undo();
        Assert.Null(TextureOf(cube));

        editor.History.Redo();
        Assert.Equal(Brick, TextureOf(cube));
    }

    [Fact]
    public void ChangingAndRemovingTheTexture_AreSeparateSteps()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();
        editor.SetTexture(cube, Brick);
        editor.SetTexture(cube, Wood);
        editor.SetTexture(cube, null);

        editor.History.Undo();
        Assert.Equal(Wood, TextureOf(cube));
        editor.History.Undo();
        Assert.Equal(Brick, TextureOf(cube));
        editor.History.Undo();
        Assert.Null(TextureOf(cube));
        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void SettingTheSameTexture_AddsNothingToUndo()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();
        editor.SetTexture(cube, Brick);

        editor.SetTexture(cube, Brick);
        editor.History.Undo();

        Assert.Null(TextureOf(cube));
        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void UndoingTheTexture_SelectsTheObject()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();
        editor.SetTexture(cube, Brick);
        editor.Select(null);

        editor.History.Undo();

        Assert.Same(cube, editor.Selected);
    }

    [Fact]
    public void SetTexture_KeepsTheColorAndTheGlossiness()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();
        Material material = cube.GetComponent<MeshRenderer>()!.Material;
        material.Color = new Vector3(0.2f, 0.4f, 0.6f);
        material.Glossiness = 0.9f;

        editor.SetTexture(cube, Brick);
        editor.History.Undo();

        Assert.Equal(new MaterialState(new Vector3(0.2f, 0.4f, 0.6f), 0.9f, null), material.Capture());
    }

    [Fact]
    public void AnInvalidPath_ChangesNothing()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();
        editor.SetTexture(cube, Brick);

        Assert.Throws<ArgumentException>(() => editor.SetTexture(cube, "ladrillo.png"));

        Assert.Equal(Brick, TextureOf(cube));
        editor.History.Undo();
        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void AnObjectWithoutMesh_CannotHaveATexture()
    {
        var editor = new SceneEditor();
        GameObject empty = editor.CreateEmpty(Vector3.Zero);

        Assert.Throws<ArgumentException>(() => editor.SetTexture(empty, Brick));
    }

    [Fact]
    public void SettingATexture_IsAnUnsavedChange()
    {
        (SceneEditor editor, GameObject cube) = EditorWithACube();
        editor.History.MarkSaved();

        editor.SetTexture(cube, Brick);
        Assert.True(editor.History.HasUnsavedChanges);

        editor.History.Undo();
        Assert.False(editor.History.HasUnsavedChanges);
    }
}
