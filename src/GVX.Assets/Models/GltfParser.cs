using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using GVX.Engine.Geometry;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Assets.Models;

/// <summary>
/// El trabajo de <see cref="GltfReader"/> sobre el JSON ya leído: búferes, vistas, accesores, mallas y nodos. Cada
/// método comprueba lo que lee y explica el problema con el lugar del archivo donde está ("el nodo 3", "el accesor 5").
/// </summary>
internal sealed partial class GltfParser
{
    // Tipos de número de los accesores (los valores de OpenGL).
    private const int SignedByte = 5120;
    private const int UnsignedByte = 5121;
    private const int SignedShort = 5122;
    private const int UnsignedShort = 5123;
    private const int UnsignedInt = 5125;
    private const int Float = 5126;

    // Modos de dibujo de una parte de malla.
    private const int PointsMode = 0;
    private const int LineStripMode = 3;
    private const int TrianglesMode = 4;
    private const int TriangleStripMode = 5;
    private const int TriangleFanMode = 6;

    private const float MatrixTolerance = 1e-5f;

    // Prefijos de las extensiones que solo cambian el aspecto del modelo (materiales, texturas, luces y metadatos): sin
    // ellas se puede importar la forma. Las que se leen están en SupportedAppearanceExtensions.
    private static readonly string[] AppearanceOnlyExtensions =
        ["KHR_materials_", "KHR_texture_", "KHR_lights_", "EXT_texture_", "EXT_lights_", "MSFT_texture_", "KHR_xmp"];
    private const float MinRotationLength = 1e-6f;

    private readonly JsonElement _root;
    private readonly ReadOnlyMemory<byte>? _binaryChunk;
    private readonly GltfResourceReader? _readResource;
    private readonly List<ReadOnlyMemory<byte>> _buffers = [];
    private readonly List<BufferView> _views = [];
    private readonly List<string> _warnings = [];
    private JsonElement[] _accessors = [];
    private int _vertexBudget = GltfReader.MaxVertices;
    private int _indexBudget = GltfReader.MaxIndices;

    // Cuántas cosas se descartaron, para avisar una sola vez de cada clase.
    private int _skippedPointsAndLines;
    private int _skippedWithoutPositions;
    private int _skippedWithoutTriangles;
    private int _morphTargets;
    private int _invalidNormals;
    private int _invalidTexCoordsOrColors;

    public GltfParser(JsonElement root, ReadOnlyMemory<byte>? binaryChunk, GltfResourceReader? readResource)
    {
        _root = root;
        _binaryChunk = binaryChunk;
        _readResource = readResource;
    }

    private readonly record struct BufferView(ReadOnlyMemory<byte> Data, int? Stride);

    private readonly record struct Accessor(
        int? View, int Offset, int ComponentType, bool Normalized, int Count, int Components, string Type, JsonElement? Sparse);

    public ModelData Parse()
    {
        if (_root.ValueKind != JsonValueKind.Object)
        {
            throw new ModelFileException("No es un glTF válido: debería empezar con '{'.");
        }

        CheckAsset();
        CheckExtensions();
        LoadBuffers();
        LoadBufferViews();
        _accessors = [.. OptionalArray(_root, "accessors", "El modelo")];
        ReadAppearance();

        List<ModelMesh> meshes = ReadMeshes();
        List<(ModelNode Node, IReadOnlyList<int> Children)> nodes = ReadNodes(meshes.Count);
        List<int> roots = ReadRoots(nodes.Count, ParentsOf(nodes));
        CheckDepth(nodes, roots);
        WarnAboutIgnoredParts(meshes, nodes, roots);

        return new ModelData(meshes, [.. nodes.Select(n => n.Node)], roots, _warnings, _materials, _textures, _images);
    }

    // ---------------------------------------------------------------- Cabecera y extensiones

    private void CheckAsset()
    {
        JsonElement asset = RequireObject(_root, "asset", "El modelo");
        string version = ReadString(Require(asset, "version", "El modelo"), "El modelo", "la versión");
        if (!TryParseVersion(version, out int major, out _))
        {
            throw new ModelFileException($"El modelo dice ser de la versión \"{Quote(version)}\" de glTF, que no es un número de versión.");
        }

        if (major != 2)
        {
            throw new ModelFileException($"El modelo es de la versión {Quote(version)} de glTF, y solo se lee la 2.");
        }

        if (asset.TryGetProperty("minVersion", out JsonElement minElement))
        {
            string min = ReadString(minElement, "El modelo", "la versión mínima");
            if (!TryParseVersion(min, out int minMajor, out int minMinor) || minMajor != 2 || minMinor > 0)
            {
                throw new ModelFileException($"El modelo necesita la versión {Quote(min)} de glTF, y solo se lee la 2.0.");
            }
        }
    }

    private static bool TryParseVersion(string text, out int major, out int minor)
    {
        major = 0;
        minor = 0;
        string[] parts = text.Split('.');
        return parts.Length == 2 && int.TryParse(parts[0], out major) && int.TryParse(parts[1], out minor);
    }

    /// <summary>
    /// Las extensiones "necesarias" que el modelo no puede perder. Las que solo cambian su aspecto (materiales, texturas,
    /// luces), que de momento se ignora, no impiden importar su forma: se avisa. Las demás cambian cómo se leen las mallas
    /// (por ejemplo, comprimidas): sin ellas no se puede leer el modelo.
    /// </summary>
    private void CheckExtensions()
    {
        List<string> required = ReadStringList("extensionsRequired");
        string[] blocking = [.. required.Where(name => !AppearanceOnlyExtensions.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))];
        if (blocking.Length > 0)
        {
            string hint = blocking.Any(name => name is "KHR_draco_mesh_compression" or "EXT_meshopt_compression")
                ? " Sus mallas están comprimidas: se puede exportar de nuevo sin comprimir."
                : blocking.Contains("KHR_mesh_quantization")
                    ? " Sus mallas están cuantizadas (guardadas con números enteros): se puede exportar de nuevo sin cuantizar."
                    : string.Empty;
            throw new ModelFileException(
                $"El modelo necesita extensiones de glTF que no se saben leer: {string.Join(", ", blocking.Select(Quote))}.{hint}");
        }

        string[] ignored = [.. required.Where(name => !SupportedAppearanceExtensions.Contains(name))];
        if (ignored.Length > 0)
        {
            _warnings.Add(
                $"El modelo pide extensiones de glTF para su aspecto que no se leen: {string.Join(", ", ignored.Select(Quote))}. " +
                "Se importa sin ellas.");
        }

        string[] used = [.. ReadStringList("extensionsUsed").Where(name => !required.Contains(name) && !SupportedAppearanceExtensions.Contains(name))];
        if (used.Length > 0)
        {
            _warnings.Add($"El modelo usa extensiones de glTF que se ignoran: {string.Join(", ", used.Select(Quote))}.");
        }
    }

    private List<string> ReadStringList(string property)
    {
        var list = new List<string>();
        foreach (JsonElement item in OptionalArray(_root, property, "El modelo"))
        {
            list.Add(ReadString(item, "El modelo", $"\"{property}\""));
        }

        return list;
    }

    // ---------------------------------------------------------------- Búferes y vistas

    private void LoadBuffers()
    {
        long total = 0;
        int index = 0;
        foreach (JsonElement buffer in OptionalArray(_root, "buffers", "El modelo"))
        {
            string context = $"El búfer {index}";
            RequireObject(buffer, context);
            int byteLength = ReadInt(Require(buffer, "byteLength", context), context, "su tamaño", 1, int.MaxValue);
            total += byteLength;
            if (total > GltfReader.MaxBufferBytes)
            {
                throw new ModelFileException(
                    $"Los datos del modelo ocupan más de {GltfReader.MaxBufferBytes / (1024 * 1024)} MB, el máximo que se lee.");
            }

            byte[]? owned = null;
            ReadOnlyMemory<byte> data;
            if (!buffer.TryGetProperty("uri", out JsonElement uriElement))
            {
                if (index != 0 || _binaryChunk is null)
                {
                    throw new ModelFileException($"{context} no dice de dónde salen sus datos.");
                }

                data = _binaryChunk.Value;
            }
            else
            {
                owned = LoadUri(ReadString(uriElement, context, "su dirección"), context, byteLength);
                data = owned;
            }

            if (data.Length < byteLength)
            {
                throw new ModelFileException($"{context} dice medir {byteLength} bytes y sus datos tienen {data.Length}.");
            }

            _buffers.Add(data[..byteLength]);
            index++;
        }
    }

    private byte[] LoadUri(string uri, string context, int byteLength)
    {
        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            int comma = uri.IndexOf(',');
            if (comma < 0 || !uri[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            {
                throw new ModelFileException($"{context} lleva sus datos dentro del texto, pero no en base64.");
            }

            // En base64, cada 4 letras son 3 bytes: se comprueba antes de reservar memoria.
            long expected = ((long)(uri.Length - comma - 1) / 4) * 3;
            if (expected > byteLength + 3L)
            {
                throw new ModelFileException($"{context} lleva dentro del texto más datos de los que dice medir.");
            }

            try
            {
                return Convert.FromBase64String(uri[(comma + 1)..]);
            }
            catch (FormatException ex)
            {
                throw new ModelFileException($"{context} lleva dentro del texto unos datos en base64 dañados.", ex);
            }
        }

        string relative;
        try
        {
            relative = Uri.UnescapeDataString(uri);
        }
        catch (UriFormatException ex)
        {
            throw new ModelFileException($"{context} tiene una dirección que no se entiende: \"{Quote(uri)}\".", ex);
        }

        // Solo un archivo junto al modelo (o en una subcarpeta): nunca una dirección de internet ni una ruta completa.
        if (SchemePattern().IsMatch(relative) || Path.IsPathRooted(relative))
        {
            throw new ModelFileException(
                $"{context} pide el archivo \"{Quote(relative)}\": solo se leen archivos con ruta relativa a la del modelo, " +
                "nunca direcciones de internet ni rutas completas.");
        }

        if (_readResource is null)
        {
            throw new ModelFileException($"{context} está en el archivo aparte \"{Quote(relative)}\", y aquí no se puede leer.");
        }

        return _readResource(relative);
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.\\-]*:")]
    private static partial Regex SchemePattern();

    private void LoadBufferViews()
    {
        int index = 0;
        foreach (JsonElement view in OptionalArray(_root, "bufferViews", "El modelo"))
        {
            string context = $"La vista de búfer {index}";
            RequireObject(view, context);
            int buffer = ReadIndex(Require(view, "buffer", context), context, "su búfer", _buffers.Count);
            int offset = ReadOptionalInt(view, "byteOffset", context, "su desplazamiento", 0, int.MaxValue) ?? 0;
            int length = ReadInt(Require(view, "byteLength", context), context, "su tamaño", 1, int.MaxValue);
            int? stride = ReadOptionalInt(view, "byteStride", context, "su paso", 4, 252);

            if ((long)offset + length > _buffers[buffer].Length)
            {
                throw new ModelFileException($"{context} se sale de su búfer ({offset} + {length} bytes de {_buffers[buffer].Length}).");
            }

            _views.Add(new BufferView(_buffers[buffer].Slice(offset, length), stride));
            index++;
        }
    }

    // ---------------------------------------------------------------- Accesores

    private Accessor ReadAccessor(int index, string context)
    {
        string where = $"{context}: el accesor {index}";
        JsonElement accessor = index >= 0 && index < _accessors.Length ? _accessors[index] : default;
        if (accessor.ValueKind != JsonValueKind.Object)
        {
            throw new ModelFileException($"{where} no existe.");
        }

        int? view = accessor.TryGetProperty("bufferView", out JsonElement viewElement)
            ? ReadIndex(viewElement, where, "su vista de búfer", _views.Count)
            : null;
        int offset = ReadOptionalInt(accessor, "byteOffset", where, "su desplazamiento", 0, int.MaxValue) ?? 0;
        int componentType = ReadInt(Require(accessor, "componentType", where), where, "el tipo de sus números", 0, int.MaxValue);
        if (ComponentSize(componentType) == 0)
        {
            throw new ModelFileException($"{where} usa un tipo de número desconocido ({componentType}).");
        }

        bool normalized = accessor.TryGetProperty("normalized", out JsonElement normalizedElement) && ReadBool(normalizedElement, where, "\"normalized\"");
        int count = ReadInt(Require(accessor, "count", where), where, "su número de elementos", 1, int.MaxValue);
        string type = ReadString(Require(accessor, "type", where), where, "su tipo");
        int components = type switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            "MAT2" => 4,
            "MAT3" => 9,
            "MAT4" => 16,
            _ => throw new ModelFileException($"{where} tiene un tipo desconocido: \"{Quote(type)}\"."),
        };

        JsonElement? sparse = accessor.TryGetProperty("sparse", out JsonElement sparseElement) ? sparseElement : null;
        return new Accessor(view, offset, componentType, normalized, count, components, type, sparse);
    }

    private static int ComponentSize(int componentType) => componentType switch
    {
        SignedByte or UnsignedByte => 1,
        SignedShort or UnsignedShort => 2,
        UnsignedInt or Float => 4,
        _ => 0,
    };

    /// <summary>
    /// Los valores de un accesor como números de coma flotante. Los enteros normalizados se pasan a 0..1; los demás tipos
    /// enteros no se admiten aquí. Un valor que no es un número finito es un error, salvo con <paramref name="requireFinite"/>
    /// en falso: entonces lo arregla quien llama.
    /// </summary>
    private float[] ReadFloats(
        int index, string context, string what, int[] componentCounts, bool allowNormalized, int maxCount, bool requireFinite = true)
    {
        Accessor accessor = ReadAccessor(index, context);
        string where = $"{context}: {what} (accesor {index})";
        if (!componentCounts.Contains(accessor.Components) || accessor.Type.StartsWith("MAT", StringComparison.Ordinal))
        {
            throw new ModelFileException($"{where} es de tipo {accessor.Type}, y se esperaba otro.");
        }

        bool integerAllowed = allowNormalized && accessor.Normalized && accessor.ComponentType is UnsignedByte or UnsignedShort;
        if (accessor.ComponentType != Float && !integerAllowed)
        {
            throw new ModelFileException($"{where} usa un tipo de número ({accessor.ComponentType}) que no vale para esos datos.");
        }

        if (accessor.Count > maxCount)
        {
            throw new ModelFileException($"{where} tiene {accessor.Count} elementos y el máximo es {maxCount}.");
        }

        var values = new float[accessor.Count * accessor.Components];
        ReadElements(accessor, where, values, accessor.Count);
        if (accessor.Sparse is JsonElement sparse)
        {
            ApplySparse(accessor, sparse, where, values);
        }

        if (requireFinite && !Array.TrueForAll(values, float.IsFinite))
        {
            throw new ModelFileException($"{where} tiene un valor que no es un número finito.");
        }

        return values;
    }

    /// <summary>
    /// Lee los elementos de la vista del accesor; sin vista, todos son 0. Los datos dispersos van seguidos
    /// (<paramref name="packed"/>), sin el paso de la vista.
    /// </summary>
    private void ReadElements(Accessor accessor, string where, float[] values, int count, bool packed = false)
    {
        if (accessor.View is not int viewIndex)
        {
            return;
        }

        BufferView view = _views[viewIndex];
        int componentSize = ComponentSize(accessor.ComponentType);
        int elementSize = componentSize * accessor.Components;
        int stride = packed ? elementSize : view.Stride ?? elementSize;
        if (stride < elementSize)
        {
            throw new ModelFileException($"{where}: su vista avanza {stride} bytes por elemento y cada uno ocupa {elementSize}.");
        }

        long needed = accessor.Offset + ((long)stride * (count - 1)) + elementSize;
        if (needed > view.Data.Length)
        {
            throw new ModelFileException($"{where} se sale de su vista: necesita {needed} bytes y la vista tiene {view.Data.Length}.");
        }

        ReadOnlySpan<byte> data = view.Data.Span;
        for (int element = 0; element < count; element++)
        {
            int start = accessor.Offset + (element * stride);
            for (int component = 0; component < accessor.Components; component++)
            {
                values[(element * accessor.Components) + component] =
                    ReadComponent(data[(start + (component * componentSize))..], accessor.ComponentType, accessor.Normalized);
            }
        }
    }

    private static float ReadComponent(ReadOnlySpan<byte> data, int componentType, bool normalized) => componentType switch
    {
        Float => BinaryPrimitives.ReadSingleLittleEndian(data),
        UnsignedByte => normalized ? data[0] / 255f : data[0],
        UnsignedShort => normalized ? BinaryPrimitives.ReadUInt16LittleEndian(data) / 65535f : BinaryPrimitives.ReadUInt16LittleEndian(data),
        SignedByte => normalized ? MathF.Max((sbyte)data[0] / 127f, -1f) : (sbyte)data[0],
        SignedShort => normalized ? MathF.Max(BinaryPrimitives.ReadInt16LittleEndian(data) / 32767f, -1f) : BinaryPrimitives.ReadInt16LittleEndian(data),
        _ => BinaryPrimitives.ReadUInt32LittleEndian(data),
    };

    /// <summary>
    /// Un accesor "disperso" cambia solo algunos elementos: guarda cuáles (índices en orden creciente) y sus valores nuevos.
    /// </summary>
    private void ApplySparse(Accessor accessor, JsonElement sparse, string where, float[] values)
    {
        string context = $"{where}, parte dispersa";
        RequireObject(sparse, context);
        int count = ReadInt(Require(sparse, "count", context), context, "su número de elementos", 1, accessor.Count);

        JsonElement indicesElement = RequireObject(sparse, "indices", context);
        int indicesView = ReadIndex(Require(indicesElement, "bufferView", context), context, "la vista de sus índices", _views.Count);
        int indicesOffset = ReadOptionalInt(indicesElement, "byteOffset", context, "el desplazamiento de sus índices", 0, int.MaxValue) ?? 0;
        int indexType = ReadInt(Require(indicesElement, "componentType", context), context, "el tipo de sus índices", 0, int.MaxValue);
        if (indexType is not (UnsignedByte or UnsignedShort or UnsignedInt))
        {
            throw new ModelFileException($"{context}: sus índices usan un tipo de número que no vale ({indexType}).");
        }

        JsonElement valuesElement = RequireObject(sparse, "values", context);
        int valuesView = ReadIndex(Require(valuesElement, "bufferView", context), context, "la vista de sus valores", _views.Count);
        int valuesOffset = ReadOptionalInt(valuesElement, "byteOffset", context, "el desplazamiento de sus valores", 0, int.MaxValue) ?? 0;

        var indexAccessor = new Accessor(indicesView, indicesOffset, indexType, false, count, 1, "SCALAR", null);
        var indices = new float[count];
        ReadElements(indexAccessor, context, indices, count, packed: true);

        var replacementAccessor = accessor with { View = valuesView, Offset = valuesOffset, Count = count };
        var replacements = new float[count * accessor.Components];
        ReadElements(replacementAccessor, context, replacements, count, packed: true);

        long previous = -1;
        for (int i = 0; i < count; i++)
        {
            long target = (long)indices[i];
            if (target <= previous || target >= accessor.Count)
            {
                throw new ModelFileException($"{context}: sus índices tienen que ir en orden creciente y dentro del accesor.");
            }

            previous = target;
            Array.Copy(replacements, i * accessor.Components, values, target * accessor.Components, accessor.Components);
        }
    }

    /// <summary>Los índices de una parte de malla: enteros sin signo, cada uno menor que el número de vértices.</summary>
    private uint[] ReadIndices(int index, string context, int vertexCount)
    {
        Accessor accessor = ReadAccessor(index, context);
        string where = $"{context}: los índices (accesor {index})";
        if (accessor.Type != "SCALAR" || accessor.ComponentType is not (UnsignedByte or UnsignedShort or UnsignedInt) || accessor.Normalized)
        {
            throw new ModelFileException($"{where} tienen que ser enteros sin signo de tipo SCALAR.");
        }

        if (accessor.Count > _indexBudget)
        {
            throw new ModelFileException($"El modelo tiene demasiados índices: el máximo entre todas sus mallas es {GltfReader.MaxIndices}.");
        }

        if (accessor.ComponentType == UnsignedInt)
        {
            // Un float no guarda exacto un entero de 32 bits: estos se leen aparte.
            return ReadUnsignedInts(accessor, where, vertexCount);
        }

        var values = new float[accessor.Count];
        ReadElements(accessor, where, values, accessor.Count);
        if (accessor.Sparse is JsonElement sparse)
        {
            ApplySparse(accessor, sparse, where, values);
        }

        var indices = new uint[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            indices[i] = (uint)values[i];
            if (indices[i] >= vertexCount)
            {
                throw new ModelFileException($"{where}: el índice {indices[i]} apunta fuera de los {vertexCount} vértices.");
            }
        }

        return indices;
    }

    private uint[] ReadUnsignedInts(Accessor accessor, string where, int vertexCount)
    {
        if (accessor.Sparse is not null)
        {
            throw new ModelFileException($"{where} son dispersos y de 32 bits, una combinación que no se sabe leer.");
        }

        var indices = new uint[accessor.Count];
        if (accessor.View is not int viewIndex)
        {
            return indices;
        }

        BufferView view = _views[viewIndex];
        int stride = view.Stride ?? 4;
        long needed = accessor.Offset + ((long)stride * (accessor.Count - 1)) + 4;
        if (stride < 4 || needed > view.Data.Length)
        {
            throw new ModelFileException($"{where} se salen de su vista: necesitan {needed} bytes y la vista tiene {view.Data.Length}.");
        }

        ReadOnlySpan<byte> data = view.Data.Span;
        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] = BinaryPrimitives.ReadUInt32LittleEndian(data[(accessor.Offset + (i * stride))..]);
            if (indices[i] >= vertexCount)
            {
                throw new ModelFileException($"{where}: el índice {indices[i]} apunta fuera de los {vertexCount} vértices.");
            }
        }

        return indices;
    }

    // ---------------------------------------------------------------- Mallas

    private List<ModelMesh> ReadMeshes()
    {
        var meshes = new List<ModelMesh>();
        int index = 0;
        foreach (JsonElement mesh in OptionalArray(_root, "meshes", "El modelo"))
        {
            string context = $"La malla {index}";
            RequireObject(mesh, context);
            string name = ObjectNames.Fit(ReadOptionalString(mesh, "name", context), $"Malla {index}");
            var primitives = new List<MeshData?>();
            var materials = new List<int?>();
            int primitiveIndex = 0;
            foreach (JsonElement primitive in RequireArray(mesh, "primitives", context))
            {
                string where = $"{context}, parte {primitiveIndex}";
                primitives.Add(ReadPrimitive(primitive, where));

                // El material es del aspecto: uno que no existe no impide importar la parte, que queda con el de siempre.
                materials.Add(primitive.TryGetProperty("material", out JsonElement material)
                    ? Appearance(() => (int?)ReadIndex(material, where, "su material", _materials.Count), null)
                    : null);
                primitiveIndex++;
            }

            if (primitives.Count == 0)
            {
                throw new ModelFileException($"{context} no tiene ninguna parte.");
            }

            meshes.Add(new ModelMesh(name, primitives, materials.Any(m => m is not null) ? materials : null));
            index++;
        }

        return meshes;
    }

    private MeshData? ReadPrimitive(JsonElement primitive, string context)
    {
        RequireObject(primitive, context);
        JsonElement attributes = RequireObject(primitive, "attributes", context);
        int mode = ReadOptionalInt(primitive, "mode", context, "su modo de dibujo", PointsMode, TriangleFanMode) ?? TrianglesMode;
        if (primitive.TryGetProperty("targets", out _))
        {
            _morphTargets++;
        }

        if (mode <= LineStripMode)
        {
            _skippedPointsAndLines++;
            return null;
        }

        if (!attributes.TryGetProperty("POSITION", out JsonElement positionElement))
        {
            _skippedWithoutPositions++;
            return null;
        }

        int accessorCount = _accessors.Length;
        float[] positions = ReadFloats(ReadIndex(positionElement, context, "sus posiciones", accessorCount), context, "las posiciones", [3], false, GltfReader.MaxVertices);
        int vertexCount = positions.Length / 3;
        // Las posiciones deciden la forma: un valor que no es un número es un error. Las normales, las coordenadas de textura
        // y los colores solo cambian el aspecto, y algunos programas escriben valores así: se arreglan y se avisa.
        float[]? normals = ReadAttribute(attributes, "NORMAL", context, "las normales", [3], false, vertexCount, accessorCount, requireFinite: false);
        if (normals is not null && !Array.TrueForAll(normals, float.IsFinite))
        {
            normals = null;
            _invalidNormals++;
        }

        float[]? texCoords = ReadAttribute(attributes, "TEXCOORD_0", context, "las coordenadas de textura", [2], true, vertexCount, accessorCount, requireFinite: false);
        if (texCoords is not null && ReplaceNonFinite(texCoords, 2, 0f))
        {
            _invalidTexCoordsOrColors++;
        }
        int colorComponents = 0;
        float[]? colors = null;
        if (attributes.TryGetProperty("COLOR_0", out JsonElement colorElement))
        {
            int colorAccessor = ReadIndex(colorElement, context, "sus colores", accessorCount);
            colors = ReadFloats(colorAccessor, context, "los colores", [3, 4], true, GltfReader.MaxVertices, requireFinite: false);
            colorComponents = ReadAccessor(colorAccessor, context).Components;
            CheckCount(colors.Length / colorComponents, vertexCount, context, "los colores");
            if (ReplaceNonFinite(colors, colorComponents, 1f))
            {
                _invalidTexCoordsOrColors++;
            }
        }

        uint[] order = primitive.TryGetProperty("indices", out JsonElement indicesElement)
            ? ReadIndices(ReadIndex(indicesElement, context, "sus índices", accessorCount), context, vertexCount)
            : [.. Enumerable.Range(0, vertexCount).Select(i => (uint)i)];

        uint[] triangles = ToTriangles(order, mode, context);
        if (triangles.Length == 0)
        {
            _skippedWithoutTriangles++;
            return null;
        }

        _indexBudget -= triangles.Length;
        if (_indexBudget < 0)
        {
            throw new ModelFileException($"El modelo tiene demasiados índices: el máximo entre todas sus mallas es {GltfReader.MaxIndices}.");
        }

        Vertex MakeVertex(int i, Vector3 normal)
        {
            Vector3 position = new(positions[i * 3], positions[(i * 3) + 1], positions[(i * 3) + 2]);
            Vector3 color = colors is null
                ? Vector3.One
                : Vector3.Clamp(new Vector3(colors[i * colorComponents], colors[(i * colorComponents) + 1], colors[(i * colorComponents) + 2]), Vector3.Zero, Vector3.One);
            Vector2 texCoord = texCoords is null ? Vector2.Zero : new Vector2(texCoords[i * 2], texCoords[(i * 2) + 1]);
            return new Vertex(position, color, normal, texCoord);
        }

        if (normals is not null)
        {
            SpendVertices(vertexCount);
            var vertices = new Vertex[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                vertices[i] = MakeVertex(i, SafeNormalize(new Vector3(normals[i * 3], normals[(i * 3) + 1], normals[(i * 3) + 2])));
            }

            return new MeshData(vertices, triangles);
        }

        // Sin normales, cada triángulo lleva las suyas (la de su cara): sus vértices dejan de compartirse.
        SpendVertices(triangles.Length);
        var flat = new Vertex[triangles.Length];
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 a = PositionAt(positions, triangles[t]);
            Vector3 b = PositionAt(positions, triangles[t + 1]);
            Vector3 c = PositionAt(positions, triangles[t + 2]);
            Vector3 normal = SafeNormalize(Vector3.Cross(b - a, c - a));
            for (int corner = 0; corner < 3; corner++)
            {
                flat[t + corner] = MakeVertex((int)triangles[t + corner], normal);
            }
        }

        return new MeshData(flat, [.. Enumerable.Range(0, flat.Length).Select(i => (uint)i)]);
    }

    private float[]? ReadAttribute(
        JsonElement attributes,
        string name,
        string context,
        string what,
        int[] components,
        bool allowNormalized,
        int vertexCount,
        int accessorCount,
        bool requireFinite = true)
    {
        if (!attributes.TryGetProperty(name, out JsonElement element))
        {
            return null;
        }

        float[] values = ReadFloats(ReadIndex(element, context, what, accessorCount), context, what, components, allowNormalized, GltfReader.MaxVertices, requireFinite);
        CheckCount(values.Length / components[0], vertexCount, context, what);
        return values;
    }

    private static void CheckCount(int count, int vertexCount, string context, string what)
    {
        if (count != vertexCount)
        {
            throw new ModelFileException($"{context}: hay {vertexCount} posiciones y {count} elementos en {what}; tienen que ser los mismos.");
        }
    }

    private void SpendVertices(int count)
    {
        _vertexBudget -= count;
        if (_vertexBudget < 0)
        {
            throw new ModelFileException($"El modelo tiene demasiados vértices: el máximo entre todas sus mallas es {GltfReader.MaxVertices}.");
        }
    }

    /// <summary>
    /// Cambia entero cada elemento (de <paramref name="components"/> números) que tenga algún valor que no es un número
    /// finito: un color con un NaN pasa a ser blanco, no un color a medias.
    /// </summary>
    /// <returns><c>true</c> si cambió alguno.</returns>
    private static bool ReplaceNonFinite(float[] values, int components, float replacement)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(components);
        bool replaced = false;
        for (int start = 0; start + components <= values.Length; start += components)
        {
            if (!Array.TrueForAll(values[start..(start + components)], float.IsFinite))
            {
                Array.Fill(values, replacement, start, components);
                replaced = true;
            }
        }

        return replaced;
    }

    private static Vector3 PositionAt(float[] positions, uint index) =>
        new(positions[index * 3], positions[(index * 3) + 1], positions[(index * 3) + 2]);

    /// <summary>
    /// Lleva una dirección a longitud 1. Primero se divide por su mayor componente: con números enormes (1e30), la longitud
    /// se desbordaría a infinito y la dirección quedaría en 0, y con diminutos, en 0 también. Una normal de longitud 0 (un
    /// triángulo sin área, o un dato mal escrito) daría colores indefinidos en el shader: pasa a ser "hacia arriba".
    /// </summary>
    private static Vector3 SafeNormalize(Vector3 normal)
    {
        float largest = MathF.Max(MathF.Abs(normal.X), MathF.Max(MathF.Abs(normal.Y), MathF.Abs(normal.Z)));
        return largest > 0f && float.IsFinite(largest) ? Vector3.Normalize(normal / largest) : Vector3.UnitY;
    }

    /// <summary>Como <see cref="SafeNormalize"/>, para una rotación; <c>null</c> si es (0, 0, 0, 0) o no es finita.</summary>
    private static Quaternion? SafeNormalize(Quaternion rotation)
    {
        float largest = MathF.Max(MathF.Max(MathF.Abs(rotation.X), MathF.Abs(rotation.Y)), MathF.Max(MathF.Abs(rotation.Z), MathF.Abs(rotation.W)));
        if (!(largest > 0f) || !float.IsFinite(largest))
        {
            return null;
        }

        var scaled = new Quaternion(rotation.X / largest, rotation.Y / largest, rotation.Z / largest, rotation.W / largest);
        return Quaternion.Normalize(scaled);
    }

    /// <summary>
    /// Pasa a triángulos sueltos. En una tira, cada vértice nuevo forma un triángulo con los dos anteriores (alternando el
    /// sentido, para que todos miren al mismo lado); en un abanico, con el anterior y el primero.
    /// </summary>
    private static uint[] ToTriangles(uint[] order, int mode, string context)
    {
        switch (mode)
        {
            case TrianglesMode:
                if (order.Length % 3 != 0)
                {
                    throw new ModelFileException($"{context} tiene {order.Length} vértices en triángulos, y tiene que ser un múltiplo de 3.");
                }

                return order;

            case TriangleStripMode:
            {
                var triangles = new List<uint>();
                for (int i = 0; i + 2 < order.Length; i++)
                {
                    triangles.AddRange(i % 2 == 0 ? [order[i], order[i + 1], order[i + 2]] : [order[i + 1], order[i], order[i + 2]]);
                }

                return [.. triangles];
            }

            default:
            {
                var triangles = new List<uint>();
                for (int i = 1; i + 1 < order.Length; i++)
                {
                    triangles.AddRange([order[i], order[i + 1], order[0]]);
                }

                return [.. triangles];
            }
        }
    }

    // ---------------------------------------------------------------- Nodos y escena

    private List<(ModelNode Node, IReadOnlyList<int> Children)> ReadNodes(int meshCount)
    {
        JsonElement[] elements = [.. OptionalArray(_root, "nodes", "El modelo")];
        if (elements.Length > GltfReader.MaxNodes)
        {
            throw new ModelFileException($"El modelo tiene {elements.Length} nodos y el máximo es {GltfReader.MaxNodes}.");
        }

        int cameras = 0;
        int skins = 0;
        int lights = 0;
        var nodes = new List<(ModelNode, IReadOnlyList<int>)>(elements.Length);
        for (int index = 0; index < elements.Length; index++)
        {
            JsonElement node = elements[index];
            string context = $"El nodo {index}";
            RequireObject(node, context);

            string name = ObjectNames.Fit(ReadOptionalString(node, "name", context), $"Nodo {index}");
            int? mesh = node.TryGetProperty("mesh", out JsonElement meshElement) ? ReadIndex(meshElement, context, "su malla", meshCount) : null;
            var children = new List<int>();
            foreach (JsonElement child in OptionalArray(node, "children", context))
            {
                children.Add(ReadIndex(child, context, "un hijo", elements.Length));
            }

            cameras += node.TryGetProperty("camera", out _) ? 1 : 0;
            skins += node.TryGetProperty("skin", out _) ? 1 : 0;
            if (node.TryGetProperty("extensions", out JsonElement extensions) && extensions.ValueKind == JsonValueKind.Object &&
                extensions.TryGetProperty("KHR_lights_punctual", out _))
            {
                lights++;
            }

            (Vector3 position, Quaternion rotation, Vector3 scale) = ReadNodeTransform(node, context);
            nodes.Add((new ModelNode(name, position, rotation, scale, mesh, children), children));
        }

        if (cameras > 0)
        {
            _warnings.Add($"Se ignoran {cameras} cámara(s) del modelo.");
        }

        if (skins > 0)
        {
            _warnings.Add($"Se ignora el esqueleto de {skins} nodo(s): el motor todavía no anima personajes, y se ven en su postura de reposo.");
        }

        if (lights > 0)
        {
            _warnings.Add($"Se ignoran {lights} luz(ces) del modelo.");
        }

        return nodes;
    }

    private static (Vector3 Position, Quaternion Rotation, Vector3 Scale) ReadNodeTransform(JsonElement node, string context)
    {
        bool hasTranslation = node.TryGetProperty("translation", out JsonElement translationElement);
        bool hasRotation = node.TryGetProperty("rotation", out JsonElement rotationElement);
        bool hasScale = node.TryGetProperty("scale", out JsonElement scaleElement);

        if (node.TryGetProperty("matrix", out JsonElement matrixElement))
        {
            if (hasTranslation || hasRotation || hasScale)
            {
                throw new ModelFileException($"{context} tiene a la vez una matriz y una posición, rotación o escala: tiene que ser una cosa o la otra.");
            }

            float[] m = ReadFloatList(matrixElement, 16, context, "su matriz");

            // glTF guarda la matriz por columnas y para vectores columna; System.Numerics la usa por filas y para vectores
            // fila. Las dos diferencias se anulan: los 16 números van en el mismo orden.
            var matrix = new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
            if (MathF.Abs(matrix.M14) > MatrixTolerance || MathF.Abs(matrix.M24) > MatrixTolerance ||
                MathF.Abs(matrix.M34) > MatrixTolerance || MathF.Abs(matrix.M44 - 1f) > MatrixTolerance)
            {
                throw new ModelFileException($"{context} tiene una matriz de proyección, no de posición, rotación y escala.");
            }

            // Decompose no siempre se da cuenta de una inclinación: por eso se vuelve a construir la matriz y se compara.
            if (!Matrix4x4.Decompose(matrix, out Vector3 scale, out Quaternion rotation, out Vector3 translation) ||
                !IsFinite(scale) || !IsFinite(translation) || rotation.LengthSquared() < MinRotationLength ||
                !IsClose(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(rotation)) * Matrix4x4.CreateTranslation(translation), matrix))
            {
                throw new ModelFileException($"{context} tiene una matriz con inclinación, que no se puede convertir en posición, rotación y escala.");
            }

            return (translation, Quaternion.Normalize(rotation), scale);
        }

        Vector3 position = hasTranslation ? ToVector3(ReadFloatList(translationElement, 3, context, "su posición")) : Vector3.Zero;
        Vector3 scaleValue = hasScale ? ToVector3(ReadFloatList(scaleElement, 3, context, "su escala")) : Vector3.One;
        Quaternion rotationValue = Quaternion.Identity;
        if (hasRotation)
        {
            float[] r = ReadFloatList(rotationElement, 4, context, "su rotación");
            rotationValue = SafeNormalize(new Quaternion(r[0], r[1], r[2], r[3]))
                ?? throw new ModelFileException($"{context} tiene una rotación (0, 0, 0, 0), que no es un giro.");
        }

        return (position, rotationValue, scaleValue);
    }

    private static int[] ParentsOf(List<(ModelNode Node, IReadOnlyList<int> Children)> nodes)
    {
        var parents = new int[nodes.Count];
        Array.Fill(parents, -1);
        for (int i = 0; i < nodes.Count; i++)
        {
            foreach (int child in nodes[i].Children)
            {
                if (child == i)
                {
                    throw new ModelFileException($"El nodo {i} es hijo de sí mismo.");
                }

                if (parents[child] >= 0)
                {
                    throw new ModelFileException($"El nodo {child} es hijo de dos nodos ({parents[child]} y {i}): cada nodo tiene un solo padre.");
                }

                parents[child] = i;
            }
        }

        return parents;
    }

    private List<int> ReadRoots(int nodeCount, int[] parents)
    {
        JsonElement[] scenes = [.. OptionalArray(_root, "scenes", "El modelo")];
        int? sceneIndex = _root.TryGetProperty("scene", out JsonElement sceneElement)
            ? ReadIndex(sceneElement, "El modelo", "su escena", scenes.Length)
            : null;

        var roots = new List<int>();
        if (scenes.Length == 0)
        {
            // Sin escenas, se toma todo lo que no tiene padre.
            roots.AddRange(Enumerable.Range(0, nodeCount).Where(i => parents[i] < 0));
        }
        else
        {
            string context = $"La escena {sceneIndex ?? 0}";
            JsonElement scene = scenes[sceneIndex ?? 0];
            RequireObject(scene, context);
            var seen = new HashSet<int>();
            foreach (JsonElement root in OptionalArray(scene, "nodes", context))
            {
                int index = ReadIndex(root, context, "uno de sus nodos", nodeCount);
                if (parents[index] >= 0 || !seen.Add(index))
                {
                    throw new ModelFileException($"{context} pone el nodo {index} en su primer nivel, pero ya tiene padre o está repetido.");
                }

                roots.Add(index);
            }

            if (scenes.Length > 1)
            {
                _warnings.Add($"El modelo tiene {scenes.Length} escenas: se importa la {sceneIndex ?? 0}.");
            }
        }

        if (roots.Count == 0)
        {
            throw new ModelFileException("El modelo no tiene ningún nodo que importar.");
        }

        return roots;
    }

    private static void CheckDepth(List<(ModelNode Node, IReadOnlyList<int> Children)> nodes, List<int> roots)
    {
        var visited = new bool[nodes.Count];
        var pending = new Stack<(int Node, int Depth)>();
        foreach (int root in roots)
        {
            pending.Push((root, 1));
        }

        while (pending.Count > 0)
        {
            (int index, int depth) = pending.Pop();
            if (visited[index])
            {
                throw new ModelFileException($"La jerarquía del modelo tiene un ciclo: al nodo {index} se llega dos veces.");
            }

            if (depth > GltfReader.MaxNodeDepth)
            {
                throw new ModelFileException($"La jerarquía del modelo tiene más de {GltfReader.MaxNodeDepth} niveles.");
            }

            visited[index] = true;
            foreach (int child in nodes[index].Children)
            {
                pending.Push((child, depth + 1));
            }
        }
    }

    private void WarnAboutIgnoredParts(List<ModelMesh> meshes, List<(ModelNode Node, IReadOnlyList<int> Children)> nodes, List<int> roots)
    {
        int animations = OptionalArray(_root, "animations", "El modelo").Count();
        if (animations > 0)
        {
            _warnings.Add($"Se ignoran {animations} animación(es): el motor todavía no reproduce animaciones.");
        }

        WarnAboutAppearance();

        if (_invalidNormals > 0)
        {
            _warnings.Add($"En {_invalidNormals} parte(s) había normales que no son números válidos: se calcularon por cara.");
        }

        if (_invalidTexCoordsOrColors > 0)
        {
            _warnings.Add($"En {_invalidTexCoordsOrColors} parte(s) había coordenadas de textura o colores que no son números válidos: se usaron 0 y blanco.");
        }

        if (_morphTargets > 0)
        {
            _warnings.Add($"Se ignoran las deformaciones (morph targets) de {_morphTargets} parte(s).");
        }

        if (_skippedPointsAndLines > 0)
        {
            _warnings.Add($"Se descartan {_skippedPointsAndLines} parte(s) de puntos o líneas: solo se dibujan triángulos.");
        }

        if (_skippedWithoutPositions > 0)
        {
            _warnings.Add($"Se descartan {_skippedWithoutPositions} parte(s) sin posiciones.");
        }

        if (_skippedWithoutTriangles > 0)
        {
            _warnings.Add($"Se descartan {_skippedWithoutTriangles} parte(s) sin ningún triángulo completo.");
        }

        // ¿Algo de lo que se importa dibuja algo?
        var pending = new Stack<int>(roots);
        bool drawsSomething = false;
        while (pending.Count > 0 && !drawsSomething)
        {
            ModelNode node = nodes[pending.Pop()].Node;
            drawsSomething = node.Mesh is int mesh && meshes[mesh].Primitives.Any(p => p is not null);
            foreach (int child in node.Children)
            {
                pending.Push(child);
            }
        }

        if (!drawsSomething)
        {
            _warnings.Add("El modelo no tiene nada que se pueda dibujar: se importan solo sus nodos.");
        }
    }

    // ---------------------------------------------------------------- Lectura del JSON

    private static JsonElement Require(JsonElement obj, string name, string context) =>
        obj.TryGetProperty(name, out JsonElement value) ? value : throw new ModelFileException($"{context}: falta la propiedad \"{name}\".");

    private static JsonElement RequireObject(JsonElement obj, string name, string context)
    {
        JsonElement value = Require(obj, name, context);
        return value.ValueKind == JsonValueKind.Object ? value : throw new ModelFileException($"{context}: \"{name}\" debería ser un objeto entre llaves.");
    }

    private static void RequireObject(JsonElement value, string context)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ModelFileException($"{context} debería ser un objeto entre llaves.");
        }
    }

    private static JsonElement.ArrayEnumerator RequireArray(JsonElement obj, string name, string context)
    {
        JsonElement value = Require(obj, name, context);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : throw new ModelFileException($"{context}: \"{name}\" debería ser una lista entre corchetes.");
    }

    private static IEnumerable<JsonElement> OptionalArray(JsonElement obj, string name, string context)
    {
        if (!obj.TryGetProperty(name, out JsonElement value))
        {
            return [];
        }

        return value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : throw new ModelFileException($"{context}: \"{name}\" debería ser una lista entre corchetes.");
    }

    private static int ReadIndex(JsonElement element, string context, string what, int count)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int value) || value < 0)
        {
            throw new ModelFileException($"{context}: {what} debería ser un número entero no negativo.");
        }

        return value < count ? value : throw new ModelFileException($"{context}: {what} es el número {value}, y no existe (hay {count}).");
    }

    private static int ReadInt(JsonElement element, string context, string what, int min, int max)
    {
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int value))
        {
            throw new ModelFileException($"{context}: {what} debería ser un número entero.");
        }

        return value >= min && value <= max ? value : throw new ModelFileException($"{context}: {what} ({value}) debería estar entre {min} y {max}.");
    }

    private static int? ReadOptionalInt(JsonElement obj, string name, string context, string what, int min, int max) =>
        obj.TryGetProperty(name, out JsonElement value) ? ReadInt(value, context, what, min, max) : null;

    private static bool ReadBool(JsonElement element, string context, string what) => element.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new ModelFileException($"{context}: {what} debería ser true o false."),
    };

    private static string ReadString(JsonElement element, string context, string what)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new ModelFileException($"{context}: {what} debería ser un texto entre comillas.");
        }

        try
        {
            return element.GetString()!;
        }
        catch (InvalidOperationException ex)
        {
            throw new ModelFileException($"{context}: {what} no es un texto válido.", ex);
        }
    }

    // Un nombre que no es texto válido no detiene la importación: el objeto toma un nombre de reserva.
    private static string? ReadOptionalString(JsonElement obj, string name, string context)
    {
        if (!obj.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static float[] ReadFloatList(JsonElement element, int count, string context, string what)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != count)
        {
            throw new ModelFileException($"{context}: {what} debería ser una lista de {count} números.");
        }

        var values = new float[count];
        int i = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetSingle(out float value) || !float.IsFinite(value))
            {
                throw new ModelFileException($"{context}: {what} tiene un valor que no es un número finito.");
            }

            values[i++] = value;
        }

        return values;
    }

    private static Vector3 ToVector3(float[] values) => new(values[0], values[1], values[2]);

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    // Iguales salvo el redondeo, en proporción al tamaño de los números.
    private static bool IsClose(Matrix4x4 a, Matrix4x4 b)
    {
        float[] x = [a.M11, a.M12, a.M13, a.M21, a.M22, a.M23, a.M31, a.M32, a.M33, a.M41, a.M42, a.M43];
        float[] y = [b.M11, b.M12, b.M13, b.M21, b.M22, b.M23, b.M31, b.M32, b.M33, b.M41, b.M42, b.M43];
        float size = Math.Max(1f, y.Max(MathF.Abs));
        return x.Zip(y).All(pair => MathF.Abs(pair.First - pair.Second) <= 1e-4f * size);
    }

    // Lo que se cita de un archivo en un mensaje: corto y sin caracteres de control.
    private static string Quote(string text)
    {
        string clean = new([.. text.Select(c => char.IsControl(c) ? '?' : c)]);
        return clean.Length <= 60 ? clean : string.Concat(clean.AsSpan(0, 60), "...");
    }
}
