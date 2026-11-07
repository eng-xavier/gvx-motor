namespace GVX.Assets;

/// <summary>
/// Escribe archivos sin arriesgar el que ya existe. Primero se escribe un archivo temporal en la misma carpeta y, solo
/// cuando está completo y en el disco, ocupa el lugar del anterior. Si algo falla a medias (el disco se llena, el programa
/// se cierra...), el archivo anterior sigue entero.
/// </summary>
public static class SafeFile
{
    /// <summary>Terminación de los archivos temporales, por si alguno quedara tras un corte de luz.</summary>
    public const string TemporaryExtension = ".tmp";

    /// <summary>Escribe un archivo con lo que <paramref name="write"/> pone en la secuencia que recibe.</summary>
    /// <param name="path">El archivo de destino. Si existe, se reemplaza.</param>
    /// <param name="write">Escribe el contenido. Si lanza una excepción, el destino no cambia.</param>
    /// <exception cref="IOException">Si no se puede escribir o reemplazar el archivo.</exception>
    /// <exception cref="UnauthorizedAccessException">Si no hay permiso para escribir en esa carpeta o en ese archivo.</exception>
    public static void Write(string path, Action<Stream> write)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);

        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath)
            ?? throw new IOException($"'{fullPath}' no es la ruta de un archivo.");

        // En la misma carpeta: así reemplazar es solo cambiar un nombre, que el sistema de archivos hace de una vez.
        string temporary = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}{TemporaryExtension}");

        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);

                // Que llegue al disco antes de reemplazar: si no, un corte podría dejar un archivo vacío.
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, fullPath, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Lo importante es el error original; un temporal que no se pudo borrar no cambia el destino.
        }
    }
}
