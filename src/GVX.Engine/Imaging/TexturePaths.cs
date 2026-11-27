namespace GVX.Engine.Imaging;

/// <summary>
/// Qué rutas de archivo sirven como textura de un material. Una ruta puede venir de un archivo de escena que
/// escribió otra persona, así que no vale cualquiera: tiene que ser la ruta completa de un archivo en un disco de este
/// equipo.
/// </summary>
public static class TexturePaths
{
    /// <summary>Caracteres que puede tener una ruta de textura.</summary>
    public const int MaxLength = 1024;

    // Nombres que Windows reserva para dispositivos (la consola, los puertos...), con cualquier terminación: abrir
    // "COM1.png" no abre un archivo, abre el puerto serie.
    private static readonly string[] ReservedNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    /// <summary>Indica si una ruta sirve como textura.</summary>
    public static bool IsValid(string? path) => DescribeProblem(path) is null;

    /// <summary>Explica por qué una ruta no sirve como textura, o devuelve <c>null</c> si sirve.</summary>
    public static string? DescribeProblem(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "la ruta de la textura está vacía";
        }

        if (path.Length > MaxLength)
        {
            return $"la ruta de la textura tiene {path.Length} caracteres y el máximo es {MaxLength}";
        }

        // Antes que nada: una ruta que empieza por dos barras nombra otro equipo de la red (\\servidor\carpeta) o un
        // dispositivo (\\.\ o \\?\). Solo con intentar abrir una de red, Windows se conecta a ese equipo y le envía
        // datos del inicio de sesión del usuario: una escena ajena no puede provocar eso.
        if (path.Length >= 2 && IsSeparator(path[0]) && IsSeparator(path[1]))
        {
            return "la textura tiene que estar en un disco de este equipo, no en otro equipo de la red ni en un dispositivo";
        }

        for (int i = 0; i < path.Length; i++)
        {
            char letter = path[i];
            if (char.IsControl(letter) || letter is '<' or '>' or '"' or '|' or '?' or '*')
            {
                return "la ruta de la textura tiene caracteres que no pueden estar en el nombre de un archivo";
            }

            // Un emoji son dos char: una mitad alta seguida de una baja. Una mitad suelta no es un texto válido y no se
            // podría guardar en una escena.
            if (char.IsHighSurrogate(letter) && i + 1 < path.Length && char.IsLowSurrogate(path[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(letter))
            {
                return "la ruta de la textura tiene caracteres mal formados";
            }
        }

        // "C:\carpeta\imagen.png": letra de unidad, dos puntos y barra. Los dos puntos no pueden aparecer más veces.
        bool startsWithDrive = path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && IsSeparator(path[2]);
        if (!startsWithDrive || path.IndexOf(':', 2) >= 0)
        {
            return "la ruta de la textura tiene que ser completa, como C:\\carpeta\\imagen.png";
        }

        foreach (string part in path[3..].Split('\\', '/'))
        {
            // Para esto Windows mira solo lo que va antes del primer punto, sin los espacios del final: "con .png" y
            // "CON." también son la consola.
            int dot = part.IndexOf('.');
            string stem = (dot >= 0 ? part[..dot] : part).TrimEnd(' ');
            if (Array.Exists(ReservedNames, reserved => reserved.Equals(stem, StringComparison.OrdinalIgnoreCase)))
            {
                return $"'{part}' es un nombre que Windows reserva para un dispositivo, no un archivo";
            }
        }

        if (IsSeparator(path[^1]))
        {
            return "la ruta de la textura es una carpeta, no un archivo";
        }

        return null;
    }

    private static bool IsSeparator(char letter) => letter is '\\' or '/';
}
