using GVX.Engine.Core;

namespace GVX.Engine.Imaging;

/// <summary>
/// Qué rutas de archivo sirven como textura de un material. Una ruta puede venir de un archivo de escena que
/// escribió otra persona, así que no vale cualquiera: tiene que ser la ruta completa de un archivo en un disco de este
/// equipo (ver <see cref="LocalFilePaths"/>).
/// </summary>
public static class TexturePaths
{
    /// <summary>Caracteres que puede tener una ruta de textura.</summary>
    public const int MaxLength = LocalFilePaths.MaxLength;

    private static readonly FileSubject Subject = new("la textura", "de la textura", "imagen.png");

    /// <summary>Indica si una ruta sirve como textura.</summary>
    public static bool IsValid(string? path) => DescribeProblem(path) is null;

    /// <summary>Explica por qué una ruta no sirve como textura, o devuelve <c>null</c> si sirve.</summary>
    public static string? DescribeProblem(string? path) => LocalFilePaths.DescribeProblem(path, Subject);
}
