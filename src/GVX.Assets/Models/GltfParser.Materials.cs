using System.Numerics;
using System.Text.Json;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Assets.Models;

/// <summary>
/// El aspecto de un glTF (Fase 10B): imágenes, muestreos, texturas y materiales, traducidos al material del motor
/// (Blinn-Phong). La regla es la de D-091: el aspecto no decide la forma, así que un dato del aspecto que no se entiende no
/// impide importar el modelo; se ignora y se avisa.
/// </summary>
internal sealed partial class GltfParser
{
    // Extensiones de aspecto que sí se leen (las demás de materiales y texturas se ignoran con un aviso).
    private static readonly string[] SupportedAppearanceExtensions = ["KHR_materials_pbrSpecularGlossiness", "KHR_materials_emissive_strength"];

    // Valores de OpenGL de los muestreos.
    private const int RepeatWrap = 10497;
    private const int ClampToEdgeWrap = 33071;
    private const int MirroredRepeatWrap = 33648;
    private const int NearestFilter = 9728;

    private readonly List<ModelMaterial> _materials = [];
    private readonly List<ModelTexture> _textures = [];
    private readonly List<ModelImage> _images = [];

    // Lo que se ignora o no se pudo leer, para avisar una sola vez de cada clase.
    private int _normalMaps;
    private int _metalRoughnessMaps;
    private int _occlusionMaps;
    private int _blendMaterials;
    private int _unlitMaterials;
    private int _otherTexCoords;
    private int _textureTransforms;
    private readonly SortedSet<string> _unreadableFormats = [];
    private int _unreadableImages;
    private int _brokenImages;
    private string? _firstImageProblem;
    private int _invalidAppearance;
    private string? _firstAppearanceProblem;

    private enum ImageStatus
    {
        Unused,
        Usable,
        Unreadable,
        Broken,
    }

    /// <summary>Una referencia a una textura desde un material: cuál, con qué coordenadas y si pide transformarla.</summary>
    private readonly record struct TextureSlot(int Texture, int TexCoord);

    private sealed record RawMaterial(
        string Name,
        Vector3 Color,
        float Glossiness,
        TextureSlot? Texture,
        Vector3 Emission,
        TextureSlot? EmissionTexture,
        bool DoubleSided,
        float? AlphaCutoff);

    private void ReadAppearance()
    {
        JsonElement[] samplers = [.. OptionalArray(_root, "samplers", "El modelo")];
        JsonElement[] textures = [.. OptionalArray(_root, "textures", "El modelo")];
        JsonElement[] images = [.. OptionalArray(_root, "images", "El modelo")];
        JsonElement[] materials = [.. OptionalArray(_root, "materials", "El modelo")];

        TextureSampling[] samplings = [.. samplers.Select((s, i) => Appearance(() => ReadSampling(s, $"El muestreo {i}"), TextureSampling.Default))];
        for (int i = 0; i < textures.Length; i++)
        {
            int index = i;
            _textures.Add(Appearance(() => ReadTexture(textures[index], $"La textura {index}", samplings, images.Length), new ModelTexture(null, TextureSampling.Default)));
        }

        var raw = new RawMaterial[materials.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            int index = i;
            raw[i] = Appearance(() => ReadMaterial(materials[index], index, textures.Length), DefaultMaterial(index));
        }

        // Solo se leen las imágenes que usa algún material (color o emisión, con las primeras coordenadas de textura).
        var used = new HashSet<int>();
        foreach (TextureSlot? slot in raw.SelectMany(m => new[] { m.Texture, m.EmissionTexture }))
        {
            if (slot is TextureSlot s && s.TexCoord == 0 && _textures[s.Texture].Image is int image)
            {
                used.Add(image);
            }
        }

        var status = new ImageStatus[images.Length];
        long budget = GltfReader.MaxBufferBytes;
        for (int i = 0; i < images.Length; i++)
        {
            (ModelImage image, status[i]) = LoadImage(images[i], i, used.Contains(i), ref budget);
            _images.Add(image);
        }

        foreach (RawMaterial material in raw)
        {
            _materials.Add(new ModelMaterial(
                material.Name,
                material.Color,
                material.Glossiness,
                UsableTexture(material.Texture, status),
                material.Emission,
                UsableTexture(material.EmissionTexture, status),
                material.DoubleSided,
                material.AlphaCutoff));
        }
    }

    // Una textura sirve si usa las primeras coordenadas y su imagen está en un formato que se lee. Si la imagen falta o
    // está dañada, la referencia se conserva: el objeto se ve con el tablero de aviso, como con una textura de archivo.
    private int? UsableTexture(TextureSlot? slot, ImageStatus[] status)
    {
        if (slot is not TextureSlot s)
        {
            return null;
        }

        if (s.TexCoord != 0)
        {
            _otherTexCoords++;
            return null;
        }

        return _textures[s.Texture].Image is int image && status[image] != ImageStatus.Unreadable ? s.Texture : null;
    }

    // Hace algo del aspecto; si el dato no es válido, usa el valor de reserva y lo apunta para avisar.
    private T Appearance<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (ModelFileException ex)
        {
            _invalidAppearance++;
            _firstAppearanceProblem ??= ex.Message;
            return fallback;
        }
    }

    private static RawMaterial DefaultMaterial(int index) =>
        new($"Material {index}", Vector3.One, 0f, null, Vector3.Zero, null, false, null);

    private static TextureSampling ReadSampling(JsonElement sampler, string context)
    {
        RequireObject(sampler, context);
        TextureWrap Wrap(string name) => (ReadOptionalInt(sampler, name, context, $"\"{name}\"", 0, int.MaxValue) ?? RepeatWrap) switch
        {
            RepeatWrap => TextureWrap.Repeat,
            ClampToEdgeWrap => TextureWrap.ClampToEdge,
            MirroredRepeatWrap => TextureWrap.MirroredRepeat,
            int other => throw new ModelFileException($"{context}: \"{name}\" ({other}) no es una forma de repetir la imagen de glTF."),
        };

        bool pixelated = ReadOptionalInt(sampler, "magFilter", context, "\"magFilter\"", 0, int.MaxValue) == NearestFilter;
        return new TextureSampling(Wrap("wrapS"), Wrap("wrapT"), pixelated);
    }

    private static ModelTexture ReadTexture(JsonElement texture, string context, TextureSampling[] samplings, int imageCount)
    {
        RequireObject(texture, context);
        int? sampler = texture.TryGetProperty("sampler", out JsonElement samplerElement)
            ? ReadIndex(samplerElement, context, "su muestreo", samplings.Length)
            : null;

        // La imagen puede venir en "source" o en una extensión (WebP, KTX2...): si no hay otra, se usa esa.
        int? image = texture.TryGetProperty("source", out JsonElement sourceElement)
            ? ReadIndex(sourceElement, context, "su imagen", imageCount)
            : null;
        if (image is null && texture.TryGetProperty("extensions", out JsonElement extensions) && extensions.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty extension in extensions.EnumerateObject())
            {
                if (extension.Value.ValueKind == JsonValueKind.Object && extension.Value.TryGetProperty("source", out JsonElement extensionSource))
                {
                    image = ReadIndex(extensionSource, context, "su imagen", imageCount);
                    break;
                }
            }
        }

        return new ModelTexture(image, sampler is int s ? samplings[s] : TextureSampling.Default);
    }

    private RawMaterial ReadMaterial(JsonElement material, int index, int textureCount)
    {
        string context = $"El material {index}";
        RequireObject(material, context);
        string name = ReadOptionalString(material, "name", context) ?? $"Material {index}";
        Vector3 color = Vector3.One;
        float roughness = 1f;
        TextureSlot? texture = null;

        if (material.TryGetProperty("pbrMetallicRoughness", out JsonElement pbr))
        {
            RequireObject(pbr, $"{context}: \"pbrMetallicRoughness\"");
            if (pbr.TryGetProperty("baseColorFactor", out JsonElement factor))
            {
                color = ToVector3(ReadFloatList(factor, 4, context, "su color"));
            }

            if (pbr.TryGetProperty("roughnessFactor", out JsonElement roughnessElement))
            {
                roughness = ReadNumber(roughnessElement, context, "su rugosidad");
            }

            texture = ReadTextureSlot(pbr, "baseColorTexture", context, textureCount);
            if (pbr.TryGetProperty("metallicRoughnessTexture", out _))
            {
                _metalRoughnessMaps++;
            }
        }

        float glossiness = 1f - Math.Clamp(roughness, 0f, 1f);
        Vector3 emission = Vector3.Zero;
        if (material.TryGetProperty("emissiveFactor", out JsonElement emissive))
        {
            emission = ToVector3(ReadFloatList(emissive, 3, context, "su emisión"));
        }

        if (material.TryGetProperty("extensions", out JsonElement extensions) && extensions.ValueKind == JsonValueKind.Object)
        {
            // Especular y brillo (el modelo antiguo de glTF): su color difuso y su brillo sustituyen a los otros.
            if (extensions.TryGetProperty("KHR_materials_pbrSpecularGlossiness", out JsonElement specular))
            {
                RequireObject(specular, $"{context}: \"KHR_materials_pbrSpecularGlossiness\"");
                if (specular.TryGetProperty("diffuseFactor", out JsonElement diffuse))
                {
                    color = ToVector3(ReadFloatList(diffuse, 4, context, "su color difuso"));
                }

                glossiness = specular.TryGetProperty("glossinessFactor", out JsonElement glossElement)
                    ? Math.Clamp(ReadNumber(glossElement, context, "su brillo"), 0f, 1f)
                    : 1f;
                texture = ReadTextureSlot(specular, "diffuseTexture", context, textureCount) ?? texture;
            }

            if (extensions.TryGetProperty("KHR_materials_emissive_strength", out JsonElement strength) &&
                strength.ValueKind == JsonValueKind.Object &&
                strength.TryGetProperty("emissiveStrength", out JsonElement strengthValue))
            {
                emission *= MathF.Max(0f, ReadNumber(strengthValue, context, "la fuerza de su emisión"));
            }

            if (extensions.TryGetProperty("KHR_materials_unlit", out _))
            {
                _unlitMaterials++;
            }
        }

        TextureSlot? emissionTexture = ReadTextureSlot(material, "emissiveTexture", context, textureCount);
        if (material.TryGetProperty("normalTexture", out _))
        {
            _normalMaps++;
        }

        if (material.TryGetProperty("occlusionTexture", out _))
        {
            _occlusionMaps++;
        }

        float? cutoff = null;
        string mode = material.TryGetProperty("alphaMode", out JsonElement modeElement) ? ReadString(modeElement, context, "\"alphaMode\"") : "OPAQUE";
        switch (mode)
        {
            case "MASK":
                cutoff = material.TryGetProperty("alphaCutoff", out JsonElement cutoffElement)
                    ? Math.Clamp(ReadNumber(cutoffElement, context, "su recorte"), 0f, 1f)
                    : 0.5f;
                break;
            case "BLEND":
                _blendMaterials++;
                break;
            case "OPAQUE":
                break;
            default:
                throw new ModelFileException($"{context}: \"alphaMode\" es \"{Quote(mode)}\", y en glTF es OPAQUE, MASK o BLEND.");
        }

        bool doubleSided = material.TryGetProperty("doubleSided", out JsonElement sidedElement) && ReadBool(sidedElement, context, "\"doubleSided\"");

        return new RawMaterial(
            ObjectNames.Fit(name, $"Material {index}"),
            Vector3.Clamp(color, Vector3.Zero, Vector3.One),
            glossiness,
            texture,
            Vector3.Clamp(emission, Vector3.Zero, Vector3.One),
            emissionTexture,
            doubleSided,
            cutoff);
    }

    private static float ReadNumber(JsonElement element, string context, string what) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetSingle(out float value) && float.IsFinite(value)
            ? value
            : throw new ModelFileException($"{context}: {what} debería ser un número finito.");

    private TextureSlot? ReadTextureSlot(JsonElement owner, string property, string context, int textureCount)
    {
        if (!owner.TryGetProperty(property, out JsonElement info))
        {
            return null;
        }

        string where = $"{context}: \"{property}\"";
        RequireObject(info, where);
        int texture = ReadIndex(Require(info, "index", where), where, "su textura", textureCount);
        int texCoord = ReadOptionalInt(info, "texCoord", where, "sus coordenadas", 0, int.MaxValue) ?? 0;
        if (info.TryGetProperty("extensions", out JsonElement extensions) &&
            extensions.ValueKind == JsonValueKind.Object &&
            extensions.TryGetProperty("KHR_texture_transform", out _))
        {
            _textureTransforms++;
        }

        return new TextureSlot(texture, texCoord);
    }

    // Lee una imagen que usa algún material: dentro del .glb, en base64 o en un archivo aparte. Si no se puede (el archivo
    // falta, por ejemplo), la imagen queda con su motivo y el modelo se importa igual.
    private (ModelImage Image, ImageStatus Status) LoadImage(JsonElement image, int index, bool used, ref long budget)
    {
        string context = $"La imagen {index}";
        string name = image.ValueKind == JsonValueKind.Object
            ? ReadOptionalString(image, "name", context) ?? ImageFileName(image) ?? $"imagen {index}"
            : $"imagen {index}";
        if (!used)
        {
            return (new ModelImage(name, ReadOnlyMemory<byte>.Empty, "Ningún material la usa."), ImageStatus.Unused);
        }

        byte[] bytes;
        try
        {
            RequireObject(image, context);
            if (image.TryGetProperty("uri", out JsonElement uriElement))
            {
                bytes = LoadUri(ReadString(uriElement, context, "su dirección"), context, (int)Math.Min(int.MaxValue, budget));
            }
            else if (image.TryGetProperty("bufferView", out JsonElement viewElement))
            {
                // Una copia: si no, la imagen retendría en memoria todo el archivo del modelo.
                bytes = _views[ReadIndex(viewElement, context, "su vista de búfer", _views.Count)].Data.ToArray();
            }
            else
            {
                throw new ModelFileException($"{context} no dice de dónde salen sus datos.");
            }

            budget -= bytes.Length;
            if (budget < 0)
            {
                throw new ModelFileException($"Las imágenes del modelo ocupan más de {GltfReader.MaxBufferBytes / (1024 * 1024)} MB, el máximo que se lee.");
            }
        }
        catch (ModelFileException ex)
        {
            _brokenImages++;
            _firstImageProblem ??= $"{context} ('{Quote(name)}'): {ex.Message}";
            return (new ModelImage(name, ReadOnlyMemory<byte>.Empty, ex.Message), ImageStatus.Broken);
        }

        if (UnreadableFormat(bytes) is string format)
        {
            _unreadableImages++;
            _unreadableFormats.Add(format);
            return (new ModelImage(name, ReadOnlyMemory<byte>.Empty, $"Está en formato {format}, que no se lee."), ImageStatus.Unreadable);
        }

        return (new ModelImage(name, bytes), ImageStatus.Usable);
    }

    private static string? ImageFileName(JsonElement image)
    {
        if (!image.TryGetProperty("uri", out JsonElement uri) || uri.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? text = uri.GetString();
        if (text is null || text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return Path.GetFileName(Uri.UnescapeDataString(text));
        }
        catch (Exception ex) when (ex is UriFormatException or ArgumentException)
        {
            return null;
        }
    }

    // Los formatos de imagen que pueden llevar los glTF y que el motor no lee (solo PNG y JPEG).
    private static string? UnreadableFormat(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8) ? "WebP"
        : bytes.StartsWith((ReadOnlySpan<byte>)[0xAB, 0x4B, 0x54, 0x58]) ? "KTX2"
        : bytes.StartsWith("DDS "u8) ? "DDS"
        : bytes.StartsWith("GIF8"u8) ? "GIF"
        : null;

    private void WarnAboutAppearance()
    {
        var maps = new List<string>();
        if (_normalMaps > 0)
        {
            maps.Add($"normales ({_normalMaps})");
        }

        if (_metalRoughnessMaps > 0)
        {
            maps.Add($"metal y rugosidad ({_metalRoughnessMaps})");
        }

        if (_occlusionMaps > 0)
        {
            maps.Add($"oclusión ({_occlusionMaps})");
        }

        if (maps.Count > 0)
        {
            _warnings.Add($"Se ignoran los mapas de {string.Join(", ", maps)}: el motor todavía no los usa.");
        }

        if (_blendMaterials > 0)
        {
            _warnings.Add($"{_blendMaterials} material(es) son semitransparentes: de momento se dibujan opacos.");
        }

        if (_unlitMaterials > 0)
        {
            _warnings.Add($"{_unlitMaterials} material(es) piden no recibir luz (KHR_materials_unlit): se iluminan como los demás.");
        }

        if (_otherTexCoords > 0)
        {
            _warnings.Add($"{_otherTexCoords} textura(s) usan otro juego de coordenadas, que no se lee: esas partes se ven sin esa imagen.");
        }

        if (_textureTransforms > 0)
        {
            _warnings.Add($"{_textureTransforms} textura(s) piden mover, girar o escalar su imagen (KHR_texture_transform), y eso se ignora.");
        }

        if (_unreadableImages > 0)
        {
            _warnings.Add(
                $"{_unreadableImages} imagen(es) están en un formato que no se lee ({string.Join(", ", _unreadableFormats)}): esas partes se ven sin imagen.");
        }

        if (_brokenImages > 0)
        {
            _warnings.Add($"{_brokenImages} imagen(es) no se pudieron leer: esas partes se ven con el tablero de aviso. {_firstImageProblem}");
        }

        if (_invalidAppearance > 0)
        {
            _warnings.Add($"{_invalidAppearance} dato(s) del aspecto del modelo no son válidos y se ignoraron. {_firstAppearanceProblem}");
        }
    }
}
