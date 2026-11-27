using GVX.Engine.Imaging;

namespace GVX.Assets.Images;

/// <summary>
/// De los coeficientes a los píxeles: la transformada inversa (IDCT) de cada bloque, la ampliación de los componentes de
/// color submuestreados y el paso de YCbCr a RGB.
/// </summary>
/// <remarks>
/// La IDCT es la entera "lenta y exacta" de libjpeg (jidctint.c, algoritmo de Loeffler, Ligtenberg y Moschytz), la que
/// usan casi todos los programas. La ampliación del color es la "suave" de libjpeg-turbo para 2 × 1, 1 × 2 y 2 × 2 (cada
/// muestra nueva mezcla las vecinas, 3/4 y 1/4), y en los demás casos (3 o 4 veces más pequeño) se repite la muestra. Dos lectores de JPEG pueden diferir en uno o
/// dos niveles por píxel según estas elecciones: la norma lo permite.
/// </remarks>
internal static class JpegPixels
{
    private const int ConstBits = 13;
    private const int Pass1Bits = 2;

    // Las constantes de jidctint.c: FIX(x) = x · 2^13, redondeado.
    private const int Fix0298631336 = 2446;
    private const int Fix0390180644 = 3196;
    private const int Fix0541196100 = 4433;
    private const int Fix0765366865 = 6270;
    private const int Fix0899976223 = 7373;
    private const int Fix1175875602 = 9633;
    private const int Fix1501321110 = 12299;
    private const int Fix1847759065 = 15137;
    private const int Fix1961570560 = 16069;
    private const int Fix2053119869 = 16819;
    private const int Fix2562915447 = 20995;
    private const int Fix3072711026 = 25172;

    // Conversión de YCbCr a RGB de JFIF, con números enteros de 16 bits de fracción, como libjpeg (jdcolor.c).
    private const int ScaleBits = 16;
    private const int OneHalf = 1 << (ScaleBits - 1);
    private const int FixCrToR = 91881;   // 1.40200
    private const int FixCbToB = 116130;  // 1.77200
    private const int FixCrToG = 46802;   // 0.71414
    private const int FixCbToG = 22554;   // 0.34414

    /// <summary>Convierte los coeficientes de todos los componentes en los píxeles de la imagen.</summary>
    /// <param name="frame">La imagen, con sus componentes ya leídos y sus tablas de cuantización.</param>
    /// <param name="colorIsRgb">Si los tres componentes ya son rojo, verde y azul (sin YCbCr).</param>
    public static ImageData Build(JpegFrame frame, bool colorIsRgb)
    {
        int width = frame.Width;
        int height = frame.Height;
        var planes = new byte[frame.Components.Length][];
        for (int i = 0; i < planes.Length; i++)
        {
            JpegComponent component = frame.Components[i];
            byte[] samples = InverseTransform(component);
            planes[i] = Upsample(
                samples,
                component,
                frame.MaxHorizontal / component.Horizontal,
                frame.MaxVertical / component.Vertical,
                width,
                height);
        }

        var pixels = new byte[width * height * ImageData.BytesPerPixel];
        int count = width * height;
        if (planes.Length == 1)
        {
            byte[] gray = planes[0];
            for (int i = 0; i < count; i++)
            {
                int o = i * ImageData.BytesPerPixel;
                pixels[o] = pixels[o + 1] = pixels[o + 2] = gray[i];
                pixels[o + 3] = byte.MaxValue;
            }
        }
        else if (colorIsRgb)
        {
            for (int i = 0; i < count; i++)
            {
                int o = i * ImageData.BytesPerPixel;
                pixels[o] = planes[0][i];
                pixels[o + 1] = planes[1][i];
                pixels[o + 2] = planes[2][i];
                pixels[o + 3] = byte.MaxValue;
            }
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                int y = planes[0][i];
                int cb = planes[1][i] - 128;
                int cr = planes[2][i] - 128;
                int o = i * ImageData.BytesPerPixel;
                pixels[o] = ToByte(y + (((FixCrToR * cr) + OneHalf) >> ScaleBits));
                pixels[o + 1] = ToByte(y + (((-FixCbToG * cb) + OneHalf + (-FixCrToG * cr)) >> ScaleBits));
                pixels[o + 2] = ToByte(y + (((FixCbToB * cb) + OneHalf) >> ScaleBits));
                pixels[o + 3] = byte.MaxValue;
            }
        }

        return new ImageData(width, height, pixels);
    }

    // Todos los bloques guardados del componente, con su tabla de cuantización, en un plano de muestras.
    private static byte[] InverseTransform(JpegComponent component)
    {
        int stride = component.BlocksWide * JpegFormat.BlockSize;
        var samples = new byte[stride * component.BlocksHigh * JpegFormat.BlockSize];
        ushort[] quantization = component.Quantization!;
        Span<int> workspace = stackalloc int[JpegFormat.BlockLength];
        for (int blockY = 0; blockY < component.BlocksHigh; blockY++)
        {
            for (int blockX = 0; blockX < component.BlocksWide; blockX++)
            {
                int index = (blockY * component.BlocksWide) + blockX;
                ReadOnlySpan<short> block = component.Coefficients.AsSpan(index * JpegFormat.BlockLength, JpegFormat.BlockLength);
                int start = (blockY * JpegFormat.BlockSize * stride) + (blockX * JpegFormat.BlockSize);
                InverseTransformBlock(block, quantization, workspace, samples.AsSpan(start), stride);
            }
        }

        return samples;
    }

    /// <summary>La IDCT entera de libjpeg (jidctint.c, jpeg_idct_islow) de un bloque, con la cuantización deshecha.</summary>
    internal static void InverseTransformBlock(
        ReadOnlySpan<short> block, ReadOnlySpan<ushort> quantization, Span<int> workspace, Span<byte> output, int stride)
    {
        // Primera pasada: columnas, del bloque al espacio de trabajo.
        for (int column = 0; column < 8; column++)
        {
            if (block[8 + column] == 0 && block[16 + column] == 0 && block[24 + column] == 0 && block[32 + column] == 0 &&
                block[40 + column] == 0 && block[48 + column] == 0 && block[56 + column] == 0)
            {
                // Solo el DC: la columna entera vale lo mismo.
                int dc = block[column] * quantization[column] << Pass1Bits;
                for (int row = 0; row < 8; row++)
                {
                    workspace[(row * 8) + column] = dc;
                }

                continue;
            }

            int z2 = block[16 + column] * quantization[16 + column];
            int z3 = block[48 + column] * quantization[48 + column];
            int z1 = (z2 + z3) * Fix0541196100;
            int tmp2 = z1 + (z3 * -Fix1847759065);
            int tmp3 = z1 + (z2 * Fix0765366865);

            z2 = block[column] * quantization[column];
            z3 = block[32 + column] * quantization[32 + column];
            int tmp0 = (z2 + z3) << ConstBits;
            int tmp1 = (z2 - z3) << ConstBits;

            int tmp10 = tmp0 + tmp3;
            int tmp13 = tmp0 - tmp3;
            int tmp11 = tmp1 + tmp2;
            int tmp12 = tmp1 - tmp2;

            tmp0 = block[56 + column] * quantization[56 + column];
            tmp1 = block[40 + column] * quantization[40 + column];
            tmp2 = block[24 + column] * quantization[24 + column];
            tmp3 = block[8 + column] * quantization[8 + column];
            OddPart(ref tmp0, ref tmp1, ref tmp2, ref tmp3);

            const int shift = ConstBits - Pass1Bits;
            workspace[column] = Descale(tmp10 + tmp3, shift);
            workspace[56 + column] = Descale(tmp10 - tmp3, shift);
            workspace[8 + column] = Descale(tmp11 + tmp2, shift);
            workspace[48 + column] = Descale(tmp11 - tmp2, shift);
            workspace[16 + column] = Descale(tmp12 + tmp1, shift);
            workspace[40 + column] = Descale(tmp12 - tmp1, shift);
            workspace[24 + column] = Descale(tmp13 + tmp0, shift);
            workspace[32 + column] = Descale(tmp13 - tmp0, shift);
        }

        // Segunda pasada: filas, del espacio de trabajo a las muestras (sumando 128 y limitando a 0-255).
        for (int row = 0; row < 8; row++)
        {
            ReadOnlySpan<int> w = workspace.Slice(row * 8, 8);
            Span<byte> outRow = output.Slice(row * stride, 8);

            int z2 = w[2];
            int z3 = w[6];
            int z1 = (z2 + z3) * Fix0541196100;
            int tmp2 = z1 + (z3 * -Fix1847759065);
            int tmp3 = z1 + (z2 * Fix0765366865);

            int tmp0 = (w[0] + w[4]) << ConstBits;
            int tmp1 = (w[0] - w[4]) << ConstBits;

            int tmp10 = tmp0 + tmp3;
            int tmp13 = tmp0 - tmp3;
            int tmp11 = tmp1 + tmp2;
            int tmp12 = tmp1 - tmp2;

            tmp0 = w[7];
            tmp1 = w[5];
            tmp2 = w[3];
            tmp3 = w[1];
            OddPart(ref tmp0, ref tmp1, ref tmp2, ref tmp3);

            const int shift = ConstBits + Pass1Bits + 3;
            outRow[0] = ToSample(Descale(tmp10 + tmp3, shift));
            outRow[7] = ToSample(Descale(tmp10 - tmp3, shift));
            outRow[1] = ToSample(Descale(tmp11 + tmp2, shift));
            outRow[6] = ToSample(Descale(tmp11 - tmp2, shift));
            outRow[2] = ToSample(Descale(tmp12 + tmp1, shift));
            outRow[5] = ToSample(Descale(tmp12 - tmp1, shift));
            outRow[3] = ToSample(Descale(tmp13 + tmp0, shift));
            outRow[4] = ToSample(Descale(tmp13 - tmp0, shift));
        }
    }

    // La parte impar de la IDCT de 8 puntos (coeficientes 7, 5, 3 y 1), como en jidctint.c.
    private static void OddPart(ref int tmp0, ref int tmp1, ref int tmp2, ref int tmp3)
    {
        int z1 = tmp0 + tmp3;
        int z2 = tmp1 + tmp2;
        int z3 = tmp0 + tmp2;
        int z4 = tmp1 + tmp3;
        int z5 = (z3 + z4) * Fix1175875602;

        tmp0 *= Fix0298631336;
        tmp1 *= Fix2053119869;
        tmp2 *= Fix3072711026;
        tmp3 *= Fix1501321110;
        z1 *= -Fix0899976223;
        z2 *= -Fix2562915447;
        z3 *= -Fix1961570560;
        z4 *= -Fix0390180644;

        z3 += z5;
        z4 += z5;

        tmp0 += z1 + z3;
        tmp1 += z2 + z4;
        tmp2 += z2 + z3;
        tmp3 += z1 + z4;
    }

    private static int Descale(int value, int shift) => (value + (1 << (shift - 1))) >> shift;

    private static byte ToSample(int value) => ToByte(value + 128);

    private static byte ToByte(int value) => (byte)Math.Clamp(value, 0, 255);

    // Lleva un componente al tamaño de la imagen. "factorX" y "factorY" dicen cuántas veces más pequeño es (1, 2, 3 o 4).
    private static byte[] Upsample(byte[] samples, JpegComponent component, int factorX, int factorY, int width, int height)
    {
        int stride = component.BlocksWide * JpegFormat.BlockSize;
        int lastX = component.SamplesWide - 1;
        int lastY = component.SamplesHigh - 1;
        var plane = new byte[width * height];

        for (int y = 0; y < height; y++)
        {
            int sourceY = Math.Min(y / factorY, lastY);
            int row = y * width;

            if (factorX == 2 && factorY == 2)
            {
                // Suave 2 × 2 (h2v2_fancy_upsample): primero se mezcla en vertical la fila propia (3/4) con la vecina de
                // arriba o de abajo (1/4), y después en horizontal igual.
                int neighborY = Math.Clamp((y & 1) == 0 ? sourceY - 1 : sourceY + 1, 0, lastY);
                int near = sourceY * stride;
                int far = neighborY * stride;
                for (int x = 0; x < width; x++)
                {
                    int sourceX = Math.Min(x >> 1, lastX);
                    int neighborX = Math.Clamp((x & 1) == 0 ? sourceX - 1 : sourceX + 1, 0, lastX);
                    int own = (3 * samples[near + sourceX]) + samples[far + sourceX];
                    int other = (3 * samples[near + neighborX]) + samples[far + neighborX];
                    plane[row + x] = (byte)(((3 * own) + other + ((x & 1) == 0 ? 8 : 7)) >> 4);
                }
            }
            else if (factorX == 1 && factorY == 2)
            {
                // Suave 1 × 2 (h1v2_fancy_upsample de libjpeg-turbo): la fila propia (3/4) con la vecina (1/4).
                int neighborY = Math.Clamp((y & 1) == 0 ? sourceY - 1 : sourceY + 1, 0, lastY);
                int near = sourceY * stride;
                int far = neighborY * stride;
                int bias = (y & 1) == 0 ? 1 : 2;
                for (int x = 0; x < width; x++)
                {
                    int sourceX = Math.Min(x, lastX);
                    plane[row + x] = (byte)(((3 * samples[near + sourceX]) + samples[far + sourceX] + bias) >> 2);
                }
            }
            else if (factorX == 2 && factorY == 1)
            {
                // Suave 2 × 1 (h2v1_fancy_upsample).
                int line = sourceY * stride;
                for (int x = 0; x < width; x++)
                {
                    int sourceX = Math.Min(x >> 1, lastX);
                    int neighborX = Math.Clamp((x & 1) == 0 ? sourceX - 1 : sourceX + 1, 0, lastX);
                    int sum = (3 * samples[line + sourceX]) + samples[line + neighborX];
                    plane[row + x] = (byte)((sum + ((x & 1) == 0 ? 1 : 2)) >> 2);
                }
            }
            else
            {
                int line = sourceY * stride;
                for (int x = 0; x < width; x++)
                {
                    plane[row + x] = samples[line + Math.Min(x / factorX, lastX)];
                }
            }
        }

        return plane;
    }
}
