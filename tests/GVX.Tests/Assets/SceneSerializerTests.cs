using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

public class SceneSerializerTests
{
    private static SceneLoadResult RoundTrip(GameScene scene) => SceneSerializer.Deserialize(SceneSerializer.Serialize(scene));

    private static GameObject Only(SceneLoadResult result) => Assert.Single(result.Scene.Objects);

    [Fact]
    public void Serialize_WritesTheDocumentedFormat()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, new Vector3(0f, 0.5f, 0f));
        GameObject group = editor.CreateEmpty(new Vector3(2f, 0f, -1.5f));
        GameObject sphere = editor.CreatePrimitive(PrimitiveShape.Sphere, new Vector3(5f, 0f, 0f));
        sphere.SetParent(group, keepWorldTransform: false);
        sphere.Transform.Position = Vector3.Zero;
        editor.CreateLight(LightKind.Point, Vector3.Zero);

        string expected = """
            {
              "format": "gvx-scene",
              "version": 5,
              "ambient": [0.25, 0.25, 0.25],
              "objects": [
                {
                  "id": 1,
                  "name": "Cubo",
                  "parent": null,
                  "position": [0, 0.5, 0],
                  "rotation": [0, 0, 0, 1],
                  "rotationDegrees": [0, 0, 0],
                  "scale": [1, 1, 1],
                  "components": [{ "type": "MeshRenderer", "mesh": "cube", "color": [1, 1, 1], "glossiness": 0.25 }]
                },
                {
                  "id": 2,
                  "name": "Vacío",
                  "parent": null,
                  "position": [2, 0, -1.5],
                  "rotation": [0, 0, 0, 1],
                  "rotationDegrees": [0, 0, 0],
                  "scale": [1, 1, 1],
                  "components": []
                },
                {
                  "id": 3,
                  "name": "Esfera",
                  "parent": 2,
                  "position": [0, 0, 0],
                  "rotation": [0, 0, 0, 1],
                  "rotationDegrees": [0, 0, 0],
                  "scale": [1, 1, 1],
                  "components": [{ "type": "MeshRenderer", "mesh": "sphere", "color": [1, 1, 1], "glossiness": 0.25 }]
                },
                {
                  "id": 4,
                  "name": "Luz puntual",
                  "parent": null,
                  "position": [0, 2.5, 0],
                  "rotation": [0, 0, 0, 1],
                  "rotationDegrees": [0, 0, 0],
                  "scale": [1, 1, 1],
                  "components": [{ "type": "Light", "kind": "point", "color": [1, 1, 1], "intensity": 1, "range": 10 }]
                }
              ]
            }

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), SceneSerializer.Serialize(editor.Scene));
    }

    [Fact]
    public void Serialize_UsesUnixLineEndings_AndEndsWithANewLine()
    {
        var scene = new GameScene();
        scene.CreateObject("A");

        string text = SceneSerializer.Serialize(scene);

        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyScene_RoundTrips()
    {
        SceneLoadResult result = RoundTrip(new GameScene());

        Assert.Empty(result.Scene.Objects);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void EveryValue_RoundTripsExactly()
    {
        var scene = new GameScene();
        GameObject item = scene.CreateObject("Prueba");
        item.Transform.Position = new Vector3(0.1f, -1e-7f, 123456.79f);
        item.Transform.RotationDegrees = new Vector3(200f, -30f, 45.5f);
        item.Transform.Scale = new Vector3(-1f, 0f, 2.5f);
        item.AddComponent(new MeshRenderer(BuiltinMeshes.Plane));
        TransformState before = item.Transform.Capture();

        SceneLoadResult result = RoundTrip(scene);

        GameObject loaded = Only(result);
        Assert.Equal("Prueba", loaded.Name);
        Assert.Equal(before, loaded.Transform.Capture());
        Assert.Same(BuiltinMeshes.Plane, loaded.GetComponent<MeshRenderer>()?.Mesh);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Degrees_AreKeptAsTyped_NotConverted()
    {
        // 200 y -160 giran igual; el Inspector debe seguir mostrando el 200 que se escribió.
        var scene = new GameScene();
        scene.CreateObject("Girado").Transform.RotationDegrees = new Vector3(0f, 200f, 0f);

        GameObject loaded = Only(RoundTrip(scene));

        Assert.Equal(200f, loaded.Transform.RotationDegrees.Y);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(90f, 0f, 0f)]
    [InlineData(-90f, 30f, 0f)]
    [InlineData(10f, 20f, 30f)]
    public void ARotationMadeByTheGizmo_RoundTripsWithoutWarnings(float pitch, float yaw, float roll)
    {
        // El manipulador cambia el cuaternión y los grados se calculan de él, también en el bloqueo de cardán (90 grados).
        var scene = new GameScene();
        GameObject item = scene.CreateObject("Girado");
        item.Transform.Rotation = Quaternion.CreateFromYawPitchRoll(
            float.DegreesToRadians(yaw), float.DegreesToRadians(pitch), float.DegreesToRadians(roll));
        TransformState before = item.Transform.Capture();

        SceneLoadResult result = RoundTrip(scene);

        Assert.Equal(before, Only(result).Transform.Capture());
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void ManyAwkwardNumbers_RoundTripBitForBit()
    {
        // Cualquier float finito debe volver idéntico, incluidos -0, los muy pequeños y los muy grandes.
        var random = new Random(8);
        var scene = new GameScene();
        var expected = new List<Vector3>();
        while (expected.Count < 3000)
        {
            float x = RandomFinite(random);
            float y = RandomFinite(random);
            float z = RandomFinite(random);
            scene.CreateObject($"N{expected.Count}").Transform.Position = new Vector3(x, y, z);
            expected.Add(new Vector3(x, y, z));
        }

        scene.CreateObject("Cero negativo").Transform.Position = new Vector3(-0f, float.Epsilon, float.MaxValue);
        expected.Add(new Vector3(-0f, float.Epsilon, float.MaxValue));

        IReadOnlyList<GameObject> loaded = RoundTrip(scene).Scene.Objects;

        Assert.Equal(expected.Count, loaded.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Vector3 position = loaded[i].Transform.Position;
            Assert.Equal(Bits(expected[i]), Bits(position));
        }
    }

    [Fact]
    public void TheHierarchy_KeepsParentsAndTheOrderOfSiblings()
    {
        // A se crea antes que B, pero en la jerarquía de P queda después: el archivo debe respetar ese orden.
        var scene = new GameScene();
        GameObject first = scene.CreateObject("Primero");
        GameObject parent = scene.CreateObject("P");
        GameObject a = scene.CreateObject("A");
        GameObject b = scene.CreateObject("B");
        scene.CreateObject("Último");
        b.SetParent(parent);
        a.SetParent(parent);
        GameObject grandchild = scene.CreateObject("Nieto");
        grandchild.SetParent(a);

        GameScene loaded = RoundTrip(scene).Scene;

        Assert.Equal(["Primero", "P", "Último"], loaded.Roots.Select(o => o.Name));
        GameObject loadedParent = loaded.Roots[1];
        Assert.Equal(["B", "A"], loadedParent.Children.Select(o => o.Name));
        Assert.Equal("Nieto", Assert.Single(loadedParent.Children[1].Children).Name);
        Assert.Equal(first.Transform.Capture(), loaded.Roots[0].Transform.Capture());
    }

    [Fact]
    public void ChildValues_StayRelativeToTheParent()
    {
        var scene = new GameScene();
        GameObject parent = scene.CreateObject("Padre");
        parent.Transform.Position = new Vector3(10f, 0f, 0f);
        parent.Transform.Scale = new Vector3(2f, 2f, 2f);
        GameObject child = scene.CreateObject("Hijo");
        child.SetParent(parent, keepWorldTransform: false);
        child.Transform.Position = new Vector3(1f, 0f, 0f);

        GameObject loadedChild = RoundTrip(scene).Scene.Roots[0].Children[0];

        Assert.Equal(new Vector3(1f, 0f, 0f), loadedChild.Transform.Position);
        Assert.Equal(child.WorldMatrix, loadedChild.WorldMatrix);
    }

    [Fact]
    public void EveryShape_AndEmptyObjects_RoundTrip()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.CreatePrimitive(PrimitiveShape.Plane, Vector3.Zero);
        editor.CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);
        editor.CreateEmpty(Vector3.Zero);

        IReadOnlyList<GameObject> loaded = RoundTrip(editor.Scene).Scene.Objects;

        Assert.Same(BuiltinMeshes.Cube, loaded[0].GetComponent<MeshRenderer>()?.Mesh);
        Assert.Same(BuiltinMeshes.Plane, loaded[1].GetComponent<MeshRenderer>()?.Mesh);
        Assert.Same(BuiltinMeshes.Sphere, loaded[2].GetComponent<MeshRenderer>()?.Mesh);
        Assert.Empty(loaded[3].Components);
        Assert.Equal(editor.Scene.CountTriangles(), RoundTrip(editor.Scene).Scene.CountTriangles());
    }

    [Theory]
    [InlineData("Vacío con acentos: áéíóú ñ Ñ ü")]
    [InlineData("50%d de %s")]
    [InlineData("Uno##dos###tres")]
    [InlineData("Comillas \" y barra \\ y /")]
    [InlineData("Emoji 😀 y 中文")]
    [InlineData("<script>&amp;</script>")]
    [InlineData("  espacios alrededor  ")]
    public void Names_RoundTripExactly(string name)
    {
        var scene = new GameScene();
        scene.CreateObject(name);

        Assert.Equal(name, Only(RoundTrip(scene)).Name);
    }

    [Fact]
    public void Accents_AreWrittenAsTheyAre()
    {
        var scene = new GameScene();
        scene.CreateObject("Vacío");

        Assert.Contains("\"Vacío\"", SceneSerializer.Serialize(scene), StringComparison.Ordinal);
    }

    [Fact]
    public void ANameOfExactlyTheMaximumLength_RoundTrips()
    {
        // 63 letras "ñ" (2 bytes cada una) y una "a": 127 bytes.
        string name = new string('ñ', 63) + "a";
        var scene = new GameScene();
        scene.CreateObject(name);

        Assert.Equal(name, Only(RoundTrip(scene)).Name);
    }

    [Fact]
    public void TheDeepestAllowedHierarchy_RoundTrips()
    {
        var scene = new GameScene();
        GameObject current = scene.CreateObject("Nivel 1");
        for (int level = 2; level <= SceneSerializer.MaxHierarchyDepth; level++)
        {
            GameObject next = scene.CreateObject($"Nivel {level}");
            next.SetParent(current, keepWorldTransform: false);
            current = next;
        }

        GameScene loaded = RoundTrip(scene).Scene;

        Assert.Equal(SceneSerializer.MaxHierarchyDepth, loaded.Objects.Count);
        Assert.Equal(SceneSerializer.MaxHierarchyDepth - 1, loaded.Roots[0].Descendants.Count());
    }

    [Fact]
    public void Deserialize_GivesANewIndependentSceneEachTime()
    {
        var scene = new GameScene();
        scene.CreateObject("A");
        string text = SceneSerializer.Serialize(scene);

        GameScene first = SceneSerializer.Deserialize(text).Scene;
        GameScene second = SceneSerializer.Deserialize(text).Scene;

        Assert.NotSame(first, second);
        Assert.Same(first, first.Objects[0].Scene);
        first.Objects[0].Transform.Position = Vector3.One;
        Assert.Equal(Vector3.Zero, second.Objects[0].Transform.Position);
    }

    private static float RandomFinite(Random random)
    {
        while (true)
        {
            float value = BitConverter.Int32BitsToSingle(random.Next(int.MinValue, int.MaxValue));
            if (float.IsFinite(value))
            {
                return value;
            }
        }
    }

    private static (int, int, int) Bits(Vector3 value) =>
        (BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y), BitConverter.SingleToInt32Bits(value.Z));
}
