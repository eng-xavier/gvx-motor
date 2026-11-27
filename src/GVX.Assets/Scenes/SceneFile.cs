using System.Text;
using GVX.Assets.Models;
using GVX.Engine.Models;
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

        // Primero el texto: si algo de la escena no se puede guardar, el disco ni se toca. Las texturas se escriben
        // relativas a la carpeta del archivo.
        string? directory = GetDirectory(path, "guardar en");
        byte[] bytes = Utf8.GetBytes(SceneSerializer.Serialize(scene, directory));

        try
        {
            SafeFile.Write(path, stream => stream.Write(bytes));
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new SceneFileException($"No se pudo guardar en '{path}': {FileProblems.Describe(ex)}.", ex);
        }
    }

    /// <summary>
    /// Lee una escena. No toca nada más: la escena que devuelve es nueva. Las texturas y los modelos con ruta relativa se
    /// buscan desde la carpeta del archivo. Las imágenes no se abren aquí; los modelos sí, porque sus mallas son parte de
    /// los objetos.
    /// </summary>
    /// <param name="path">El archivo de la escena.</param>
    /// <param name="models">
    /// Cómo leer los modelos (en el editor, su <see cref="ModelLibrary"/>). Sin él, cada modelo se lee una vez para esta
    /// escena con <see cref="ModelFile.TryLoad"/>.
    /// </param>
    /// <exception cref="SceneFileException">Si el archivo no se puede leer o no es una escena válida.</exception>
    public static SceneLoadResult Load(string path, ModelLoader? models = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string? directory = GetDirectory(path, "leer");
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
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new SceneFileException($"No se pudo leer '{path}': {FileProblems.Describe(ex)}.", ex);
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

        return SceneSerializer.Deserialize(text, directory, models ?? new ModelLibrary(ModelFile.TryLoad).Get);
    }

    /// <summary>La carpeta del archivo, con su ruta completa, o <c>null</c> si la ruta es la raíz de una unidad.</summary>
    private static string? GetDirectory(string path, string action)
    {
        try
        {
            return Path.GetDirectoryName(Path.GetFullPath(path));
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new SceneFileException($"No se pudo {action} '{path}': {FileProblems.Describe(ex)}.", ex);
        }
    }
}
