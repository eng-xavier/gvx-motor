using GVX.Engine;

namespace GVX.Tests.Engine;

public class EngineInfoTests
{
    [Fact]
    public void Name_IsTheOfficialName()
    {
        Assert.Equal("GVX Motor", EngineInfo.Name);
    }

    [Fact]
    public void Name_NeverContainsZ()
    {
        // Regla de identidad del proyecto: GVX se escribe sin Z.
        Assert.DoesNotContain("Z", EngineInfo.Name, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Version_HasMajorMinorPatchFormat()
    {
        Assert.True(Version.TryParse(EngineInfo.Version, out var parsed));
        Assert.Equal(3, EngineInfo.Version.Split('.').Length);
        Assert.True(parsed.Build >= 0);
    }
}
