using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Tests.Engine.Geometry;

public class MeshDataTests
{
    private static readonly Vertex[] ThreeVertices =
    [
        new(Vector3.Zero, Vector3.One),
        new(Vector3.UnitX, Vector3.One),
        new(Vector3.UnitY, Vector3.One),
    ];

    [Fact]
    public void Bounds_EnvelopEveryVertex()
    {
        var mesh = new MeshData(
            [new(new Vector3(-1f, 5f, 2f), Vector3.One), new(new Vector3(3f, -2f, 4f), Vector3.One), new(new Vector3(0f, 0f, -6f), Vector3.One)],
            [0, 1, 2]);

        Assert.Equal(new Vector3(-1f, -2f, -6f), mesh.BoundsMin);
        Assert.Equal(new Vector3(3f, 5f, 4f), mesh.BoundsMax);
    }

    [Fact]
    public void Constructor_AcceptsValidTriangle()
    {
        var mesh = new MeshData(ThreeVertices, [0, 1, 2]);

        Assert.Equal(3, mesh.VertexCount);
        Assert.Equal(3, mesh.IndexCount);
        Assert.Equal(1, mesh.TriangleCount);
    }

    [Fact]
    public void Constructor_RejectsEmptyVertices()
    {
        Assert.Throws<ArgumentException>(() => new MeshData([], [0, 1, 2]));
    }

    [Theory]
    [InlineData(new uint[0])]
    [InlineData(new uint[] { 0, 1 })]
    [InlineData(new uint[] { 0, 1, 2, 0 })]
    public void Constructor_RejectsIndexCountNotMultipleOfThree(uint[] indices)
    {
        Assert.Throws<ArgumentException>(() => new MeshData(ThreeVertices, indices));
    }

    [Fact]
    public void Constructor_RejectsIndexOutOfRange()
    {
        var ex = Assert.Throws<ArgumentException>(() => new MeshData(ThreeVertices, [0, 1, 3]));
        Assert.Contains("3", ex.Message);
    }

    [Fact]
    public void Constructor_CopiesInputArrays()
    {
        Vertex[] vertices = (Vertex[])ThreeVertices.Clone();
        uint[] indices = [0, 1, 2];
        var mesh = new MeshData(vertices, indices);

        vertices[0] = new Vertex(new Vector3(9f), Vector3.Zero);
        indices[0] = 2;

        Assert.Equal(Vector3.Zero, mesh.Vertices[0].Position);
        Assert.Equal(0u, mesh.Indices[0]);
    }

    [Fact]
    public void Constructor_UsesTrianglesByDefault()
    {
        var mesh = new MeshData(ThreeVertices, [0, 1, 2]);

        Assert.Equal(MeshTopology.Triangles, mesh.Topology);
        Assert.Equal(0, mesh.LineCount);
    }

    [Fact]
    public void Constructor_AcceptsValidLines()
    {
        var mesh = new MeshData(ThreeVertices, [0, 1, 1, 2], MeshTopology.Lines);

        Assert.Equal(MeshTopology.Lines, mesh.Topology);
        Assert.Equal(2, mesh.LineCount);
        Assert.Equal(0, mesh.TriangleCount);
    }

    [Theory]
    [InlineData(new uint[0])]
    [InlineData(new uint[] { 0 })]
    [InlineData(new uint[] { 0, 1, 2 })]
    public void Constructor_RejectsLinesWithIndexCountNotMultipleOfTwo(uint[] indices)
    {
        var ex = Assert.Throws<ArgumentException>(() => new MeshData(ThreeVertices, indices, MeshTopology.Lines));
        Assert.Contains("múltiplo de 2", ex.Message);
    }

    [Fact]
    public void Constructor_RejectsLineIndexOutOfRange()
    {
        Assert.Throws<ArgumentException>(() => new MeshData(ThreeVertices, [0, 3], MeshTopology.Lines));
    }

    [Fact]
    public void Constructor_RejectsUnknownTopology()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshData(ThreeVertices, [0, 1, 2], (MeshTopology)99));
    }
}
