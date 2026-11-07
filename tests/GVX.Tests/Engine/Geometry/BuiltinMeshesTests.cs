using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Geometry;

public class BuiltinMeshesTests
{
    [Fact]
    public void EveryKey_LeadsToItsMesh_AndBack()
    {
        Assert.Equal(["cube", "plane", "sphere"], BuiltinMeshes.Keys);

        foreach (string key in BuiltinMeshes.Keys)
        {
            Assert.True(BuiltinMeshes.TryGet(key, out MeshData? mesh));
            Assert.True(BuiltinMeshes.TryGetKey(mesh, out string? back));
            Assert.Equal(key, back);
        }
    }

    [Fact]
    public void Keys_AreTheRightShapes()
    {
        Assert.Equal(Primitives.CreateCube().TriangleCount, BuiltinMeshes.Cube.TriangleCount);
        Assert.Equal(Primitives.CreatePlane().TriangleCount, BuiltinMeshes.Plane.TriangleCount);
        Assert.Equal(Primitives.CreateSphere().TriangleCount, BuiltinMeshes.Sphere.TriangleCount);
    }

    [Theory]
    [InlineData("Cube")]
    [InlineData("cubo")]
    [InlineData(" cube")]
    [InlineData("")]
    public void UnknownKeys_AreRejected(string key)
    {
        Assert.False(BuiltinMeshes.TryGet(key, out MeshData? mesh));
        Assert.Null(mesh);
    }

    [Fact]
    public void AnEqualCube_CreatedApart_IsNotABuiltinMesh()
    {
        Assert.False(BuiltinMeshes.TryGetKey(Primitives.CreateCube(), out string? key));
        Assert.Null(key);
    }

    [Theory]
    [InlineData(PrimitiveShape.Cube, "cube")]
    [InlineData(PrimitiveShape.Plane, "plane")]
    [InlineData(PrimitiveShape.Sphere, "sphere")]
    public void SceneEditor_CreatesShapesWithTheBuiltinMeshes(PrimitiveShape shape, string expectedKey)
    {
        var editor = new SceneEditor();

        GameObject created = editor.CreatePrimitive(shape, Vector3.Zero);

        Assert.True(BuiltinMeshes.TryGetKey(created.GetComponent<MeshRenderer>()!.Mesh, out string? key));
        Assert.Equal(expectedKey, key);
    }
}
