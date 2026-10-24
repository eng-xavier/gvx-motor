using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Tests.Engine.Geometry;

public class PrimitivesTests
{
    [Fact]
    public void CreateTriangle_HasThreeVerticesAndOneTriangle()
    {
        MeshData triangle = Primitives.CreateTriangle();

        Assert.Equal(3, triangle.VertexCount);
        Assert.Equal(new uint[] { 0, 1, 2 }, triangle.Indices.ToArray());
    }

    [Fact]
    public void CreateTriangle_IsCounterClockwise()
    {
        // Área con signo en 2D: positiva si los vértices giran en sentido antihorario.
        (Vector2 a, Vector2 b, Vector2 c) = TrianglePoints(Primitives.CreateTriangle());
        float signedArea = ((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y));

        Assert.True(signedArea > 0f, $"Área con signo {signedArea}: el triángulo va en sentido horario.");
    }

    [Fact]
    public void CreateTriangle_FitsInsideNormalizedCoordinates()
    {
        foreach (Vertex vertex in Primitives.CreateTriangle().Vertices)
        {
            Assert.InRange(vertex.Position.X, -1f, 1f);
            Assert.InRange(vertex.Position.Y, -1f, 1f);
            Assert.Equal(0f, vertex.Position.Z);
        }
    }

    [Fact]
    public void CreateTriangle_CoversCenterButNotCorner()
    {
        // La prueba de humo lee el píxel central y el de la esquina inferior izquierda.
        (Vector2 a, Vector2 b, Vector2 c) = TrianglePoints(Primitives.CreateTriangle());

        Assert.True(Contains(a, b, c, Vector2.Zero), "El centro de la pantalla debe quedar dentro del triángulo.");
        Assert.False(Contains(a, b, c, new Vector2(-0.99f, -0.99f)), "La esquina debe quedar fuera del triángulo.");
    }

    [Fact]
    public void CreateTriangle_UsesRedGreenAndBlue()
    {
        Vector3[] colors = Primitives.CreateTriangle().Vertices.ToArray().Select(v => v.Color).ToArray();

        Assert.Equal(new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }, colors);
    }

    private static (Vector2 A, Vector2 B, Vector2 C) TrianglePoints(MeshData mesh)
    {
        ReadOnlySpan<Vertex> v = mesh.Vertices;
        return (
            new Vector2(v[0].Position.X, v[0].Position.Y),
            new Vector2(v[1].Position.X, v[1].Position.Y),
            new Vector2(v[2].Position.X, v[2].Position.Y));
    }

    // Un punto está dentro si queda al mismo lado de las tres aristas.
    private static bool Contains(Vector2 a, Vector2 b, Vector2 c, Vector2 p)
    {
        static float Side(Vector2 from, Vector2 to, Vector2 point) =>
            ((to.X - from.X) * (point.Y - from.Y)) - ((to.Y - from.Y) * (point.X - from.X));

        return Side(a, b, p) >= 0f && Side(b, c, p) >= 0f && Side(c, a, p) >= 0f;
    }
}
