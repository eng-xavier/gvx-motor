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

    /// <summary>Olvida una ruta: la próxima vez se vuelve a leer el archivo (por ejemplo, porque cambió).</summary>
    public void Forget(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        _results.Remove(path);
    }

    /// <summary>Olvida todas las rutas.</summary>
    public void Clear() => _results.Clear();
}
