namespace GVX.Assets.Images;

/// <summary>
/// Una imagen no se pudo leer o guardar. El mensaje explica el motivo en español: el archivo no existe, no es un PNG,
/// está dañado o pide más de lo que el motor admite.
/// </summary>
public sealed class ImageFileException : Exception
{
    public ImageFileException(string message)
        : base(message)
    {
    }

    public ImageFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
