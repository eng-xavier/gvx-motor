using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

// Lo que el formato 6 añade: si una luz da sombra.
public class SceneSerializerShadowTests
{
    private static string Scene(string light, int version = 6) =>
        "{ \"format\": \"gvx-scene\", \"version\": " + version + ", \"objects\": [{ \"id\": 1, \"name\": \"Sol\", \"parent\": null, " +
        "\"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"scale\": [1, 1, 1], \"components\": [" + light + "] }] }";

    [Fact]
    public void ALightWithShadows_WritesThem_AndOneWithoutWritesNothing()
    {
        var editor = new SceneEditor();
        editor.CreateLight(LightKind.Directional, Vector3.Zero);
        editor.CreateLight(LightKind.Point, Vector3.Zero);

        string text = SceneSerializer.Serialize(editor.Scene);

        Assert.Equal(1, text.Split("\"shadows\": true").Length - 1);
        Assert.DoesNotContain("\"shadows\": false", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Shadows_RoundTrip()
    {
        var editor = new SceneEditor();
        GameObject sun = editor.CreateLight(LightKind.Directional, Vector3.Zero);
        GameObject moon = editor.CreateLight(LightKind.Directional, Vector3.Zero);
        moon.GetComponent<Light>()!.CastsShadows = false;

        GameScene loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(editor.Scene)).Scene;

        Assert.True(loaded.Objects[0].GetComponent<Light>()!.CastsShadows);
        Assert.False(loaded.Objects[1].GetComponent<Light>()!.CastsShadows);
        Assert.Equal(sun.GetComponent<Light>()!.Capture(), loaded.Objects[0].GetComponent<Light>()!.Capture());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void ALightOfAnOlderScene_HasNoShadows(int version)
    {
        // Así una escena antigua se ve como antes.
        Light light = SceneSerializer.Deserialize(Scene("{ \"type\": \"Light\", \"kind\": \"directional\" }", version)).Scene.Objects[0].GetComponent<Light>()!;

        Assert.False(light.CastsShadows);
    }

    [Theory]
    [InlineData("\"sí\"")]
    [InlineData("1")]
    [InlineData("null")]
    public void ShadowsThatAreNotTrueOrFalse_AreRejected(string value)
    {
        SceneFileException error = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(Scene("{ \"type\": \"Light\", \"kind\": \"directional\", \"shadows\": " + value + " }")));

        Assert.Contains("la sombra de la luz debe ser true o false", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownLightProperty_IsStillAnError()
    {
        SceneFileException error = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(Scene("{ \"type\": \"Light\", \"kind\": \"directional\", \"sombras\": true }")));

        Assert.Contains("sombras", error.Message, StringComparison.Ordinal);
    }
}
