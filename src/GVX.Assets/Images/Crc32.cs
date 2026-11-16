namespace GVX.Assets.Images;

/// <summary>
/// Suma de comprobación CRC-32, la que acompaña a cada bloque de un PNG. Es un número de 32 bits calculado a partir de
/// los bytes: si un solo bit cambia por el camino, el número deja de coincidir y el daño se detecta. No protege contra
/// cambios hechos a propósito (quien cambia los bytes puede recalcularla); protege contra archivos estropeados.
/// </summary>
public static class Crc32
{
    // El polinomio del CRC-32 de PNG, zlib y Ethernet, con los bits en orden inverso.
    private const uint Polynomial = 0xEDB88320;

    // Lo que aporta cada posible byte, calculado una vez: así cada byte cuesta una consulta y no ocho pasos.
    private static readonly uint[] Table = BuildTable();

    /// <summary>La suma de comprobación de unos bytes.</summary>
    public static uint Compute(ReadOnlySpan<byte> data) => ~Update(uint.MaxValue, data);

    /// <summary>La suma de comprobación de dos tramos seguidos, como si fueran uno solo.</summary>
    public static uint Compute(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second) =>
        ~Update(Update(uint.MaxValue, first), second);

    private static uint Update(uint state, ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            state = Table[(state ^ value) & 0xFF] ^ (state >> 8);
        }

        return state;
    }

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint value = 0; value < table.Length; value++)
        {
            uint entry = value;
            for (int bit = 0; bit < 8; bit++)
            {
                entry = (entry & 1) != 0 ? Polynomial ^ (entry >> 1) : entry >> 1;
            }

            table[value] = entry;
        }

        return table;
    }
}
