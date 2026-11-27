using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

/// <summary>La versión 2 del formato: materiales, luces y luz ambiente. Y que la versión 1 se siga abriendo.</summary>
public class SceneSerializerLightingTests
{
    private static SceneLoadResult RoundTrip(GameScene scene) => SceneSerializer.Deserialize(SceneSerializer.Serialize(scene));

    private static string Scene(string components, string extra = "") =>
        "{ \"format\": \"gvx-scene\", \"version\": 2, " + extra + "\"objects\": [{ \"id\": 1, \"name\": \"A\", \"parent\": null, " +
        "\"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"scale\": [1, 1, 1], \"components\": " + components + " }] }";

    private static void AssertRejected(string json, string expectedFragment)
    {
        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneSerializer.Deserialize(json));
        Assert.Contains(expectedFragment, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MaterialsLightsAndAmbient_RoundTripExactly()
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        cube.GetComponent<MeshRenderer>()!.Material.Restore(new MaterialState(new Vector3(0.1f, 0.2f, 0.3f), 0.77f));
        GameObject sun = editor.CreateLight(LightKind.Directional, Vector3.Zero);
        sun.GetComponent<Light>()!.Restore(new LightState(LightKind.Directional, new Vector3(1f, 0.9f, 0.8f), 2.5f, 3f));
        GameObject bulb = editor.CreateLight(LightKind.Point, Vector3.Zero);
        bulb.GetComponent<Light>()!.Restore(new LightState(LightKind.Point, new Vector3(0f, 0.5f, 1f), 0.3f, 12.5f));
        editor.Scene.AmbientColor = new Vector3(0.05f, 0.1f, 0.15f);

        SceneLoadResult result = RoundTrip(editor.Scene);

        IReadOnlyList<GameObject> objects = result.Scene.Objects;
        Assert.Equal(new MaterialState(new Vector3(0.1f, 0.2f, 0.3f), 0.77f), objects[0].GetComponent<MeshRenderer>()!.Material.Capture());
        Assert.Equal(sun.GetComponent<Light>()!.Capture(), objects[1].GetComponent<Light>()!.Capture());
        Assert.Equal(bulb.GetComponent<Light>()!.Capture(), objects[2].GetComponent<Light>()!.Capture());
        Assert.Equal(sun.Transform.Capture(), objects[1].Transform.Capture());
        Assert.Equal(new Vector3(0.05f, 0.1f, 0.15f), result.Scene.AmbientColor);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void AnObject_CanHaveAMeshAndALight()
    {
        string json = Scene("[{ \"type\": \"MeshRenderer\", \"mesh\": \"sphere\" }, { \"type\": \"Light\", \"kind\": \"point\" }]");

        GameObject loaded = Assert.Single(SceneSerializer.Deserialize(json).Scene.Objects);

        Assert.Same(BuiltinMeshes.Sphere, loaded.GetComponent<MeshRenderer>()?.Mesh);
        Assert.Equal(LightKind.Point, loaded.GetComponent<Light>()?.Kind);
    }

    [Fact]
    public void MissingValues_TakeTheirDefaults()
    {
        string json = Scene("[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\" }, { \"type\": \"Light\", \"kind\": \"directional\" }]");

        GameScene scene = SceneSerializer.Deserialize(json).Scene;
        GameObject loaded = Assert.Single(scene.Objects);

        Assert.Equal(new Material().Capture(), loaded.GetComponent<MeshRenderer>()!.Material.Capture());
        Assert.Equal(new Light(LightKind.Directional).Capture(), loaded.GetComponent<Light>()!.Capture());
        Assert.Equal(Lighting.DefaultAmbient, scene.AmbientColor);
    }

    [Fact]
    public void AVersion1File_StillOpens_WithTheDefaultLook()
    {
        // Un archivo tal como lo escribía la Fase 8.
        const string json = """
            {
              "format": "gvx-scene",
              "version": 1,
              "objects": [
                {
                  "id": 1, "name": "Cubo", "parent": null, "position": [0, 0.5, 0], "rotation": [0, 0, 0, 1],
                  "rotationDegrees": [0, 0, 0], "scale": [1, 1, 1], "components": [{ "type": "MeshRenderer", "mesh": "cube" }]
                }
              ]
            }
            """;

        SceneLoadResult result = SceneSerializer.Deserialize(json);

        GameObject cube = Assert.Single(result.Scene.Objects);
        Assert.Equal(new Material().Capture(), cube.GetComponent<MeshRenderer>()!.Material.Capture());
        Assert.Equal(Lighting.DefaultAmbient, result.Scene.AmbientColor);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void AVersion1File_IsSavedWithTheCurrentVersion()
    {
        string json = Scene("[]").Replace("\"version\": 2", "\"version\": 1", StringComparison.Ordinal);

        string saved = SceneSerializer.Serialize(SceneSerializer.Deserialize(json).Scene);

        Assert.Contains("\"version\": 3", saved, StringComparison.Ordinal);
        Assert.Contains("\"ambient\": [0.25, 0.25, 0.25]", saved, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\", \"color\": [1.5, 0, 0] }]", "el color del material debe tener cada componente entre 0 y 1")]
    [InlineData("[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\", \"color\": [1, 0] }]", "el color del material debe ser una lista de 3 números")]
    [InlineData("[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\", \"glossiness\": 1.5 }]", "el brillo (1.5) debe estar entre 0 y 1")]
    [InlineData("[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\", \"glossiness\": \"alto\" }]", "el brillo no es un número válido")]
    [InlineData("[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\", \"range\": 3 }]", "un MeshRenderer no tiene la propiedad \"range\"")]
    [InlineData("[{ \"type\": \"Light\" }]", "falta la propiedad \"kind\"")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"spot\" }]", "clase de luz desconocida \"spot\" (se admiten: directional, point)")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"Point\" }]", "clase de luz desconocida \"Point\"")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\", \"intensity\": -1 }]", "la intensidad (-1) debe estar entre 0 y 100")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\", \"intensity\": 1e39 }]", "la intensidad no es un número válido")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\", \"range\": 0 }]", "el alcance (0) debe estar entre 0 y 10000")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\", \"range\": 20000 }]", "el alcance (20000) debe estar entre 0 y 10000")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\", \"color\": [0, 0, -0.5] }]", "el color de la luz debe tener cada componente entre 0 y 1")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\", \"mesh\": \"cube\" }]", "un Light no tiene la propiedad \"mesh\"")]
    [InlineData("[{ \"type\": \"Light\", \"kind\": \"point\" }, { \"type\": \"Light\", \"kind\": \"directional\" }]", "componente 2: el objeto ya tiene una Light")]
    [InlineData("[{ \"type\": \"Camera\" }]", "tipo de componente desconocido \"Camera\" (se admiten: MeshRenderer, Light)")]
    public void LightingValues_AreChecked(string components, string expectedFragment)
    {
        AssertRejected(Scene(components), expectedFragment);
    }

    [Theory]
    [InlineData("\"ambient\": [1, 1], ", "la luz ambiente debe ser una lista de 3 números")]
    [InlineData("\"ambient\": [0, 0, 2], ", "la luz ambiente debe tener cada componente entre 0 y 1")]
    [InlineData("\"ambient\": \"gris\", ", "la luz ambiente debe ser una lista de 3 números")]
    public void TheAmbient_IsChecked(string ambient, string expectedFragment)
    {
        AssertRejected(Scene("[]", ambient), expectedFragment);
    }
}
