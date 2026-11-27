using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

namespace GVX.Tests.Assets;

/// <summary>
/// Construye modelos glTF para las pruebas, escrito a partir de la especificación y sin usar nada del lector. El JSON se
/// puede tocar a mano (<see cref="Root"/>) para preparar archivos raros o rotos.
/// </summary>
internal sealed class GltfBuilder
{
    public const int Byte = 5120;
    public const int UnsignedByte = 5121;
    public const int Short = 5122;
    public const int UnsignedShort = 5123;
    public const int UnsignedInt = 5125;
    public const int Float = 5126;

    private readonly List<byte> _binary = [];

    public GltfBuilder()
    {
        Root["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "GltfBuilder de las pruebas" };
    }

    public JsonObject Root { get; } = [];

    public int BinaryLength => _binary.Count;

    private JsonArray Array(string name) => Root[name] as JsonArray ?? (JsonArray)(Root[name] = new JsonArray());

    /// <summary>Añade bytes al búfer (alineados a 4) y una vista que los abarca.</summary>
    public int AddView(byte[] data, int? stride = null)
    {
        while (_binary.Count % 4 != 0)
        {
            _binary.Add(0);
        }

        var view = new JsonObject { ["buffer"] = 0, ["byteOffset"] = _binary.Count, ["byteLength"] = data.Length };
        if (stride is int value)
        {
            view["byteStride"] = value;
        }

        _binary.AddRange(data);
        JsonArray views = Array("bufferViews");
        views.Add(view);
        return views.Count - 1;
    }

    public int AddAccessor(int? view, int componentType, string type, int count, bool normalized = false, int byteOffset = 0)
    {
        var accessor = new JsonObject { ["componentType"] = componentType, ["type"] = type, ["count"] = count };
        if (view is int index)
        {
            accessor["bufferView"] = index;
        }

        if (byteOffset != 0)
        {
            accessor["byteOffset"] = byteOffset;
        }

        if (normalized)
        {
            accessor["normalized"] = true;
        }

        JsonArray accessors = Array("accessors");
        accessors.Add(accessor);
        return accessors.Count - 1;
    }

    public JsonObject Accessor(int index) => (JsonObject)Array("accessors")[index]!;

    public int Vectors(params Vector3[] values) => AddAccessor(AddView(FloatBytes(values.SelectMany(v => new[] { v.X, v.Y, v.Z }))), Float, "VEC3", values.Length);

    public int Vectors(params Vector2[] values) => AddAccessor(AddView(FloatBytes(values.SelectMany(v => new[] { v.X, v.Y }))), Float, "VEC2", values.Length);

    public int Colors(params Vector4[] values) =>
        AddAccessor(AddView(FloatBytes(values.SelectMany(v => new[] { v.X, v.Y, v.Z, v.W }))), Float, "VEC4", values.Length);

    public int ByteIndices(params byte[] values) => AddAccessor(AddView(values), UnsignedByte, "SCALAR", values.Length);

    public int ShortIndices(params ushort[] values)
    {
        var bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        }

        return AddAccessor(AddView(bytes), UnsignedShort, "SCALAR", values.Length);
    }

    public int IntIndices(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        }

        return AddAccessor(AddView(bytes), UnsignedInt, "SCALAR", values.Length);
    }

    public static byte[] FloatBytes(IEnumerable<float> values)
    {
        float[] array = [.. values];
        var bytes = new byte[array.Length * 4];
        for (int i = 0; i < array.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), array[i]);
        }

        return bytes;
    }

    public static JsonObject Primitive(int position, int? normal = null, int? texCoord = null, int? color = null, int? indices = null, int? mode = null)
    {
        var attributes = new JsonObject { ["POSITION"] = position };
        if (normal is int n)
        {
            attributes["NORMAL"] = n;
        }

        if (texCoord is int t)
        {
            attributes["TEXCOORD_0"] = t;
        }

        if (color is int c)
        {
            attributes["COLOR_0"] = c;
        }

        var primitive = new JsonObject { ["attributes"] = attributes };
        if (indices is int i)
        {
            primitive["indices"] = i;
        }

        if (mode is int m)
        {
            primitive["mode"] = m;
        }

        return primitive;
    }

    public int AddMesh(string? name, params JsonObject[] primitives)
    {
        var mesh = new JsonObject { ["primitives"] = new JsonArray([.. primitives]) };
        if (name is not null)
        {
            mesh["name"] = name;
        }

        JsonArray meshes = Array("meshes");
        meshes.Add(mesh);
        return meshes.Count - 1;
    }

    public int AddNode(JsonObject node)
    {
        JsonArray nodes = Array("nodes");
        nodes.Add(node);
        return nodes.Count - 1;
    }

    public JsonObject Node(int index) => (JsonObject)Array("nodes")[index]!;

    public GltfBuilder Scene(params int[] roots)
    {
        Array("scenes").Add(new JsonObject { ["nodes"] = new JsonArray([.. roots.Select(r => (JsonNode)r)]) });
        Root["scene"] = Array("scenes").Count - 1;
        return this;
    }

    private void SetBuffer(string? uri)
    {
        if (_binary.Count == 0)
        {
            Root.Remove("buffers");
            return;
        }

        var buffer = new JsonObject { ["byteLength"] = _binary.Count };
        if (uri is not null)
        {
            buffer["uri"] = uri;
        }

        Root["buffers"] = new JsonArray(buffer);
    }

    /// <summary>Un .gltf con los datos dentro del texto, en base64.</summary>
    public byte[] ToGltf()
    {
        SetBuffer($"data:application/octet-stream;base64,{Convert.ToBase64String([.. _binary])}");
        return Encoding.UTF8.GetBytes(Root.ToJsonString());
    }

    /// <summary>Un .gltf y su archivo de datos aparte, con la dirección indicada (ya codificada si hace falta).</summary>
    public (byte[] Json, byte[] Binary) ToGltfWithFile(string uri)
    {
        SetBuffer(uri);
        return (Encoding.UTF8.GetBytes(Root.ToJsonString()), [.. _binary]);
    }

    /// <summary>Un .glb: cabecera de 12 bytes, bloque JSON (rellenado con espacios) y bloque binario (rellenado con ceros).</summary>
    public byte[] ToGlb()
    {
        SetBuffer(null);
        byte[] json = Encoding.UTF8.GetBytes(Root.ToJsonString());
        int jsonLength = (json.Length + 3) / 4 * 4;
        int binLength = (_binary.Count + 3) / 4 * 4;
        int total = 12 + 8 + jsonLength + (_binary.Count > 0 ? 8 + binLength : 0);

        var glb = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(glb, 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(8), (uint)total);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), (uint)jsonLength);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), 0x4E4F534A);
        glb.AsSpan(20, jsonLength).Fill((byte)' ');
        json.CopyTo(glb, 20);
        if (_binary.Count > 0)
        {
            int offset = 20 + jsonLength;
            BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(offset), (uint)binLength);
            BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(offset + 4), 0x004E4942);
            _binary.ToArray().CopyTo(glb, offset + 8);
        }

        return glb;
    }

    /// <summary>
    /// Un cuadrado horizontal de lado 1 que mira hacia arriba (+Y), en sentido antihorario visto desde arriba, con normales,
    /// coordenadas de textura y color; en un nodo con nombre, solo en la escena.
    /// </summary>
    public static GltfBuilder Quad(string nodeName = "Cuadrado", string meshName = "Cuadrado")
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, -0.5f));
        int normals = builder.Vectors(Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY);
        int uvs = builder.Vectors(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f));
        int colors = builder.Colors(new Vector4(1f, 0f, 0f, 1f), new Vector4(0f, 1f, 0f, 1f), new Vector4(0f, 0f, 1f, 1f), new Vector4(1f, 1f, 1f, 0.5f));
        int indices = builder.ByteIndices(0, 1, 2, 0, 2, 3);
        int mesh = builder.AddMesh(meshName, Primitive(positions, normals, uvs, colors, indices));
        int node = builder.AddNode(new JsonObject { ["name"] = nodeName, ["mesh"] = mesh });
        return builder.Scene(node);
    }
}
