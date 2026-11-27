using System.Text;

namespace GVX.Engine.Scene;

/// <summary>Qué nombres puede tener un objeto, para que se puedan guardar en una escena y escribir en el Inspector.</summary>
public static class ObjectNames
{
    /// <summary>Bytes UTF-8 que puede ocupar un nombre.</summary>
    public const int MaxBytes = 127;

    /// <summary>
    /// Convierte un nombre que viene de fuera (de un modelo, de un archivo) en uno que sirve: sin caracteres de control
    /// (se cambian por espacios), sin medios caracteres sueltos, sin espacios a los lados y de como mucho
    /// <see cref="MaxBytes"/> bytes, cortado sin partir ningún carácter. Si no queda nada, devuelve el de reserva.
    /// </summary>
    /// <param name="name">El nombre que llega, o <c>null</c>.</param>
    /// <param name="fallback">El nombre que se usa si no queda nada, que ya debe servir.</param>
    public static string Fit(string? name, string fallback)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fallback);

        var builder = new StringBuilder();
        int bytes = 0;

        // EnumerateRunes cambia cada mitad suelta de un emoji por el carácter de sustitución.
        foreach (Rune rune in (name ?? string.Empty).EnumerateRunes())
        {
            Rune letter = Rune.IsControl(rune) ? new Rune(' ') : rune;
            if (bytes + letter.Utf8SequenceLength > MaxBytes)
            {
                break;
            }

            builder.Append(letter.ToString());
            bytes += letter.Utf8SequenceLength;
        }

        string result = builder.ToString().Trim();
        return result.Length > 0 ? result : fallback;
    }
}
