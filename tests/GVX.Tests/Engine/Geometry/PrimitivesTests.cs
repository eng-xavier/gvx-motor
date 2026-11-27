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

    [Fact]
    public void CreateCube_Has24VerticesAnd12Triangles()
    {
        MeshData cube = Primitives.CreateCube();

        Assert.Equal(24, cube.VertexCount);
        Assert.Equal(36, cube.IndexCount);
        Assert.Equal(12, cube.TriangleCount);
    }

    [Fact]
    public void CreateCube_EveryTriangleFacesOutward()
    {
        // En una figura convexa centrada en el origen, un triángulo en sentido antihorario visto desde
        // fuera tiene su normal (producto vectorial de dos aristas) apuntando hacia fuera.
        MeshData cube = Primitives.CreateCube();
        ReadOnlySpan<Vertex> v = cube.Vertices;
        ReadOnlySpan<uint> idx = cube.Indices;

        for (int t = 0; t < cube.TriangleCount; t++)
        {
            Vector3 a = v[(int)idx[t * 3]].Position;
            Vector3 b = v[(int)idx[(t * 3) + 1]].Position;
            Vector3 c = v[(int)idx[(t * 3) + 2]].Position;

            Vector3 normal = Vector3.Cross(b - a, c - a);
            Vector3 centroid = (a + b + c) / 3f;

            Assert.True(Vector3.Dot(normal, centroid) > 0f, $"El triángulo {t} mira hacia dentro (sentido horario).");
        }
    }

    [Fact]
    public void CreateCube_IsWhite()
    {
        // El color lo ponen el material y la textura, que multiplican al del vértice: con blanco se ven tal cual.
        Assert.All(Primitives.CreateCube().Vertices.ToArray(), v => Assert.Equal(Vector3.One, v.Color));
        Assert.Equal(Vector3.One, Primitives.ShapeColor);
    }

    [Fact]
    public void CreateCube_CornersAreAtHalfTheSize()
    {
        foreach (Vertex vertex in Primitives.CreateCube(size: 2f).Vertices)
        {
            Assert.Equal(1f, MathF.Abs(vertex.Position.X));
            Assert.Equal(1f, MathF.Abs(vertex.Position.Y));
            Assert.Equal(1f, MathF.Abs(vertex.Position.Z));
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void CreateCube_RejectsNonPositiveSize(float size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.CreateCube(size));
    }

    [Fact]
    public void CreateWireCube_HasTwelveEdgesOfTheSameLengthAndColor()
    {
        var color = new Vector3(0.1f, 0.2f, 0.3f);
        MeshData wire = Primitives.CreateWireCube(color);
        ReadOnlySpan<Vertex> v = wire.Vertices;
        ReadOnlySpan<uint> idx = wire.Indices;
        var edges = new HashSet<(uint, uint)>();

        Assert.Equal(MeshTopology.Lines, wire.Topology);
        Assert.Equal(12, wire.LineCount);
        for (int line = 0; line < wire.LineCount; line++)
        {
            uint from = idx[line * 2];
            uint to = idx[(line * 2) + 1];
            Assert.Equal(1f, Vector3.Distance(v[(int)from].Position, v[(int)to].Position));
            Assert.Equal(color, v[(int)from].Color);
            Assert.True(edges.Add((Math.Min(from, to), Math.Max(from, to))), "Una arista está repetida.");
        }
    }

    [Fact]
    public void CreateWireCube_EnvelopsAUnitCube()
    {
        MeshData wire = Primitives.CreateWireCube(Vector3.One);

        Assert.Equal(Primitives.CreateCube().BoundsMin, wire.BoundsMin);
        Assert.Equal(Primitives.CreateCube().BoundsMax, wire.BoundsMax);
    }

    [Fact]
    public void CreatePlane_IsTwoTrianglesFacingUp()
    {
        MeshData plane = Primitives.CreatePlane();
        ReadOnlySpan<Vertex> v = plane.Vertices;
        ReadOnlySpan<uint> idx = plane.Indices;

        Assert.Equal(2, plane.TriangleCount);
        for (int t = 0; t < plane.TriangleCount; t++)
        {
            Vector3 a = v[(int)idx[t * 3]].Position;
            Vector3 b = v[(int)idx[(t * 3) + 1]].Position;
            Vector3 c = v[(int)idx[(t * 3) + 2]].Position;

            Assert.True(Vector3.Cross(b - a, c - a).Y > 0f, $"El triángulo {t} mira hacia abajo.");
        }
    }

    [Fact]
    public void CreatePlane_LiesFlatWithTheGivenSizeAndOneColor()
    {
        Vertex[] vertices = Primitives.CreatePlane(size: 4f).Vertices.ToArray();

        Assert.All(vertices, v => Assert.Equal(0f, v.Position.Y));
        Assert.All(vertices, v => Assert.Equal(Primitives.ShapeColor, v.Color));
        Assert.Equal(-2f, vertices.Min(v => v.Position.X));
        Assert.Equal(2f, vertices.Max(v => v.Position.X));
        Assert.Equal(-2f, vertices.Min(v => v.Position.Z));
        Assert.Equal(2f, vertices.Max(v => v.Position.Z));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void CreatePlane_RejectsNonPositiveSize(float size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.CreatePlane(size));
    }

    // Vértices: uno por división en cada polo, y en cada anillo intermedio uno por división más el de la costura.
    [Theory]
    [InlineData(32, 16, 559, 960)]
    [InlineData(3, 2, 10, 6)]
    [InlineData(8, 4, 43, 48)]
    public void CreateSphere_HasTheExpectedCounts(int segments, int rings, int expectedVertices, int expectedTriangles)
    {
        MeshData sphere = Primitives.CreateSphere(segments: segments, rings: rings);

        Assert.Equal(expectedVertices, sphere.VertexCount);
        Assert.Equal(expectedTriangles, sphere.TriangleCount);
    }

    [Fact]
    public void CreateSphere_EveryVertexIsAtTheRadius()
    {
        foreach (Vertex vertex in Primitives.CreateSphere(radius: 2f).Vertices)
        {
            Assert.Equal(2f, vertex.Position.Length(), 0.0001f);
        }
    }

    [Fact]
    public void CreateSphere_EveryTriangleFacesOutward()
    {
        MeshData sphere = Primitives.CreateSphere();
        ReadOnlySpan<Vertex> v = sphere.Vertices;
        ReadOnlySpan<uint> idx = sphere.Indices;

        for (int t = 0; t < sphere.TriangleCount; t++)
        {
            Vector3 a = v[(int)idx[t * 3]].Position;
            Vector3 b = v[(int)idx[(t * 3) + 1]].Position;
            Vector3 c = v[(int)idx[(t * 3) + 2]].Position;

            Vector3 normal = Vector3.Cross(b - a, c - a);

            Assert.True(normal.Length() > 0f, $"El triángulo {t} no tiene área.");
            Assert.True(Vector3.Dot(normal, (a + b + c) / 3f) > 0f, $"El triángulo {t} mira hacia dentro.");
        }
    }

    [Fact]
    public void CreateSphere_HasNoHoles()
    {
        // En una superficie cerrada, cada arista la comparten dos triángulos y se recorre una vez en cada sentido. Las
        // aristas se comparan por la posición de sus extremos, no por el número de vértice: en la costura y en los polos
        // hay vértices distintos en el mismo sitio (cada uno con su punto de la imagen), y eso no es un agujero.
        MeshData sphere = Primitives.CreateSphere();
        ReadOnlySpan<Vertex> v = sphere.Vertices;
        ReadOnlySpan<uint> idx = sphere.Indices;
        var edges = new HashSet<(PositionKey From, PositionKey To)>();

        for (int t = 0; t < sphere.TriangleCount; t++)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                var from = new PositionKey(v[(int)idx[(t * 3) + corner]].Position);
                var to = new PositionKey(v[(int)idx[(t * 3) + ((corner + 1) % 3)]].Position);
                Assert.True(edges.Add((from, to)), "Una arista se repite en el mismo sentido.");
            }
        }

        Assert.All(edges, edge => Assert.Contains((edge.To, edge.From), edges));
    }

    [Fact]
    public void CreateSphere_IsWhite()
    {
        Assert.All(Primitives.CreateSphere().Vertices.ToArray(), v => Assert.Equal(Primitives.ShapeColor, v.Color));
    }

    [Theory]
    [InlineData(0f, 32, 16)]
    [InlineData(-1f, 32, 16)]
    [InlineData(1f, 2, 16)]
    [InlineData(1f, 32, 1)]
    public void CreateSphere_RejectsInvalidValues(float radius, int segments, int rings)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.CreateSphere(radius, segments, rings));
    }

    [Fact]
    public void CreateGrid_HasTheExpectedNumberOfLines()
    {
        MeshData grid = Primitives.CreateGrid();

        // 21 líneas en cada dirección para cubrir 20 x 20 celdas.
        Assert.Equal(MeshTopology.Lines, grid.Topology);
        Assert.Equal(42, grid.LineCount);
        Assert.Equal(84, grid.VertexCount);
        Assert.Equal(0, grid.TriangleCount);
    }

    [Fact]
    public void CreateGrid_LiesOnTheFloorAndReachesTheEdges()
    {
        Vertex[] vertices = Primitives.CreateGrid().Vertices.ToArray();

        Assert.All(vertices, v => Assert.Equal(0f, v.Position.Y));
        Assert.Equal(-10f, vertices.Min(v => v.Position.X));
        Assert.Equal(10f, vertices.Max(v => v.Position.X));
        Assert.Equal(-10f, vertices.Min(v => v.Position.Z));
        Assert.Equal(10f, vertices.Max(v => v.Position.Z));
    }

    [Fact]
    public void CreateGrid_IsSymmetric()
    {
        HashSet<Vector3> positions = Primitives.CreateGrid().Vertices.ToArray().Select(v => v.Position).ToHashSet();

        foreach (Vector3 position in positions)
        {
            Assert.Contains(new Vector3(-position.X, 0f, position.Z), positions);
            Assert.Contains(new Vector3(position.X, 0f, -position.Z), positions);
        }
    }

    [Fact]
    public void CreateGrid_EachAxisIsOneLineOfItsOwnColor()
    {
        List<(Vector3 From, Vector3 To, Vector3 Color)> lines = GridLines(Primitives.CreateGrid());

        (Vector3 from, Vector3 to, _) = Assert.Single(lines, l => l.Color == Primitives.GridAxisXColor);
        Assert.Equal(new Vector3(-10f, 0f, 0f), from);
        Assert.Equal(new Vector3(10f, 0f, 0f), to);

        (from, to, _) = Assert.Single(lines, l => l.Color == Primitives.GridAxisZColor);
        Assert.Equal(new Vector3(0f, 0f, -10f), from);
        Assert.Equal(new Vector3(0f, 0f, 10f), to);
    }

    [Fact]
    public void CreateGrid_EveryOtherLineIsGray()
    {
        List<(Vector3 From, Vector3 To, Vector3 Color)> lines = GridLines(Primitives.CreateGrid());

        Assert.Equal(40, lines.Count(l => l.Color == Primitives.GridLineColor));
    }

    [Fact]
    public void CreateGrid_PutsTheAxesFirst()
    {
        List<(Vector3 From, Vector3 To, Vector3 Color)> lines = GridLines(Primitives.CreateGrid());

        Assert.Equal(Primitives.GridAxisXColor, lines[0].Color);
        Assert.Equal(Primitives.GridAxisZColor, lines[1].Color);
    }

    [Fact]
    public void CreateGrid_UsesTheSizeAndSpacing()
    {
        MeshData grid = Primitives.CreateGrid(halfSize: 2, spacing: 0.5f);
        float[] coordinates = grid.Vertices.ToArray().Select(v => v.Position.X).Distinct().Order().ToArray();

        Assert.Equal(10, grid.LineCount);
        Assert.Equal(new[] { -1f, -0.5f, 0f, 0.5f, 1f }, coordinates);
    }

    [Theory]
    [InlineData(0, 1f)]
    [InlineData(-1, 1f)]
    [InlineData(10, 0f)]
    [InlineData(10, -1f)]
    public void CreateGrid_RejectsNonPositiveValues(int halfSize, float spacing)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.CreateGrid(halfSize, spacing));
    }

    private static List<(Vector3 From, Vector3 To, Vector3 Color)> GridLines(MeshData grid)
    {
        ReadOnlySpan<Vertex> v = grid.Vertices;
        ReadOnlySpan<uint> idx = grid.Indices;
        var lines = new List<(Vector3, Vector3, Vector3)>();

        for (int line = 0; line < grid.LineCount; line++)
        {
            Vertex from = v[(int)idx[line * 2]];
            Vertex to = v[(int)idx[(line * 2) + 1]];
            Assert.Equal(from.Color, to.Color);
            lines.Add((from.Position, to.Position, from.Color));
        }

        return lines;
    }

    private static (Vector2 A, Vector2 B, Vector2 C) TrianglePoints(MeshData mesh)
    {
        ReadOnlySpan<Vertex> v = mesh.Vertices;
        return (
            new Vector2(v[0].Position.X, v[0].Position.Y),
            new Vector2(v[1].Position.X, v[1].Position.Y),
            new Vector2(v[2].Position.X, v[2].Position.Y));
    }

    /// <summary>Una posición redondeada a una diezmilésima: dos vértices en el mismo sitio dan la misma.</summary>
    private readonly record struct PositionKey(int X, int Y, int Z)
    {
        public PositionKey(Vector3 position)
            : this((int)MathF.Round(position.X * 10_000f), (int)MathF.Round(position.Y * 10_000f), (int)MathF.Round(position.Z * 10_000f))
        {
        }
    }

    // Un punto está dentro si queda al mismo lado de las tres aristas.
    private static bool Contains(Vector2 a, Vector2 b, Vector2 c, Vector2 p)
    {
        static float Side(Vector2 from, Vector2 to, Vector2 point) =>
            ((to.X - from.X) * (point.Y - from.Y)) - ((to.Y - from.Y) * (point.X - from.X));

        return Side(a, b, p) >= 0f && Side(b, c, p) >= 0f && Side(c, a, p) >= 0f;
    }
}
