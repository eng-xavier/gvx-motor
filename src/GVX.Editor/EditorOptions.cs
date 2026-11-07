using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GVX.Editor;

/// <summary>Opciones de la línea de comandos del editor.</summary>
/// <param name="ExitAfterFrames">
/// Si tiene valor, el editor dibuja ese número de fotogramas y se cierra solo.
/// Sirve para comprobar automáticamente que la ventana abre y cierra bien.
/// </param>
/// <param name="SmokeTest">
/// Si es verdadero, se crean unos objetos de prueba y en el último fotograma se leen píxeles de la imagen para
/// comprobar que la escena se dibujó de verdad (cubo en el centro, objetos y ejes en su sitio y fondo donde no hay nada).
/// Mientras dura, el ratón y el teclado no llegan a la interfaz ni a la cámara: el resultado es siempre el mismo.
/// </param>
/// <param name="ScenePath">Si tiene valor, el editor arranca con esa escena en lugar de la inicial.</param>
internal sealed record EditorOptions(int? ExitAfterFrames, bool SmokeTest, string? ScenePath = null)
{
    public const string ExitAfterFramesFlag = "--exit-after-frames";

    public const string SmokeTestFlag = "--smoke-test";

    public const string SceneFlag = "--scene";

    /// <summary>Fotogramas que dibuja <c>--smoke-test</c> si no se indica otro número.</summary>
    public const int DefaultSmokeTestFrames = 30;

    public const string Usage =
        $"Uso: GVX.Editor [{ExitAfterFramesFlag} <número de fotogramas>] [{SmokeTestFlag}] [{SceneFlag} <archivo .gvxscene>]";

    public static bool TryParse(
        string[] args,
        [NotNullWhen(true)] out EditorOptions? options,
        [NotNullWhen(false)] out string? error)
    {
        int? exitAfterFrames = null;
        bool smokeTest = false;
        string? scenePath = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case SmokeTestFlag:
                    smokeTest = true;
                    break;

                case ExitAfterFramesFlag:
                    if (i + 1 >= args.Length ||
                        !int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int frames) ||
                        frames <= 0)
                    {
                        return Fail($"{ExitAfterFramesFlag} necesita un número entero mayor que 0.", out options, out error);
                    }

                    exitAfterFrames = frames;
                    i++;
                    break;

                case SceneFlag:
                    if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                    {
                        return Fail($"{SceneFlag} necesita la ruta de un archivo de escena.", out options, out error);
                    }

                    if (scenePath is not null)
                    {
                        return Fail($"{SceneFlag} solo se puede indicar una vez.", out options, out error);
                    }

                    scenePath = args[i + 1];
                    i++;
                    break;

                default:
                    return Fail($"Argumento no reconocido: '{args[i]}'.", out options, out error);
            }
        }

        // La prueba de humo prepara su propia escena: con otra, sus comprobaciones no tendrían sentido.
        if (smokeTest && scenePath is not null)
        {
            return Fail($"{SceneFlag} no se puede usar junto con {SmokeTestFlag}.", out options, out error);
        }

        // La prueba de humo siempre termina sola: si no se indicó cuándo, usa el valor por defecto.
        if (smokeTest && exitAfterFrames is null)
        {
            exitAfterFrames = DefaultSmokeTestFrames;
        }

        options = new EditorOptions(exitAfterFrames, smokeTest, scenePath);
        error = null;
        return true;
    }

    private static bool Fail(string message, out EditorOptions? options, out string? error)
    {
        options = null;
        error = message;
        return false;
    }
}
