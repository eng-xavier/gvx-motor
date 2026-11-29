using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GVX.Engine;
using GVX.Engine.Core;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Assets.Scenes;

/// <summary>Una escena leída de un archivo, con los avisos que dejó la lectura (cosas que se corrigieron).</summary>
public sealed record SceneLoadResult(GameScene Scene, IReadOnlyList<string> Warnings);

/// <summary>
/// Convierte una escena en texto JSON y al revés. El texto es legible: se puede abrir con un editor y comparar en Git.
/// </summary>
/// <remarks>
/// <para>
/// Los objetos se escriben en el orden de la jerarquía: cada padre antes que sus hijos, y los hermanos en su orden. Cada
/// uno lleva un <c>id</c> que solo sirve dentro del archivo, para que los hijos digan quién es su padre. Como el padre
/// siempre va antes, un archivo no puede describir un ciclo.
/// </para>
/// <para>
/// Al leer, el archivo se trata como un dato que pudo modificar cualquiera: solo se crean los componentes de una lista
/// cerrada (nunca "la clase que diga el archivo"), y se comprueban los tamaños, los números, los nombres y las
/// referencias. Si algo no encaja, se lanza <see cref="SceneFileException"/> con el motivo y no se devuelve nada a medias.
/// </para>
/// <para>
/// Lo que se puede guardar se puede volver a abrir: al guardar se aplican las mismas reglas que al leer.
/// </para>
/// </remarks>
public static class SceneSerializer
{
    /// <summary>Valor de <c>"format"</c>: dice que el archivo es una escena de GVX Motor.</summary>
    public const string FormatName = "gvx-scene";

    /// <summary>
    /// La versión del formato que se escribe y la más nueva que se sabe leer. La 2 añade materiales, luces y luz ambiente;
    /// la 3, la textura del material; la 4, las mallas de modelos importados; la 5, el aspecto de los modelos (su textura
    /// y su emisión, la doble cara y el recorte); la 6, la sombra de las luces.
    /// </summary>
    public const int FormatVersion = 6;

    /// <summary>Caracteres que puede tener el texto de una escena: 16 MB, de sobra para cien mil objetos.</summary>
    public const int MaxTextLength = 16 * 1024 * 1024;

    /// <summary>Objetos que puede tener una escena.</summary>
    public const int MaxObjects = 100_000;

    /// <summary>
    /// Niveles de la jerarquía. Varias partes del motor la recorren de forma recursiva, y una cadena de miles de hijos
    /// podría agotar la pila del programa y cerrarlo de golpe.
    /// </summary>
    public const int MaxHierarchyDepth = 256;

    /// <summary>Bytes UTF-8 que puede ocupar un nombre: los mismos que admite el campo Nombre del Inspector.</summary>
    public const int MaxNameBytes = ObjectNames.MaxBytes;

    /// <summary>Tipo del componente que dibuja una malla, con su material.</summary>
    public const string MeshRendererType = "MeshRenderer";

    /// <summary>Tipo del componente de luz.</summary>
    public const string LightType = "Light";

    private const string FormatProperty = "format";
    private const string VersionProperty = "version";
    private const string ObjectsProperty = "objects";
    private const string IdProperty = "id";
    private const string NameProperty = "name";
    private const string ParentProperty = "parent";
    private const string PositionProperty = "position";
    private const string RotationProperty = "rotation";
    private const string RotationDegreesProperty = "rotationDegrees";
    private const string ScaleProperty = "scale";
    private const string ComponentsProperty = "components";
    private const string TypeProperty = "type";
    private const string MeshProperty = "mesh";
    private const string AmbientProperty = "ambient";
    private const string ColorProperty = "color";
    private const string GlossinessProperty = "glossiness";
    private const string TextureProperty = "texture";
    private const string ModelProperty = "model";
    private const string ModelMeshProperty = "modelMesh";
    private const string ModelPrimitiveProperty = "modelPrimitive";
    private const string ModelTextureProperty = "modelTexture";
    private const string EmissionProperty = "emission";
    private const string ModelEmissionTextureProperty = "modelEmissionTexture";
    private const string DoubleSidedProperty = "doubleSided";
    private const string AlphaCutoffProperty = "alphaCutoff";
    private const string KindProperty = "kind";
    private const string IntensityProperty = "intensity";
    private const string RangeProperty = "range";
    private const string ShadowsProperty = "shadows";
    private const string DirectionalKind = "directional";
    private const string PointKind = "point";

    // Lo más hondo que llega el formato es 5 (escena, lista, objeto, lista de componentes, componente); el resto sobra.
    private const int MaxJsonDepth = 16;

    // Si los grados guardados y el cuaternión difieren en más de medio grado, se avisa y mandan el cuaternión.
    private const float RotationMismatchTolerance = 1e-5f;

    // Un cuaternión algo más largo o más corto que 1 se normaliza; uno escrito por el editor se deja intacto.
    private const float UnitQuaternionTolerance = 1e-5f;

    private const float MinQuaternionLengthSquared = 1e-12f;

    // Lo que se cita de un archivo en un mensaje: lo suficiente para encontrarlo, sin llenar la pantalla.
    private const int MaxQuotedLength = 40;

    private static readonly string[] SceneProperties = [FormatProperty, VersionProperty, AmbientProperty, ObjectsProperty];

    private static readonly string[] ObjectProperties =
    [
        IdProperty, NameProperty, ParentProperty, PositionProperty, RotationProperty, RotationDegreesProperty, ScaleProperty,
        ComponentsProperty,
    ];

    private static readonly string[] MeshRendererProperties =
    [
        TypeProperty, MeshProperty, ModelProperty, ModelMeshProperty, ModelPrimitiveProperty, ColorProperty, GlossinessProperty, TextureProperty,
        ModelTextureProperty, EmissionProperty, ModelEmissionTextureProperty, DoubleSidedProperty, AlphaCutoffProperty,
    ];

    private static readonly FileSubject TextureSubject = new("la textura", "de la textura", "imagen.png");

    private static readonly FileSubject ModelSubject = new("el modelo", "del modelo", "modelo.glb");

    private static readonly string[] LightProperties = [TypeProperty, KindProperty, ColorProperty, IntensityProperty, RangeProperty, ShadowsProperty];

    private static readonly string[] AnyComponentProperties = [.. MeshRendererProperties.Union(LightProperties)];

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Escribe la escena como texto JSON.</summary>
    /// <param name="scene">La escena.</param>
    /// <param name="sceneDirectory">
    /// Carpeta donde se guardará la escena, con su ruta completa. Las texturas que estén en la misma unidad se escriben
    /// relativas a ella (<c>texturas/ladrillo.png</c>), para que la carpeta se pueda mover o copiar a otro equipo con sus
    /// imágenes. Sin carpeta, o en otra unidad, se escribe la ruta completa.
    /// </param>
    /// <exception cref="SceneFileException">
    /// Si algo de la escena no se podría volver a abrir: un nombre vacío o demasiado largo, un número infinito, una malla
    /// que no es una forma básica, demasiados objetos o niveles...
    /// </exception>
    /// <exception cref="ArgumentException">Si la carpeta no es una ruta completa.</exception>
    public static string Serialize(GameScene scene, string? sceneDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        CheckSceneDirectory(sceneDirectory);

        if (scene.Objects.Count > MaxObjects)
        {
            throw new SceneFileException($"La escena tiene {scene.Objects.Count} objetos y el máximo es {MaxObjects}.");
        }

        var options = new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",

            // Escribe los acentos tal cual ("Vacío" y no "Vacío"). Lo de "unsafe" se refiere a meter el texto en una
            // página web; en un archivo de datos no hay ese riesgo. Las comillas y los caracteres de control se siguen escapando.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        var ids = new Dictionary<GameObject, int>(ReferenceEqualityComparer.Instance);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, options))
        {
            writer.WriteStartObject();
            writer.WriteString(FormatProperty, FormatName);
            writer.WriteNumber(VersionProperty, FormatVersion);
            WriteNumbers(writer, AmbientProperty, [scene.AmbientColor.X, scene.AmbientColor.Y, scene.AmbientColor.Z], "La escena", "la luz ambiente");
            writer.WriteStartArray(ObjectsProperty);

            foreach ((GameObject gameObject, int depth) in InHierarchyOrder(scene))
            {
                int id = ids.Count + 1;
                WriteObject(writer, gameObject, id, depth, ids, sceneDirectory);
                ids.Add(gameObject, id);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length) + "\n";
    }

    /// <summary>Lee una escena escrita con <see cref="Serialize"/>, o a mano con el mismo formato.</summary>
    /// <param name="json">El texto de la escena.</param>
    /// <param name="sceneDirectory">
    /// Carpeta de la que viene la escena, con su ruta completa: las texturas con ruta relativa se buscan desde ella. Sin
    /// carpeta, una textura o un modelo con ruta relativa es un error.
    /// </param>
    /// <param name="models">
    /// Cómo leer los modelos que usa la escena (en el editor, una <c>ModelLibrary</c>, que lee cada archivo una vez). Sin
    /// él, una escena con modelos es un error. Un modelo que no se puede leer no impide abrir la escena: sus objetos se
    /// ven con <see cref="ModelPlaceholder"/> y se avisa.
    /// </param>
    /// <returns>Una escena nueva, independiente de cualquier otra, y los avisos de la lectura.</returns>
    /// <exception cref="SceneFileException">Si el texto no es una escena válida; el mensaje dice por qué.</exception>
    /// <exception cref="ArgumentException">Si la carpeta no es una ruta completa.</exception>
    public static SceneLoadResult Deserialize(string json, string? sceneDirectory = null, ModelLoader? models = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        CheckSceneDirectory(sceneDirectory);

        if (json.Length > MaxTextLength)
        {
            throw new SceneFileException($"El texto de la escena es demasiado grande: el máximo es {MaxTextLength / (1024 * 1024)} MB.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
        }
        catch (JsonException ex)
        {
            throw new SceneFileException($"El archivo no es un JSON válido{DescribeLocation(ex)}.", ex);
        }
        catch (ArgumentException ex)
        {
            throw new SceneFileException("El texto de la escena tiene caracteres mal codificados.", ex);
        }

        using (document)
        {
            return ReadScene(document.RootElement, new ReadState(sceneDirectory, models));
        }
    }

    private static void CheckSceneDirectory(string? sceneDirectory)
    {
        if (sceneDirectory is not null && !Path.IsPathFullyQualified(sceneDirectory))
        {
            throw new ArgumentException("La carpeta de la escena tiene que ser una ruta completa.", nameof(sceneDirectory));
        }
    }

    /// <summary>Los objetos en el orden de la jerarquía, con su nivel (1 para los que no tienen padre). Sin recursión.</summary>
    private static List<(GameObject Object, int Depth)> InHierarchyOrder(GameScene scene)
    {
        var ordered = new List<(GameObject, int)>(scene.Objects.Count);
        var pending = new Stack<(GameObject, int)>();
        for (int i = scene.Roots.Count - 1; i >= 0; i--)
        {
            pending.Push((scene.Roots[i], 1));
        }

        while (pending.Count > 0)
        {
            (GameObject gameObject, int depth) = pending.Pop();
            ordered.Add((gameObject, depth));

            // Al revés, para que el primer hijo salga el primero de la pila.
            for (int i = gameObject.Children.Count - 1; i >= 0; i--)
            {
                pending.Push((gameObject.Children[i], depth + 1));
            }
        }

        return ordered;
    }

    private static void WriteObject(
        Utf8JsonWriter writer,
        GameObject gameObject,
        int id,
        int depth,
        Dictionary<GameObject, int> ids,
        string? sceneDirectory)
    {
        if (DescribeNameProblem(gameObject.Name) is string nameProblem)
        {
            throw new SceneFileException($"El objeto número {id} de la jerarquía no se puede guardar: {nameProblem}.");
        }

        string context = $"El objeto '{gameObject.Name}'";
        if (depth > MaxHierarchyDepth)
        {
            throw new SceneFileException($"{context} no se puede guardar: está a más de {MaxHierarchyDepth} niveles de profundidad en la jerarquía.");
        }

        Transform transform = gameObject.Transform;
        Quaternion rotation = transform.Rotation;
        if (!IsFinite(rotation) || rotation.LengthSquared() < MinQuaternionLengthSquared)
        {
            throw new SceneFileException($"{context} no se puede guardar: su rotación no es un giro válido.");
        }

        writer.WriteStartObject();
        writer.WriteNumber(IdProperty, id);
        writer.WriteString(NameProperty, gameObject.Name);
        if (gameObject.Parent is GameObject parent)
        {
            writer.WriteNumber(ParentProperty, ids[parent]);
        }
        else
        {
            writer.WriteNull(ParentProperty);
        }

        WriteNumbers(writer, PositionProperty, [transform.Position.X, transform.Position.Y, transform.Position.Z], context, "la posición");
        WriteNumbers(writer, RotationProperty, [rotation.X, rotation.Y, rotation.Z, rotation.W], context, "la rotación");
        Vector3 degrees = transform.RotationDegrees;
        WriteNumbers(writer, RotationDegreesProperty, [degrees.X, degrees.Y, degrees.Z], context, "la rotación en grados");
        WriteNumbers(writer, ScaleProperty, [transform.Scale.X, transform.Scale.Y, transform.Scale.Z], context, "la escala");

        // Los textos que se escriben aquí salen de listas fijas de palabras en minúsculas, salvo la ruta de la textura,
        // que se escapa (ver FormatText).
        var components = new List<string>();
        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (Component component in gameObject.Components)
        {
            string type = component switch
            {
                MeshRenderer => MeshRendererType,
                Light => LightType,
                _ => throw new SceneFileException(
                    $"{context} no se puede guardar: tiene un componente de tipo {component.GetType().Name}, que aún no se sabe guardar."),
            };

            if (!types.Add(type))
            {
                throw new SceneFileException($"{context} no se puede guardar: tiene más de un {type}.");
            }

            if (component is MeshRenderer meshRenderer)
            {
                string mesh = DescribeMesh(meshRenderer, context, sceneDirectory);

                Material material = meshRenderer.Material;

                // Sin textura no se escribe nada: el archivo de una escena sin texturas no cambia de aspecto.
                string texture = material.TexturePath is string texturePath
                    ? $", \"{TextureProperty}\": {FormatText(ToStoredPath(texturePath, sceneDirectory))}"
                    : string.Empty;
                components.Add(
                    $"{{ \"{TypeProperty}\": \"{MeshRendererType}\", {mesh}, " +
                    $"\"{ColorProperty}\": {FormatNumbers(material.Color, context, "el color del material")}, " +
                    $"\"{GlossinessProperty}\": {FormatNumber(material.Glossiness, context, "el brillo")}{texture}" +
                    $"{DescribeAppearance(meshRenderer, context)} }}");
            }
            else if (component is Light light)
            {
                string kind = light.Kind == LightKind.Directional ? DirectionalKind : PointKind;
                components.Add(
                    $"{{ \"{TypeProperty}\": \"{LightType}\", \"{KindProperty}\": \"{kind}\", " +
                    $"\"{ColorProperty}\": {FormatNumbers(light.Color, context, "el color de la luz")}, " +
                    $"\"{IntensityProperty}\": {FormatNumber(light.Intensity, context, "la intensidad")}, " +
                    $"\"{RangeProperty}\": {FormatNumber(light.Range, context, "el alcance")}" +
                    $"{(light.CastsShadows ? $", \"{ShadowsProperty}\": true" : string.Empty)} }}");
            }
        }

        // En una sola línea, como los números: un componente se lee de un vistazo.
        writer.WritePropertyName(ComponentsProperty);
        writer.WriteRawValue($"[{string.Join(", ", components)}]");
        writer.WriteEndObject();
    }

    /// <summary>Una lista de números en una sola línea, como <c>[0, 0.5, 0]</c>: más fácil de leer que uno por línea.</summary>
    private static void WriteNumbers(Utf8JsonWriter writer, string property, float[] values, string context, string what)
    {
        writer.WritePropertyName(property);
        writer.WriteRawValue(FormatNumbers(values, context, what));
    }

    private static string FormatNumbers(Vector3 value, string context, string what) =>
        FormatNumbers([value.X, value.Y, value.Z], context, what);

    private static string FormatNumbers(float[] values, string context, string what)
    {
        if (!Array.TrueForAll(values, float.IsFinite))
        {
            throw new SceneFileException($"{context} no se puede guardar: {what} tiene un valor que no es un número finito.");
        }

        return $"[{string.Join(", ", values.Select(FormatFloat))}]";
    }

    private static string FormatNumber(float value, string context, string what) =>
        float.IsFinite(value)
            ? FormatFloat(value)
            : throw new SceneFileException($"{context} no se puede guardar: {what} no es un número finito.");

    // "R": el texto más corto que, al leerlo, da exactamente el mismo número. Y con punto decimal siempre.
    private static string FormatFloat(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Un texto entre comillas, con las comillas, las barras y los caracteres de control escapados; los acentos, tal cual.</summary>
    private static string FormatText(string text) =>
        $"\"{JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";

    /// <summary>
    /// La ruta de un archivo que usa la escena (una textura o un modelo) tal como se escribe: relativa a la carpeta de la
    /// escena y con barras '/' (que valen en cualquier sistema) si están en la misma unidad; si no, o si no hay carpeta, la
    /// ruta completa.
    /// </summary>
    private static string ToStoredPath(string path, string? sceneDirectory)
    {
        if (sceneDirectory is null)
        {
            return path;
        }

        // Si están en unidades distintas, GetRelativePath devuelve la ruta completa.
        string relative = Path.GetRelativePath(sceneDirectory, Path.GetFullPath(path));
        return Path.IsPathRooted(relative) ? path : relative.Replace('\\', '/');
    }

    /// <summary>
    /// Las propiedades de la malla de un <c>MeshRenderer</c>: <c>"mesh": "cube"</c> para una forma básica, o el modelo, la
    /// malla y la parte de la que sale. Un objeto cuyo modelo no se pudo leer conserva su referencia y se guarda con ella.
    /// </summary>
    private static string DescribeMesh(MeshRenderer meshRenderer, string context, string? sceneDirectory)
    {
        if (BuiltinMeshes.TryGetKey(meshRenderer.Mesh, out string? meshKey))
        {
            return $"\"{MeshProperty}\": \"{meshKey}\"";
        }

        if (meshRenderer.Source is ModelMeshReference source)
        {
            return $"\"{ModelProperty}\": {FormatText(ToStoredPath(source.ModelPath, sceneDirectory))}, " +
                   $"\"{ModelMeshProperty}\": {source.Mesh}, \"{ModelPrimitiveProperty}\": {source.Primitive}";
        }

        throw new SceneFileException($"{context} no se puede guardar: su malla no es una forma básica ni sale de un modelo.");
    }

    private static SceneLoadResult ReadScene(JsonElement root, ReadState state)
    {
        const string context = "El archivo";
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new SceneFileException("El archivo no contiene una escena: debería empezar con '{'.");
        }

        Dictionary<string, JsonElement> properties = ReadProperties(root, context, SceneProperties);

        if (!properties.TryGetValue(FormatProperty, out JsonElement format) ||
            format.ValueKind != JsonValueKind.String ||
            !format.ValueEquals(FormatName))
        {
            throw new SceneFileException($"No es una escena de {EngineInfo.Name}: le falta \"{FormatProperty}\": \"{FormatName}\".");
        }

        int version = ReadInteger(Require(properties, VersionProperty, context), context, "la versión");
        if (version > FormatVersion)
        {
            throw new SceneFileException(
                $"La escena usa la versión {version} del formato, más nueva que esta versión de {EngineInfo.Name}, que lee hasta la {FormatVersion}.");
        }

        if (version < 1)
        {
            throw new SceneFileException($"La versión del formato ({version}) no es válida.");
        }

        JsonElement objects = Require(properties, ObjectsProperty, context);
        if (objects.ValueKind != JsonValueKind.Array)
        {
            throw new SceneFileException($"\"{ObjectsProperty}\" debe ser una lista entre corchetes.");
        }

        int count = objects.GetArrayLength();
        if (count > MaxObjects)
        {
            throw new SceneFileException($"La escena tiene {count} objetos y el máximo es {MaxObjects}.");
        }

        var scene = new GameScene();

        // Las escenas de la versión 1 no tienen luz ambiente: se quedan con la de una escena nueva.
        if (properties.TryGetValue(AmbientProperty, out JsonElement ambient))
        {
            scene.AmbientColor = ReadColor(ambient, context, "la luz ambiente");
        }

        var byId = new Dictionary<int, (GameObject Object, int Depth)>(count);
        int index = 0;
        foreach (JsonElement element in objects.EnumerateArray())
        {
            index++;
            ReadObject(element, index, scene, byId, state);
        }

        return new SceneLoadResult(scene, state.Warnings);
    }

    private static void ReadObject(
        JsonElement element,
        int index,
        GameScene scene,
        Dictionary<int, (GameObject Object, int Depth)> byId,
        ReadState state)
    {
        string context = $"Objeto {index} de la lista";
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new SceneFileException($"{context}: debería ser un objeto entre llaves.");
        }

        Dictionary<string, JsonElement> properties = ReadProperties(element, context, ObjectProperties);

        int id = ReadInteger(Require(properties, IdProperty, context), context, "el id");
        if (id < 1)
        {
            throw new SceneFileException($"{context}: el id ({id}) debe ser mayor que 0.");
        }

        if (byId.ContainsKey(id))
        {
            throw new SceneFileException($"{context}: el id {id} está repetido.");
        }

        string name = ReadText(Require(properties, NameProperty, context), context, "el nombre");
        if (DescribeNameProblem(name) is string nameProblem)
        {
            throw new SceneFileException($"{context}: {nameProblem}.");
        }

        context = $"{context} ('{name}')";
        (GameObject? parent, int depth) = ReadParent(Require(properties, ParentProperty, context), id, context, byId);

        Vector3 position = ToVector3(ReadNumbers(Require(properties, PositionProperty, context), 3, context, "la posición"));
        Quaternion rotation = ReadRotation(Require(properties, RotationProperty, context), context);
        Vector3 degrees = properties.TryGetValue(RotationDegreesProperty, out JsonElement degreesElement)
            ? ReadDegrees(degreesElement, rotation, context, state.Warnings)
            : EulerAngles.FromQuaternion(rotation);
        Vector3 scale = ToVector3(ReadNumbers(Require(properties, ScaleProperty, context), 3, context, "la escala"));
        ComponentData components = ReadComponents(Require(properties, ComponentsProperty, context), context, state);

        // Todo está comprobado: ahora se crea el objeto.
        GameObject gameObject = scene.CreateObject(name);
        if (parent is not null)
        {
            // Los valores del archivo ya son relativos al padre: no hay que recalcularlos.
            gameObject.SetParent(parent, keepWorldTransform: false);
        }

        gameObject.Transform.Restore(new TransformState(position, rotation, degrees, scale));
        if (components.Mesh is not null)
        {
            gameObject.AddComponent(new MeshRenderer(components.Mesh, components.Source)).Material.Restore(components.Material);
        }

        if (components.Light is LightState lightState)
        {
            var light = new Light(lightState.Kind);
            light.Restore(lightState);
            gameObject.AddComponent(light);
        }

        byId.Add(id, (gameObject, depth));
    }

    private static (GameObject? Parent, int Depth) ReadParent(
        JsonElement element,
        int id,
        string context,
        Dictionary<int, (GameObject Object, int Depth)> byId)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return (null, 1);
        }

        int parentId = ReadInteger(element, context, "el padre");
        if (parentId == id)
        {
            throw new SceneFileException($"{context}: no puede ser su propio padre.");
        }

        if (!byId.TryGetValue(parentId, out (GameObject Object, int Depth) parent))
        {
            throw new SceneFileException($"{context}: su padre (id {parentId}) no aparece antes que él en la lista.");
        }

        int depth = parent.Depth + 1;
        if (depth > MaxHierarchyDepth)
        {
            throw new SceneFileException($"{context}: la jerarquía tiene más de {MaxHierarchyDepth} niveles.");
        }

        return (parent.Object, depth);
    }

    private static Quaternion ReadRotation(JsonElement element, string context)
    {
        float[] values = ReadNumbers(element, 4, context, "la rotación");
        var rotation = new Quaternion(values[0], values[1], values[2], values[3]);

        float lengthSquared = rotation.LengthSquared();
        if (lengthSquared < MinQuaternionLengthSquared)
        {
            throw new SceneFileException($"{context}: la rotación (0, 0, 0, 0) no es un giro válido.");
        }

        return MathF.Abs(lengthSquared - 1f) > UnitQuaternionTolerance ? Quaternion.Normalize(rotation) : rotation;
    }

    /// <summary>
    /// Los grados se guardan para que un 200 no vuelva como -160 (ver <see cref="Transform.RotationDegrees"/>). Si no
    /// describen el mismo giro que el cuaternión, por ejemplo porque el archivo se editó a mano, manda el cuaternión.
    /// </summary>
    private static Vector3 ReadDegrees(JsonElement element, Quaternion rotation, string context, List<string> warnings)
    {
        Vector3 degrees = ToVector3(ReadNumbers(element, 3, context, "la rotación en grados"));
        float match = MathF.Abs(Quaternion.Dot(Quaternion.Normalize(rotation), EulerAngles.ToQuaternion(degrees)));
        if (match >= 1f - RotationMismatchTolerance)
        {
            return degrees;
        }

        Vector3 fromRotation = EulerAngles.FromQuaternion(rotation);
        warnings.Add(FormattableString.Invariant(
            $"{context}: los grados guardados ({degrees.X:0.##}, {degrees.Y:0.##}, {degrees.Z:0.##}) no corresponden a su rotación; ") +
            FormattableString.Invariant($"se usan los de la rotación ({fromRotation.X:0.##}, {fromRotation.Y:0.##}, {fromRotation.Z:0.##})."));
        return fromRotation;
    }

    /// <summary>Lo que dicen los componentes de un objeto, ya comprobado.</summary>
    /// <param name="Mesh">La malla, o <c>null</c> si no tiene <c>MeshRenderer</c>.</param>
    /// <param name="Source">El modelo del que sale la malla, o <c>null</c> si es una forma básica.</param>
    /// <param name="Material">El material de esa malla.</param>
    /// <param name="Light">La luz, o <c>null</c> si no tiene.</param>
    private readonly record struct ComponentData(MeshData? Mesh, ModelMeshReference? Source, MaterialState Material, LightState? Light);

    /// <summary>
    /// Los componentes de un objeto: como mucho un <c>MeshRenderer</c> y una <c>Light</c>. Las propiedades que faltan toman
    /// su valor por defecto: así un archivo de la versión 1, sin materiales, se lee como antes.
    /// </summary>
    private static ComponentData ReadComponents(JsonElement element, string context, ReadState state)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new SceneFileException($"{context}: \"{ComponentsProperty}\" debe ser una lista entre corchetes.");
        }

        var data = new ComponentData(null, null, new Material().Capture(), null);
        bool hasMeshRenderer = false;
        int number = 0;
        foreach (JsonElement component in element.EnumerateArray())
        {
            number++;
            string componentContext = $"{context}, componente {number}";
            if (component.ValueKind != JsonValueKind.Object)
            {
                throw new SceneFileException($"{componentContext}: debería ser un objeto entre llaves.");
            }

            Dictionary<string, JsonElement> properties = ReadProperties(component, componentContext, AnyComponentProperties);
            string type = ReadText(Require(properties, TypeProperty, componentContext), componentContext, "el tipo");

            // Una lista cerrada: el archivo elige entre los componentes que el motor conoce, nunca crea uno cualquiera.
            switch (type)
            {
                case MeshRendererType:
                    RejectOtherProperties(properties, MeshRendererProperties, componentContext, type);
                    if (hasMeshRenderer)
                    {
                        throw new SceneFileException($"{componentContext}: el objeto ya tiene un {MeshRendererType}.");
                    }

                    hasMeshRenderer = true;
                    (MeshData mesh, ModelMeshReference? source) = ReadMesh(properties, componentContext, state);
                    data = data with
                    {
                        Mesh = mesh,
                        Source = source,
                        Material = ReadMaterial(properties, componentContext, state, source),
                    };
                    break;

                case LightType:
                    RejectOtherProperties(properties, LightProperties, componentContext, type);
                    if (data.Light is not null)
                    {
                        throw new SceneFileException($"{componentContext}: el objeto ya tiene una {LightType}.");
                    }

                    data = data with { Light = ReadLight(properties, componentContext) };
                    break;

                default:
                    throw new SceneFileException(
                        $"{componentContext}: tipo de componente desconocido \"{Quote(type)}\" (se admiten: {MeshRendererType}, {LightType}).");
            }
        }

        return data;
    }

    /// <summary>Cada tipo de componente admite solo sus propiedades: un "range" en un MeshRenderer es una errata.</summary>
    private static void RejectOtherProperties(Dictionary<string, JsonElement> properties, string[] allowed, string context, string type)
    {
        foreach (string name in properties.Keys)
        {
            if (!allowed.Contains(name, StringComparer.Ordinal))
            {
                throw new SceneFileException($"{context}: un {type} no tiene la propiedad \"{name}\".");
            }
        }
    }

    /// <summary>
    /// La malla de un <c>MeshRenderer</c>: una forma básica (<c>"mesh"</c>) o una parte de un modelo (<c>"model"</c>,
    /// <c>"modelMesh"</c> y <c>"modelPrimitive"</c>). Si el modelo no se puede leer o ya no tiene esa parte, la escena se
    /// abre igual: el objeto se ve con <see cref="ModelPlaceholder"/>, conserva su referencia y se avisa una vez por modelo.
    /// </summary>
    private static (MeshData Mesh, ModelMeshReference? Source) ReadMesh(Dictionary<string, JsonElement> properties, string context, ReadState state)
    {
        bool hasMesh = properties.TryGetValue(MeshProperty, out JsonElement meshElement);
        bool hasModel = properties.TryGetValue(ModelProperty, out JsonElement modelElement);
        if (hasMesh == hasModel)
        {
            throw new SceneFileException(
                $"{context}: un {MeshRendererType} necesita \"{MeshProperty}\" (una forma básica) o \"{ModelProperty}\" (un modelo), y solo uno de los dos.");
        }

        if (hasMesh)
        {
            if (properties.ContainsKey(ModelMeshProperty) || properties.ContainsKey(ModelPrimitiveProperty))
            {
                throw new SceneFileException($"{context}: \"{ModelMeshProperty}\" y \"{ModelPrimitiveProperty}\" solo tienen sentido con \"{ModelProperty}\".");
            }

            string key = ReadText(meshElement, context, "la malla");
            return BuiltinMeshes.TryGet(key, out MeshData? builtin)
                ? (builtin, null)
                : throw new SceneFileException($"{context}: malla desconocida \"{Quote(key)}\" (se admiten: {string.Join(", ", BuiltinMeshes.Keys)}).");
        }

        string modelPath = ReadFilePath(modelElement, state.SceneDirectory, context, ModelSubject, ModelPaths.DescribeProblem);
        int meshIndex = ReadIndexNumber(Require(properties, ModelMeshProperty, context), context, "la malla del modelo");
        int primitiveIndex = ReadIndexNumber(Require(properties, ModelPrimitiveProperty, context), context, "la parte de la malla del modelo");
        var source = new ModelMeshReference(modelPath, meshIndex, primitiveIndex);

        if (state.Models is null)
        {
            throw new SceneFileException($"{context}: usa el modelo '{modelPath}', y aquí no se pueden leer modelos.");
        }

        ModelLoadResult result = state.Models(modelPath);
        if (result.Model is not ModelData model)
        {
            state.WarnOnce(modelPath, $"No se pudo leer un modelo de la escena; sus objetos se ven como cubos con un tablero magenta. {result.Problem}");
            return (ModelPlaceholder.Mesh, source);
        }

        if (meshIndex < model.Meshes.Count && primitiveIndex < model.Meshes[meshIndex].Primitives.Count &&
            model.Meshes[meshIndex].Primitives[primitiveIndex] is MeshData mesh)
        {
            return (mesh, source);
        }

        state.WarnOnce(
            $"{modelPath}|{meshIndex}|{primitiveIndex}",
            $"{context}: el modelo '{modelPath}' ya no tiene la parte {primitiveIndex} de su malla {meshIndex} (¿cambió el archivo?); " +
            "se ve como un cubo con un tablero magenta.");
        return (ModelPlaceholder.Mesh, source);
    }

    private static int ReadIndexNumber(JsonElement element, string context, string what)
    {
        int value = ReadInteger(element, context, what);
        return value >= 0 ? value : throw new SceneFileException($"{context}: {what} ({value}) no puede ser negativa.");
    }

    private static MaterialState ReadMaterial(Dictionary<string, JsonElement> properties, string context, ReadState state, ModelMeshReference? source)
    {
        Vector3 color = properties.TryGetValue(ColorProperty, out JsonElement colorElement)
            ? ReadColor(colorElement, context, "el color del material")
            : Material.DefaultColor;
        float glossiness = properties.TryGetValue(GlossinessProperty, out JsonElement glossinessElement)
            ? ReadNumberInRange(glossinessElement, 0f, 1f, context, "el brillo")
            : Material.DefaultGlossiness;
        string? texturePath = properties.TryGetValue(TextureProperty, out JsonElement textureElement)
            ? ReadFilePath(textureElement, state.SceneDirectory, context, TextureSubject, TexturePaths.DescribeProblem)
            : null;
        ModelTextureReference? modelTexture = ReadModelTexture(properties, ModelTextureProperty, context, state, source, "la textura del modelo");
        if (texturePath is not null && modelTexture is not null)
        {
            throw new SceneFileException($"{context}: un material tiene una sola textura: \"{TextureProperty}\" o \"{ModelTextureProperty}\", no las dos.");
        }

        Vector3 emission = properties.TryGetValue(EmissionProperty, out JsonElement emissionElement)
            ? ReadColor(emissionElement, context, "la emisión del material")
            : Vector3.Zero;
        ModelTextureReference? emissionTexture =
            ReadModelTexture(properties, ModelEmissionTextureProperty, context, state, source, "la imagen de la emisión del modelo");
        bool doubleSided = properties.TryGetValue(DoubleSidedProperty, out JsonElement sidedElement) && ReadBoolean(sidedElement, context, "la doble cara");
        float? cutoff = properties.TryGetValue(AlphaCutoffProperty, out JsonElement cutoffElement)
            ? ReadNumberInRange(cutoffElement, 0f, 1f, context, "el recorte")
            : null;
        return new MaterialState(color, glossiness, texturePath, modelTexture, emission, emissionTexture, doubleSided, cutoff);
    }

    /// <summary>
    /// Una textura del modelo de la parte (<c>"modelTexture"</c> o <c>"modelEmissionTexture"</c>): solo tiene sentido con
    /// <c>"model"</c>. Si el modelo se leyó y ya no tiene esa textura (porque el archivo cambió), se avisa una vez y el
    /// material se queda sin ella; si el modelo no se pudo leer, se conserva (ya se ve como el cubo de aviso).
    /// </summary>
    private static ModelTextureReference? ReadModelTexture(
        Dictionary<string, JsonElement> properties, string property, string context, ReadState state, ModelMeshReference? source, string what)
    {
        if (!properties.TryGetValue(property, out JsonElement element))
        {
            return null;
        }

        if (source is null)
        {
            throw new SceneFileException($"{context}: \"{property}\" solo tiene sentido con \"{ModelProperty}\".");
        }

        int index = ReadIndexNumber(element, context, what);
        if (state.Models?.Invoke(source.ModelPath).Model is ModelData model && index >= model.Textures.Count)
        {
            state.WarnOnce(
                $"{source.ModelPath}|textura {index}",
                $"{context}: el modelo '{source.ModelPath}' ya no tiene la textura {index} (¿cambió el archivo?); se ve sin ella.");
            return null;
        }

        return new ModelTextureReference(source.ModelPath, index);
    }

    private static bool ReadBoolean(JsonElement element, string context, string what) => element.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new SceneFileException($"{context}: {what} debe ser true o false."),
    };

    /// <summary>
    /// Lo que el formato 5 añade al material, solo si no es lo de siempre: así una escena sin modelos no cambia. Las
    /// texturas de un modelo se guardan por número, y solo pueden ser del modelo de la propia parte.
    /// </summary>
    private static string DescribeAppearance(MeshRenderer meshRenderer, string context)
    {
        Material material = meshRenderer.Material;
        var text = new StringBuilder();
        string? Texture(ModelTextureReference? reference, string property)
        {
            if (reference is null)
            {
                return null;
            }

            if (meshRenderer.Source is not ModelMeshReference source || !string.Equals(source.ModelPath, reference.ModelPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new SceneFileException($"{context} no se puede guardar: su material usa una textura de un modelo que no es el suyo.");
            }

            return $", \"{property}\": {reference.Texture.ToString(CultureInfo.InvariantCulture)}";
        }

        text.Append(Texture(material.ModelTexture, ModelTextureProperty));
        if (material.Emission != Vector3.Zero)
        {
            text.Append($", \"{EmissionProperty}\": {FormatNumbers(material.Emission, context, "la emisión")}");
        }

        text.Append(Texture(material.EmissionTexture, ModelEmissionTextureProperty));
        if (material.DoubleSided)
        {
            text.Append($", \"{DoubleSidedProperty}\": true");
        }

        if (material.AlphaCutoff is float cutoff)
        {
            text.Append($", \"{AlphaCutoffProperty}\": {FormatNumber(cutoff, context, "el recorte")}");
        }

        return text.ToString();
    }

    /// <summary>
    /// La ruta de un archivo que usa la escena (una textura o un modelo): completa (<c>C:\carpeta\imagen.png</c>) o relativa
    /// a la carpeta de la escena (<c>texturas/imagen.png</c>). Como la escena pudo escribirla cualquiera, la ruta que
    /// resulta pasa las mismas reglas que una elegida en el editor (ver <see cref="LocalFilePaths"/>): nunca otro equipo
    /// de la red, un dispositivo o un nombre reservado. Aquí no se abre el archivo.
    /// </summary>
    private static string ReadFilePath(
        JsonElement element, string? sceneDirectory, string context, FileSubject subject, Func<string?, string?> describeProblem)
    {
        string text = ReadText(element, context, subject.Name);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new SceneFileException($"{context}: la ruta {subject.Of} está vacía.");
        }

        string candidate;
        if (Path.IsPathFullyQualified(text))
        {
            candidate = text;
        }
        else if (Path.IsPathRooted(text))
        {
            // "\imagen.png" o "C:imagen.png": dependen de la unidad o de la carpeta en la que esté el programa.
            throw new SceneFileException(
                $"{context}: {subject.Name} \"{Quote(text)}\" tiene una ruta a medias: tiene que ser completa " +
                $"(C:\\carpeta\\{subject.Example}) o relativa a la carpeta de la escena (carpeta/{subject.Example}).");
        }
        else if (sceneDirectory is null)
        {
            throw new SceneFileException(
                $"{context}: {subject.Name} \"{Quote(text)}\" tiene una ruta relativa, y esta escena no viene de una carpeta desde la que buscarla.");
        }
        else
        {
            candidate = Path.Join(sceneDirectory, text);
        }

        // Dos veces: antes de pedirle a Windows la ruta completa (que no reciba cualquier cosa) y después (que lo que
        // resulte de resolver los ".." también sirva).
        string full;
        try
        {
            full = describeProblem(candidate) is null ? Path.GetFullPath(candidate) : candidate;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new SceneFileException($"{context}: {subject.Name} \"{Quote(text)}\" no tiene una ruta válida.", ex);
        }

        return describeProblem(full) is string problem
            ? throw new SceneFileException($"{context}: {subject.Name} \"{Quote(text)}\" no sirve: {problem}.")
            : full;
    }

    /// <summary>Lo que necesita la lectura de toda la escena: de dónde viene, cómo leer modelos y los avisos.</summary>
    private sealed class ReadState(string? sceneDirectory, ModelLoader? models)
    {
        private readonly HashSet<string> _reported = new(StringComparer.OrdinalIgnoreCase);

        public string? SceneDirectory { get; } = sceneDirectory;

        public ModelLoader? Models { get; } = models;

        public List<string> Warnings { get; } = [];

        /// <summary>Un aviso por clave: un modelo que falta no repite el aviso en cada uno de sus objetos.</summary>
        public void WarnOnce(string key, string warning)
        {
            if (_reported.Add(key))
            {
                Warnings.Add(warning);
            }
        }
    }

    private static LightState ReadLight(Dictionary<string, JsonElement> properties, string context)
    {
        string kindText = ReadText(Require(properties, KindProperty, context), context, "la clase de luz");
        LightKind kind = kindText switch
        {
            DirectionalKind => LightKind.Directional,
            PointKind => LightKind.Point,
            _ => throw new SceneFileException(
                $"{context}: clase de luz desconocida \"{Quote(kindText)}\" (se admiten: {DirectionalKind}, {PointKind})."),
        };

        Vector3 color = properties.TryGetValue(ColorProperty, out JsonElement colorElement)
            ? ReadColor(colorElement, context, "el color de la luz")
            : Vector3.One;
        float intensity = properties.TryGetValue(IntensityProperty, out JsonElement intensityElement)
            ? ReadNumberInRange(intensityElement, 0f, Light.MaxIntensity, context, "la intensidad")
            : 1f;
        float range = properties.TryGetValue(RangeProperty, out JsonElement rangeElement)
            ? ReadNumberInRange(rangeElement, float.Epsilon, Light.MaxRange, context, "el alcance")
            : Light.DefaultRange;

        // Sin la propiedad (y en las versiones 1 a 5), la luz no da sombra: una escena antigua se ve como antes.
        bool shadows = properties.TryGetValue(ShadowsProperty, out JsonElement shadowsElement) && ReadBoolean(shadowsElement, context, "la sombra de la luz");
        return new LightState(kind, color, intensity, range, shadows);
    }

    private static Vector3 ReadColor(JsonElement element, string context, string what)
    {
        Vector3 color = ToVector3(ReadNumbers(element, 3, context, what));
        return Material.IsValidColor(color)
            ? color
            : throw new SceneFileException($"{context}: {what} debe tener cada componente entre 0 y 1.");
    }

    private static float ReadNumberInRange(JsonElement element, float min, float max, string context, string what)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetSingle(out float value) || !float.IsFinite(value))
        {
            throw new SceneFileException($"{context}: {what} no es un número válido: {Quote(element.GetRawText())}.");
        }

        return value >= min && value <= max
            ? value
            : throw new SceneFileException(FormattableString.Invariant($"{context}: {what} ({value}) debe estar entre {(min == float.Epsilon ? 0f : min)} y {max}."));
    }

    /// <summary>
    /// Las propiedades de un objeto JSON. Una desconocida o repetida es un error: suele ser una errata ("scael") que, si se
    /// ignorara, haría perder un valor sin avisar.
    /// </summary>
    private static Dictionary<string, JsonElement> ReadProperties(JsonElement element, string context, string[] allowed)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            string name;
            try
            {
                name = property.Name;
            }
            catch (InvalidOperationException ex)
            {
                throw new SceneFileException($"{context} tiene una propiedad cuyo nombre no es un texto válido.", ex);
            }

            if (!allowed.Contains(name, StringComparer.Ordinal))
            {
                throw new SceneFileException($"{context} tiene una propiedad desconocida: \"{Quote(name)}\".");
            }

            if (!properties.TryAdd(name, property.Value))
            {
                throw new SceneFileException($"{context} repite la propiedad \"{name}\".");
            }
        }

        return properties;
    }

    private static JsonElement Require(Dictionary<string, JsonElement> properties, string name, string context) =>
        properties.TryGetValue(name, out JsonElement value)
            ? value
            : throw new SceneFileException($"{context}: falta la propiedad \"{name}\".");

    private static int ReadInteger(JsonElement element, string context, string what) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value)
            ? value
            : throw new SceneFileException($"{context}: {what} debe ser un número entero, y es {Quote(element.GetRawText())}.");

    private static string ReadText(JsonElement element, string context, string what)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new SceneFileException($"{context}: {what} debe ser un texto entre comillas.");
        }

        try
        {
            return element.GetString()!;
        }
        catch (InvalidOperationException ex)
        {
            // Por ejemplo, "\uD800": media letra de un emoji, que no forma un carácter.
            throw new SceneFileException($"{context}: {what} no es un texto válido.", ex);
        }
    }

    private static float[] ReadNumbers(JsonElement element, int count, string context, string what)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != count)
        {
            throw new SceneFileException($"{context}: {what} debe ser una lista de {count} números entre corchetes.");
        }

        var values = new float[count];
        int i = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            // Un número enorme como 1e39 no cabe en un float: daría infinito.
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetSingle(out float value) || !float.IsFinite(value))
            {
                throw new SceneFileException($"{context}: {what} tiene un valor que no es un número válido: {Quote(item.GetRawText())}.");
            }

            values[i++] = value;
        }

        return values;
    }

    /// <returns>Qué le pasa al nombre, o <c>null</c> si se puede guardar y leer.</returns>
    private static string? DescribeNameProblem(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "el nombre está vacío";
        }

        int bytes;
        try
        {
            bytes = StrictUtf8.GetByteCount(name);
        }
        catch (EncoderFallbackException)
        {
            return "el nombre no es un texto válido";
        }

        if (bytes > MaxNameBytes)
        {
            return $"el nombre ocupa {bytes} bytes y el máximo es {MaxNameBytes}";
        }

        if (name.Any(char.IsControl))
        {
            return "el nombre tiene caracteres de control (saltos de línea, tabuladores...)";
        }

        return null;
    }

    private static string DescribeLocation(JsonException ex) =>
        ex.LineNumber is long line && ex.BytePositionInLine is long position
            ? $" (línea {line + 1}, posición {position + 1})"
            : string.Empty;

    /// <summary>Un trozo del archivo para citarlo en un mensaje: corto y sin caracteres de control.</summary>
    private static string Quote(string text)
    {
        string clean = new(text.Select(c => char.IsControl(c) ? '?' : c).ToArray());
        return clean.Length <= MaxQuotedLength ? clean : string.Concat(clean.AsSpan(0, MaxQuotedLength), "...");
    }

    private static Vector3 ToVector3(float[] values) => new(values[0], values[1], values[2]);

    private static bool IsFinite(Quaternion value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
}
