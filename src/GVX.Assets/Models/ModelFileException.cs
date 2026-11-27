namespace GVX.Assets.Models;

/// <summary>Un archivo de modelo que no se puede leer: no existe, está dañado o usa algo que el motor no sabe leer.</summary>
public sealed class ModelFileException : Exception
{
    public ModelFileException(string message)
        : base(message)
    {
    }

    public ModelFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
