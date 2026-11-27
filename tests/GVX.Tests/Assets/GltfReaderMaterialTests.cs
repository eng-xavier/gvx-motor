using System.Numerics;
using System.Text.Json.Nodes;
using GVX.Assets.Images;
using GVX.Assets.Models;
using GVX.Engine.Imaging;
using GVX.Engine.Models;

namespace GVX.Tests.Assets;

// El aspecto de los modelos (Fase 10B): materiales, texturas, muestreos e imágenes, traducidos al material del motor.
public class GltfReaderMaterialTests
{
    private static ModelData Read(byte[] file, GltfResourceReader? resources = null) => GltfReader.Decode(file, resources);

    private static string Warnings(ModelData model) => string.Join(" | ", model.Warnings);

    // Un cuadrado cuya única parte usa el material 0, con los materiales, texturas, muestreos e imágenes que se den.
    private static GltfBuilder Quad(JsonObject material, JsonArray? textures = null, JsonArray? images = null, JsonArray? samplers = null)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        FirstPrimitive(builder)["material"] = 0;
        builder.Root["materials"] = new JsonArray(material);
        if (textures is not null)
        {
            builder.Root["textures"] = textures;
        }

        if (images is not null)
        {
            builder.Root["images"] = images;
        }

        if (samplers is not null)
        {
            builder.Root["samplers"] = samplers;
        }

        return builder;
    }

    private static JsonObject FirstPrimitive(GltfBuilder builder) =>
        (JsonObject)((JsonArray)((JsonObject)((JsonArray)builder.Root["meshes"]!)[0]!)["primitives"]!)[0]!;

    private static JsonObject ColorTexture(int index, int? texCoord = null)
    {
        var info = new JsonObject { ["index"] = index };
        if (texCoord is int set)
        {
            info["texCoord"] = set;
        }

        return new JsonObject { ["pbrMetallicRoughness"] = new JsonObject { ["baseColorTexture"] = info } };
    }

    private static byte[] Png(byte r = 10, byte g = 20, byte b = 30, byte a = 255) => PngWriter.Encode(new ImageData(1, 1, [r, g, b, a]));

    // Una imagen dentro del .glb, en su propia vista de búfer.
    private static JsonObject Embedded(GltfBuilder builder, byte[] image, string mime = "image/png") =>
        new() { ["bufferView"] = builder.AddView(image), ["mimeType"] = mime };

    [Fact]
    public void AMaterial_IsTranslatedToTheEngine()
    {
        var material = new JsonObject
        {
            ["name"] = "Pintura",
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(0.2, 0.4, 0.6, 0.5), ["roughnessFactor"] = 0.25 },
            ["emissiveFactor"] = new JsonArray(0.1, 0.2, 0.3),
            ["alphaMode"] = "MASK",
            ["alphaCutoff"] = 0.3,
            ["doubleSided"] = true,
        };

        ModelData model = Read(Quad(material).ToGlb());

        ModelMaterial read = Assert.Single(model.Materials);
        Assert.Equal("Pintura", read.Name);
        Assert.Equal(new Vector3(0.2f, 0.4f, 0.6f), read.Color);
        Assert.Equal(0.75f, read.Glossiness);
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), read.Emission);
        Assert.Equal(0.3f, read.AlphaCutoff);
        Assert.True(read.DoubleSided);
        Assert.Null(read.Texture);
        Assert.Equal(0, model.Meshes[0].MaterialOf(0));
        Assert.DoesNotContain("material", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyMaterial_UsesTheDefaultsOfGltf()
    {
        // glTF: color blanco, rugosidad 1 (sin brillo), sin emisión, opaco y de una cara. Un recorte sin valor es 0,5.
        ModelData model = Read(Quad([]).ToGlb());
        ModelData mask = Read(Quad(new JsonObject { ["alphaMode"] = "MASK" }).ToGlb());

        Assert.Equal(new ModelMaterial("Material 0", Vector3.One, 0f, null, Vector3.Zero, null, false, null), model.Materials[0]);
        Assert.Equal(0.5f, mask.Materials[0].AlphaCutoff);
    }

    [Fact]
    public void APartWithoutMaterial_HasNone()
    {
        ModelData model = Read(GltfBuilder.Quad().ToGlb());

        Assert.Empty(model.Materials);
        Assert.Null(model.Meshes[0].Materials);
        Assert.Null(model.Meshes[0].MaterialOf(0));
    }

    [Fact]
    public void ValuesOutOfRange_AreLimited()
    {
        var material = new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(2, -1, 0.5, 1), ["roughnessFactor"] = -3 },
            ["emissiveFactor"] = new JsonArray(4, 0, 0),
        };

        ModelMaterial read = Read(Quad(material).ToGlb()).Materials[0];

        Assert.Equal(new Vector3(1f, 0f, 0.5f), read.Color);
        Assert.Equal(1f, read.Glossiness);
        Assert.Equal(new Vector3(1f, 0f, 0f), read.Emission);
    }

    [Fact]
    public void TheEmissiveStrength_MultipliesTheEmission()
    {
        var material = new JsonObject
        {
            ["emissiveFactor"] = new JsonArray(0.1, 0.2, 0.3),
            ["extensions"] = new JsonObject { ["KHR_materials_emissive_strength"] = new JsonObject { ["emissiveStrength"] = 2 } },
        };
        GltfBuilder builder = Quad(material);
        builder.Root["extensionsUsed"] = new JsonArray("KHR_materials_emissive_strength");

        ModelData model = Read(builder.ToGlb());

        Assert.Equal(new Vector3(0.2f, 0.4f, 0.6f), model.Materials[0].Emission);
        Assert.DoesNotContain("KHR_materials_emissive_strength", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void TheColorImageInsideTheGlb_IsKeptWithItsSampling()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        byte[] png = Png();
        JsonObject image = Embedded(builder, png);
        builder = WithAppearance(
            builder,
            ColorTexture(0),
            new JsonArray(new JsonObject { ["source"] = 0, ["sampler"] = 0 }),
            new JsonArray(image),
            new JsonArray(new JsonObject { ["magFilter"] = 9728, ["wrapS"] = 33071, ["wrapT"] = 33648 }));

        ModelData model = Read(builder.ToGlb());

        Assert.Equal(0, model.Materials[0].Texture);
        Assert.Equal(new ModelTexture(0, new TextureSampling(TextureWrap.ClampToEdge, TextureWrap.MirroredRepeat, Pixelated: true)), model.Textures[0]);
        Assert.Equal(png, model.Images[0].Bytes.ToArray());
        Assert.Null(model.Images[0].Problem);
    }

    [Fact]
    public void ATextureWithoutSampler_RepeatsAndIsSmooth()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        JsonObject image = Embedded(builder, Png());
        builder = WithAppearance(builder, ColorTexture(0), new JsonArray(new JsonObject { ["source"] = 0 }), new JsonArray(image));

        Assert.Equal(TextureSampling.Default, Read(builder.ToGlb()).Textures[0].Sampling);
    }

    [Fact]
    public void ImagesInBase64AndInFilesApart_AreRead()
    {
        byte[] jpeg = JpegBuilder.TinyGray(90);
        var images = new JsonArray(
            new JsonObject { ["uri"] = $"data:image/png;base64,{Convert.ToBase64String(Png())}" },
            new JsonObject { ["uri"] = "texturas/piedra%20gris.jpg" });
        var textures = new JsonArray(new JsonObject { ["source"] = 0 }, new JsonObject { ["source"] = 1 });
        var material = new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorTexture"] = new JsonObject { ["index"] = 0 } },
            ["emissiveTexture"] = new JsonObject { ["index"] = 1 },
        };
        var requested = new List<string>();

        ModelData model = Read(Quad(material, textures, images).ToGltf(), path =>
        {
            requested.Add(path);
            return jpeg;
        });

        Assert.Equal(["texturas/piedra gris.jpg"], requested);
        Assert.Equal(jpeg, model.Images[1].Bytes.ToArray());
        Assert.Equal("piedra gris.jpg", model.Images[1].Name);
        Assert.Equal(0, model.Materials[0].Texture);
        Assert.Equal(1, model.Materials[0].EmissionTexture);
    }

    [Fact]
    public void AnImageNoMaterialUses_IsNotRead()
    {
        var images = new JsonArray(new JsonObject { ["uri"] = "sobra.png" });
        var requested = new List<string>();

        ModelData model = Read(Quad([], new JsonArray(new JsonObject { ["source"] = 0 }), images).ToGltf(), path =>
        {
            requested.Add(path);
            return Png();
        });

        Assert.Empty(requested);
        Assert.Equal("Ningún material la usa.", model.Images[0].Problem);
        Assert.DoesNotContain("imagen", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingImageFile_KeepsTheTexture_WithAWarning()
    {
        // Como una textura de archivo que falta: el objeto se verá con el tablero de aviso, y se dice al importar.
        var images = new JsonArray(new JsonObject { ["uri"] = "no-existe.png" });
        ModelData model = Read(
            Quad(ColorTexture(0), new JsonArray(new JsonObject { ["source"] = 0 }), images).ToGltf(),
            _ => throw new ModelFileException("El archivo no existe."));

        Assert.Equal(0, model.Materials[0].Texture);
        Assert.Equal("El archivo no existe.", model.Images[0].Problem);
        Assert.Contains("1 imagen(es) no se pudieron leer", Warnings(model), StringComparison.Ordinal);
        Assert.Contains("El archivo no existe.", Warnings(model), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://ejemplo.com/imagen.png")]
    [InlineData("C:/imagenes/imagen.png")]
    public void AnImageOutsideTheModelFolder_IsNeverRead(string uri)
    {
        var requested = new List<string>();
        ModelData model = Read(
            Quad(ColorTexture(0), new JsonArray(new JsonObject { ["source"] = 0 }), new JsonArray(new JsonObject { ["uri"] = uri })).ToGltf(),
            path =>
            {
                requested.Add(path);
                return Png();
            });

        Assert.Empty(requested);
        Assert.Contains("solo se leen archivos con ruta relativa", model.Images[0].Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "WebP")]
    [InlineData(new byte[] { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB }, "KTX2")]
    [InlineData(new byte[] { 0x44, 0x44, 0x53, 0x20, 0, 0, 0, 0 }, "DDS")]
    public void AnImageInAFormatThatIsNotRead_LeavesThePartWithoutImage(byte[] bytes, string format)
    {
        GltfBuilder builder = GltfBuilder.Quad();
        JsonObject image = Embedded(builder, bytes, "image/x");
        builder = WithAppearance(builder, ColorTexture(0), new JsonArray(new JsonObject { ["source"] = 0 }), new JsonArray(image));

        ModelData model = Read(builder.ToGlb());

        Assert.Null(model.Materials[0].Texture);
        Assert.Contains($"en un formato que no se lee ({format})", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void ATextureWhoseImageIsInAnExtension_UsesIt()
    {
        // EXT_texture_webp y compañía ponen la imagen en una extensión; si no hay otra, es esa.
        GltfBuilder builder = GltfBuilder.Quad();
        JsonObject image = Embedded(builder, Png());
        var texture = new JsonObject { ["extensions"] = new JsonObject { ["EXT_texture_webp"] = new JsonObject { ["source"] = 0 } } };
        builder = WithAppearance(builder, ColorTexture(0), new JsonArray(texture), new JsonArray(image));

        Assert.Equal(0, Read(builder.ToGlb()).Textures[0].Image);
    }

    [Fact]
    public void ATextureWithOtherCoordinates_IsDropped_WithAWarning()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        JsonObject image = Embedded(builder, Png());
        builder = WithAppearance(builder, ColorTexture(0, texCoord: 1), new JsonArray(new JsonObject { ["source"] = 0 }), new JsonArray(image));

        ModelData model = Read(builder.ToGlb());

        Assert.Null(model.Materials[0].Texture);
        Assert.Contains("1 textura(s) usan otro juego de coordenadas", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void ATextureTransform_IsIgnoredWithAWarning()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        JsonObject image = Embedded(builder, Png());
        JsonObject material = ColorTexture(0);
        ((JsonObject)((JsonObject)material["pbrMetallicRoughness"]!)["baseColorTexture"]!)["extensions"] =
            new JsonObject { ["KHR_texture_transform"] = new JsonObject { ["scale"] = new JsonArray(2, 2) } };
        builder = WithAppearance(builder, material, new JsonArray(new JsonObject { ["source"] = 0 }), new JsonArray(image));

        ModelData model = Read(builder.ToGlb());

        Assert.Equal(0, model.Materials[0].Texture);
        Assert.Contains("KHR_texture_transform", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void WhatTheEngineDoesNotUseYet_IsListedInTheWarnings()
    {
        var textures = new JsonArray(new JsonObject());
        var maps = new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["metallicRoughnessTexture"] = new JsonObject { ["index"] = 0 } },
            ["normalTexture"] = new JsonObject { ["index"] = 0 },
            ["occlusionTexture"] = new JsonObject { ["index"] = 0 },
            ["alphaMode"] = "BLEND",
            ["extensions"] = new JsonObject { ["KHR_materials_unlit"] = new JsonObject() },
        };

        ModelData model = Read(Quad(maps, textures).ToGlb());
        string warnings = Warnings(model);

        Assert.Contains("Se ignoran los mapas de normales (1), metal y rugosidad (1), oclusión (1)", warnings, StringComparison.Ordinal);
        Assert.Contains("1 material(es) son semitransparentes: de momento se dibujan opacos", warnings, StringComparison.Ordinal);
        Assert.Contains("1 material(es) piden no recibir luz (KHR_materials_unlit)", warnings, StringComparison.Ordinal);
        Assert.Null(model.Materials[0].AlphaCutoff);
    }

    [Fact]
    public void SpecularGlossiness_IsRead_AndItsRequirementIsNoLongerWarned()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        JsonObject image = Embedded(builder, Png());
        // Con las dos formas a la vez (como exportan algunos programas), manda la de especular y brillo.
        var material = new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject
            {
                ["baseColorFactor"] = new JsonArray(1, 1, 1, 1),
                ["roughnessFactor"] = 0.9,
                ["baseColorTexture"] = new JsonObject { ["index"] = 1 },
            },
            ["extensions"] = new JsonObject
            {
                ["KHR_materials_pbrSpecularGlossiness"] = new JsonObject
                {
                    ["diffuseFactor"] = new JsonArray(0.5, 0.25, 1, 1),
                    ["glossinessFactor"] = 0.8,
                    ["diffuseTexture"] = new JsonObject { ["index"] = 0 },
                },
            },
        };
        builder = WithAppearance(
            builder, material, new JsonArray(new JsonObject { ["source"] = 0 }, new JsonObject { ["source"] = 0 }), new JsonArray(image));
        builder.Root["extensionsRequired"] = new JsonArray("KHR_materials_pbrSpecularGlossiness");
        builder.Root["extensionsUsed"] = new JsonArray("KHR_materials_pbrSpecularGlossiness");

        ModelData model = Read(builder.ToGlb());

        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), model.Materials[0].Color);
        Assert.Equal(0.8f, model.Materials[0].Glossiness);
        Assert.Equal(0, model.Materials[0].Texture);
        Assert.DoesNotContain("KHR_materials_pbrSpecularGlossiness", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void SpecularGlossiness_WithoutGlossiness_IsFullyGlossy()
    {
        // En la extensión, el brillo por defecto es 1 (no 0, como la rugosidad de PBR al revés).
        var material = new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["roughnessFactor"] = 0.9 },
            ["extensions"] = new JsonObject
            {
                ["KHR_materials_pbrSpecularGlossiness"] = new JsonObject { ["diffuseFactor"] = new JsonArray(1, 1, 1, 1) },
            },
        };

        Assert.Equal(1f, Read(Quad(material).ToGlb()).Materials[0].Glossiness);
    }

    [Fact]
    public void ARequiredAppearanceExtensionThatIsNotRead_IsWarned()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        builder.Root["extensionsRequired"] = new JsonArray("KHR_materials_transmission");
        builder.Root["extensionsUsed"] = new JsonArray("KHR_materials_transmission");

        string warnings = Warnings(Read(builder.ToGlb()));

        Assert.Contains("pide extensiones de glTF para su aspecto que no se leen: KHR_materials_transmission", warnings, StringComparison.Ordinal);
        Assert.Contains("Se importa sin ellas", warnings, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> BrokenAppearance() => new()
    {
        { "modo de alfa raro", """{ "materials": [{ "alphaMode": "RARO" }] }""" },
        { "color de 3 números", """{ "materials": [{ "pbrMetallicRoughness": { "baseColorFactor": [1, 1, 1] } }] }""" },
        { "rugosidad de texto", """{ "materials": [{ "pbrMetallicRoughness": { "roughnessFactor": "mucha" } }] }""" },
        { "textura que no existe", """{ "materials": [{ "pbrMetallicRoughness": { "baseColorTexture": { "index": 7 } } }] }""" },
        { "doble cara de texto", """{ "materials": [{ "doubleSided": "sí" }] }""" },
        { "material que no es un objeto", """{ "materials": [3] }""" },
        { "repetición desconocida", """{ "materials": [{}], "samplers": [{ "wrapS": 1234 }], "textures": [{ "sampler": 0 }] }""" },
        { "imagen que no existe", """{ "materials": [{}], "textures": [{ "source": 5 }] }""" },
    };

    [Theory]
    [MemberData(nameof(BrokenAppearance))]
    public void InvalidAppearanceData_DoesNotStopTheImport(string name, string extra)
    {
        // El aspecto no decide la forma (D-091): se ignora lo que no se entiende, con un aviso, y la parte se importa.
        GltfBuilder builder = GltfBuilder.Quad();
        foreach ((string key, JsonNode? value) in JsonNode.Parse(extra)!.AsObject().ToList())
        {
            builder.Root[key] = value?.DeepClone();
        }

        FirstPrimitive(builder)["material"] = 0;

        ModelData model = Read(builder.ToGlb());

        Assert.True(model.Meshes[0].Primitives[0] is not null, name);
        Assert.Contains("dato(s) del aspecto del modelo no son válidos", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void APartWhoseMaterialDoesNotExist_IsImportedWithoutIt()
    {
        GltfBuilder builder = GltfBuilder.Quad();
        FirstPrimitive(builder)["material"] = 3;

        ModelData model = Read(builder.ToGlb());

        Assert.Null(model.Meshes[0].MaterialOf(0));
        Assert.Contains("su material es el número 3, y no existe", Warnings(model), StringComparison.Ordinal);
    }

    [Fact]
    public void ModelLibrary_DecodesATextureImage_WithTheModelSampling()
    {
        const string Path = @"C:\modelos\cartel.glb";
        ModelData model = TwoTextures();
        var library = new ModelLibrary(path => path == Path ? ModelLoadResult.Loaded(model) : ModelLoadResult.Failed("no"));

        ModelTextureLoadResult png = library.LoadTexture(new ModelTextureReference(Path, 0));
        ModelTextureLoadResult jpeg = library.LoadTexture(new ModelTextureReference(Path, 1));

        Assert.Equal(new Rgba32(10, 20, 30), png.Image!.GetPixel(0, 0));
        Assert.True(png.Sampling.Pixelated);
        Assert.Equal(new Rgba32(90, 90, 90), jpeg.Image!.GetPixel(3, 3));
    }

    [Fact]
    public void ModelLibrary_ExplainsATextureItCannotGive()
    {
        const string Path = @"C:\modelos\cartel.glb";
        var library = new ModelLibrary(path => path == Path ? ModelLoadResult.Loaded(TwoTextures()) : ModelLoadResult.Failed("El modelo no existe."));

        Assert.Equal("El modelo no existe.", library.LoadTexture(new ModelTextureReference(@"C:\otro.glb", 0)).Problem);
        Assert.Contains("ya no tiene esa textura", library.LoadTexture(new ModelTextureReference(Path, 9)).Problem, StringComparison.Ordinal);
        Assert.Contains("ya no tiene esa textura", library.LoadTexture(new ModelTextureReference(Path, 5)).Problem, StringComparison.Ordinal);
        Assert.Contains("no dice qué imagen usa", library.LoadTexture(new ModelTextureReference(Path, 2)).Problem, StringComparison.Ordinal);
        Assert.Contains("El archivo falta.", library.LoadTexture(new ModelTextureReference(Path, 3)).Problem, StringComparison.Ordinal);
        Assert.Contains("no es una imagen PNG ni JPEG", library.LoadTexture(new ModelTextureReference(Path, 4)).Problem, StringComparison.Ordinal);
    }

    // Un modelo de una malla con texturas: PNG (pixelada), JPEG, sin imagen, con la imagen que falta y con bytes que no son una imagen.
    private static ModelData TwoTextures()
    {
        var mesh = new ModelMesh("Malla", [GVX.Engine.Geometry.Primitives.CreatePlane()]);
        return new ModelData(
            [mesh],
            [new ModelNode("Nodo", Vector3.Zero, Quaternion.Identity, Vector3.One, 0, [])],
            [0],
            [],
            [],
            [
                new ModelTexture(0, new TextureSampling(TextureWrap.Repeat, TextureWrap.Repeat, Pixelated: true)),
                new ModelTexture(1, TextureSampling.Default),
                new ModelTexture(null, TextureSampling.Default),
                new ModelTexture(2, TextureSampling.Default),
                new ModelTexture(3, TextureSampling.Default),
            ],
            [
                new ModelImage("png", Png()),
                new ModelImage("jpeg", JpegBuilder.TinyGray(90)),
                new ModelImage("falta", ReadOnlyMemory<byte>.Empty, "El archivo falta."),
                new ModelImage("rara", new byte[] { 1, 2, 3, 4 }),
            ]);
    }

    // Añade a un constructor ya hecho (con sus imágenes en el búfer) el material 0 y lo demás del aspecto.
    private static GltfBuilder WithAppearance(GltfBuilder builder, JsonObject material, JsonArray textures, JsonArray images, JsonArray? samplers = null)
    {
        FirstPrimitive(builder)["material"] = 0;
        builder.Root["materials"] = new JsonArray(material);
        builder.Root["textures"] = textures;
        builder.Root["images"] = images;
        if (samplers is not null)
        {
            builder.Root["samplers"] = samplers;
        }

        return builder;
    }
}
