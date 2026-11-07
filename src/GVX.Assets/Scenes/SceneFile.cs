using System.Text;
using GVX.Engine.Scene;

namespace GVX.Assets.Scenes;

/// <summary>Guarda escenas en archivos <c>.gvxscene</c> y las abre.</summary>
public static class SceneFile
{
    /// <summary>Terminación de los archivos de escena.</summary>
    public const string Extension = ".gvxscene";

    /// <summary>Tamaño máximo de un archivo de escena: 16 MB.</summary>
    public const long MaxFileBytes = SceneSerializer.MaxTextLength;

    // Sin la marca de orden de bytes al escribir, y estricta al leer: un byte que no es UTF-8 es un error, no un "?".
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Guarda la escena. El archivo anterior, si existía, solo se reemplaza cuando el nuevo está completo (ver
    /// <see cref="SafeFile"/>): un fallo a medias no lo estropea.
    /// </summary>
    /// <exception cref="SceneFileException">Si la escena no se puede guardar o el archivo no se puede escribir.</exception>
    public static void Save(GameScene scene, string path)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Primero el texto: si algo de la escena no se puede guardar, el disco ni se toca.
        byte[] bytes = Utf8.GetBytes(SceneSerializer.Serialize(scene));

        try
        {
            SafeFile.Write(path, stream => stream.Write(bytes));
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            throw new SceneFileException($"No se pudo guardar en '{path}': {DescribeFileProblem(ex)}.", ex);
        }
    }

    /// <summary>Lee una escena. No toca nada más: la escena que devuelve es nueva.</summary>
    /// <exception cref="SceneFileException">Si el archivo no se puede leer o no es una escena válida.</exception>
    public static SceneLoadResult Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        byte[] bytes;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            // Se comprueba antes de leer: un archivo enorme no llega a ocupar memoria.
            if (stream.Length > MaxFileBytes)
            {
                throw new SceneFileException(
                    $"'{path}' ocupa {stream.Length / (1024 * 1024)} MB y una escena puede ocupar como mucho {MaxFileBytes / (1024 * 1024)} MB.");
            }

            bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            throw new SceneFileException($"No se pudo leer '{path}': {DescribeFileProblem(ex)}.", ex);
        }

        string text;
        try
        {
            text = Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new SceneFileException($"'{path}' no es un texto UTF-8 válido: no puede ser una escena.", ex);
        }

        // Algunos editores de texto añaden al principio la marca de orden de bytes; no forma parte del contenido.
        if (text.StartsWith('﻿'))
        {
            text = text[1..];
        }

        return SceneSerializer.Deserialize(text);
    }

    private static bool IsFileProblem(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    // Los mensajes de .NET llegan en inglés: los casos frecuentes se explican en español, y el original queda en la excepción.
    private static string DescribeFileProblem(Exception ex) => ex switch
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
