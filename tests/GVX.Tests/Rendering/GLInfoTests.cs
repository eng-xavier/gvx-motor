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

    private static GLInfo CreateInfo(GLVersion? version) =>
        new("Vendor", "Renderer", "texto", "GLSL", version);
}
