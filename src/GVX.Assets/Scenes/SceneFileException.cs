namespace GVX.Assets.Scenes;

/// <summary>
/// Una escena no se pudo guardar o abrir. El mensaje explica el motivo en español y, si se puede, dice qué objeto o qué
/// parte del archivo falla, para que el usuario sepa qué corregir.
/// </summary>
public sealed class SceneFileException : Exception
{
    public SceneFileException(string message)
        : base(message)
    {
    }

    public SceneFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
