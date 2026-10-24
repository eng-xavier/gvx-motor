using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Datos del contexto OpenGL activo: quién fabrica el driver, qué GPU dibuja, qué versión ofrece
/// y cuántos bits de profundidad tiene la ventana.
/// </summary>
public sealed record GLInfo(
    string Vendor,
    string Renderer,
    string VersionText,
    string ShadingLanguageVersion,
    GLVersion? Version,
    int DepthBits = 0)
{
    /// <summary>Bits de profundidad que pide GVX Motor para la ventana (ver docs/DECISIONS.md, D-025).</summary>
    public const int RequiredDepthBits = 24;

    // GL_DEPTH: así se llama la profundidad de la ventana (el framebuffer por defecto) al consultarla.
    private const FramebufferAttachment DefaultFramebufferDepth = (FramebufferAttachment)0x1801;

    /// <summary>Indica si el contexto cumple la versión mínima de GVX Motor.</summary>
    public bool MeetsRequirement => Version is { } version && version.IsAtLeast(GLVersion.Required);

    /// <summary>Indica si la ventana tiene un búfer de profundidad suficiente para dibujar en 3D.</summary>
    public bool HasRequiredDepthBuffer => DepthBits >= RequiredDepthBits;

    /// <summary>Consulta al driver. Necesita un contexto OpenGL activo en el hilo actual.</summary>
    public static GLInfo Query()
    {
        string versionText = GL.GetString(StringName.Version) ?? string.Empty;

        GL.GetFramebufferAttachmentParameter(
            FramebufferTarget.Framebuffer,
            DefaultFramebufferDepth,
            FramebufferParameterName.FramebufferAttachmentDepthSize,
            out int depthBits);

        return new GLInfo(
            Vendor: GL.GetString(StringName.Vendor) ?? "(desconocido)",
            Renderer: GL.GetString(StringName.Renderer) ?? "(desconocido)",
            VersionText: versionText,
            ShadingLanguageVersion: GL.GetString(StringName.ShadingLanguageVersion) ?? "(desconocido)",
            Version: GLVersion.TryParse(versionText, out GLVersion version) ? version : null,
            DepthBits: depthBits);
    }
}
