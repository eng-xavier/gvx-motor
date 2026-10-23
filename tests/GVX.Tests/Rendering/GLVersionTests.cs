using GVX.Rendering.OpenGL;

namespace GVX.Tests.Rendering;

public class GLVersionTests
{
    [Theory]
    [InlineData("4.6.0 Core Profile Context 25.8.1.250630", 4, 6)] // AMD
    [InlineData("4.5.0 NVIDIA 560.94", 4, 5)]                      // NVIDIA
    [InlineData("4.6.0 - Build 31.0.101.5186", 4, 6)]              // Intel
    [InlineData("3.3 (Core Profile) Mesa 24.0.5", 3, 3)]           // Mesa
    [InlineData("4.6", 4, 6)]
    [InlineData("  4.5.0  ", 4, 5)]
    [InlineData("10.2.1", 10, 2)]
    public void TryParse_ReadsMajorAndMinor(string text, int major, int minor)
    {
        Assert.True(GLVersion.TryParse(text, out GLVersion version));
        Assert.Equal(new GLVersion(major, minor), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("OpenGL ES 3.2 Mesa 24.0.5")]
    [InlineData("4")]
    [InlineData("4.x")]
    [InlineData("cuatro.cinco")]
    public void TryParse_RejectsInvalidText(string? text)
    {
        Assert.False(GLVersion.TryParse(text, out _));
    }

    [Fact]
    public void Required_Is45()
    {
        Assert.Equal(new GLVersion(4, 5), GLVersion.Required);
    }

    [Theory]
    [InlineData(4, 6, true)]
    [InlineData(4, 5, true)]
    [InlineData(5, 0, true)]
    [InlineData(4, 4, false)]
    [InlineData(3, 3, false)]
    public void IsAtLeast_ComparesAgainstRequired(int major, int minor, bool expected)
    {
        Assert.Equal(expected, new GLVersion(major, minor).IsAtLeast(GLVersion.Required));
    }

    [Fact]
    public void ToString_UsesMajorDotMinor()
    {
        Assert.Equal("4.6", new GLVersion(4, 6).ToString());
    }
}
