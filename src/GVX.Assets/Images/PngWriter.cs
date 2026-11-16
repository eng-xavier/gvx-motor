using System.Buffers.Binary;
using System.IO.Compression;
using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>
/// Escribe imágenes PNG. Es deliberadamente sencillo: siempre color con alfa de 8 bits, sin filtros ni entrelazado. El
/// archivo es válido para cualquier programa y guarda cada píxel exacto; solo ocupa algo más que el de un programa de
/// dibujo, que prueba varios filtros en cada fila para comprimir mejor.
/// </summary>
public static class PngWriter
{
    private const byte BitDepth = 8;
    private const byte NoFilter = 0;

    /// <summary>Devuelve los bytes de un archivo PNG con esa imagen.</summary>
    public static byte[] Encode(ImageData image)
    {
        ArgumentNullException.ThrowIfNull(image);

        using var output = new MemoryStream();
        output.Write(PngFormat.Signature);

        Span<byte> header = stackalloc byte[PngFormat.HeaderLength];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)image.Width);
        BinaryPrimitives.WriteUInt32BigEndian(header[4..], (uint)image.Height);
        header[8] = BitDepth;
        header[9] = (byte)PngColorType.Rgba;

        // Los tres últimos bytes quedan en 0: compresión y filtrado normales, sin entrelazado.
        WriteChunk(output, PngFormat.Header, header);
        WriteChunk(output, PngFormat.ImageData, Compress(image));
        WriteChunk(output, PngFormat.End, []);
        return output.ToArray();
    }

    // Cada fila va precedida del byte de su filtro, y todas juntas se comprimen con zlib.
    private static byte[] Compress(ImageData image)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            int rowBytes = image.Width * ImageData.BytesPerPixel;
            for (int y = 0; y < image.Height; y++)
            {
                zlib.WriteByte(NoFilter);
                zlib.Write(image.Pixels.Slice(y * rowBytes, rowBytes));
            }
        }

        return compressed.ToArray();
    }

    // Un bloque: longitud del contenido, nombre, contenido y la suma de comprobación del nombre y el contenido.
    private static void WriteChunk(Stream output, uint type, ReadOnlySpan<byte> content)
    {
        Span<byte> number = stackalloc byte[4];
        Span<byte> name = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(name, type);

        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)content.Length);
        output.Write(number);
        output.Write(name);
        output.Write(content);

        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32.Compute(name, content));
        output.Write(number);
    }
}
