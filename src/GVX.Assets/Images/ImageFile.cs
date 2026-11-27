using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>Lee imágenes de archivos PNG y JPEG, y las guarda como PNG.</summary>
public static class ImageFile
{
    /// <summary>Terminaciones de los archivos de imagen que se leen. Lo que decide el formato es el contenido, no el nombre.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".png", ".jpg", ".jpeg"];

    /// <summary>
    /// Tamaño máximo de un archivo de imagen: 64 MB, lo que ocupa sin comprimir la mayor imagen que admite
    /// <see cref="ImageData"/>. Un PNG o un JPEG normal ocupa mucho menos.
    /// </summary>
    public const long MaxFileBytes = 64L * 1024 * 1024;

    /// <summary>
    /// Convierte el contenido de un archivo de imagen en una imagen: PNG o JPEG, según sus primeros bytes (una imagen
    /// renombrada se lee igual).
    /// </summary>
    /// <exception cref="ImageFileException">Si no es un PNG ni un JPEG válido.</exception>
    public static ImageData Decode(ReadOnlyMemory<byte> file)
    {
        ReadOnlySpan<byte> start = file.Span;
        if (start.Length >= 2 && start[0] == 0xFF && start[1] == 0xD8)
        {
            return JpegReader.Decode(file);
        }

        // Lo que no empieza como un JPEG lo explica el lector de PNG (vacío, cortado, copiado como texto...), salvo que
        // sea otro formato de imagen conocido.
        string? other = start.StartsWith("GIF8"u8) ? "GIF"
            : start.StartsWith("BM"u8) ? "BMP"
            : start.Length >= 12 && start.StartsWith("RIFF"u8) && start.Slice(8, 4).SequenceEqual("WEBP"u8) ? "WebP"
            : null;
        if (other is not null)
        {
            throw new ImageFileException(
                $"El archivo es una imagen {other} y solo se pueden leer imágenes PNG y JPEG. Se puede convertir con cualquier programa de dibujo.");
        }

        if (!start.IsEmpty && !PngReader.HasSignature(start) && start[0] != 0x89)
        {
            throw new ImageFileException("El archivo no es una imagen PNG ni JPEG.");
        }

        return PngReader.Decode(file);
    }

    /// <summary>Lee una imagen PNG o JPEG.</summary>
    /// <exception cref="ImageFileException">Si el archivo no se puede leer o no es un PNG ni un JPEG válido.</exception>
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
            return Decode(bytes);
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
