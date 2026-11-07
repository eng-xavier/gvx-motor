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
        Assert.Equal(36, Vertex.SizeInBytes);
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
    public void TheShortConstructor_LeavesNoNormal()
    {
        Assert.Equal(System.Numerics.Vector3.Zero, new Vertex(System.Numerics.Vector3.One, System.Numerics.Vector3.One).Normal);
    }
}
