namespace GVX.Engine.Imaging;

/// <summary>
/// Lo que da un intento de leer una imagen: la imagen, o la explicación de por qué no se pudo leer. Nunca las dos.
/// </summary>
/// <param name="Image">La imagen, o <c>null</c> si no se pudo leer.</param>
/// <param name="Problem">
/// Por qué no se pudo leer, en español y nombrando el archivo (se muestra tal cual), o <c>null</c> si se leyó.
/// </param>
public readonly record struct ImageLoadResult(ImageData? Image, string? Problem)
{
    public static ImageLoadResult Loaded(ImageData image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new ImageLoadResult(image, null);
    }

    public static ImageLoadResult Failed(string problem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(problem);
        return new ImageLoadResult(null, problem);
    }
}

/// <summary>
/// Lee la imagen de una ruta. Rendering necesita imágenes para sus texturas pero no sabe leer archivos (eso es de
/// Assets): quien lo crea le pasa una función de este tipo. Un archivo que falta o está dañado no es una excepción, es un
/// resultado: la escena se sigue dibujando.
/// </summary>
public delegate ImageLoadResult ImageLoader(string path);
