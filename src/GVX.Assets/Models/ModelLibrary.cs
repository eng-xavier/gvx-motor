using GVX.Assets.Images;
using GVX.Engine.Models;

namespace GVX.Assets.Models;

/// <summary>
/// Los modelos que ya se leyeron, por ruta: cada archivo se lee una sola vez, y todos los objetos que lo usan comparten
/// sus mallas (y, por tanto, su copia en la GPU). Un modelo que no se pudo leer también se recuerda, con su motivo, para
/// no intentarlo otra vez en cada consulta.
/// </summary>
public sealed class ModelLibrary
{
    private readonly ModelLoader _loader;

    // En Windows, "C:\Robot.glb" y "c:\robot.GLB" son el mismo archivo.
    private readonly Dictionary<string, ModelLoadResult> _results = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="loader">Cómo leer un modelo (en el editor, <see cref="ModelFile.TryLoad"/>).</param>
    public ModelLibrary(ModelLoader loader)
    {
        ArgumentNullException.ThrowIfNull(loader);
        _loader = loader;
    }

    /// <summary>Número de rutas que se han intentado leer desde la última vez que se vació.</summary>
    public int Count => _results.Count;

    /// <summary>El modelo de una ruta, o por qué no se pudo leer. La primera vez lee el archivo. Encaja con <see cref="ModelLoader"/>.</summary>
    public ModelLoadResult Get(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!_results.TryGetValue(path, out ModelLoadResult result))
        {
            result = _loader(path);
            if (result.Model is null && result.Problem is null)
            {
                result = ModelLoadResult.Failed($"No se pudo leer el modelo '{path}'.");
            }

            _results.Add(path, result);
        }

        return result;
    }

    /// <summary>
    /// La imagen de una textura de un modelo, ya descomprimida, con la repetición y el filtro que pide el modelo, o por qué
    /// no se pudo (el modelo no se leyó, la textura no existe o su imagen falta o está dañada). Encaja con
    /// <see cref="ModelTextureLoader"/>.
    /// </summary>
    public ModelTextureLoadResult LoadTexture(ModelTextureReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        ModelLoadResult result = Get(reference.ModelPath);
        if (result.Model is not ModelData model)
        {
            return ModelTextureLoadResult.Failed(result.Problem!);
        }

        string where = $"la textura {reference.Texture} del modelo '{reference.ModelPath}'";
        if (reference.Texture >= model.Textures.Count)
        {
            return ModelTextureLoadResult.Failed($"No se pudo leer {where}: el modelo ya no tiene esa textura.");
        }

        ModelTexture texture = model.Textures[reference.Texture];
        if (texture.Image is not int index)
        {
            return ModelTextureLoadResult.Failed($"No se pudo leer {where}: el modelo no dice qué imagen usa.");
        }

        ModelImage image = model.Images[index];
        if (image.Problem is string problem)
        {
            return ModelTextureLoadResult.Failed($"No se pudo leer la imagen '{image.Name}' de {where}. {problem}");
        }

        try
        {
            return ModelTextureLoadResult.Loaded(ImageFile.Decode(image.Bytes), texture.Sampling);
        }
        catch (ImageFileException ex)
        {
            return ModelTextureLoadResult.Failed($"No se pudo leer la imagen '{image.Name}' de {where}. {ex.Message}");
        }
    }

    /// <summary>Olvida una ruta: la próxima vez se vuelve a leer el archivo (por ejemplo, porque cambió).</summary>
    public void Forget(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        _results.Remove(path);
    }

    /// <summary>Olvida todas las rutas.</summary>
    public void Clear() => _results.Clear();
}
