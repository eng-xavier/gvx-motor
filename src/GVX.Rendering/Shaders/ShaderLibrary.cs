using System.Reflection;

namespace GVX.Rendering.Shaders;

/// <summary>
/// Acceso a los shaders del motor, que viajan dentro de la DLL como recursos embebidos.
/// Así nunca fallan por la carpeta desde la que se ejecuta el programa (ver docs/DECISIONS.md, D-019).
/// </summary>
public static class ShaderLibrary
{
    // El compilador nombra cada recurso como "<espacio de nombres raíz>.<carpeta>.<archivo>".
    private const string ResourcePrefix = "GVX.Rendering.Shaders.";

    private static readonly Assembly ResourceAssembly = typeof(ShaderLibrary).Assembly;

    /// <summary>Devuelve el código fuente de un shader, por ejemplo "vertex_color.vert".</summary>
    /// <exception cref="FileNotFoundException">Si el shader no existe dentro de la DLL.</exception>
    public static string Load(string fileName)
    {
        using Stream? stream = ResourceAssembly.GetManifestResourceStream(ResourcePrefix + fileName);
        if (stream is null)
        {
            throw new FileNotFoundException($"No existe el shader embebido '{fileName}'.", fileName);
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Nombres de todos los shaders embebidos (por ejemplo "vertex_color.frag").</summary>
    public static IReadOnlyList<string> AvailableShaders() =>
        ResourceAssembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(name => name[ResourcePrefix.Length..])
            .Order(StringComparer.Ordinal)
            .ToArray();
}
