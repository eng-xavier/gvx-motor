using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using GVX.Assets.Models;
using GVX.Engine.Geometry;
using GVX.Engine.Models;

namespace GVX.Tests.Assets;

public class GltfReaderTests
{
    private const float Tolerance = 1e-5f;

    private static ModelData Read(byte[] file, GltfResourceReader? resources = null) => GltfReader.Decode(file, resources);

    private static MeshData OnlyPrimitive(ModelData model) => Assert.Single(Assert.Single(model.Meshes).Primitives)!;

    private static void AssertQuad(ModelData model)
    {
        MeshData quad = OnlyPrimitive(model);
        Vertex[] vertices = quad.Vertices.ToArray();
        Assert.Equal(new uint[] { 0, 1, 2, 0, 2, 3 }, quad.Indices.ToArray());
        Assert.Equal(
            new[] { new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, -0.5f) },
            vertices.Select(v => v.Position));
        Assert.All(vertices, v => Assert.Equal(Vector3.UnitY, v.Normal));
        Assert.Equal(new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) }, vertices.Select(v => v.TexCoord));

        // El alfa del color se ignora: los objetos son opacos.
        Assert.Equal(new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.One }, vertices.Select(v => v.Color));
        Assert.Equal("Cuadrado", Assert.Single(model.Nodes).Name);
        Assert.Equal([0], model.Roots);
        Assert.Empty(model.Warnings);
    }

    [Fact]
    public void AGltfWithItsDataInsideTheText_IsRead()
    {
        AssertQuad(Read(GltfBuilder.Quad().ToGltf()));
    }

    [Fact]
    public void AGlb_IsRead()
    {
        byte[] glb = GltfBuilder.Quad().ToGlb();

        Assert.True(GltfReader.IsBinary(glb));
        AssertQuad(Read(glb));
    }

    [Fact]
    public void AGltfWithItsDataInAnotherFile_AsksForItByItsDecodedName()
    {
        (byte[] json, byte[] binary) = GltfBuilder.Quad().ToGltfWithFile("datos%20del%20modelo.bin");
        var asked = new List<string>();

        ModelData model = Read(json, path =>
        {
            asked.Add(path);
            return binary;
        });

        AssertQuad(model);
        Assert.Equal(["datos del modelo.bin"], asked);
    }

    [Fact]
    public void TheByteOrderMarkOfAGltf_IsIgnored()
    {
        byte[] json = GltfBuilder.Quad().ToGltf();

        AssertQuad(Read([0xEF, 0xBB, 0xBF, .. json]));
    }

    [Fact]
    public void BytesAfterTheEndOfAGlb_AndUnknownChunks_AreIgnored()
    {
        byte[] glb = GltfBuilder.Quad().ToGlb();

        // Un bloque de un tipo desconocido, dentro de la longitud declarada, y basura detrás.
        byte[] extraChunk = [4, 0, 0, 0, (byte)'X', (byte)'Y', (byte)'Z', 0, 1, 2, 3, 4];
        byte[] withChunk = [.. glb, .. extraChunk];
        BitConverter.GetBytes((uint)withChunk.Length).CopyTo(withChunk, 8);

        AssertQuad(Read([.. withChunk, 9, 9, 9]));
    }

    [Theory]
    [InlineData(GltfBuilder.UnsignedByte)]
    [InlineData(GltfBuilder.UnsignedShort)]
    [InlineData(GltfBuilder.UnsignedInt)]
    public void EveryIndexType_IsRead(int type)
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.One);
        int indices = type switch
        {
            GltfBuilder.UnsignedByte => builder.ByteIndices(3, 1, 0, 2, 1, 3),
            GltfBuilder.UnsignedShort => builder.ShortIndices(3, 1, 0, 2, 1, 3),
            _ => builder.IntIndices(3, 1, 0, 2, 1, 3),
        };
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, builder.Vectors(Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY), indices: indices)) });

        Assert.Equal(new uint[] { 3, 1, 0, 2, 1, 3 }, OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Indices.ToArray());
    }

    [Fact]
    public void WithoutIndices_TheVerticesGoInOrder()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int normals = builder.Vectors(Vector3.UnitY, Vector3.UnitY, Vector3.UnitY);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals)) });

        Assert.Equal(new uint[] { 0, 1, 2 }, OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Indices.ToArray());
    }

    [Fact]
    public void WithoutNormals_EachTriangleGetsTheNormalOfItsFace()
    {
        // Dos triángulos que comparten vértices pero miran a lados distintos: suelo (+Y) y pared (+Z).
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY);
        int indices = builder.ByteIndices(0, 1, 2, 0, 2, 3);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, indices: indices)) });

        MeshData mesh = OnlyPrimitive(Read(builder.Scene(0).ToGlb()));
        Vertex[] vertices = mesh.Vertices.ToArray();

        Assert.Equal(6, mesh.VertexCount);
        Assert.Equal(new uint[] { 0, 1, 2, 3, 4, 5 }, mesh.Indices.ToArray());
        Assert.All(vertices[..3], v => TestMath.AssertClose(Vector3.UnitY, v.Normal));
        Assert.All(vertices[3..], v => TestMath.AssertClose(Vector3.UnitZ, v.Normal));
        Assert.Equal(new[] { Vector3.Zero, Vector3.UnitZ, Vector3.UnitX, Vector3.Zero, Vector3.UnitX, Vector3.UnitY }, vertices.Select(v => v.Position));
    }

    [Fact]
    public void ATriangleStrip_BecomesTrianglesFacingTheSameWay()
    {
        // Una tira de 5 vértices en zigzag sobre el suelo: 3 triángulos, todos mirando hacia arriba.
        var builder = new GltfBuilder();
        Vector3[] points = [new(0f, 0f, 0f), new(0f, 0f, 1f), new(1f, 0f, 0f), new(1f, 0f, 1f), new(2f, 0f, 0f)];
        int positions = builder.Vectors(points);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, mode: 5)) });

        MeshData mesh = OnlyPrimitive(Read(builder.Scene(0).ToGlb()));

        Assert.Equal(3, mesh.TriangleCount);
        Assert.All(mesh.Vertices.ToArray(), v => TestMath.AssertClose(Vector3.UnitY, v.Normal));
    }

    [Fact]
    public void ATriangleFan_BecomesTrianglesAroundTheFirstVertex()
    {
        var builder = new GltfBuilder();
        Vector3[] points = [Vector3.Zero, new(1f, 0f, 0f), new(1f, 0f, -1f), new(0f, 0f, -1f), new(-1f, 0f, -1f)];
        int positions = builder.Vectors(points);
        int normals = builder.Vectors(Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals, mode: 6)) });

        MeshData mesh = OnlyPrimitive(Read(builder.Scene(0).ToGlb()));

        Assert.Equal(new uint[] { 1, 2, 0, 2, 3, 0, 3, 4, 0 }, mesh.Indices.ToArray());
        ReadOnlySpan<Vertex> v = mesh.Vertices;
        for (int t = 0; t < 3; t++)
        {
            Vector3 a = v[(int)mesh.Indices[t * 3]].Position;
            Vector3 b = v[(int)mesh.Indices[(t * 3) + 1]].Position;
            Vector3 c = v[(int)mesh.Indices[(t * 3) + 2]].Position;
            Assert.True(Vector3.Cross(b - a, c - a).Y > 0f, $"El triángulo {t} mira hacia abajo.");
        }
    }

    [Fact]
    public void NormalizedIntegerTexCoordsAndColors_AreConvertedTo0To1()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int normals = builder.Vectors(Vector3.UnitY, Vector3.UnitY, Vector3.UnitY);
        int uvs = builder.AddAccessor(builder.AddView([0, 255, 255, 0, 128, 64, 0, 0]), GltfBuilder.UnsignedByte, "VEC2", 3, normalized: true);
        byte[] colorBytes = new byte[18];
        ushort[] colorValues = [65535, 0, 0, 0, 32768, 65535, 13107, 26214, 39321];
        for (int i = 0; i < colorValues.Length; i++)
        {
            BitConverter.GetBytes(colorValues[i]).CopyTo(colorBytes, i * 2);
        }

        int colors = builder.AddAccessor(builder.AddView(colorBytes), GltfBuilder.UnsignedShort, "VEC3", 3, normalized: true);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals, uvs, colors)) });

        Vertex[] vertices = OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Vertices.ToArray();

        Assert.Equal(new[] { new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(128f / 255f, 64f / 255f) }, vertices.Select(v => v.TexCoord));
        Assert.Equal(new[] { Vector3.UnitX, new Vector3(0f, 32768f / 65535f, 1f), new Vector3(0.2f, 0.4f, 0.6f) }, vertices.Select(v => v.Color));
    }

    [Fact]
    public void ColorsOutsideTheRange_AreClamped()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int colors = builder.Vectors(new Vector3(2f, -1f, 0.5f), Vector3.One, Vector3.Zero);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, color: colors)) });

        Assert.Equal(new Vector3(1f, 0f, 0.5f), OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Vertices[0].Color);
    }

    [Fact]
    public void InterleavedVertices_AreReadWithTheStrideOfTheirView()
    {
        // Posición y normal juntas: cada vértice ocupa 24 bytes, y cada accesor empieza en su desplazamiento.
        var builder = new GltfBuilder();
        Vector3[] positions = [Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ];
        byte[] data = GltfBuilder.FloatBytes(positions.SelectMany(p => new[] { p.X, p.Y, p.Z, 0f, 1f, 0f }));
        int view = builder.AddView(data, stride: 24);
        int position = builder.AddAccessor(view, GltfBuilder.Float, "VEC3", 3);
        int normal = builder.AddAccessor(view, GltfBuilder.Float, "VEC3", 3, byteOffset: 12);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(position, normal)) });

        Vertex[] vertices = OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Vertices.ToArray();

        Assert.Equal(positions, vertices.Select(v => v.Position));
        Assert.All(vertices, v => Assert.Equal(Vector3.UnitY, v.Normal));
    }

    [Fact]
    public void ASparseAccessor_ReplacesOnlySomeElements()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ, Vector3.One);
        int indicesView = builder.AddView([1, 3]);
        int valuesView = builder.AddView(GltfBuilder.FloatBytes([5f, 6f, 7f, 8f, 9f, 10f]));
        builder.Accessor(positions)["sparse"] = new JsonObject
        {
            ["count"] = 2,
            ["indices"] = new JsonObject { ["bufferView"] = indicesView, ["componentType"] = GltfBuilder.UnsignedByte },
            ["values"] = new JsonObject { ["bufferView"] = valuesView },
        };
        int indices = builder.ByteIndices(0, 1, 2);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, indices: indices)) });

        Vertex[] vertices = OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Vertices.ToArray();

        // Sin normales, los vértices se separan por triángulo: el 1 cambió y el 3 no se usa.
        Assert.Equal(new[] { Vector3.Zero, new Vector3(5f, 6f, 7f), -Vector3.UnitZ }, vertices.Select(v => v.Position));
    }

    [Fact]
    public void AnAccessorWithoutView_IsAllZeros_UntilItsSparsePartSaysOtherwise()
    {
        var builder = new GltfBuilder();
        int positions = builder.AddAccessor(null, GltfBuilder.Float, "VEC3", 3);
        int indicesView = builder.AddView([1, 2]);
        int valuesView = builder.AddView(GltfBuilder.FloatBytes([1f, 0f, 0f, 0f, 0f, -1f]));
        builder.Accessor(positions)["sparse"] = new JsonObject
        {
            ["count"] = 2,
            ["indices"] = new JsonObject { ["bufferView"] = indicesView, ["componentType"] = GltfBuilder.UnsignedByte },
            ["values"] = new JsonObject { ["bufferView"] = valuesView },
        };
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions)) });

        Vertex[] vertices = OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Vertices.ToArray();

        Assert.Equal(new[] { Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ }, vertices.Select(v => v.Position));
    }

    [Fact]
    public void TheHierarchy_KeepsParentsChildrenOrderAndTransforms()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);
        builder.Node(0)["translation"] = new JsonArray(1, 2, 3);
        builder.Node(0)["rotation"] = new JsonArray(rotation.X, rotation.Y, rotation.Z, rotation.W);
        builder.Node(0)["scale"] = new JsonArray(2, -1, 0.5);
        int child1 = builder.AddNode(new JsonObject { ["name"] = "Hijo 1" });
        int child2 = builder.AddNode(new JsonObject { ["name"] = "Hijo 2", ["mesh"] = 0 });
        builder.Node(0)["children"] = new JsonArray(child2, child1);

        ModelData model = Read(builder.ToGlb());

        ModelNode root = model.Nodes[0];
        Assert.Equal(new Vector3(1f, 2f, 3f), root.Position);
        Assert.Equal(new Vector3(2f, -1f, 0.5f), root.Scale);
        Assert.True(MathF.Abs(Quaternion.Dot(rotation, root.Rotation)) > 1f - Tolerance);
        Assert.Equal([child2, child1], root.Children);
        Assert.Equal(0, model.Nodes[child2].Mesh);
        Assert.Null(model.Nodes[child1].Mesh);
        Assert.Equal([0], model.Roots);
    }

    [Fact]
    public void AMatrix_BecomesPositionRotationAndScale()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        Matrix4x4 matrix = Matrix4x4.CreateScale(1f, 2f, 3f) * Matrix4x4.CreateRotationZ(0.5f) * Matrix4x4.CreateTranslation(4f, 5f, 6f);

        // glTF la guarda por columnas: en System.Numerics, eso es fila a fila (M11, M12...).
        builder.Node(0)["matrix"] = new JsonArray(
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44);

        ModelNode node = Read(builder.ToGlb()).Nodes[0];

        TestMath.AssertClose(new Vector3(4f, 5f, 6f), node.Position);
        TestMath.AssertClose(new Vector3(1f, 2f, 3f), node.Scale);
        Assert.True(MathF.Abs(Quaternion.Dot(node.Rotation, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f))) > 1f - Tolerance);
    }

    [Fact]
    public void ARotationThatIsNotOfLength1_IsNormalized()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Node(0)["rotation"] = new JsonArray(0, 0, 0, 2);

        Assert.Equal(Quaternion.Identity, Read(builder.ToGlb()).Nodes[0].Rotation);
    }

    [Fact]
    public void WithoutScenes_EveryNodeWithoutParentIsARoot()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.AddNode(new JsonObject { ["name"] = "Otro" });
        int child = builder.AddNode(new JsonObject { ["name"] = "Hijo" });
        builder.Node(1)["children"] = new JsonArray(child);
        builder.Root.Remove("scenes");
        builder.Root.Remove("scene");

        Assert.Equal([0, 1], Read(builder.ToGlb()).Roots);
    }

    [Fact]
    public void WithSeveralScenes_TheChosenOneIsImported_AndItIsSaid()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        int other = builder.AddNode(new JsonObject { ["name"] = "Otro" });
        builder.Scene(other);

        ModelData model = Read(builder.ToGlb());

        Assert.Equal([other], model.Roots);
        Assert.Contains(model.Warnings, w => w.Contains("2 escenas: se importa la 1", StringComparison.Ordinal));
    }

    [Fact]
    public void PointsAndLines_AreSkipped_ButTheOtherPartsKeepTheirNumber()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        builder.AddNode(new JsonObject
        {
            ["mesh"] = builder.AddMesh("Mezcla", GltfBuilder.Primitive(positions, mode: 1), GltfBuilder.Primitive(positions), GltfBuilder.Primitive(positions, mode: 0)),
        });

        ModelData model = Read(builder.Scene(0).ToGlb());
        IReadOnlyList<MeshData?> primitives = Assert.Single(model.Meshes).Primitives;

        Assert.Equal(3, primitives.Count);
        Assert.Null(primitives[0]);
        Assert.NotNull(primitives[1]);
        Assert.Null(primitives[2]);
        Assert.Contains(model.Warnings, w => w.Contains("2 parte(s) de puntos o líneas", StringComparison.Ordinal));
    }

    [Fact]
    public void WhatIsNotUsed_IsListedInTheWarnings()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Root["animations"] = new JsonArray(new JsonObject());
        builder.Root["materials"] = new JsonArray(new JsonObject(), new JsonObject());
        builder.Root["extensionsUsed"] = new JsonArray("KHR_materials_unlit");
        builder.Node(0)["camera"] = 0;
        builder.Node(0)["skin"] = 0;
        builder.Node(0)["extensions"] = new JsonObject { ["KHR_lights_punctual"] = new JsonObject { ["light"] = 0 } };
        ((JsonObject)((JsonArray)((JsonObject)((JsonArray)builder.Root["meshes"]!)[0]!)["primitives"]!)[0]!)["targets"] = new JsonArray();

        string warnings = string.Join(" | ", Read(builder.ToGlb()).Warnings);

        Assert.Contains("1 animación(es)", warnings, StringComparison.Ordinal);
        Assert.DoesNotContain("material(es) y sus texturas", warnings, StringComparison.Ordinal); // desde la 10B, los materiales se leen
        Assert.Contains("KHR_materials_unlit", warnings, StringComparison.Ordinal);
        Assert.Contains("1 cámara(s)", warnings, StringComparison.Ordinal);
        Assert.Contains("esqueleto de 1 nodo(s)", warnings, StringComparison.Ordinal);
        Assert.Contains("1 luz(ces)", warnings, StringComparison.Ordinal);
        Assert.Contains("deformaciones (morph targets) de 1 parte(s)", warnings, StringComparison.Ordinal);
    }

    [Fact]
    public void AModelThatDrawsNothing_IsReadWithAWarning()
    {
        var builder = new GltfBuilder();
        builder.AddNode(new JsonObject { ["name"] = "Solo" });

        ModelData model = Read(builder.Scene(0).ToGltf());

        Assert.Empty(model.Meshes);
        Assert.Contains(model.Warnings, w => w.Contains("nada que se pueda dibujar", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null, "Nodo 0")]
    [InlineData("", "Nodo 0")]
    [InlineData("   ", "Nodo 0")]
    [InlineData("Brazo\tizquierdo\n", "Brazo izquierdo")]
    [InlineData("Ñandú", "Ñandú")]
    public void NodeNames_AreMadeValid(string? name, string expected)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        if (name is null)
        {
            builder.Node(0).Remove("name");
        }
        else
        {
            builder.Node(0)["name"] = name;
        }

        Assert.Equal(expected, Read(builder.ToGlb()).Nodes[0].Name);
    }

    [Fact]
    public void AVeryLongName_IsCutWithoutSplittingACharacter()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Node(0)["name"] = string.Concat(Enumerable.Repeat("ñ", 100));

        string name = Read(builder.ToGlb()).Nodes[0].Name;

        Assert.Equal(63, name.Length);
        Assert.True(Encoding.UTF8.GetByteCount(name) <= 127);
    }

    [Fact]
    public void ANameThatIsNotValidText_GetsTheFallbackName()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        string json = Encoding.UTF8.GetString(builder.ToGltf()).Replace("\"name\":\"Cuadrado\",\"mesh\"", "\"name\":\"\\uD800\",\"mesh\"", StringComparison.Ordinal);

        Assert.Equal("Nodo 0", Read(Encoding.UTF8.GetBytes(json)).Nodes[0].Name);
    }

    [Fact]
    public void ANodeWithNegativeScale_IsKept()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Node(0)["scale"] = new JsonArray(-1, 1, 1);

        Assert.Equal(new Vector3(-1f, 1f, 1f), Read(builder.ToGlb()).Nodes[0].Scale);
    }

    [Fact]
    public void ANormalOfLength0_BecomesUp()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int normals = builder.Vectors(Vector3.Zero, new Vector3(0f, 2f, 0f), Vector3.UnitX);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals)) });

        Vertex[] vertices = OnlyPrimitive(Read(builder.Scene(0).ToGlb())).Vertices.ToArray();

        Assert.Equal(new[] { Vector3.UnitY, Vector3.UnitY, Vector3.UnitX }, vertices.Select(v => v.Normal));
    }

    [Fact]
    public void HugeAndTinyNormalsAndRotations_AreStillOfLength1()
    {
        // Lo encontró la prueba de robustez: con 1e30, la longitud se desbordaba a infinito y la dirección quedaba en 0.
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ);
        int normals = builder.Vectors(new Vector3(0f, 1e30f, 0f), new Vector3(3e38f, 3e38f, 0f), new Vector3(0f, 0f, 1e-30f));
        int mesh = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals));
        builder.AddNode(new JsonObject { ["mesh"] = mesh, ["rotation"] = new JsonArray(0, 3e38, 0, 3e38) });

        ModelData model = Read(builder.Scene(0).ToGlb());
        Vertex[] vertices = OnlyPrimitive(model).Vertices.ToArray();

        TestMath.AssertClose(Vector3.UnitY, vertices[0].Normal);
        TestMath.AssertClose(Vector3.Normalize(new Vector3(1f, 1f, 0f)), vertices[1].Normal);
        TestMath.AssertClose(Vector3.UnitZ, vertices[2].Normal);
        Assert.True(MathF.Abs(Quaternion.Dot(model.Nodes[0].Rotation, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f))) > 1f - Tolerance);
    }

    [Fact]
    public void NormalsThatAreNotNumbers_AreRecalculatedPerFace_WithAWarning()
    {
        // Lo encontró un modelo real (una ciudad exportada desde otro programa): una sola normal NaN rechazaba el modelo entero.
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitZ, Vector3.UnitX);
        int normals = builder.AddAccessor(builder.AddView(GltfBuilder.FloatBytes([1f, 0f, 0f, float.NaN, 1f, 0f, 1f, 0f, 0f])), GltfBuilder.Float, "VEC3", 3);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, normals)) });

        ModelData model = Read(builder.Scene(0).ToGlb());

        // Las normales dadas apuntan a +X; las de la cara, a +Y: solo recalculándolas salen hacia arriba.
        Assert.All(OnlyPrimitive(model).Vertices.ToArray(), v => TestMath.AssertClose(Vector3.UnitY, v.Normal));
        Assert.Contains(model.Warnings, w => w.Contains("1 parte(s) había normales que no son números válidos", StringComparison.Ordinal));
    }

    [Fact]
    public void TexCoordsAndColorsThatAreNotNumbers_BecomeZeroAndWhite_WithAWarning()
    {
        var builder = new GltfBuilder();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitZ, Vector3.UnitX);
        int uvs = builder.AddAccessor(builder.AddView(GltfBuilder.FloatBytes([float.NaN, 0.5f, 1f, 1f, 0f, float.PositiveInfinity])), GltfBuilder.Float, "VEC2", 3);
        int colors = builder.AddAccessor(builder.AddView(GltfBuilder.FloatBytes([float.NaN, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f])), GltfBuilder.Float, "VEC3", 3);
        builder.AddNode(new JsonObject { ["mesh"] = builder.AddMesh(null, GltfBuilder.Primitive(positions, texCoord: uvs, color: colors)) });

        ModelData model = Read(builder.Scene(0).ToGlb());
        Vertex[] vertices = OnlyPrimitive(model).Vertices.ToArray();

        Assert.Equal(new[] { Vector2.Zero, new Vector2(1f, 1f), Vector2.Zero }, vertices.Select(v => v.TexCoord));
        Assert.Equal(new[] { Vector3.One, Vector3.UnitX, Vector3.UnitX }, vertices.Select(v => v.Color));
        Assert.Contains(model.Warnings, w => w.Contains("2 parte(s) había coordenadas de textura o colores", StringComparison.Ordinal));
    }

    [Fact]
    public void RequiredExtensionsThatOnlyChangeTheAppearance_DoNotStopTheImport()
    {
        // También lo encontraron modelos reales: pedían extensiones de materiales y luces, que de momento se ignoran.
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Root["extensionsRequired"] = new JsonArray("KHR_materials_pbrSpecularGlossiness", "KHR_texture_transform", "KHR_lights_punctual");
        builder.Root["extensionsUsed"] = new JsonArray("KHR_materials_pbrSpecularGlossiness", "KHR_texture_transform", "KHR_lights_punctual", "KHR_materials_unlit");

        ModelData model = Read(builder.ToGlb());

        Assert.Equal(2, model.TriangleCount);
        string required = Assert.Single(model.Warnings, w => w.Contains("pide extensiones de glTF para su aspecto", StringComparison.Ordinal));
        Assert.Contains("KHR_texture_transform", required, StringComparison.Ordinal);
        string used = Assert.Single(model.Warnings, w => w.Contains("usa extensiones de glTF que se ignoran", StringComparison.Ordinal));
        Assert.Equal("El modelo usa extensiones de glTF que se ignoran: KHR_materials_unlit.", used);
    }

    [Fact]
    public void TheTriangleCount_CountsEachMeshOnce()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.AddNode(new JsonObject { ["mesh"] = 0 });
        builder.Root["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 1) });

        Assert.Equal(2, Read(builder.ToGlb()).TriangleCount);
    }
}
