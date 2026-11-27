namespace GVX.Engine.Core;

/// <summary>
/// De qué archivo se habla en los mensajes de <see cref="LocalFilePaths"/>: "la textura" y "de la textura", o "el modelo"
/// y "del modelo" (en español, "de el" se contrae).
/// </summary>
/// <param name="Name">Con su artículo: "la textura".</param>
/// <param name="Of">Con "de" delante: "de la textura".</param>
/// <param name="Example">Un nombre de archivo de ejemplo para los mensajes: "imagen.png".</param>
public readonly record struct FileSubject(string Name, string Of, string Example);

/// <summary>
/// Qué rutas sirven para abrir un archivo que nombra otro archivo (una escena o un modelo que pudo escribir otra persona):
/// solo la ruta completa de un archivo en un disco de este equipo. Lo usan las texturas y los modelos.
/// </summary>
public static class LocalFilePaths
{
    /// <summary>Caracteres que puede tener una ruta.</summary>
    public const int MaxLength = 1024;

    // Nombres que Windows reserva para dispositivos (la consola, los puertos...), con cualquier terminación: abrir
    // "COM1.png" no abre un archivo, abre el puerto serie.
    private static readonly string[] ReservedNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    /// <summary>Explica por qué una ruta no sirve, o devuelve <c>null</c> si sirve.</summary>
    /// <param name="path">La ruta.</param>
    /// <param name="subject">De qué archivo se trata, para el mensaje.</param>
    public static string? DescribeProblem(string? path, FileSubject subject)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return $"la ruta {subject.Of} está vacía";
        }

        if (path.Length > MaxLength)
        {
            return $"la ruta {subject.Of} tiene {path.Length} caracteres y el máximo es {MaxLength}";
        }

        // Antes que nada: una ruta que empieza por dos barras nombra otro equipo de la red (\\servidor\carpeta) o un
        // dispositivo (\\.\ o \\?\). Solo con intentar abrir una de red, Windows se conecta a ese equipo y le envía
        // datos del inicio de sesión del usuario: un archivo ajeno no puede provocar eso.
        if (path.Length >= 2 && IsSeparator(path[0]) && IsSeparator(path[1]))
        {
            return $"{subject.Name} tiene que estar en un disco de este equipo, no en otro equipo de la red ni en un dispositivo";
        }

        for (int i = 0; i < path.Length; i++)
        {
            char letter = path[i];
            if (char.IsControl(letter) || letter is '<' or '>' or '"' or '|' or '?' or '*')
            {
                return $"la ruta {subject.Of} tiene caracteres que no pueden estar en el nombre de un archivo";
            }

            // Un emoji son dos char: una mitad alta seguida de una baja. Una mitad suelta no es un texto válido y no se
            // podría guardar en un archivo de texto.
            if (char.IsHighSurrogate(letter) && i + 1 < path.Length && char.IsLowSurrogate(path[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(letter))
            {
                return $"la ruta {subject.Of} tiene caracteres mal formados";
            }
        }

        // "C:\carpeta\imagen.png": letra de unidad, dos puntos y barra. Los dos puntos no pueden aparecer más veces.
        bool startsWithDrive = path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && IsSeparator(path[2]);
        if (!startsWithDrive || path.IndexOf(':', 2) >= 0)
        {
            return $"la ruta {subject.Of} tiene que ser completa, como C:\\carpeta\\{subject.Example}";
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
            return $"la ruta {subject.Of} es una carpeta, no un archivo";
        }

        return null;
    }

    private static bool IsSeparator(char letter) => letter is '\\' or '/';
}
