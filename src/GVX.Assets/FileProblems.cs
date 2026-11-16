namespace GVX.Assets;

/// <summary>Los fallos del sistema de archivos, explicados en español. Lo usan los lectores de escenas y de imágenes.</summary>
internal static class FileProblems
{
    /// <summary>Indica si una excepción viene de abrir, leer o escribir un archivo, y no de su contenido.</summary>
    public static bool IsFileProblem(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    // Los mensajes de .NET llegan en inglés: los casos frecuentes se explican en español, y el original queda en la excepción.
    public static string Describe(Exception ex) => ex switch
    {
        FileNotFoundException => "el archivo no existe",
        DirectoryNotFoundException => "la carpeta no existe",
        PathTooLongException => "la ruta es demasiado larga",
        // Windows también responde "acceso denegado" al reemplazar un archivo que otro programa tiene abierto.
        UnauthorizedAccessException => "no hay permiso para usar ese archivo o esa carpeta, el archivo es de solo lectura o lo tiene abierto otro programa",
        IOException => $"el archivo no está disponible; quizá lo tiene abierto otro programa ({ex.Message})",
        _ => $"la ruta no es válida ({ex.Message})",
    };
}
