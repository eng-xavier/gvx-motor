using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GVX.Engine.Geometry;

namespace GVX.Tests.Engine.Geometry;

// La GPU lee los vértices byte a byte con los desplazamientos que le indica GpuMesh.
// Si la disposición real de Vertex no coincidiera con esas constantes, la imagen saldría corrupta.
public class VertexTests
{
    [Fact]
    public void SizeInBytes_MatchesRealSize()
    {
        Assert.Equal(44, Vertex.SizeInBytes);
        Assert.Equal(Vertex.SizeInBytes, Unsafe.SizeOf<Vertex>());
        Assert.Equal(Vertex.SizeInBytes, Marshal.SizeOf<Vertex>());
    }

    [Fact]
    public void PositionOffset_MatchesRealLayout()
    {
        Assert.Equal(Vertex.PositionOffset, (int)Marshal.OffsetOf<Vertex>(nameof(Vertex.Position)));
    }

    [Fact]
    public void ColorOffset_MatchesRealLayout()
    {
        Assert.Equal(Vertex.ColorOffset, (int)Marshal.OffsetOf<Vertex>(nameof(Vertex.Color)));
    }

    [Fact]
    public void NormalOffset_MatchesRealLayout()
    {
        Assert.Equal(Vertex.NormalOffset, (int)Marshal.OffsetOf<Vertex>(nameof(Vertex.Normal)));
    }

    [Fact]
    public void TexCoordOffset_MatchesRealLayout()
    {
        Assert.Equal(36, Vertex.TexCoordOffset);
        Assert.Equal(Vertex.TexCoordOffset, (int)Marshal.OffsetOf<Vertex>(nameof(Vertex.TexCoord)));
    }

    [Fact]
    public void TheShortConstructor_LeavesNoNormal()
    {
        Assert.Equal(System.Numerics.Vector3.Zero, new Vertex(System.Numerics.Vector3.One, System.Numerics.Vector3.One).Normal);
    }

    [Fact]
    public void TheShorterConstructors_LeaveTexCoordAtZero()
    {
        var one = System.Numerics.Vector3.One;

        Assert.Equal(System.Numerics.Vector2.Zero, new Vertex(one, one).TexCoord);
        Assert.Equal(System.Numerics.Vector2.Zero, new Vertex(one, one, one).TexCoord);
    }

    [Fact]
    public void TheFullConstructor_KeepsEveryValue()
    {
        var vertex = new Vertex(new(1f, 2f, 3f), new(0.1f, 0.2f, 0.3f), new(0f, 1f, 0f), new(0.25f, 0.75f));

        Assert.Equal(new System.Numerics.Vector3(1f, 2f, 3f), vertex.Position);
        Assert.Equal(new System.Numerics.Vector3(0.1f, 0.2f, 0.3f), vertex.Color);
        Assert.Equal(System.Numerics.Vector3.UnitY, vertex.Normal);
        Assert.Equal(new System.Numerics.Vector2(0.25f, 0.75f), vertex.TexCoord);
    }
}
