using GVX.Rendering;
using GVX.Rendering.Shaders;

namespace GVX.Tests.Rendering;

public class ShaderLibraryTests
{
    [Fact]
    public void AvailableShaders_IncludesVertexColorPair()
    {
        IReadOnlyList<string> shaders = ShaderLibrary.AvailableShaders();

        Assert.Contains("vertex_color.vert", shaders);
        Assert.Contains("vertex_color.frag", shaders);
    }

    [Fact]
    public void EveryShader_StartsWithVersion450Core()
    {
        foreach (string name in ShaderLibrary.AvailableShaders())
        {
            string firstLine = ShaderLibrary.Load(name).Split('\n')[0].Trim();
            Assert.Equal("#version 450 core", firstLine);
        }
    }

    [Fact]
    public void EveryShader_IsPlainAscii()
    {
        // Algunos drivers rechazan caracteres fuera de ASCII incluso en los comentarios.
        foreach (string name in ShaderLibrary.AvailableShaders())
        {
            string source = ShaderLibrary.Load(name);
            Assert.True(source.All(char.IsAscii), $"El shader '{name}' contiene caracteres que no son ASCII.");
        }
    }

    [Fact]
    public void VertexShader_DeclaresEveryUniformTheRendererSends()
    {
        string source = ShaderLibrary.Load("vertex_color.vert");

        foreach (string uniform in Renderer.RequiredUniforms)
        {
            Assert.Contains($"uniform mat4 {uniform};", source);
        }
    }

    [Fact]
    public void Load_ThrowsForMissingShader()
    {
        Assert.Throws<FileNotFoundException>(() => ShaderLibrary.Load("no_existe.vert"));
    }
}
