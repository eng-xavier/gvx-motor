namespace GVX.Assets.Images;

/// <summary>
/// Suma de comprobación Adler-32, con la que zlib termina sus datos comprimidos: 4 bytes calculados sobre los datos ya
/// descomprimidos. Son dos sumas: la de todos los bytes y la de los resultados parciales de la primera, que hace que
/// también importe el orden. Es más rápida que el CRC-32 y algo menos fiable.
/// </summary>
public static class Adler32
{
    /// <summary>El valor del que se parte, antes de ver ningún byte.</summary>
    public const uint Initial = 1;

    // El mayor número primo menor que 65 536: las dos sumas se guardan como restos de dividir por él.
    private const uint Modulus = 65521;

    // Cuántos bytes se pueden sumar sin que las sumas dejen de caber en 32 bits; después hay que tomar el resto.
    private const int BytesBetweenReductions = 5552;

    /// <summary>La suma de comprobación de unos bytes.</summary>
    public static uint Compute(ReadOnlySpan<byte> data) => Update(Initial, data);

    /// <summary>Añade más bytes a una suma ya empezada: permite calcularla por partes.</summary>
    /// <param name="checksum">La suma de los bytes anteriores, o <see cref="Initial"/> si no hay ninguno.</param>
    public static uint Update(uint checksum, ReadOnlySpan<byte> data)
    {
        uint low = checksum & 0xFFFF;
        uint high = checksum >> 16;

        while (!data.IsEmpty)
        {
            ReadOnlySpan<byte> block = data[..Math.Min(data.Length, BytesBetweenReductions)];
            foreach (byte value in block)
            {
                low += value;
                high += low;
            }

            low %= Modulus;
            high %= Modulus;
            data = data[block.Length..];
        }

        return (high << 16) | low;
    }
}
