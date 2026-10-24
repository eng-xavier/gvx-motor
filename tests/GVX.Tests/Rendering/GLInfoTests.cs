using GVX.Rendering.OpenGL;

namespace GVX.Tests.Rendering;

public class GLInfoTests
{
    [Fact]
    public void MeetsRequirement_IsTrueFor46()
    {
        Assert.True(CreateInfo(new GLVersion(4, 6)).MeetsRequirement);
    }

    [Fact]
    public void MeetsRequirement_IsFalseFor33()
    {
        Assert.False(CreateInfo(new GLVersion(3, 3)).MeetsRequirement);
    }

    [Fact]
    public void MeetsRequirement_IsFalseWhenVersionIsUnknown()
    {
        Assert.False(CreateInfo(null).MeetsRequirement);
    }

    [Theory]
    [InlineData(24, true)]
    [InlineData(32, true)]
    [InlineData(16, false)]
    [InlineData(0, false)]
    public void HasRequiredDepthBuffer_NeedsAtLeast24Bits(int depthBits, bool expected)
    {
        GLInfo info = CreateInfo(new GLVersion(4, 5)) with { DepthBits = depthBits };

        Assert.Equal(expected, info.HasRequiredDepthBuffer);
    }

    private static GLInfo CreateInfo(GLVersion? version) =>
        new("Vendor", "Renderer", "texto", "GLSL", version);
}
