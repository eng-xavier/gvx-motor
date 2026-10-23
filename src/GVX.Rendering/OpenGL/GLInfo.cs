using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Datos del contexto OpenGL activo: quién fabrica el driver, qué GPU dibuja y qué versión ofrece.
/// </summary>
public sealed record GLInfo(
    string Vendor,
    string Renderer,
    string VersionText,
    string ShadingLanguageVersion,
    GLVersion? Version)
{
    /// <summary>Indica si el contexto cumple la versión mínima de GVX Motor.</summary>
    public bool MeetsRequirement => Version is { } version && version.IsAtLeast(GLVersion.Required);

    /// <summary>Consulta al driver. Necesita un contexto OpenGL activo en el hilo actual.</summary>
    public static GLInfo Query()
    {
        string versionText = GL.GetString(StringName.Version) ?? string.Empty;

        return new GLInfo(
            Vendor: GL.GetString(StringName.Vendor) ?? "(desconocido)",
            Renderer: GL.GetString(StringName.Renderer) ?? "(desconocido)",
            VersionText: versionText,
            ShadingLanguageVersion: GL.GetString(StringName.ShadingLanguageVersion) ?? "(desconocido)",
            Version: GLVersion.TryParse(versionText, out GLVersion version) ? version : null);
    }
}
