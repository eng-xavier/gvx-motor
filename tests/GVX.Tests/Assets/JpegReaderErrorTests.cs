using GVX.Assets.Images;
using GVX.Engine.Imaging;
using static GVX.Tests.Assets.JpegBuilder;

namespace GVX.Tests.Assets;

// Cada motivo de rechazo, con su mensaje. Los archivos se arman pieza a pieza: una imagen gris de un bloque, con las
// tablas que tienen todos los símbolos (DC: 4 bits; AC: 8 bits), y lo que haga falta para provocar cada error.
public class JpegReaderErrorTests
{
    // Los datos de un bloque gris de valor 128: DC "0000" (diferencia 0) y fin de bloque "00000000", rellenado con unos.
    private static readonly byte[] FlatBlock = [0x00, 0x0F];

    private static byte[] Soi => [0xFF, 0xD8];

    private static byte[] Eoi => [0xFF, 0xD9];

    private static byte[] Dqt => QuantizationSegment(0, Ones());

    private static byte[] DhtDc => HuffmanSegment(0, 0, Generic(true));

    private static byte[] DhtAc => HuffmanSegment(1, 0, Generic(false));

    private static byte[] Gray(int width = 8, int height = 8, byte marker = 0xC0, int precision = 8) =>
        FrameSegment(marker, width, height, [1], [(1, 1)], [0], precision);

    private static byte[] Color(byte marker = 0xC0, (int, int)? luma = null) =>
        FrameSegment(marker, 8, 8, [1, 2, 3], [luma ?? (1, 1), (1, 1), (1, 1)], [0, 0, 0]);

    private static byte[] SosGray(int start = 0, int end = 63, int high = 0, int low = 0) => ScanSegment([1], [0x00], start, end, high, low);

    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(p => p)];

    private static byte[] Valid() => Join(Soi, Dqt, Gray(), DhtDc, DhtAc, SosGray(), FlatBlock, Eoi);

    private static byte[] Segment(byte marker, params byte[] content) => JpegBuilder.Segment(marker, content);

    private static string Reject(byte[] file) => Assert.Throws<ImageFileException>(() => JpegReader.Decode(file)).Message;

    [Fact]
    public void TheBaseFile_IsValid()
    {
        ImageData image = JpegReader.Decode(Valid());

        Assert.Equal(new Rgba32(128, 128, 128), image.GetPixel(7, 7));
    }

    public static TheoryData<string, byte[], string> Cases() => new()
    {
        { "vacío", [], "está vacío" },
        { "solo FF", [0xFF], "solo contiene el principio de un JPEG" },
        { "un PNG", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], "es una imagen PNG, no un JPEG" },
        { "un texto", [0x68, 0x6F, 0x6C, 0x61], "no es una imagen JPEG" },
        { "solo la firma", [0xFF, 0xD8, 0xFF], "termina antes de la marca de final de imagen" },
        { "sin final", Valid()[..^2], "termina antes de la marca de final de imagen" },
        { "algo que no es una marca", Join(Soi, Dqt, [0x00], Gray()), "en el byte 71 debería empezar una marca" },
        { "dos principios", Join(Soi, Soi, Dqt), "dos marcas de principio de imagen" },
        { "reinicio suelto", Join(Soi, [0xFF, 0xD0], Dqt), "marca de reinicio (RST) fuera de los datos" },
        { "marca desconocida", Join(Soi, Segment(0x02, 1, 2)), "marca desconocida (0xFF02)" },
        { "longitud 1", Join(Soi, [0xFF, 0xFE, 0x00, 0x01]), "dice medir 1 bytes, menos que su propia longitud" },
        { "longitud de más", Join(Soi, [0xFF, 0xFE, 0x00, 0x40, 0x41]), "dice medir 64 bytes y el archivo termina antes" },
        { "longitud cortada", Join(Soi, [0xFF, 0xFE, 0x00]), "se corta en su longitud" },
        { "12 bits", Join(Soi, Dqt, Gray(precision: 12)), "12 bits por muestra" },
        { "9 bits", Join(Soi, Dqt, Gray(precision: 9)), "dice usar 9 bits por muestra" },
        { "alto 0", Join(Soi, Gray(height: 0)), "da su altura al final, en una marca DNL" },
        { "ancho 0", Join(Soi, Gray(width: 0)), "dice medir 0 píxeles de ancho" },
        { "demasiado ancho", Join(Soi, Gray(width: 5000)), "La imagen mide 5000 × 8 píxeles y el máximo es 4096 × 4096" },
        { "sin datos para tanto", Join(Soi, Gray(width: 4096, height: 4096), Eoi), "dice medir 4096 × 4096 píxeles y no tiene datos para tantos" },
        { "CMYK", Join(Soi, FrameSegment(0xC0, 8, 8, [1, 2, 3, 4], [(1, 1), (1, 1), (1, 1), (1, 1)], [0, 0, 0, 0])), "está en CMYK" },
        { "dos componentes", Join(Soi, FrameSegment(0xC0, 8, 8, [1, 2], [(1, 1), (1, 1)], [0, 0])), "dice tener 2 componentes" },
        { "cabecera de más", Join(Soi, Segment(0xC0, 8, 0, 8, 0, 8, 1, 1, 0x11, 0, 9)), "y con 1 componentes debería medir 11" },
        { "cabecera cortada", Join(Soi, Segment(0xC0, 8, 0, 8)), "la cabecera de la imagen (SOF) está cortada" },
        { "componentes repetidos", Join(Soi, FrameSegment(0xC0, 8, 8, [1, 1, 3], [(1, 1), (1, 1), (1, 1)], [0, 0, 0])), "dos componentes tienen el mismo número (1)" },
        { "muestreo 0", Join(Soi, Color(luma: (0, 1))), "un muestreo de 0 × 1" },
        { "muestreo 5", Join(Soi, Color(luma: (5, 1))), "un muestreo de 5 × 1" },
        { "cuantización 4", Join(Soi, FrameSegment(0xC0, 8, 8, [1], [(1, 1)], [4])), "usa la tabla de cuantización 4" },
        { "muestreo fraccionario", Join(Soi, FrameSegment(0xC0, 8, 8, [1, 2, 3], [(3, 1), (2, 1), (1, 1)], [0, 0, 0])), "no es una fracción exacta" },
        { "dos cabeceras", Join(Soi, Gray(), Gray()), "dos cabeceras de imagen (SOF)" },
        { "sin pérdida", Join(Soi, Gray(marker: 0xC3)), "es un JPEG sin pérdida (lossless)" },
        { "aritmética", Join(Soi, Gray(marker: 0xC9)), "es un JPEG con codificación aritmética" },
        { "jerárquica", Join(Soi, Gray(marker: 0xC5)), "es un JPEG jerárquico" },
        { "DNL", Join(Soi, Segment(0xDC, 0, 8)), "en una marca DNL" },
        { "DAC", Join(Soi, Segment(0xCC, 0, 0)), "usa codificación aritmética" },
        { "DQT número 4", Join(Soi, Segment(0xDB, [0x04, .. new byte[64]])), "define la tabla de cuantización 4" },
        { "DQT precisión 2", Join(Soi, Segment(0xDB, [0x20, .. new byte[64]])), "una precisión (2) que no existe" },
        { "DQT cortada", Join(Soi, Segment(0xDB, [0x00, .. Enumerable.Repeat((byte)1, 63)])), "una tabla de cuantización (DQT) está cortada" },
        { "DQT con un 0", Join(Soi, Segment(0xDB, [0x00, 0, .. Enumerable.Repeat((byte)1, 63)])), "tiene un 0, y cada valor es al menos 1" },
        { "DHT clase 2", Join(Soi, Segment(0xC4, [0x20, .. new byte[16]])), "de clase 2 y número 0" },
        { "DHT número 4", Join(Soi, Segment(0xC4, [0x04, .. new byte[16]])), "de clase 0 y número 4" },
        { "DHT cortada", Join(Soi, Segment(0xC4, 0x00, 1, 2)), "una tabla Huffman (DHT) está cortada" },
        { "DHT sin símbolos", Join(Soi, Segment(0xC4, [0x00, 1, .. new byte[15]])), "una tabla Huffman (DHT) está cortada" },
        { "DHT de 300", Join(Soi, Segment(0xC4, [0x10, .. new byte[14], 45, 255, .. new byte[300]])), "dice tener 300 símbolos" },
        { "DHT llena", Join(Soi, Segment(0xC4, [0x00, 3, .. new byte[15], 0, 1, 2])), "más códigos de 1 bits de los que caben" },
        { "DHT todo unos", Join(Soi, Segment(0xC4, [0x00, 2, .. new byte[15], 0, 1])), "más códigos de 1 bits de los que caben" },
        { "DRI de 3", Join(Soi, Segment(0xDD, 0, 1, 2)), "el intervalo de reinicio (DRI) mide 5 bytes" },
        { "pasada sin cabecera", Join(Soi, Dqt, DhtDc, DhtAc, SosGray(), FlatBlock, Eoi), "llegan antes que su cabecera (SOF)" },
        { "pasada de 0", Join(Soi, Dqt, Gray(), Segment(0xDA, 0, 0, 63, 0)), "dice traer 0 componentes" },
        { "pasada de 2 en gris", Join(Soi, Dqt, Gray(), ScanSegment([1, 1], [0, 0], 0, 63, 0, 0)), "dice traer 2 componentes y la imagen tiene 1" },
        { "pasada cortada", Join(Soi, Dqt, Gray(), Segment(0xDA, 1, 1, 0, 0, 63)), "debería medir 8" },
        { "pasada de un componente que no existe", Join(Soi, Dqt, Gray(), DhtDc, DhtAc, ScanSegment([9], [0], 0, 63, 0, 0)), "el componente 9, que no está en la cabecera" },
        { "componente repetido", Join(Soi, Dqt, Color(), DhtDc, DhtAc, ScanSegment([1, 1], [0, 0], 0, 63, 0, 0)), "trae dos veces el componente 1" },
        { "tabla Huffman 4", Join(Soi, Dqt, Gray(), DhtDc, DhtAc, ScanSegment([1], [0x40], 0, 63, 0, 0)), "usa la tabla Huffman 4" },
        { "sin tabla DC", Join(Soi, Dqt, Gray(), DhtAc, SosGray()), "la tabla Huffman DC 0, que no está definida" },
        { "sin tabla AC", Join(Soi, Dqt, Gray(), DhtDc, SosGray()), "la tabla Huffman AC 0, que no está definida" },
        { "sin cuantización", Join(Soi, Gray(), DhtDc, DhtAc, SosGray()), "la tabla de cuantización 0, que no está definida" },
        { "MCU de 14 bloques", Join(Soi, Dqt, Color(luma: (4, 3)), DhtDc, DhtAc, ScanSegment([1, 2, 3], [0, 0, 0], 0, 63, 0, 0)), "14 bloques por MCU" },
        { "secuencial incompleta", Join(Soi, Dqt, Gray(), DhtDc, DhtAc, SosGray(end: 5)), "no trae todos los coeficientes" },
        { "progresiva al revés", Join(Soi, Dqt, Gray(marker: 0xC2), DhtAc, SosGray(start: 5, end: 2)), "de 5 a 2" },
        { "progresiva hasta 64", Join(Soi, Dqt, Gray(marker: 0xC2), DhtAc, SosGray(start: 1, end: 64)), "de 1 a 64" },
        { "progresiva DC y AC", Join(Soi, Dqt, Gray(marker: 0xC2), DhtDc, DhtAc, SosGray(start: 0, end: 5)), "mezcla el coeficiente DC con los AC" },
        { "progresiva AC de dos", Join(Soi, Dqt, Color(marker: 0xC2), DhtAc, ScanSegment([1, 2], [0, 0], 1, 5, 0, 0)), "trae más de un componente" },
        { "refina 2 bits", Join(Soi, Dqt, Gray(marker: 0xC2), DhtAc, SosGray(start: 1, end: 5, high: 2, low: 0)), "refina del bit 2 al 0" },
        { "Al de 14", Join(Soi, Dqt, Gray(marker: 0xC2), DhtAc, SosGray(start: 1, end: 5, low: 14)), "refina del bit 0 al 14" },
        { "demasiadas pasadas", Join([Soi, Dqt, Gray(marker: 0xC2), DhtDc, .. Enumerable.Repeat(Join(SosGray(end: 0), [0x0F]), 129), Eoi]), "tiene más de 128 pasadas" },
        { "un componente sin pasada", Join(Soi, Dqt, Color(), DhtDc, DhtAc, ScanSegment([1], [0], 0, 63, 0, 0), FlatBlock, Eoi), "el componente 2 no aparece en ninguna pasada" },
        { "sin cabecera", Join(Soi, Eoi), "le falta la cabecera de la imagen (SOF)" },
        { "sin pasadas", Join(Soi, Dqt, Gray(), Eoi), "ninguna pasada SOS" },
        { "datos cortados", Join(Soi, Dqt, Gray(), DhtDc, DhtAc, SosGray(), Eoi), "se acaban antes de tiempo" },
        { "código que no existe", Join(Soi, Dqt, Gray(), HuffmanSegment(0, 0, new HuffmanCode([1, .. new byte[15]], [0])), DhtAc, SosGray(), [0xFF, 0x00, 0xFF, 0x00, 0xFF, 0x00], Eoi), "un código Huffman que no está en su tabla" },
        { "DC de 12 bits", Join(Soi, Dqt, Gray(), HuffmanSegment(0, 0, new HuffmanCode([1, .. new byte[15]], [12])), DhtAc, SosGray(), [0x00, 0x00], Eoi), "dice tener 12 bits" },
        { "AC de 11 bits", Join(Soi, Dqt, Gray(), DhtDc, HuffmanSegment(1, 0, new HuffmanCode([1, .. new byte[15]], [0x0B])), SosGray(), [0x07], Eoi), "un coeficiente AC dice tener 11 bits" },
        { "65 coeficientes", Join(Soi, Dqt, Gray(), DhtDc, HuffmanSegment(1, 0, new HuffmanCode([1, .. new byte[15]], [0xF0])), SosGray(), [0x00, 0x00], Eoi), "más de 64 coeficientes" },
        { "coeficiente tras el 63", Join(Soi, Dqt, Gray(), DhtDc, HuffmanSegment(1, 0, new HuffmanCode([1, .. new byte[15]], [0xF1])), SosGray(), [0x00, 0x00, 0x00], Eoi), "más de 64 coeficientes" },
        { "falta un reinicio", Join(Soi, Dqt, Gray(width: 16), DhtDc, DhtAc, Segment(0xDD, 0, 1), SosGray(), [0x00, 0x00, 0x00], Eoi), "falta la marca de reinicio número 0 (RST0)" },
        { "reinicio desordenado", Join(Soi, Dqt, Gray(width: 16), DhtDc, DhtAc, Segment(0xDD, 0, 1), SosGray(), FlatBlock, [0xFF, 0xD1], FlatBlock, Eoi), "falta la marca de reinicio número 0 (RST0)" },
        { "refinamiento de 2 bits", Join(Soi, Dqt, Gray(marker: 0xC2), DhtDc, DhtAc, SosGray(end: 0), [0x0F], SosGray(start: 1, end: 63, high: 1, low: 0), [0x02], Eoi), "un coeficiente nuevo dice tener más de 1 bit" },
        { "refinamiento fuera de la banda", Join(Soi, Dqt, Gray(marker: 0xC2), DhtDc, DhtAc, SosGray(end: 0), [0x0F], SosGray(start: 1, end: 2, high: 1, low: 0), [0x21, 0xFF, 0x00], Eoi), "un coeficiente nuevo cae fuera de la banda" },
        { "fuera de la banda",Join(Soi, Dqt, Gray(marker: 0xC2), DhtDc, DhtAc, SosGray(end: 0), [0x0F], SosGray(start: 1, end: 2), [0x21], Eoi), "un coeficiente cae fuera de la banda de su pasada" },
        { "ceros fuera de la banda", Join(Soi, Dqt, Gray(marker: 0xC2), DhtDc, DhtAc, SosGray(end: 0), [0x0F], SosGray(start: 1, end: 5), [0xF0], Eoi), "una serie de ceros se sale de la banda" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnInvalidFile_IsRejectedWithItsReason(string name, byte[] file, string expected)
    {
        string message = Reject(file);

        Assert.True(message.Contains(expected, StringComparison.Ordinal), $"{name}: el mensaje fue \"{message}\".");
    }

    [Fact]
    public void WhatTheReaderDoesNotSupport_SaysHowToConvertIt()
    {
        string message = Reject(Join(Soi, Gray(marker: 0xC9)));

        Assert.Contains("este lector no lo admite", message, StringComparison.Ordinal);
        Assert.Contains("como PNG", message, StringComparison.Ordinal);
    }
}
