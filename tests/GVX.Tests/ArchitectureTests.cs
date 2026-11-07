using GVX.Engine;
using GVX.Rendering;

namespace GVX.Tests;

// Las reglas de docs/ARCHITECTURE.md, comprobadas sobre las bibliotecas ya compiladas.
public class ArchitectureTests
{
    [Fact]
    public void Engine_DependsOnlyOnDotNet()
    {
        string[] references = ReferencedAssemblies(typeof(EngineInfo));

        Assert.All(references, name => Assert.True(name.StartsWith("System", StringComparison.Ordinal), $"El Engine depende de {name}."));
    }

    [Fact]
    public void Assets_DependsOnlyOnTheEngineAndDotNet()
    {
        string[] references = ReferencedAssemblies(typeof(GVX.Assets.SafeFile));

        Assert.All(references, name => Assert.True(
            name.StartsWith("System", StringComparison.Ordinal) || name == "GVX.Engine",
            $"Assets depende de {name}."));
    }

    [Fact]
    public void Rendering_DoesNotKnowImGui()
    {
        Assert.DoesNotContain("ImGui.NET", ReferencedAssemblies(typeof(UiRenderer)));
    }

    [Fact]
    public void Rendering_DoesNotKnowTheWindow()
    {
        Assert.DoesNotContain(
            ReferencedAssemblies(typeof(UiRenderer)),
            name => name.StartsWith("OpenTK.Windowing", StringComparison.Ordinal));
    }

    private static string[] ReferencedAssemblies(Type type) =>
        type.Assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty).ToArray();
}
