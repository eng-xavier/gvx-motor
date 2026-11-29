using GVX.Engine.Geometry;
using GVX.Rendering.OpenGL;

namespace GVX.Tests.Rendering;

public class GpuMemoryTests
{
    [Theory]
    [InlineData(1, 1, false, 4)]
    [InlineData(1, 1, true, 4)]
    [InlineData(8, 8, false, 256)]
    [InlineData(2, 2, true, (4 + 1) * 4)]
    [InlineData(64, 64, true, (4096 + 1024 + 256 + 64 + 16 + 4 + 1) * 4)]
    [InlineData(4, 1, true, (4 + 2 + 1) * 4)]
    [InlineData(1, 8, true, (8 + 4 + 2 + 1) * 4)]
    [InlineData(5, 3, true, (15 + 2 + 1) * 4)]
    public void TextureBytes_SumsEveryReducedVersionDownToOnePixel(int width, int height, bool mipmaps, long expected)
    {
        Assert.Equal(expected, GpuMemory.TextureBytes(width, height, mipmaps));
    }

    [Fact]
    public void TextureBytes_WithMipmaps_IsAboutAThirdMore()
    {
        long plain = GpuMemory.TextureBytes(2048, 2048, mipmaps: false);
        long withMipmaps = GpuMemory.TextureBytes(2048, 2048, mipmaps: true);

        Assert.Equal(16L * 1024 * 1024, plain);
        Assert.InRange(withMipmaps / (double)plain, 1.333, 1.334);
    }

    [Fact]
    public void TextureBytes_DoesNotOverflowWithTheLargestTextures()
    {
        Assert.Equal(16384L * 16384 * 4, GpuMemory.TextureBytes(16384, 16384, mipmaps: false));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-4, 4)]
    public void TextureBytes_RejectsSizesThatAreNotPositive(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GpuMemory.TextureBytes(width, height, mipmaps: true));
    }

    [Fact]
    public void MeshBytes_CountsTheVerticesAndTheIndices()
    {
        Assert.Equal((24L * Vertex.SizeInBytes) + (36L * 4), GpuMemory.MeshBytes(24, 36));
        Assert.Equal(0, GpuMemory.MeshBytes(0, 0));
        Assert.Equal(44, Vertex.SizeInBytes);
    }

    [Fact]
    public void MeshBytes_RejectsNegativeCounts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GpuMemory.MeshBytes(-1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => GpuMemory.MeshBytes(3, -1));
    }

    [Fact]
    public void TargetBytes_IsFourBytesPerPixelWithoutMipmaps()
    {
        Assert.Equal(1280L * 720 * 4, GpuMemory.TargetBytes(1280, 720));
    }
}
