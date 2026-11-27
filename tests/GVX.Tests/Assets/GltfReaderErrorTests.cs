using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using GVX.Assets.Models;

namespace GVX.Tests.Assets;

// Cada motivo de rechazo, con su mensaje. El lector solo puede devolver un modelo o lanzar ModelFileException.
public class GltfReaderErrorTests
{
    private static string Reject(byte[] file, GltfResourceReader? resources = null) =>
        Assert.Throws<ModelFileException>(() => GltfReader.Decode(file, resources)).Message;

    private static string RejectJson(string json) => Reject(Encoding.UTF8.GetBytes(json));

    private static string Reject(GltfBuilder builder) => Reject(builder.ToGlb());

    private static JsonObject FirstPrimitive(GltfBuilder builder) =>
        (JsonObject)((JsonArray)((JsonObject)((JsonArray)builder.Root["meshes"]!)[0]!)["primitives"]!)[0]!;

    [Theory]
    [InlineData("no soy JSON", "su texto JSON está mal formado")]
    [InlineData("[1, 2]", "debería empezar con '{'")]
    [InlineData("{}", "falta la propiedad \"asset\"")]
    [InlineData("{ \"asset\": {} }", "falta la propiedad \"version\"")]
    [InlineData("{ \"asset\": { \"version\": \"1.0\" } }", "solo se lee la 2")]
    [InlineData("{ \"asset\": { \"version\": \"dos\" } }", "que no es un número de versión")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\", \"minVersion\": \"2.1\" } }", "necesita la versión 2.1")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"extensionsRequired\": [\"KHR_draco_mesh_compression\"] }", "KHR_draco_mesh_compression")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" } }", "no tiene ningún nodo que importar")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": {} }", "\"nodes\" debería ser una lista")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"mesh\": 0 }] }", "su malla es el número 0, y no existe")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"children\": [5] }] }", "un hijo es el número 5, y no existe")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"children\": [0] }] }", "es hijo de sí mismo")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"children\": [2] }, { \"children\": [2] }, {}] }", "es hijo de dos nodos")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"children\": [1] }, { \"children\": [0] }], \"scenes\": [{ \"nodes\": [0] }] }", "ya tiene padre")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{}], \"scenes\": [{ \"nodes\": [0, 0] }] }", "ya tiene padre o está repetido")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{}], \"scenes\": [{ \"nodes\": [] }] }", "no tiene ningún nodo que importar")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{}], \"scene\": 0 }", "su escena es el número 0, y no existe")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"translation\": [1, 2] }] }", "su posición debería ser una lista de 3 números")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"rotation\": [0, 0, 0, 0] }] }", "no es un giro")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"scale\": [1, \"a\", 1] }] }", "su escala tiene un valor que no es un número finito")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"scale\": [1, 1e39, 1] }] }", "su escala tiene un valor que no es un número finito")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"matrix\": [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1], \"scale\": [1, 1, 1] }] }", "a la vez una matriz")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"matrix\": [1,0,0,0, 0,1,0,0, 0,0,1,1, 0,0,0,1] }] }", "matriz de proyección")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"matrix\": [1,0,0,0, 0.5,1,0,0, 0,0,1,0, 0,0,0,1] }] }", "matriz con inclinación")]
    // Una inclinación pequeña la acepta Matrix4x4.Decompose (su base casi es ortonormal): la detecta la comparación propia.
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"matrix\": [1,0,0,0, 0.1,1,0,0, 0,0,1,0, 0,0,0,1] }] }", "matriz con inclinación")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"matrix\": [2,0,0,0, 0,3,0.05,0, 0,0,1,0, 5,6,7,1] }] }", "matriz con inclinación")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"nodes\": [{ \"matrix\": [1,0,0] }] }", "su matriz debería ser una lista de 16 números")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"uri\": \"data:;base64,AAAA\" }] }", "falta la propiedad \"byteLength\"")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 4 }] }", "no dice de dónde salen sus datos")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 3, \"uri\": \"data:application/octet-stream,abc\" }] }", "no en base64")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 3, \"uri\": \"data:application/octet-stream;base64,A$$=\" }] }", "base64 dañados")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 3, \"uri\": \"data:application/octet-stream;base64,AAAAAAAAAAAAAAAA\" }] }", "más datos de los que dice medir")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 8, \"uri\": \"data:application/octet-stream;base64,AAAA\" }] }", "dice medir 8 bytes y sus datos tienen 3")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 4, \"uri\": \"https://ejemplo.com/datos.bin\" }] }", "nunca direcciones de internet")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 4, \"uri\": \"file:///C:/datos.bin\" }] }", "nunca direcciones de internet")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 4, \"uri\": \"C:/datos.bin\" }] }", "ni rutas completas")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 4, \"uri\": \"/datos.bin\" }] }", "ni rutas completas")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 4, \"uri\": \"datos.bin\" }] }", "está en el archivo aparte \"datos.bin\", y aquí no se puede leer")]
    [InlineData("{ \"asset\": { \"version\": \"2.0\" }, \"buffers\": [{ \"byteLength\": 2147483647, \"uri\": \"a.bin\" }] }", "más de 256 MB")]
    public void AnInvalidDocument_IsRejectedWithItsReason(string json, string expectedFragment)
    {
        Assert.Contains(expectedFragment, RejectJson(json), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Kaydara FBX Binary  \0", "modelo FBX")]
    [InlineData("BLENDER-v300", "modelo de Blender (.blend)")]
    [InlineData("# Blender 4.0\no Cubo\nv 1 1 1\n", "modelo OBJ")]
    [InlineData("v 0 0 0\nv 1 0 0\n", "modelo OBJ")]
    // Un OBJ real (exportado por ImageToStl.com) empieza con comentarios de otro programa; también con saltos de Windows,
    // líneas en blanco, tabuladores y acentos en los comentarios.
    [InlineData("# File generated by ImageToStl.com - Free\n# www.imagetostl.com\n\nmtllib dancefloor.mtl\nv 0 0 0\n", "modelo OBJ")]
    [InlineData("# Exportado\r\n\r\n  # Otra línea\r\ng\tsuelo\r\nv 0 0 0\r\n", "modelo OBJ")]
    [InlineData("#\nusemtl rojo\nf 1 2 3\n", "modelo OBJ")]
    [InlineData("solid cubo\nfacet normal 0 0 1\n", "modelo STL")]
    [InlineData("PK\u0003\u0004resto", "comprimido (ZIP)")]
    [InlineData("# Materiales\nnewmtl Rojo\nKd 1 0 0\n", "lista de materiales (.mtl) de un modelo OBJ")]
    [InlineData("\u0089PNG\r\n\u001A\n\0\0\0\rIHDR", "imagen PNG")]
    [InlineData("ÿØÿà\0\u0010JFIF", "imagen JPEG")]
    [InlineData("GIF89a\u0001\0\u0001\0", "imagen GIF")]
    [InlineData("RIFF$\0\0\0WEBPVP8 ", "imagen WebP")]
    [InlineData("BM6\0\0\0", "imagen BMP")]
    public void AnotherModelFormat_IsNamed(string start, string expectedFragment)
    {
        string message = Reject(Encoding.Latin1.GetBytes(start));

        Assert.Contains(expectedFragment, message, StringComparison.Ordinal);
        Assert.Contains("solo se leen modelos glTF", message, StringComparison.Ordinal);
    }

    [Theory]
    // Texto que no es JSON ni un OBJ: solo comentarios, una orden que no es de OBJ, o JSON detrás de un comentario.
    [InlineData("# solo un comentario\n")]
    [InlineData("# comentario\nhola mundo\n")]
    [InlineData("# comentario\n{ \"asset\": { \"version\": \"2.0\" } }")]
    [InlineData("RIFF$\0\0\0WAVEfmt ")]
    public void TextThatIsNotAnObj_IsNotCalledOne(string start)
    {
        string message = Reject(Encoding.Latin1.GetBytes(start));

        Assert.Contains("su texto JSON está mal formado", message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnObjWhoseFirstOrderIsBeyondTheStart_IsNotGuessed()
    {
        // Solo se miran los primeros 4 KB: con más comentarios no se adivina, y el mensaje es el de un JSON mal formado.
        string comments = string.Concat(Enumerable.Repeat("# comentario largo de relleno\n", 200));

        string message = Reject(Encoding.ASCII.GetBytes(comments + "v 0 0 0\n"));

        Assert.Contains("su texto JSON está mal formado", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("KHR_draco_mesh_compression", "Sus mallas están comprimidas")]
    [InlineData("EXT_meshopt_compression", "Sus mallas están comprimidas")]
    [InlineData("KHR_mesh_quantization", "Sus mallas están cuantizadas")]
    public void ARequiredExtensionThatChangesTheMeshes_IsRejectedWithAHint(string extension, string hint)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Root["extensionsRequired"] = new JsonArray("KHR_materials_unlit", extension);

        string message = Reject(builder);

        Assert.Contains($"que no se saben leer: {extension}.", message, StringComparison.Ordinal);
        Assert.Contains(hint, message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownRequiredExtension_IsRejectedWithoutAWrongHint()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Root["extensionsRequired"] = new JsonArray("EXT_mesh_gpu_instancing");

        string message = Reject(builder);

        Assert.EndsWith("que no se saben leer: EXT_mesh_gpu_instancing.", message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGlbOfAnotherVersion_IsRejected()
    {
        byte[] glb = GltfBuilder.Quad().ToGlb();
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), 1);

        Assert.Contains("versión 1 del formato", Reject(glb), StringComparison.Ordinal);
    }

    [Fact]
    public void AGlbThatSaysItIsLongerThanItIs_IsIncomplete()
    {
        byte[] glb = GltfBuilder.Quad().ToGlb();

        Assert.Contains("está incompleto", Reject(glb[..^1]), StringComparison.Ordinal);
    }

    [Fact]
    public void AGlbWhoseFirstChunkIsNotJson_IsRejected()
    {
        byte[] glb = GltfBuilder.Quad().ToGlb();
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), 0x004E4942);

        Assert.Contains("no empieza con su bloque JSON", Reject(glb), StringComparison.Ordinal);
    }

    [Fact]
    public void AGlbChunkThatDoesNotFit_IsIncomplete()
    {
        byte[] glb = GltfBuilder.Quad().ToGlb();
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), 1_000_000);

        Assert.Contains("el bloque 1 dice medir 1000000 bytes", Reject(glb), StringComparison.Ordinal);
    }

    [Fact]
    public void AGlbShorterThanItsHeader_IsIncomplete()
    {
        Assert.Contains("más corto que su cabecera", Reject([0x67, 0x6C, 0x54, 0x46, 2, 0, 0, 0]), StringComparison.Ordinal);
    }

    [Fact]
    public void AViewOutsideItsBuffer_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        ((JsonObject)((JsonArray)builder.Root["bufferViews"]!)[0]!)["byteOffset"] = 10_000;

        Assert.Contains("se sale de su búfer", Reject(builder), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(256)]
    public void AStrideOutOfRange_IsRejected(int stride)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        ((JsonObject)((JsonArray)builder.Root["bufferViews"]!)[0]!)["byteStride"] = stride;

        Assert.Contains("su paso", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void AStrideSmallerThanTheElement_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        ((JsonObject)((JsonArray)builder.Root["bufferViews"]!)[0]!)["byteStride"] = 8;

        Assert.Contains("avanza 8 bytes por elemento y cada uno ocupa 12", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAccessorOutsideItsView_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(0)["count"] = 5;

        Assert.Contains("se sale de su vista", Reject(builder), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("componentType", "1234", "tipo de número desconocido (1234)")]
    [InlineData("type", "\"VEC5\"", "tipo desconocido: \"VEC5\"")]
    [InlineData("count", "0", "su número de elementos (0) debería estar entre 1")]
    [InlineData("bufferView", "99", "su vista de búfer es el número 99, y no existe")]
    [InlineData("byteOffset", "-4", "su desplazamiento (-4) debería estar entre 0")]
    [InlineData("normalized", "\"sí\"", "\"normalized\" debería ser true o false")]
    public void AnInvalidAccessor_IsRejected(string property, string valueJson, string expectedFragment)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(0)[property] = JsonNode.Parse(valueJson);

        Assert.Contains(expectedFragment, Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void PositionsThatAreNotFloats_AreRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(0)["componentType"] = GltfBuilder.UnsignedShort;

        Assert.Contains("no vale para esos datos", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void PositionsOfTheWrongType_AreRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(0)["type"] = "VEC2";

        Assert.Contains("es de tipo VEC2, y se esperaba otro", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void ANormalCountThatDoesNotMatch_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(1)["count"] = 3;

        Assert.Contains("hay 4 posiciones y 3 elementos en las normales", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FewerColorsThanVertices_AreRejectedAtOnce()
    {
        // Un error mío al escribir el arreglo de colores lo dejaba en un bucle sin fin con este archivo.
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitZ, Vector3.UnitX, Vector3.One);
        int colors = builder.AddAccessor(builder.AddView(GltfBuilder.FloatBytes([float.NaN, 0f, 0f])), GltfBuilder.Float, "VEC3", 1);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, color: colors)) });
        CancellationToken cancel = TestContext.Current.CancellationToken;

        // Si no termina en 10 segundos, WaitAsync lanza TimeoutException y la prueba falla.
        string message = await Task.Run(() => Reject(builder.Scene(0)), cancel).WaitAsync(TimeSpan.FromSeconds(10), cancel);

        Assert.Contains("hay 4 posiciones y 1 elementos en los colores", message, StringComparison.Ordinal);
    }

    [Fact]
    public void APositionThatIsNotANumber_IsRejected()
    {
        var builder = new GltfBuilder();
        int positions = builder.AddAccessor(builder.AddView(GltfBuilder.FloatBytes([0f, 0f, 0f, float.NaN, 0f, 0f, 0f, 0f, 1f])), GltfBuilder.Float, "VEC3", 3);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions)) });

        Assert.Contains("no es un número finito", Reject(builder.Scene(0)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GltfBuilder.UnsignedByte)]
    [InlineData(GltfBuilder.UnsignedInt)]
    public void AnIndexOutsideTheVertices_IsRejected(int type)
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int indices = type == GltfBuilder.UnsignedByte ? builder.ByteIndices(0, 1, 3) : builder.IntIndices(0, 1, 3);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, indices: indices)) });

        Assert.Contains("el índice 3 apunta fuera de los 3 vértices", Reject(builder.Scene(0)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GltfBuilder.Float, false)]
    [InlineData(GltfBuilder.UnsignedByte, true)]
    [InlineData(GltfBuilder.Short, false)]
    public void IndicesOfAnInvalidType_AreRejected(int type, bool normalized)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(4)["componentType"] = type;
        if (normalized)
        {
            builder.Accessor(4)["normalized"] = true;
        }

        Assert.Contains("tienen que ser enteros sin signo de tipo SCALAR", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void TrianglesThatAreNotComplete_AreRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(4)["count"] = 5;

        Assert.Contains("tiene 5 vértices en triángulos", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownDrawingMode_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        FirstPrimitive(builder)["mode"] = 7;

        Assert.Contains("su modo de dibujo (7) debería estar entre 0 y 6", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void AMeshWithoutParts_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        ((JsonObject)((JsonArray)builder.Root["meshes"]!)[0]!)["primitives"] = new JsonArray();

        Assert.Contains("no tiene ninguna parte", Reject(builder), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(new byte[] { 2, 1 }, "orden creciente")]
    [InlineData(new byte[] { 1, 1 }, "orden creciente")]
    [InlineData(new byte[] { 1, 4 }, "dentro del accesor")]
    public void SparseIndicesOutOfOrderOrOutside_AreRejected(byte[] sparseIndices, string expectedFragment)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        int indicesView = builder.AddView(sparseIndices);
        int valuesView = builder.AddView(GltfBuilder.FloatBytes(new float[6]));
        builder.Accessor(0)["sparse"] = new JsonObject
        {
            ["count"] = 2,
            ["indices"] = new JsonObject { ["bufferView"] = indicesView, ["componentType"] = GltfBuilder.UnsignedByte },
            ["values"] = new JsonObject { ["bufferView"] = valuesView },
        };

        Assert.Contains(expectedFragment, Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void ASparsePartLargerThanItsAccessor_IsRejected()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Accessor(0)["sparse"] = new JsonObject { ["count"] = 9, ["indices"] = new JsonObject(), ["values"] = new JsonObject() };

        Assert.Contains("su número de elementos (9) debería estar entre 1 y 4", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void TooManyVertices_AreRejectedBeforeReservingMemory()
    {
        var builder = new GltfBuilder();
        int positions = builder.AddAccessor(null, GltfBuilder.Float, "VEC3", GltfReader.MaxVertices + 1);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions)) });

        long before = GC.GetAllocatedBytesForCurrentThread();
        string message = Reject(builder.Scene(0));

        Assert.Contains($"el máximo es {GltfReader.MaxVertices}", message, StringComparison.Ordinal);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000, "Reservó memoria antes de rechazar.");
    }

    [Fact]
    public void TooManyIndices_AreRejectedBeforeReservingMemory()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int indices = builder.AddAccessor(null, GltfBuilder.UnsignedShort, "SCALAR", GltfReader.MaxIndices + 3);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, indices: indices)) });

        long before = GC.GetAllocatedBytesForCurrentThread();
        string message = Reject(builder.Scene(0));

        Assert.Contains($"el máximo entre todas sus mallas es {GltfReader.MaxIndices}", message, StringComparison.Ordinal);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000, "Reservó memoria antes de rechazar.");
    }

    [Fact]
    public void ManySmallMeshes_StillHaveAVertexLimit()
    {
        // Cada malla sola cabe, pero entre todas no: el límite es del modelo entero.
        var builder = new GltfBuilder();
        int positions = builder.AddAccessor(null, GltfBuilder.Float, "VEC3", 3);
        int normals = builder.AddAccessor(null, GltfBuilder.Float, "VEC3", 3);
        int indices = builder.AddAccessor(null, GltfBuilder.UnsignedByte, "SCALAR", 3);
        var root = new JsonArray();
        builder.Root["accessors"]!.AsArray()[0]!["count"] = 700_000;
        builder.Root["accessors"]!.AsArray()[1]!["count"] = 700_000;
        for (int i = 0; i < 3; i++)
        {
            root.Add(builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals, indices: indices)) }));
        }

        builder.Root["scenes"] = new JsonArray(new JsonObject { ["nodes"] = root });

        Assert.Contains("demasiados vértices", Reject(builder), StringComparison.Ordinal);
    }

    [Fact]
    public void AHierarchyDeeperThanTheLimit_IsRejected()
    {
        var builder = new GltfBuilder();
        for (int i = 0; i <= GltfReader.MaxNodeDepth; i++)
        {
            var node = new JsonObject();
            if (i < GltfReader.MaxNodeDepth)
            {
                node["children"] = new JsonArray(i + 1);
            }

            builder.AddNode(node);
        }

        Assert.Contains($"más de {GltfReader.MaxNodeDepth} niveles", Reject(builder.Scene(0)), StringComparison.Ordinal);
    }

    [Fact]
    public void AHierarchyExactlyAtTheLimit_IsRead()
    {
        var builder = new GltfBuilder();
        for (int i = 0; i < GltfReader.MaxNodeDepth; i++)
        {
            var node = new JsonObject();
            if (i < GltfReader.MaxNodeDepth - 1)
            {
                node["children"] = new JsonArray(i + 1);
            }

            builder.AddNode(node);
        }

        Assert.Equal(GltfReader.MaxNodeDepth, GltfReader.Decode(builder.Scene(0).ToGltf(), null).Nodes.Count);
    }

    [Fact]
    public void AnExternalFileThatCannotBeRead_StopsTheReading()
    {
        (byte[] json, _) = GltfBuilder.Quad().ToGltfWithFile("datos.bin");

        string message = Reject(json, _ => throw new ModelFileException("No se pudo leer 'datos.bin': el archivo no existe."));

        Assert.Contains("el archivo no existe", message, StringComparison.Ordinal);
    }

    [Fact]
    public void JsonNestedTooDeeply_IsRejected()
    {
        string deep = string.Concat(Enumerable.Repeat("[", 100)) + string.Concat(Enumerable.Repeat("]", 100));

        Assert.Contains("mal formado", RejectJson($"{{ \"asset\": {{ \"version\": \"2.0\" }}, \"extras\": {deep} }}"), StringComparison.Ordinal);
    }
}
