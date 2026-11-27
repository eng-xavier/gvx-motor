using GVX.Engine.Core;
using GVX.Engine.Models;

namespace GVX.Assets.Models;

/// <summary>Lee modelos glTF de archivos <c>.gltf</c> y <c>.glb</c>.</summary>
public static class ModelFile
{
    /// <summary>Terminaciones de los archivos de modelo que se leen.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".gltf", ".glb"];

    /// <summary>Tamaño máximo del archivo del modelo y de cada archivo de datos que nombre: lo que admiten sus búferes.</summary>
    public const long MaxFileBytes = GltfReader.MaxBufferBytes;

    private static readonly FileSubject DataSubject = new("el archivo de datos del modelo", "del archivo de datos del modelo", "datos.bin");

    /// <summary>
    /// Lee un modelo. Los archivos de datos que nombre (por ejemplo, su <c>.bin</c>) se buscan desde la carpeta del modelo
    /// y tienen que estar en un disco de este equipo, con las mismas reglas que una textura.
    /// </summary>
    /// <exception cref="ModelFileException">Si el archivo no se puede leer o no es un glTF válido.</exception>
    public static ModelData Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new ModelFileException($"No se pudo leer '{path}': {FileProblems.Describe(ex)}.", ex);
        }

        byte[] bytes = ReadFile(fullPath, path);
        string directory = Path.GetDirectoryName(fullPath) ?? fullPath;

        try
        {
            return GltfReader.Decode(bytes, relative => ReadResource(directory, relative));
        }
        catch (ModelFileException ex)
        {
            // El lector no sabe de qué archivo vienen los bytes: aquí se añade.
            throw new ModelFileException($"No se pudo leer el modelo '{path}'. {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Como <see cref="Load"/>, pero un archivo que falta o está dañado da un resultado con la explicación, no una
    /// excepción. Encaja con <see cref="ModelLoader"/>.
    /// </summary>
    public static ModelLoadResult TryLoad(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            return ModelLoadResult.Loaded(Load(path));
        }
        catch (ModelFileException ex)
        {
            return ModelLoadResult.Failed(ex.Message);
        }
    }

    private static byte[] ReadResource(string directory, string relative)
    {
        string candidate = Path.Join(directory, relative);
        if (LocalFilePaths.DescribeProblem(candidate, DataSubject) is string problem)
        {
            throw new ModelFileException($"No se puede usar \"{relative}\": {problem}.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(candidate);
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new ModelFileException($"No se puede usar \"{relative}\": {FileProblems.Describe(ex)}.", ex);
        }

        // Otra vez, por si al resolver los ".." la ruta cambió.
        if (LocalFilePaths.DescribeProblem(fullPath, DataSubject) is string resolvedProblem)
        {
            throw new ModelFileException($"No se puede usar \"{relative}\": {resolvedProblem}.");
        }

        return ReadFile(fullPath, relative);
    }

    private static byte[] ReadFile(string fullPath, string shownPath)
    {
        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);

            // Se comprueba antes de leer: un archivo enorme no llega a ocupar memoria.
            if (stream.Length > MaxFileBytes)
            {
                throw new ModelFileException(
                    $"'{shownPath}' ocupa {stream.Length / (1024 * 1024)} MB y un modelo puede ocupar como mucho {MaxFileBytes / (1024 * 1024)} MB.");
            }

            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new ModelFileException($"No se pudo leer '{shownPath}': {FileProblems.Describe(ex)}.", ex);
        }
    }
}
