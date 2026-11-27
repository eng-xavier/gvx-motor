using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using GVX.Engine.Models;

namespace GVX.Assets.Models;

/// <summary>
/// Lee el contenido de un archivo externo que nombra un glTF (por ejemplo, su <c>.bin</c>). Recibe la ruta tal como la
/// escribe el modelo, ya sin codificar (<c>"mi modelo.bin"</c> y no <c>"mi%20modelo.bin"</c>), y relativa a su carpeta.
/// </summary>
/// <exception cref="ModelFileException">Si el archivo no se puede usar o leer.</exception>
public delegate byte[] GltfResourceReader(string relativePath);

/// <summary>
/// Lector de modelos glTF 2.0, el formato estándar de modelos 3D: un <c>.gltf</c> (texto JSON, con sus datos en archivos
/// aparte o dentro del propio texto) o un <c>.glb</c> (todo en un archivo binario).
/// </summary>
/// <remarks>
/// <para>
/// Lee la jerarquía de nodos (con su posición, rotación y escala, o su matriz) y las mallas: posiciones, normales,
/// coordenadas de textura y colores de los vértices, con índices o sin ellos, en triángulos, tiras o abanicos. Si una
/// malla no trae normales, se calculan por cara.
/// </para>
/// <para>
/// El archivo se trata como un dato que no es de fiar, igual que un PNG (D-078): cada índice, tamaño y número se comprueba
/// antes de usarlo, hay límites de memoria que se miran antes de reservarla y cualquier problema es una
/// <see cref="ModelFileException"/> con el motivo en español. Lo que el modelo trae y no se usa (animaciones, cámaras,
/// materiales...) no es un error: queda en <see cref="ModelData.Warnings"/>.
/// </para>
/// </remarks>
public static class GltfReader
{
    /// <summary>Vértices que puede tener un modelo entre todas sus mallas: unos 88 MB en memoria.</summary>
    public const int MaxVertices = 2_000_000;

    /// <summary>Índices que puede tener un modelo entre todas sus mallas: dos millones de triángulos.</summary>
    public const int MaxIndices = 6_000_000;

    /// <summary>Bytes que pueden sumar los datos binarios (búferes) de un modelo.</summary>
    public const long MaxBufferBytes = 256L * 1024 * 1024;

    /// <summary>Nodos que puede tener un modelo: los mismos objetos que admite una escena.</summary>
    public const int MaxNodes = 100_000;

    /// <summary>
    /// Niveles de la jerarquía de un modelo. Al importarlo cuelga de un objeto más, así que cabe en una escena (256).
    /// </summary>
    public const int MaxNodeDepth = 255;

    /// <summary>Lo más hondo que puede anidarse el JSON.</summary>
    public const int MaxJsonDepth = 64;

    private const uint GlbMagic = 0x46546C67; // "glTF"
    private const uint JsonChunkType = 0x4E4F534A; // "JSON"
    private const uint BinChunkType = 0x004E4942; // "BIN\0"
    private const int GlbHeaderBytes = 12;
    private const int ChunkHeaderBytes = 8;

    /// <summary>Indica si los bytes empiezan como un <c>.glb</c>.</summary>
    public static bool IsBinary(ReadOnlySpan<byte> file) =>
        file.Length >= 4 && BinaryPrimitives.ReadUInt32LittleEndian(file) == GlbMagic;

    /// <summary>Lee un modelo de los bytes de un <c>.gltf</c> o un <c>.glb</c>.</summary>
    /// <param name="file">El archivo entero.</param>
    /// <param name="readResource">
    /// Cómo leer los archivos externos que nombre el modelo; <c>null</c> si no hay de dónde (un modelo que los necesite
    /// es entonces un error).
    /// </param>
    /// <exception cref="ModelFileException">Si no es un glTF válido o usa algo que no se sabe leer.</exception>
    public static ModelData Decode(ReadOnlyMemory<byte> file, GltfResourceReader? readResource)
    {
        ReadOnlyMemory<byte> json;
        ReadOnlyMemory<byte>? binary = null;
        if (IsBinary(file.Span))
        {
            (json, binary) = SplitGlb(file);
        }
        else
        {
            CheckForOtherFormats(file.Span);
            json = file;

            // Algunos programas escriben al principio la marca de orden de bytes de UTF-8; no forma parte del JSON.
            if (json.Span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
            {
                json = json[3..];
            }
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
        }
        catch (JsonException ex)
        {
            string where = ex.LineNumber is long line && ex.BytePositionInLine is long position
                ? $" (línea {line + 1}, posición {position + 1})"
                : string.Empty;
            throw new ModelFileException($"No es un glTF válido: su texto JSON está mal formado{where}.", ex);
        }
        catch (ArgumentException ex)
        {
            throw new ModelFileException("No es un glTF válido: su texto tiene caracteres mal codificados.", ex);
        }

        using (document)
        {
            return new GltfParser(document.RootElement, binary, readResource).Parse();
        }
    }

    private static (ReadOnlyMemory<byte> Json, ReadOnlyMemory<byte>? Binary) SplitGlb(ReadOnlyMemory<byte> file)
    {
        ReadOnlySpan<byte> span = file.Span;
        if (span.Length < GlbHeaderBytes + ChunkHeaderBytes)
        {
            throw new ModelFileException("El .glb está incompleto: es más corto que su cabecera.");
        }

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(span[4..]);
        if (version != 2)
        {
            throw new ModelFileException($"El .glb es de la versión {version} del formato, y solo se lee la 2.");
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(span[8..]);
        if (length > (uint)span.Length)
        {
            throw new ModelFileException($"El .glb está incompleto: dice medir {length} bytes y tiene {span.Length}.");
        }

        if (length < GlbHeaderBytes + ChunkHeaderBytes)
        {
            throw new ModelFileException($"El .glb dice medir {length} bytes, menos que su cabecera.");
        }

        // Lo que haya detrás del final que declara no forma parte del modelo: se ignora, como en un PNG (D-078).
        file = file[..(int)length];
        span = file.Span;

        int offset = GlbHeaderBytes;
        ReadOnlyMemory<byte>? json = null;
        ReadOnlyMemory<byte>? binary = null;
        for (int chunk = 0; offset < span.Length; chunk++)
        {
            if (span.Length - offset < ChunkHeaderBytes)
            {
                throw new ModelFileException("El .glb está incompleto: un bloque se corta en su cabecera.");
            }

            uint chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(span[offset..]);
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(span[(offset + 4)..]);
            offset += ChunkHeaderBytes;
            if (chunkLength > (uint)(span.Length - offset))
            {
                throw new ModelFileException($"El .glb está incompleto: el bloque {chunk + 1} dice medir {chunkLength} bytes y no caben.");
            }

            ReadOnlyMemory<byte> data = file.Slice(offset, (int)chunkLength);
            offset += (int)chunkLength;

            if (chunk == 0)
            {
                if (type != JsonChunkType)
                {
                    throw new ModelFileException("El .glb no empieza con su bloque JSON.");
                }

                json = data;
            }
            else if (chunk == 1 && type == BinChunkType)
            {
                binary = data;
            }
            else if (type == JsonChunkType || type == BinChunkType)
            {
                throw new ModelFileException("El .glb tiene un bloque JSON o binario repetido o fuera de su sitio.");
            }

            // Los bloques de otros tipos se ignoran: el formato permite añadirlos.
        }

        return (json!.Value, binary);
    }

    /// <summary>Si el archivo es de otro formato de modelo conocido, o una imagen, lo dice con su nombre.</summary>
    private static void CheckForOtherFormats(ReadOnlySpan<byte> file)
    {
        static bool Starts(ReadOnlySpan<byte> data, string text) => data.StartsWith(Encoding.Latin1.GetBytes(text));

        // Una imagen con la terminación cambiada (por ejemplo, una foto renombrada a .glb).
        string? image = Starts(file, "\u0089PNG\r\n\u001A\n") ? "PNG"
            : Starts(file, "ÿØÿ") ? "JPEG"
            : Starts(file, "GIF87a") || Starts(file, "GIF89a") ? "GIF"
            : Starts(file, "RIFF") && file.Length >= 12 && Starts(file[8..], "WEBP") ? "WebP"
            : Starts(file, "BM") ? "BMP"
            : null;
        if (image is not null)
        {
            throw new ModelFileException($"El archivo es una imagen {image}, no un modelo: solo se leen modelos glTF (.gltf y .glb).");
        }

        string? word = FirstObjWord(file);
        if (word == "newmtl")
        {
            throw new ModelFileException(
                "El archivo es la lista de materiales (.mtl) de un modelo OBJ, no un modelo: solo se leen modelos glTF (.gltf y .glb).");
        }

        string? format = Starts(file, "Kaydara FBX Binary") || Starts(file, "; FBX") ? "FBX"
            : Starts(file, "BLENDER") ? "de Blender (.blend)"
            : Starts(file, "solid ") ? "STL"
            : Starts(file, "PK\u0003\u0004") ? "comprimido (ZIP)"
            : Starts(file, "# Blender") || (word is not null && ObjWords.Contains(word)) ? "OBJ"
            : null;

        if (format is not null)
        {
            throw new ModelFileException(
                $"El archivo es un modelo {format}, y solo se leen modelos glTF (.gltf y .glb). Se puede convertir, por ejemplo, " +
                "abriéndolo en Blender y exportándolo como glTF.");
        }
    }

    /// <summary>Las órdenes con las que empiezan las líneas de un OBJ (vértices, caras, objetos, grupos, materiales).</summary>
    private static readonly string[] ObjWords = ["v", "vt", "vn", "vp", "f", "l", "p", "o", "g", "s", "mtllib", "usemtl"];

    /// <summary>Hasta dónde se busca la primera orden de un OBJ: sus comentarios del principio son cortos.</summary>
    private const int ObjSniffBytes = 4096;

    /// <summary>
    /// La primera palabra de la primera línea que no está en blanco ni es un comentario (<c>#</c>), si va seguida de un espacio
    /// o un tabulador; o <c>null</c>. Un OBJ suele empezar con comentarios del programa que lo exportó, y después sus órdenes.
    /// </summary>
    private static string? FirstObjWord(ReadOnlySpan<byte> file)
    {
        ReadOnlySpan<byte> rest = file[..Math.Min(file.Length, ObjSniffBytes)];
        while (!rest.IsEmpty)
        {
            int end = rest.IndexOf((byte)'\n');
            if (end < 0 && file.Length > ObjSniffBytes)
            {
                return null; // La línea sigue más allá de lo que se mira: no se sabe cómo acaba.
            }

            ReadOnlySpan<byte> line = (end < 0 ? rest : rest[..end]).Trim(" \t\r"u8);
            rest = end < 0 ? [] : rest[(end + 1)..];
            if (line.IsEmpty || line[0] == (byte)'#')
            {
                continue;
            }

            int space = line.IndexOfAny(" \t"u8);
            return space > 0 ? Encoding.ASCII.GetString(line[..space]) : null;
        }

        return null;
    }
}
