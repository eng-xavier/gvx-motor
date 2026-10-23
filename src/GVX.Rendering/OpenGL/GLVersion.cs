using System.Globalization;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Versión de OpenGL (mayor.menor). Se obtiene del texto que devuelve el driver,
/// por ejemplo "4.6.0 Core Profile Context 25.8.1" representa la versión 4.6.
/// </summary>
public readonly record struct GLVersion(int Major, int Minor) : IComparable<GLVersion>
{
    /// <summary>Versión mínima que necesita GVX Motor (ver docs/DECISIONS.md, D-005).</summary>
    public static readonly GLVersion Required = new(4, 5);

    /// <summary>
    /// Lee la versión del texto de GL_VERSION, cuyo formato es
    /// "&lt;mayor&gt;.&lt;menor&gt;[.&lt;revisión&gt;] [información del fabricante]".
    /// </summary>
    public static bool TryParse(string? text, out GLVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // "4.6.0 Core Profile..." -> "4.6.0" -> ["4", "6", "0"]
        string firstWord = text.Trim().Split(' ')[0];
        string[] parts = firstWord.Split('.');
        if (parts.Length < 2)
        {
            return false;
        }

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minor))
        {
            return false;
        }

        version = new GLVersion(major, minor);
        return true;
    }

    public bool IsAtLeast(GLVersion other) => CompareTo(other) >= 0;

    public int CompareTo(GLVersion other) =>
        Major != other.Major ? Major.CompareTo(other.Major) : Minor.CompareTo(other.Minor);

    public override string ToString() => $"{Major}.{Minor}";
}
