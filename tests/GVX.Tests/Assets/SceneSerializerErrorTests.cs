using System.Globalization;
using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

/// <summary>
/// Archivos rotos, editados a mano o malintencionados: cada uno debe dar un mensaje que diga qué falla, nunca una escena
/// a medias ni otra excepción.
/// </summary>
public class SceneSerializerErrorTests
{
    // Un objeto válido. Cada prueba cambia o quita una de sus propiedades.
    private static readonly Dictionary<string, string> ValidObject = new()
    {
        ["id"] = "1",
        ["name"] = "\"Cubo\"",
        ["parent"] = "null",
        ["position"] = "[0, 0.5, 0]",
        ["rotation"] = "[0, 0, 0, 1]",
        ["rotationDegrees"] = "[0, 0, 0]",
        ["scale"] = "[1, 1, 1]",
        ["components"] = "[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\" }]",
    };

    private static string Object(params (string Property, string? Value)[] changes)
    {
        var properties = new Dictionary<string, string>(ValidObject);
        foreach ((string property, string? value) in changes)
        {
            if (value is null)
            {
                properties.Remove(property);
            }
            else
            {
                properties[property] = value;
            }
        }

        return "{ " + string.Join(", ", properties.Select(p => $"\"{p.Key}\": {p.Value}")) + " }";
    }

    private static string Scene(params string[] objects) =>
        $"{{ \"format\": \"gvx-scene\", \"version\": 1, \"objects\": [{string.Join(", ", objects)}] }}";

    private static void AssertRejected(string json, string expectedFragment)
    {
        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneSerializer.Deserialize(json));
        Assert.Contains(expectedFragment, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheValidObject_IsAccepted()
    {
        GameObject loaded = Assert.Single(SceneSerializer.Deserialize(Scene(Object())).Scene.Objects);

        Assert.Equal("Cubo", loaded.Name);
    }

    [Theory]
    [InlineData("esto no es JSON", "no es un JSON válido (línea 1")]
    [InlineData("{ \"format\": \"gvx-scene\", ", "no es un JSON válido")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 1, \"objects\": [], }", "no es un JSON válido")]
    [InlineData("// comentario\n{}", "no es un JSON válido")]
    [InlineData("[]", "no contiene una escena")]
    [InlineData("\"texto\"", "no contiene una escena")]
    [InlineData("{}", "le falta \"format\": \"gvx-scene\"")]
    [InlineData("{ \"format\": \"gvx-material\", \"version\": 1, \"objects\": [] }", "No es una escena de GVX Motor")]
    [InlineData("{ \"format\": 1, \"version\": 1, \"objects\": [] }", "No es una escena de GVX Motor")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 7, \"objects\": [] }", "versión 7 del formato, más nueva")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 0, \"objects\": [] }", "no es válida")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": \"1\", \"objects\": [] }", "la versión debe ser un número entero")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 1.5, \"objects\": [] }", "la versión debe ser un número entero")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 1 }", "falta la propiedad \"objects\"")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 1, \"objects\": {} }", "\"objects\" debe ser una lista")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 1, \"objects\": [], \"camera\": 1 }", "propiedad desconocida: \"camera\"")]
    [InlineData("{ \"format\": \"gvx-scene\", \"version\": 1, \"version\": 1, \"objects\": [] }", "repite la propiedad \"version\"")]
    public void TheDocument_MustBeAGvxScene(string json, string expectedFragment)
    {
        AssertRejected(json, expectedFragment);
    }

    [Theory]
    [InlineData("id", "0", "debe ser mayor que 0")]
    [InlineData("id", "-3", "debe ser mayor que 0")]
    [InlineData("id", "1.5", "el id debe ser un número entero")]
    [InlineData("id", "\"1\"", "el id debe ser un número entero")]
    [InlineData("id", "99999999999", "el id debe ser un número entero")]
    [InlineData("id", null, "falta la propiedad \"id\"")]
    [InlineData("name", "\"\"", "el nombre está vacío")]
    [InlineData("name", "\"   \"", "el nombre está vacío")]
    [InlineData("name", "\"a\\tb\"", "caracteres de control")]
    [InlineData("name", "\"a\\u0000b\"", "caracteres de control")]
    [InlineData("name", "\"a\\uD800b\"", "el nombre no es un texto válido")]
    [InlineData("name", "7", "el nombre debe ser un texto")]
    [InlineData("name", null, "falta la propiedad \"name\"")]
    [InlineData("parent", "\"1\"", "el padre debe ser un número entero")]
    [InlineData("parent", "1", "no puede ser su propio padre")]
    [InlineData("parent", "5", "su padre (id 5) no aparece antes que él")]
    [InlineData("parent", null, "falta la propiedad \"parent\"")]
    [InlineData("position", "[0, 0]", "la posición debe ser una lista de 3 números")]
    [InlineData("position", "[0, 0, 0, 0]", "la posición debe ser una lista de 3 números")]
    [InlineData("position", "{ \"x\": 0 }", "la posición debe ser una lista de 3 números")]
    [InlineData("position", "[0, \"1\", 0]", "la posición tiene un valor que no es un número válido: \"1\"")]
    [InlineData("position", "[0, null, 0]", "la posición tiene un valor que no es un número válido")]
    [InlineData("position", "[0, 1e39, 0]", "la posición tiene un valor que no es un número válido: 1e39")]
    [InlineData("position", "[0, -1e39, 0]", "la posición tiene un valor que no es un número válido")]
    [InlineData("position", null, "falta la propiedad \"position\"")]
    [InlineData("rotation", "[0, 0, 0]", "la rotación debe ser una lista de 4 números")]
    [InlineData("rotation", "[0, 0, 0, 0]", "no es un giro válido")]
    [InlineData("rotation", null, "falta la propiedad \"rotation\"")]
    [InlineData("rotationDegrees", "[0, 0]", "la rotación en grados debe ser una lista de 3 números")]
    [InlineData("scale", "[1, 1]", "la escala debe ser una lista de 3 números")]
    [InlineData("scale", null, "falta la propiedad \"scale\"")]
    [InlineData("components", "{}", "\"components\" debe ser una lista")]
    [InlineData("components", "[1]", "componente 1: debería ser un objeto")]
    [InlineData("components", "[{ \"mesh\": \"cube\" }]", "falta la propiedad \"type\"")]
    [InlineData("components", "[{ \"type\": \"Script\", \"mesh\": \"cube\" }]", "tipo de componente desconocido \"Script\"")]
    [InlineData("components", "[{ \"type\": \"System.IO.File\" }]", "tipo de componente desconocido \"System.IO.File\"")]
    [InlineData("components", "[{ \"type\": \"MeshRenderer\" }]", "necesita \"mesh\" (una forma básica) o \"model\" (un modelo)")]
    [InlineData("components", "[{ \"type\": \"MeshRenderer\", \"mesh\": \"Cube\" }]", "malla desconocida \"Cube\" (se admiten: cube, plane, sphere)")]
    [InlineData("components", "[{ \"type\": \"MeshRenderer\", \"mesh\": \"C:/modelo.obj\" }]", "malla desconocida")]
    [InlineData("components", "[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\", \"textura\": 1 }]", "propiedad desconocida: \"textura\"")]
    [InlineData("components", "[{ \"type\": \"MeshRenderer\", \"mesh\": \"cube\" }, { \"type\": \"MeshRenderer\", \"mesh\": \"plane\" }]", "componente 2: el objeto ya tiene un MeshRenderer")]
    [InlineData("components", null, "falta la propiedad \"components\"")]
    [InlineData("scael", "[1, 1, 1]", "propiedad desconocida: \"scael\"")]
    public void EveryObjectProperty_IsChecked(string property, string? value, string expectedFragment)
    {
        AssertRejected(Scene(Object((property, value))), expectedFragment);
    }

    [Fact]
    public void Messages_SayWhichObjectFails()
    {
        string second = Object(("id", "2"), ("name", "\"Plano roto\""), ("scale", "[1, 1]"));

        AssertRejected(Scene(Object(), second), "Objeto 2 de la lista ('Plano roto'): la escala");
    }

    [Fact]
    public void ARepeatedId_IsRejected()
    {
        AssertRejected(Scene(Object(), Object(("name", "\"Otro\""))), "Objeto 2 de la lista: el id 1 está repetido");
    }

    [Fact]
    public void AParentListedLater_IsRejected()
    {
        // Si los padres pudieran ir después, dos objetos podrían ser padre uno del otro.
        string first = Object(("id", "1"), ("parent", "2"));
        string second = Object(("id", "2"), ("parent", "1"));

        AssertRejected(Scene(first, second), "su padre (id 2) no aparece antes que él");
    }

    [Fact]
    public void AnObjectThatIsNotAnObject_IsRejected()
    {
        AssertRejected(Scene("[1, 2, 3]"), "Objeto 1 de la lista: debería ser un objeto entre llaves");
    }

    [Fact]
    public void ARepeatedProperty_IsRejected()
    {
        string json = Scene("{ \"id\": 1, \"id\": 2, \"name\": \"A\" }");

        AssertRejected(json, "repite la propiedad \"id\"");
    }

    [Fact]
    public void ANameTooLong_IsRejected()
    {
        string name = new string('ñ', 64);

        AssertRejected(Scene(Object(("name", $"\"{name}\""))), "el nombre ocupa 128 bytes y el máximo es 127");
    }

    [Fact]
    public void TooManyObjects_AreRejectedBeforeReadingThem()
    {
        string json = Scene(Enumerable.Repeat("1", SceneSerializer.MaxObjects + 1).ToArray());

        AssertRejected(json, $"tiene {SceneSerializer.MaxObjects + 1} objetos y el máximo es {SceneSerializer.MaxObjects}");
    }

    [Fact]
    public void ATooDeepHierarchy_IsRejected()
    {
        var objects = new List<string> { Object() };
        for (int id = 2; id <= SceneSerializer.MaxHierarchyDepth + 1; id++)
        {
            objects.Add(Object(("id", $"{id}"), ("parent", $"{id - 1}")));
        }

        AssertRejected(Scene([.. objects]), $"la jerarquía tiene más de {SceneSerializer.MaxHierarchyDepth} niveles");
    }

    [Fact]
    public void DeeplyNestedJson_IsRejected()
    {
        string json = new string('[', 1000) + new string(']', 1000);

        AssertRejected(json, "no es un JSON válido");
    }

    [Fact]
    public void ATooLongText_IsRejected()
    {
        string json = new(' ', SceneSerializer.MaxTextLength + 1);

        AssertRejected(json, "demasiado grande");
    }

    [Fact]
    public void LongQuotes_AreShortened()
    {
        string type = new string('x', 500);

        SceneFileException error = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(Scene(Object(("components", $"[{{ \"type\": \"{type}\" }}]")))));

        Assert.True(error.Message.Length < 200, error.Message);
    }

    [Fact]
    public void RotationDegrees_AreOptional()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(90f));
        string json = Scene(Object(
            ("rotation", Numbers(rotation.X, rotation.Y, rotation.Z, rotation.W)),
            ("rotationDegrees", null)));

        SceneLoadResult result = SceneSerializer.Deserialize(json);

        Assert.Equal(90f, Assert.Single(result.Scene.Objects).Transform.RotationDegrees.Y, 0.001f);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void DegreesThatDoNotMatchTheRotation_GiveAWarning_AndTheRotationWins()
    {
        // Alguien cambió los grados a mano y no el cuaternión: manda el cuaternión, que es lo que se dibuja.
        string json = Scene(Object(("rotation", "[0, 0, 0, 1]"), ("rotationDegrees", "[0, 45, 0]")));

        SceneLoadResult result = SceneSerializer.Deserialize(json);

        GameObject loaded = Assert.Single(result.Scene.Objects);
        Assert.Equal(Quaternion.Identity, loaded.Transform.Rotation);
        Assert.Equal(Vector3.Zero, loaded.Transform.RotationDegrees);
        string warning = Assert.Single(result.Warnings);
        Assert.Contains("Objeto 1 de la lista ('Cubo'): los grados guardados (0, 45, 0) no corresponden", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void ARotationLongerThanOne_IsNormalized()
    {
        string json = Scene(Object(("rotation", "[0, 0, 0, 2]"), ("rotationDegrees", null)));

        GameObject loaded = Assert.Single(SceneSerializer.Deserialize(json).Scene.Objects);

        Assert.Equal(Quaternion.Identity, loaded.Transform.Rotation);
    }

    [Fact]
    public void PropertiesInAnyOrder_AreAccepted()
    {
        string json = "{ \"objects\": [{ \"components\": [], \"scale\": [1, 1, 1], \"rotation\": [0, 0, 0, 1], \"position\": [1, 2, 3], " +
                      "\"parent\": null, \"name\": \"Al revés\", \"id\": 7 }], \"version\": 1, \"format\": \"gvx-scene\" }";

        GameObject loaded = Assert.Single(SceneSerializer.Deserialize(json).Scene.Objects);

        Assert.Equal("Al revés", loaded.Name);
        Assert.Equal(new Vector3(1f, 2f, 3f), loaded.Transform.Position);
    }

    [Fact]
    public void IdsNeedNotBeConsecutive()
    {
        string json = Scene(Object(("id", "40")), Object(("id", "7"), ("name", "\"Hijo\""), ("parent", "40")));

        GameScene loaded = SceneSerializer.Deserialize(json).Scene;

        Assert.Equal("Hijo", Assert.Single(loaded.Roots[0].Children).Name);
    }

    [Fact]
    public void Serialize_RejectsWhatCouldNotBeOpenedAgain()
    {
        AssertNotSavable(scene => scene.CreateObject("a\tb"), "caracteres de control");
        AssertNotSavable(scene => scene.CreateObject(new string('ñ', 64)), "ocupa 128 bytes");
        AssertNotSavable(scene => scene.CreateObject("Roto").Transform.Position = new Vector3(float.NaN, 0f, 0f), "'Roto' no se puede guardar: la posición");
        AssertNotSavable(scene => scene.CreateObject("Roto").Transform.Scale = new Vector3(1f, float.PositiveInfinity, 1f), "la escala");
        AssertNotSavable(scene => scene.CreateObject("Roto").Transform.Rotation = default, "su rotación no es un giro válido");
        AssertNotSavable(scene => scene.CreateObject("Roto").AddComponent(new MeshRenderer(Primitives.CreateCube())), "no es una forma básica ni sale de un modelo");
        AssertNotSavable(scene => scene.CreateObject("Roto").AddComponent(new UnknownComponent()), "componente de tipo UnknownComponent");
        AssertNotSavable(
            scene =>
            {
                GameObject item = scene.CreateObject("Roto");
                item.AddComponent(new MeshRenderer(BuiltinMeshes.Cube));
                item.AddComponent(new MeshRenderer(BuiltinMeshes.Plane));
            },
            "más de un MeshRenderer");
    }

    [Fact]
    public void Serialize_RejectsATooDeepHierarchy()
    {
        var scene = new GameScene();
        GameObject current = scene.CreateObject("Nivel 1");
        for (int level = 2; level <= SceneSerializer.MaxHierarchyDepth + 1; level++)
        {
            GameObject next = scene.CreateObject($"Nivel {level}");
            next.SetParent(current, keepWorldTransform: false);
            current = next;
        }

        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneSerializer.Serialize(scene));
        Assert.Contains($"'Nivel {SceneSerializer.MaxHierarchyDepth + 1}' no se puede guardar", error.Message, StringComparison.Ordinal);
    }

    private static void AssertNotSavable(Action<GameScene> build, string expectedFragment)
    {
        var scene = new GameScene();
        build(scene);

        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneSerializer.Serialize(scene));
        Assert.Contains(expectedFragment, error.Message, StringComparison.Ordinal);
    }

    private static string Numbers(params float[] values) =>
        "[" + string.Join(", ", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + "]";

    private sealed class UnknownComponent : Component
    {
    }
}
