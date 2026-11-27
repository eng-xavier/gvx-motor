using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using GVX.Assets.Models;
using GVX.Engine.Models;

namespace GVX.Tests.Assets;

// Un archivo dañado o preparado con mala intención solo puede dar un modelo o un ModelFileException: nunca otra
// excepción, ni un modelo con datos imposibles.
public class GltfReaderRobustnessTests
{
    /// <summary>Un modelo con de todo: jerarquía, matriz, colores, índices de 16 bits, una tira y un accesor disperso.</summary>
    private static GltfBuilder RichModel()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        int positions = builder.Vectors(Vector3.Zero, Vector3.UnitZ, Vector3.UnitX, new Vector3(1f, 0f, 1f), new Vector3(2f, 0f, 0f));
        int indices = builder.ShortIndices(0, 1, 2, 3, 4);
        int sparseIndices = builder.AddView([2]);
        int sparseValues = builder.AddView(GltfBuilder.FloatBytes([1f, 0.5f, 0f]));
        builder.Accessor(positions)["sparse"] = new JsonObject
        {
            ["count"] = 1,
            ["indices"] = new JsonObject { ["bufferView"] = sparseIndices, ["componentType"] = GltfBuilder.UnsignedByte },
            ["values"] = new JsonObject { ["bufferView"] = sparseValues },
        };
        int strip = builder.AddMesh("Tira", GltfBuilder.Primitive(positions, indices: indices, mode: 5));
        int child = builder.AddNode(new JsonObject
        {
            ["name"] = "Hijo",
            ["mesh"] = strip,
            ["matrix"] = new JsonArray(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 3, 0, 0, 1),
        });
        builder.Node(0)["children"] = new JsonArray(child);
        builder.Node(0)["rotation"] = new JsonArray(0, 0.38268343, 0, 0.9238795);
        return builder;
    }

    private static void ReadOrReject(byte[] file)
    {
        try
        {
            ModelData model = GltfReader.Decode(file, _ => throw new ModelFileException("Sin archivos externos en esta prueba."));
            CheckIsSane(model);
        }
        catch (ModelFileException)
        {
            // Correcto: rechazado con su motivo.
        }
    }

    /// <summary>Lo que se devuelve tiene que poder usarse: índices dentro de rango, números finitos, nombres que sirven.</summary>
    private static void CheckIsSane(ModelData model)
    {
        foreach (ModelNode node in model.Nodes)
        {
            Assert.False(string.IsNullOrWhiteSpace(node.Name));
            Assert.True(Encoding.UTF8.GetByteCount(node.Name) <= 127);
            Assert.True(float.IsFinite(node.Position.X + node.Position.Y + node.Position.Z));
            Assert.True(float.IsFinite(node.Scale.X + node.Scale.Y + node.Scale.Z));
            Assert.InRange(node.Rotation.Length(), 0.999f, 1.001f);
        }

        foreach (ModelMesh mesh in model.Meshes)
        {
            foreach (var primitive in mesh.Primitives)
            {
                if (primitive is null)
                {
                    continue;
                }

                foreach (var vertex in primitive.Vertices)
                {
                    Assert.True(float.IsFinite(vertex.Position.X + vertex.Position.Y + vertex.Position.Z));
                    Assert.InRange(vertex.Normal.Length(), 0.999f, 1.001f);
                    Assert.InRange(vertex.Color.X, 0f, 1f);
                    Assert.InRange(vertex.Color.Y, 0f, 1f);
                    Assert.InRange(vertex.Color.Z, 0f, 1f);
                }
            }
        }
    }

    [Fact]
    public void TheRichModel_IsReadCorrectly()
    {
        ModelData model = GltfReader.Decode(RichModel().ToGlb(), null);

        Assert.Equal(2, model.Meshes.Count);
        Assert.Equal(3, model.Meshes[1].Primitives[0]!.TriangleCount);
        Assert.Equal(new Vector3(3f, 0f, 0f), model.Nodes[1].Position);
        CheckIsSane(model);
    }

    [Fact]
    public void AGlbCutAtEveryByte_IsReadOrRejected()
    {
        byte[] glb = RichModel().ToGlb();
        for (int length = 0; length < glb.Length; length++)
        {
            ReadOrReject(glb[..length]);
        }
    }

    [Fact]
    public void AGlbWithEveryBitChanged_IsReadOrRejected()
    {
        byte[] glb = RichModel().ToGlb();
        for (int bit = 0; bit < glb.Length * 8; bit++)
        {
            byte[] damaged = (byte[])glb.Clone();
            damaged[bit / 8] ^= (byte)(1 << (bit % 8));
            ReadOrReject(damaged);
        }
    }

    [Fact]
    public void AGlbWithItsDeclaredLengthsChanged_IsReadOrRejected()
    {
        // Los números que dicen tamaños son los más peligrosos: se prueban todos sus valores extremos.
        byte[] glb = RichModel().ToGlb();
        uint[] values = [0, 1, 3, 4, 7, 8, 12, 0x7FFFFFFF, 0x80000000, 0xFFFFFFF0, 0xFFFFFFFF];
        foreach (int offset in new[] { 8, 12, 20 + BitConverter.ToInt32(glb, 12) })
        {
            foreach (uint value in values)
            {
                byte[] damaged = (byte[])glb.Clone();
                BitConverter.GetBytes(value).CopyTo(damaged, offset);
                ReadOrReject(damaged);
            }
        }
    }

    [Fact]
    public void ThousandsOfRandomlyDamagedFiles_AreReadOrRejected()
    {
        // Semilla fija: los casos son siempre los mismos y un fallo se puede repetir.
        var random = new Random(20261127);
        byte[] glb = RichModel().ToGlb();
        byte[] gltf = RichModel().ToGltf();
        for (int round = 0; round < 6000; round++)
        {
            byte[] damaged = (byte[])(round % 2 == 0 ? glb : gltf).Clone();
            int changes = random.Next(1, 8);
            for (int i = 0; i < changes; i++)
            {
                damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            }

            ReadOrReject(damaged);
        }
    }

    [Fact]
    public void ThousandsOfRandomlyChangedNumbersInTheJson_AreReadOrRejected()
    {
        // Cambiar un número del JSON por otro llega más adentro que estropear bytes: el texto sigue siendo JSON válido.
        var random = new Random(9);
        string json = Encoding.UTF8.GetString(RichModel().ToGltf());
        int[] numberStarts = [.. Enumerable.Range(1, json.Length - 1).Where(i => char.IsDigit(json[i]) && !char.IsDigit(json[i - 1]) && json[i - 1] != '.' && json[i - 1] != 'e')];
        string[] replacements = ["0", "1", "2", "3", "4", "5", "-1", "65535", "4294967295", "2147483648", "1e30", "-0.5", "0.0001"];
        for (int round = 0; round < 4000; round++)
        {
            int start = numberStarts[random.Next(numberStarts.Length)];
            int end = start;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] is '.' or 'e' or 'E' or '-' or '+'))
            {
                end++;
            }

            string changed = string.Concat(json.AsSpan(0, start), replacements[random.Next(replacements.Length)], json.AsSpan(end));
            ReadOrReject(Encoding.UTF8.GetBytes(changed));
        }
    }
}
