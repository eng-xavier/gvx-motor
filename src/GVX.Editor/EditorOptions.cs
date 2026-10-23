using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GVX.Editor;

/// <summary>Opciones de la línea de comandos del editor.</summary>
/// <param name="ExitAfterFrames">
/// Si tiene valor, el editor dibuja ese número de fotogramas y se cierra solo.
/// Sirve para comprobar automáticamente que la ventana abre y cierra bien.
/// </param>
internal sealed record EditorOptions(int? ExitAfterFrames)
{
    public const string ExitAfterFramesFlag = "--exit-after-frames";

    public const string Usage = $"Uso: GVX.Editor [{ExitAfterFramesFlag} <número de fotogramas>]";

    public static bool TryParse(
        string[] args,
        [NotNullWhen(true)] out EditorOptions? options,
        [NotNullWhen(false)] out string? error)
    {
        int? exitAfterFrames = null;

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] != ExitAfterFramesFlag)
            {
                return Fail($"Argumento no reconocido: '{args[i]}'.", out options, out error);
            }

            if (i + 1 >= args.Length ||
                !int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int frames) ||
                frames <= 0)
            {
                return Fail($"{ExitAfterFramesFlag} necesita un número entero mayor que 0.", out options, out error);
            }

            exitAfterFrames = frames;
            i++;
        }

        options = new EditorOptions(exitAfterFrames);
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
