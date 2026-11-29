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
    public void TheLitShader_DeclaresEveryUniformTheRendererSends()
    {
        string source = ShaderLibrary.Load($"{Renderer.LitShaderName}.vert") + ShaderLibrary.Load($"{Renderer.LitShaderName}.frag");

        foreach (string uniform in Renderer.LitUniforms)
        {
            Assert.Matches($@"uniform \w+ {uniform}(\[MAX_LIGHTS\])?;", source);
        }
    }

    [Theory]
    [InlineData("layout(location = 0) in vec3 a_Position;", GVX.Rendering.OpenGL.GpuMesh.PositionAttribute)]
    [InlineData("layout(location = 1) in vec3 a_Color;", GVX.Rendering.OpenGL.GpuMesh.ColorAttribute)]
    [InlineData("layout(location = 2) in vec3 a_Normal;", GVX.Rendering.OpenGL.GpuMesh.NormalAttribute)]
    [InlineData("layout(location = 3) in vec2 a_TexCoord;", GVX.Rendering.OpenGL.GpuMesh.TexCoordAttribute)]
    public void TheLitShader_ReadsTheAttributesWhereGpuMeshPutsThem(string declaration, int location)
    {
        Assert.Contains(declaration, ShaderLibrary.Load($"{Renderer.LitShaderName}.vert"));
        Assert.Contains($"location = {location})", declaration);
    }

    [Fact]
    public void TheLitShader_MultipliesTheBaseColorByTheTexture()
    {
        string fragment = ShaderLibrary.Load($"{Renderer.LitShaderName}.frag");

        Assert.Contains($"uniform sampler2D {Renderer.TextureUniform};", fragment);
        Assert.Contains($"vec4 texel = texture({Renderer.TextureUniform}, v_TexCoord);", fragment);
        Assert.Contains("v_Color * u_MaterialColor * texel.rgb", fragment);
    }

    [Fact]
    public void TheLitShader_CutsGlowsAndTurnsTheBackFace_LikeLightingShade()
    {
        // Lo mismo que Lighting.Shade y la prueba de humo: recorte antes de iluminar, emisión al final y normal girada por detrás.
        string fragment = ShaderLibrary.Load($"{Renderer.LitShaderName}.frag");

        Assert.Contains($"if ({Renderer.AlphaCutoffUniform} >= 0.0 && texel.a < {Renderer.AlphaCutoffUniform})", fragment);
        Assert.Contains($"if ({Renderer.DoubleSidedUniform} != 0 && !gl_FrontFacing)", fragment);
        Assert.Contains($"color += {Renderer.EmissionUniform} * texture({Renderer.EmissionTextureUniform}, v_TexCoord).rgb;", fragment);
        Assert.True(
            fragment.IndexOf("discard;", StringComparison.Ordinal) < fragment.IndexOf("vec3 baseColor", StringComparison.Ordinal),
            "El recorte debe ir antes de calcular el color.");
        Assert.True(
            fragment.IndexOf($"color += {Renderer.EmissionUniform}", StringComparison.Ordinal) < fragment.IndexOf("o_Color = vec4(clamp(color", StringComparison.Ordinal),
            "La emisión debe sumarse antes de limitar el color.");
    }

    [Fact]
    public void TheShadowShader_DeclaresEveryUniformTheRendererSends_AndCutsLikeTheLitOne()
    {
        string vertex = ShaderLibrary.Load($"{Renderer.ShadowShaderName}.vert");
        string fragment = ShaderLibrary.Load($"{Renderer.ShadowShaderName}.frag");

        foreach (string uniform in Renderer.ShadowUniforms)
        {
            Assert.Matches($@"uniform \w+ {uniform};", vertex + fragment);
        }

        Assert.Contains("layout(location = 0) in vec3 a_Position;", vertex);
        Assert.Contains("layout(location = 3) in vec2 a_TexCoord;", vertex);
        Assert.Contains($"gl_Position = {Renderer.LightViewProjectionUniform} * {Renderer.ModelUniform} * vec4(a_Position, 1.0);", vertex);
        Assert.Contains($"if ({Renderer.AlphaCutoffUniform} >= 0.0 && texture({Renderer.TextureUniform}, v_TexCoord).a < {Renderer.AlphaCutoffUniform})", fragment);
    }

    [Fact]
    public void TheLitShader_ShadowsOnlyTheDiffuseAndTheHighlightOfItsLight()
    {
        // Lo mismo que Lighting.Shade: la sombra multiplica la luz difusa y el reflejo de una sola luz, nunca el ambiente.
        string fragment = ShaderLibrary.Load($"{Renderer.LitShaderName}.frag");

        Assert.Contains($"uniform sampler2DShadow {Renderer.ShadowMapUniform};", fragment);
        Assert.Contains($"float shadow = {Renderer.ShadowLightUniform} >= 0 ? ShadowVisibility(n) : 1.0;", fragment);
        Assert.Contains($"float reaches = i == {Renderer.ShadowLightUniform} ? shadow : 1.0;", fragment);
        Assert.Contains("color += u_LightRadiance[i] * attenuation * reaches * (baseColor * diffuse + vec3(specular));", fragment);
        Assert.Contains("vec3 color = u_Ambient * baseColor;", fragment);
        Assert.True(
            fragment.IndexOf("n = -n;", StringComparison.Ordinal) < fragment.IndexOf("ShadowVisibility(n) : 1.0", StringComparison.Ordinal),
            "La sombra debe usar la normal ya girada de una cara de atrás.");
    }

    [Fact]
    public void TheLitShader_HasTheViewModes_AfterTheCutAndInTheirPlace()
    {
        // Sin luz: el color base; normales: la normal ya girada en una cara de atrás; un solo color: antes de todo, pero
        // después del recorte (lo recortado tampoco tiene aristas).
        string fragment = ShaderLibrary.Load($"{Renderer.LitShaderName}.frag");

        Assert.Contains($"uniform int {Renderer.ShadingUniform};", fragment);
        Assert.Contains($"uniform vec3 {Renderer.FlatColorUniform};", fragment);
        Assert.Contains($"if ({Renderer.ShadingUniform} == {(int)Renderer.Shading.Flat})", fragment);
        Assert.Contains($"o_Color = vec4({Renderer.FlatColorUniform}, 1.0);", fragment);
        Assert.Contains($"if ({Renderer.ShadingUniform} == {(int)Renderer.Shading.Unlit})", fragment);
        Assert.Contains("o_Color = vec4(clamp(baseColor, 0.0, 1.0), 1.0);", fragment);
        Assert.Contains($"if ({Renderer.ShadingUniform} == {(int)Renderer.Shading.Normals})", fragment);
        Assert.Contains("o_Color = vec4(n * 0.5 + 0.5, 1.0);", fragment);

        int discard = fragment.IndexOf("discard;", StringComparison.Ordinal);
        int flat = fragment.IndexOf($"{Renderer.ShadingUniform} == {(int)Renderer.Shading.Flat}", StringComparison.Ordinal);
        int baseColor = fragment.IndexOf("vec3 baseColor", StringComparison.Ordinal);
        int unlit = fragment.IndexOf($"{Renderer.ShadingUniform} == {(int)Renderer.Shading.Unlit}", StringComparison.Ordinal);
        int turn = fragment.IndexOf("n = -n;", StringComparison.Ordinal);
        int normals = fragment.IndexOf($"{Renderer.ShadingUniform} == {(int)Renderer.Shading.Normals}", StringComparison.Ordinal);
        int lighting = fragment.IndexOf("vec3 color = u_Ambient * baseColor;", StringComparison.Ordinal);
        Assert.True(discard < flat && flat < baseColor && baseColor < unlit && unlit < turn && turn < normals && normals < lighting,
            "Los modos de vista no están en su sitio.");
    }

    [Fact]
    public void TheShadowViewShader_ReadsTheMapAsAPlainTexture()
    {
        IReadOnlyList<string> shaders = ShaderLibrary.AvailableShaders();
        Assert.Contains($"{GVX.Rendering.OpenGL.ShadowMapView.ShaderName}.vert", shaders);
        Assert.Contains($"{GVX.Rendering.OpenGL.ShadowMapView.ShaderName}.frag", shaders);

        string vertex = ShaderLibrary.Load($"{GVX.Rendering.OpenGL.ShadowMapView.ShaderName}.vert");
        string fragment = ShaderLibrary.Load($"{GVX.Rendering.OpenGL.ShadowMapView.ShaderName}.frag");

        // Sin malla: el triángulo sale del número del vértice. Y el mapa se lee como una textura normal, sin comparar.
        Assert.Contains("gl_VertexID", vertex);
        Assert.DoesNotContain(" in vec", vertex);
        Assert.Contains($"uniform sampler2D {GVX.Rendering.OpenGL.ShadowMapView.ShadowMapUniform};", fragment);
        Assert.Contains("o_Color = vec4(vec3(depth), 1.0);", fragment);
    }

    [Fact]
    public void TheLitShader_UsesAsManyLightsAsTheEngine()
    {
        Assert.Contains($"const int MAX_LIGHTS = {GVX.Engine.Scene.Lighting.MaxLights};", ShaderLibrary.Load($"{Renderer.LitShaderName}.frag"));
    }

    [Fact]
    public void AvailableShaders_IncludesUiPair()
    {
        IReadOnlyList<string> shaders = ShaderLibrary.AvailableShaders();

        Assert.Contains($"{UiRenderer.ShaderName}.vert", shaders);
        Assert.Contains($"{UiRenderer.ShaderName}.frag", shaders);
    }

    [Fact]
    public void UiShaders_DeclareEveryUniformTheUiRendererSends()
    {
        string vertex = ShaderLibrary.Load($"{UiRenderer.ShaderName}.vert");
        string fragment = ShaderLibrary.Load($"{UiRenderer.ShaderName}.frag");

        Assert.Contains($"uniform mat4 {UiRenderer.ProjectionUniform};", vertex);
        Assert.Contains($"uniform sampler2D {UiRenderer.TextureUniform};", fragment);
    }

    [Theory]
    [InlineData("layout(location = 0) in vec2 a_Position;")]
    [InlineData("layout(location = 1) in vec2 a_TexCoord;")]
    [InlineData("layout(location = 2) in vec4 a_Color;")]
    public void UiVertexShader_ReadsTheAttributesInTheExpectedPlaces(string declaration)
    {
        Assert.Contains(declaration, ShaderLibrary.Load($"{UiRenderer.ShaderName}.vert"));
    }

    [Fact]
    public void Load_ThrowsForMissingShader()
    {
        Assert.Throws<FileNotFoundException>(() => ShaderLibrary.Load("no_existe.vert"));
    }
}
