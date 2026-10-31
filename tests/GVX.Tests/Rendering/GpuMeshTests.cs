using GVX.Engine.Geometry;
using GVX.Rendering.OpenGL;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Tests.Rendering;

// Solo se prueba la traducción de tipos: crear una malla de verdad necesita un contexto OpenGL.
public class GpuMeshTests
{
    [Theory]
    [InlineData(MeshTopology.Triangles, PrimitiveType.Triangles)]
    [InlineData(MeshTopology.Lines, PrimitiveType.Lines)]
    public void ToPrimitiveType_TranslatesEachTopology(MeshTopology topology, PrimitiveType expected)
    {
        Assert.Equal(expected, GpuMesh.ToPrimitiveType(topology));
    }

    [Fact]
    public void ToPrimitiveType_RejectsUnknownTopology()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GpuMesh.ToPrimitiveType((MeshTopology)99));
    }
}
