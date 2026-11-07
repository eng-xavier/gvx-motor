using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class SceneEditorReplaceTests
{
    [Fact]
    public void ReplaceScene_EditsTheNewOne_WithNothingSelectedNorToUndo()
    {
        var editor = new SceneEditor();
        GameObject old = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        var loaded = new GameScene();
        GameObject inLoaded = loaded.CreateObject("Cargado");

        editor.ReplaceScene(loaded);

        Assert.Same(loaded, editor.Scene);
        Assert.Null(editor.Selected);
        Assert.False(editor.History.CanUndo);
        Assert.False(editor.History.CanRedo);
        Assert.False(editor.History.HasUnsavedChanges);
        Assert.Same(inLoaded, Assert.Single(editor.Scene.Objects));
        Assert.DoesNotContain(old, editor.Scene.Objects);
    }

    [Fact]
    public void AfterReplaceScene_NewObjectsGoToTheNewScene()
    {
        var editor = new SceneEditor();
        GameScene first = editor.Scene;
        var second = new GameScene();
        editor.ReplaceScene(second);

        GameObject created = editor.CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);

        Assert.Same(second, created.Scene);
        Assert.Empty(first.Objects);
        Assert.True(editor.History.HasUnsavedChanges);
    }

    [Fact]
    public void AfterReplaceScene_UndoDoesNotTouchTheOldScene()
    {
        var editor = new SceneEditor();
        GameScene first = editor.Scene;
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.ReplaceScene(new GameScene());

        Assert.False(editor.History.Undo());
        Assert.Single(first.Objects);
    }

    [Fact]
    public void ReplaceScene_RequiresAScene()
    {
        Assert.Throws<ArgumentNullException>(() => new SceneEditor().ReplaceScene(null!));
    }
}
