using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

// Lo que el formato 5 añade al material: textura e imagen de emisión de un modelo, emisión, doble cara y recorte.
public class SceneSerializerAppearanceTests
{
    private const string SceneDirectory = @"C:\proyecto\escenas";
    private const string ModelPath = @"C:\proyecto\escenas\modelos\cartel.glb";

    // Una parte con el material 0: textura 1, emisión con la imagen 0, doble cara y recorte.
    private static ModelData Sign() => new(
        [new ModelMesh("Cartel", [Primitives.CreatePlane()], [0])],
        [new ModelNode("Cartel", Vector3.Zero, Quaternion.Identity, Vector3.One, 0, [])],
        [0],
        [],
        [new ModelMaterial("Letrero", new Vector3(1f, 0.5f, 0.25f), 0.5f, 1, new Vector3(0.25f, 0.5f, 0f), 0, true, 0.75f)],
        [new ModelTexture(0, TextureSampling.Default), new ModelTexture(0, TextureSampling.Default)],
        [new ModelImage("imagen", new byte[] { 1 })]);

    private static ModelLoader Only(ModelData model) =>
        requested => string.Equals(requested, ModelPath, StringComparison.OrdinalIgnoreCase)
            ? ModelLoadResult.Loaded(model)
            : ModelLoadResult.Failed($"No se pudo leer el modelo '{requested}': el archivo no existe.");

    private static (GameScene Scene, Material Material) SceneWithSign()
    {
        var editor = new SceneEditor();
        GameObject root = editor.ImportModel(Sign(), ModelPath, Vector3.Zero);
        return (editor.Scene, root.Children[0].GetComponent<MeshRenderer>()!.Material);
    }

    private static string SceneText(string meshJson, int version = 5) => $$"""
        { "format": "gvx-scene", "version": {{version}}, "objects": [
          { "id": 1, "name": "Pieza", "parent": null, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1],
            "components": [{ "type": "MeshRenderer", {{meshJson}} }] } ] }
        """;

    private const string ModelPart = "\"model\": \"modelos/cartel.glb\", \"modelMesh\": 0, \"modelPrimitive\": 0";

    private static Material OnlyMaterial(SceneLoadResult result) =>
        result.Scene.Objects.Select(o => o.GetComponent<MeshRenderer>()).OfType<MeshRenderer>().Single().Material;

    [Fact]
    public void TheMaterialOfAModel_IsWritten_AndReadBack()
    {
        (GameScene scene, Material material) = SceneWithSign();

        string text = SceneSerializer.Serialize(scene, SceneDirectory);
        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory, Only(Sign()));

        Assert.Contains(
            "\"modelTexture\": 1, \"emission\": [0.25, 0.5, 0], \"modelEmissionTexture\": 0, \"doubleSided\": true, \"alphaCutoff\": 0.75",
            text,
            StringComparison.Ordinal);
        Assert.Empty(result.Warnings);
        Assert.Equal(material.Capture(), OnlyMaterial(result).Capture());
    }

    [Fact]
    public void AnOrdinaryMaterial_WritesNothingNew()
    {
        // Así una escena sin nada de esto se escribe igual que en la versión 4 (salvo el número de versión).
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);

        string text = SceneSerializer.Serialize(editor.Scene);

        foreach (string property in new[] { "modelTexture", "emission", "modelEmissionTexture", "doubleSided", "alphaCutoff" })
        {
            Assert.DoesNotContain($"\"{property}\"", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ABasicShape_CanAlsoGlow_BeDoubleSided_AndBeCut()
    {
        var editor = new SceneEditor();
        GameObject plane = editor.CreatePrimitive(PrimitiveShape.Plane, Vector3.Zero);
        Material material = plane.GetComponent<MeshRenderer>()!.Material;
        material.Emission = new Vector3(0.5f, 0f, 0f);
        material.DoubleSided = true;
        material.AlphaCutoff = 0.25f;

        SceneLoadResult result = SceneSerializer.Deserialize(SceneSerializer.Serialize(editor.Scene));

        Assert.Equal(material.Capture(), OnlyMaterial(result).Capture());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public void ATextureTheModelNoLongerHas_IsDropped_WithOneWarning(int texture)
    {
        // El modelo tiene 2 texturas: la 2 ya no existe.
        string text = SceneText($"{ModelPart}, \"modelTexture\": {texture}, \"modelEmissionTexture\": {texture}");

        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory, Only(Sign()));

        Material material = OnlyMaterial(result);
        Assert.Null(material.ModelTexture);
        Assert.Null(material.EmissionTexture);
        Assert.Contains($"ya no tiene la textura {texture}", Assert.Single(result.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void WhenTheModelCannotBeRead_ItsTexturesAreKept()
    {
        // Para no perderlas al guardar otra vez: el objeto ya se ve como el cubo de aviso.
        string text = SceneText($"{ModelPart}, \"modelTexture\": 7");

        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory, _ => ModelLoadResult.Failed("El archivo no existe."));

        Assert.Equal(new ModelTextureReference(ModelPath, 7), OnlyMaterial(result).ModelTexture);
        Assert.Contains("\"modelTexture\": 7", SceneSerializer.Serialize(result.Scene, SceneDirectory), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"mesh\": \"plane\", \"modelTexture\": 0", "\"modelTexture\" solo tiene sentido con \"model\"")]
    [InlineData("\"mesh\": \"plane\", \"modelEmissionTexture\": 0", "\"modelEmissionTexture\" solo tiene sentido con \"model\"")]
    [InlineData(ModelPart + ", \"texture\": \"texturas/piedra.png\", \"modelTexture\": 0", "un material tiene una sola textura")]
    [InlineData(ModelPart + ", \"modelTexture\": -1", "no puede ser negativa")]
    [InlineData(ModelPart + ", \"modelTexture\": 0.5", "debe ser un número entero")]
    [InlineData("\"mesh\": \"plane\", \"doubleSided\": \"sí\"", "la doble cara debe ser true o false")]
    [InlineData("\"mesh\": \"plane\", \"alphaCutoff\": 2", "el recorte (2) debe estar entre 0 y 1")]
    [InlineData("\"mesh\": \"plane\", \"emission\": [2, 0, 0]", "la emisión del material debe tener cada componente entre 0 y 1")]
    [InlineData("\"mesh\": \"plane\", \"emission\": [0, 0]", "la emisión del material")]
    [InlineData("\"mesh\": \"plane\", \"doblesided\": true", "doblesided")]
    public void InvalidAppearance_IsRejected(string meshJson, string expectedFragment)
    {
        SceneFileException exception = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(SceneText(meshJson), SceneDirectory, Only(Sign())));

        Assert.Contains(expectedFragment, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ATextureFromAnotherModel_CannotBeSaved()
    {
        (GameScene scene, Material material) = SceneWithSign();
        material.ModelTexture = new ModelTextureReference(@"C:\proyecto\otro.glb", 0);

        SceneFileException exception = Assert.Throws<SceneFileException>(() => SceneSerializer.Serialize(scene, SceneDirectory));

        Assert.Contains("usa una textura de un modelo que no es el suyo", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void OlderScenes_AreStillRead_WithTheUsualMaterial(int version)
    {
        string text = version == 1
            ? SceneText("\"mesh\": \"cube\"", version)
            : SceneText("\"mesh\": \"cube\", \"color\": [1, 0, 0], \"glossiness\": 0.5", version);

        Material material = OnlyMaterial(SceneSerializer.Deserialize(text));

        Assert.Equal(Vector3.Zero, material.Emission);
        Assert.False(material.DoubleSided);
        Assert.Null(material.AlphaCutoff);
        Assert.Null(material.ModelTexture);
    }
}
