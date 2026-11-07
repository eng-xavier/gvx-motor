using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Tests.Engine.Geometry;

/// <summary>Las normales deciden la luz: deben medir 1 y apuntar hacia fuera de cada forma.</summary>
public class PrimitiveNormalsTests
{
    private const float Tolerance = 1e-5f;

    [Fact]
    public void TheCube_HasTheNormalOfEachFace()
    {
        MeshData cube = Primitives.CreateCube();
        Vector3[] faceNormals = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

        for (int face = 0; face < 6; face++)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                Vertex vertex = cube.Vertices[(face * 4) + corner];
                Assert.Equal(faceNormals[face], vertex.Normal);

                // El vértice está en esa cara: su coordenada en el eje de la normal vale 0,5.
                Assert.Equal(0.5f, Vector3.Dot(vertex.Position, vertex.Normal), Tolerance);
            }
        }
    }

    [Fact]
    public void TheCube_NormalsAgreeWithTheTriangleWinding()
    {
        // La normal geométrica de cada triángulo, que sale del sentido antihorario, coincide con la de sus vértices.
        MeshData cube = Primitives.CreateCube();
        for (int i = 0; i < cube.IndexCount; i += 3)
        {
            Vertex a = cube.Vertices[(int)cube.Indices[i]];
            Vertex b = cube.Vertices[(int)cube.Indices[i + 1]];
            Vertex c = cube.Vertices[(int)cube.Indices[i + 2]];
            Vector3 geometric = Vector3.Normalize(Vector3.Cross(b.Position - a.Position, c.Position - a.Position));

            Assert.Equal(1f, Vector3.Dot(geometric, a.Normal), Tolerance);
        }
    }

    [Fact]
    public void ThePlane_LooksUp()
    {
        Assert.All(Primitives.CreatePlane().Vertices.ToArray(), vertex => Assert.Equal(Vector3.UnitY, vertex.Normal));
    }

    [Fact]
    public void TheSphere_NormalsPointAwayFromTheCenter()
    {
        const float radius = 0.5f;
        MeshData sphere = Primitives.CreateSphere(radius);

        Assert.All(sphere.Vertices.ToArray(), vertex =>
        {
            Assert.Equal(1f, vertex.Normal.Length(), Tolerance);
            Assert.Equal(vertex.Position / radius, vertex.Normal);
        });
    }

    [Fact]
    public void Lines_HaveNoNormal()
    {
        Assert.All(Primitives.CreateGrid().Vertices.ToArray(), vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
        Assert.All(Primitives.CreateWireCube(Vector3.One).Vertices.ToArray(), vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
    }
}
