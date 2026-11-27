using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>Lee imágenes de archivos PNG y las guarda.</summary>
public static class ImageFile
{
    /// <summary>Terminación de los archivos de imagen que se leen.</summary>
    public const string Extension = ".png";

    /// <summary>
    /// Tamaño máximo de un archivo de imagen: 64 MB, lo que ocupa sin comprimir la mayor imagen que admite
    /// <see cref="ImageData"/>. Un PNG normal ocupa mucho menos.
    /// </summary>
    public const long MaxFileBytes = 64L * 1024 * 1024;

    /// <summary>Lee una imagen PNG.</summary>
    /// <exception cref="ImageFileException">Si el archivo no se puede leer o no es un PNG válido.</exception>
    public static ImageData Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        byte[] bytes;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            // Se comprueba antes de leer: un archivo enorme no llega a ocupar memoria.
            if (stream.Length > MaxFileBytes)
            {
                throw new ImageFileException(
                    $"'{path}' ocupa {stream.Length / (1024 * 1024)} MB y una imagen puede ocupar como mucho {MaxFileBytes / (1024 * 1024)} MB.");
            }

            bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new ImageFileException($"No se pudo leer '{path}': {FileProblems.Describe(ex)}.", ex);
        }

        try
        {
            return PngReader.Decode(bytes);
        }
        catch (ImageFileException ex)
        {
            // El lector no sabe de qué archivo vienen los bytes: aquí se añade.
            throw new ImageFileException($"No se pudo leer la imagen '{path}'. {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Como <see cref="Load"/>, pero un archivo que falta o está dañado da un resultado con la explicación, no una
    /// excepción. Encaja con <see cref="ImageLoader"/>, que es lo que necesita quien carga texturas.
    /// </summary>
    public static ImageLoadResult TryLoad(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            return ImageLoadResult.Loaded(Load(path));
        }
        catch (ImageFileException ex)
        {
            return ImageLoadResult.Failed(ex.Message);
        }
    }

    /// <summary>
    /// Guarda una imagen como PNG. El archivo anterior, si existía, solo se reemplaza cuando el nuevo está completo (ver
    /// <see cref="SafeFile"/>).
    /// </summary>
    /// <exception cref="ImageFileException">Si el archivo no se puede escribir.</exception>
    public static void Save(ImageData image, string path)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        byte[] bytes = PngWriter.Encode(image);

        try
        {
            SafeFile.Write(path, stream => stream.Write(bytes));
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new ImageFileException($"No se pudo guardar en '{path}': {FileProblems.Describe(ex)}.", ex);
        }
    }
}
