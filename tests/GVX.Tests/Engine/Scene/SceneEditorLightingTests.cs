using System.Numerics;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class SceneEditorLightingTests
{
    [Theory]
    [InlineData(LightKind.Directional, "Luz direccional")]
    [InlineData(LightKind.Point, "Luz puntual")]
    public void CreateLight_MakesALightAboveWhatIsSeen_AndSelectsIt(LightKind kind, string name)
    {
        var editor = new SceneEditor();

        GameObject created = editor.CreateLight(kind, new Vector3(1f, 0.5f, 0f));

        Assert.Equal(name, created.Name);
        Assert.Equal(kind, created.GetComponent<Light>()?.Kind);
        Assert.Null(created.GetComponent<MeshRenderer>());
        Assert.Equal(new Vector3(1f, 3f, 0f), created.Transform.Position);
        Assert.Same(created, editor.Selected);
    }

    [Fact]
    public void ANewDirectionalLight_ShinesDownOntoWhatTheStartViewSees()
    {
        // La vista inicial mira desde +X, +Y y +Z: la luz debe venir de ese lado y bajar.
        var editor = new SceneEditor();

        Vector3 direction = editor.CreateLight(LightKind.Directional, Vector3.Zero).GetComponent<Light>()!.WorldDirection;

        Assert.True(direction.Y < -0.5f);
        Assert.True(direction.X < 0f && direction.Z < 0f);
    }

    [Fact]
    public void CreateLight_CanBeUndone_AndRedone()
    {
        var editor = new SceneEditor();
        GameObject created = editor.CreateLight(LightKind.Point, Vector3.Zero);

        editor.History.Undo();
        Assert.Empty(editor.Scene.Objects);

        editor.History.Redo();
        Assert.Same(created, Assert.Single(editor.Scene.Objects));
        Assert.NotNull(created.GetComponent<Light>());
    }

    [Fact]
    public void CreateLight_RejectsAnUnknownKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneEditor().CreateLight((LightKind)9, Vector3.Zero));
    }

    [Fact]
    public void AMaterialChange_IsUndoneAndRedoneInOneStep_AndSelectsTheObject()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        Material material = cube.GetComponent<MeshRenderer>()!.Material;
        MaterialState before = material.Capture();
        material.Color = new Vector3(1f, 0f, 0f);
        material.Glossiness = 0.9f;
        editor.RecordMaterialChange(cube, before);
        editor.Select(null);

        Assert.Equal("cambiar el material", editor.History.UndoDescription);
        editor.History.Undo();
        Assert.Equal(before, material.Capture());
        Assert.Same(cube, editor.Selected);

        editor.History.Redo();
        Assert.Equal(new MaterialState(new Vector3(1f, 0f, 0f), 0.9f), material.Capture());
    }

    [Fact]
    public void AMaterialChange_WithoutChanges_IsNotRecorded()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.History.Clear();

        editor.RecordMaterialChange(cube, cube.GetComponent<MeshRenderer>()!.Material.Capture());

        Assert.False(editor.History.CanUndo);
        Assert.False(editor.History.HasUnsavedChanges);
    }

    [Fact]
    public void AMaterialChange_NeedsAMesh()
    {
        var editor = new SceneEditor();
        GameObject empty = editor.CreateEmpty(Vector3.Zero);

        Assert.Throws<ArgumentException>(() => editor.RecordMaterialChange(empty, new Material().Capture()));
    }

    [Fact]
    public void ALightChange_IsUndoneAndRedone()
    {
        var editor = new SceneEditor();
        GameObject lamp = editor.CreateLight(LightKind.Point, Vector3.Zero);
        Light light = lamp.GetComponent<Light>()!;
        LightState before = light.Capture();
        light.Kind = LightKind.Directional;
        light.Intensity = 4f;
        editor.RecordLightChange(lamp, before);

        Assert.Equal("cambiar la luz", editor.History.UndoDescription);
        editor.History.Undo();
        Assert.Equal(before, light.Capture());

        editor.History.Redo();
        Assert.Equal(LightKind.Directional, light.Kind);
        Assert.Equal(4f, light.Intensity);
    }

    [Fact]
    public void ALightChange_NeedsALight()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        Assert.Throws<ArgumentException>(() => editor.RecordLightChange(cube, new Light(LightKind.Point).Capture()));
    }

    [Fact]
    public void AnAmbientChange_IsUndone_LeavingNothingSelected()
    {
        // La luz ambiente se edita con el Inspector sin objeto: deshacerla lo deja así, para que se vea qué cambió.
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        Vector3 before = editor.Scene.AmbientColor;
        editor.Scene.AmbientColor = new Vector3(0.5f, 0.1f, 0.1f);
        editor.RecordAmbientChange(before);
        editor.Select(cube);

        editor.History.Undo();

        Assert.Equal(before, editor.Scene.AmbientColor);
        Assert.Null(editor.Selected);
        editor.History.Redo();
        Assert.Equal(new Vector3(0.5f, 0.1f, 0.1f), editor.Scene.AmbientColor);
    }

    [Fact]
    public void LightingChanges_CountAsUnsavedChanges()
    {
        var editor = new SceneEditor();
        editor.History.Clear();
        Vector3 before = editor.Scene.AmbientColor;
        editor.Scene.AmbientColor = Vector3.Zero;

        editor.RecordAmbientChange(before);

        Assert.True(editor.History.HasUnsavedChanges);
    }
}
