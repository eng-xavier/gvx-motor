using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

// Lo que la Fase 10B añade al material: textura de un modelo, emisión, doble cara y recorte.
public class MaterialAppearanceTests
{
    private const string ModelPath = @"C:\modelos\Cartel.glb";
    private const string FilePath = @"C:\texturas\piedra.png";

    private static readonly ModelTextureReference FirstTexture = new(ModelPath, 0);

    [Fact]
    public void ANewMaterial_IsOpaque_OneSided_WithoutEmission_AndWithoutTexture()
    {
        var material = new Material();

        Assert.Equal(Vector3.Zero, material.Emission);
        Assert.Null(material.EmissionTexture);
        Assert.False(material.DoubleSided);
        Assert.Null(material.AlphaCutoff);
        Assert.Null(material.ModelTexture);
        Assert.False(material.HasTexture);
    }

    [Fact]
    public void AMaterial_HasOnlyOneTexture()
    {
        var withFile = new Material { TexturePath = FilePath };
        var withModel = new Material { ModelTexture = FirstTexture };

        Assert.Throws<ArgumentException>(() => withFile.ModelTexture = FirstTexture);
        Assert.Throws<ArgumentException>(() => withModel.TexturePath = FilePath);
        Assert.True(withFile.HasTexture);
        Assert.True(withModel.HasTexture);
        Assert.Equal(FilePath, withFile.TexturePath);
        Assert.Equal(FirstTexture, withModel.ModelTexture);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    public void AnEmissionOrACutoffOutOfRange_IsRejected(float value)
    {
        var material = new Material();

        Assert.Throws<ArgumentOutOfRangeException>(() => material.Emission = new Vector3(0f, value, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => material.AlphaCutoff = value);
        Assert.Equal(Vector3.Zero, material.Emission);
        Assert.Null(material.AlphaCutoff);
    }

    [Fact]
    public void CaptureAndRestore_KeepEverything()
    {
        var state = new MaterialState(
            new Vector3(0.5f), 0.4f, null, FirstTexture, new Vector3(0.1f, 0.2f, 0.3f), new ModelTextureReference(ModelPath, 1), true, 0.6f);
        var material = new Material();

        material.Restore(state);

        Assert.Equal(state, material.Capture());
    }

    [Fact]
    public void Restore_CanChangeAFileTextureForAModelTexture()
    {
        var material = new Material { TexturePath = FilePath };

        material.Restore(new MaterialState(Vector3.One, 0f, ModelTexture: FirstTexture));

        Assert.Null(material.TexturePath);
        Assert.Equal(FirstTexture, material.ModelTexture);
    }

    [Fact]
    public void Restore_WithTwoTexturesOrABadValue_LeavesTheMaterialAsItWas()
    {
        var material = new Material { ModelTexture = FirstTexture, DoubleSided = true };
        MaterialState before = material.Capture();

        Assert.Throws<ArgumentException>(() => material.Restore(new MaterialState(Vector3.One, 0f, FilePath, FirstTexture)));
        Assert.Throws<ArgumentOutOfRangeException>(() => material.Restore(new MaterialState(Vector3.One, 0f, AlphaCutoff: 2f)));

        Assert.Equal(before, material.Capture());
    }

    [Fact]
    public void AModelTextureReference_IsTheSameWhateverTheCase()
    {
        var upper = new ModelTextureReference(@"C:\MODELOS\cartel.GLB", 2);
        var lower = new ModelTextureReference(@"c:\modelos\Cartel.glb", 2);

        Assert.Equal(upper, lower);
        Assert.Equal(upper.GetHashCode(), lower.GetHashCode());
        Assert.NotEqual(upper, new ModelTextureReference(@"C:\modelos\Cartel.glb", 3));
    }

    [Fact]
    public void AModelTextureReference_NeedsACompletePath_AndAnIndexFromZero()
    {
        Assert.Throws<ArgumentException>(() => new ModelTextureReference("Cartel.glb", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelTextureReference(ModelPath, -1));
    }

    [Fact]
    public void TheEmission_IsAddedToTheLitColor_AndLimitedToWhite()
    {
        var material = new Material { Glossiness = 0f };
        Vector3 dark = Lighting.Shade(new Vector3(0.5f), Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), material, new Vector3(0.2f), []);
        Vector3 glowing = Lighting.Shade(
            new Vector3(0.5f), Vector3.UnitY, Vector3.Zero, new Vector3(0f, 5f, 0f), material, new Vector3(0.2f), [], new Vector3(0.3f, 0f, 1f));

        Assert.Equal(new Vector3(0.1f), dark);
        Assert.Equal(0.4f, glowing.X, 5);
        Assert.Equal(0.1f, glowing.Y, 5);
        Assert.Equal(1f, glowing.Z);
    }

    [Fact]
    public void HalfSize_AveragesEachSquareOfFour_Rounding()
    {
        // 2 × 2 → 1 × 1: la media de 0, 10, 20 y 31 es 15,25 → 15; la de 1, 2, 2, 2 es 1,75 → 2.
        var image = new ImageData(2, 2, [0, 1, 0, 255, 10, 2, 0, 255, 20, 2, 0, 255, 31, 2, 0, 255]);

        ImageData half = image.HalfSize();

        Assert.Equal((1, 1), (half.Width, half.Height));
        Assert.Equal(new Rgba32(15, 2, 0, 255), half.GetPixel(0, 0));
    }

    [Fact]
    public void HalfSize_OfAnOddSide_UsesWhatThereIsAtTheEdge()
    {
        // 3 × 1 → 2 × 1: el primero es la media de los dos primeros; el segundo, el último tal cual.
        var image = new ImageData(3, 1, [100, 0, 0, 255, 200, 0, 0, 255, 50, 0, 0, 255]);

        ImageData half = image.HalfSize();

        Assert.Equal((2, 1), (half.Width, half.Height));
        Assert.Equal(new Rgba32(150, 0, 0, 255), half.GetPixel(0, 0));
        Assert.Equal(new Rgba32(50, 0, 0, 255), half.GetPixel(1, 0));
        ImageData one = new ImageData(1, 1, [1, 2, 3, 4]).HalfSize();
        Assert.Equal((1, 1), (one.Width, one.Height));
        Assert.Equal(new Rgba32(1, 2, 3, 4), one.GetPixel(0, 0));
    }
}

// Las imágenes grandes se reducen antes de subirlas a la GPU (D-101).
public class TextureSizeTests
{
    [Fact]
    public void TheLargestTextureSide_Is2048()
    {
        Assert.Equal(2048, GVX.Rendering.TextureCache.MaxTextureSize);
    }

    [Fact]
    public void AnImageThatFits_IsTheSameImage()
    {
        var image = new ImageData(4, 2, new byte[4 * 2 * 4]);

        Assert.Same(image, image.FitWithin(4));
    }

    [Theory]
    [InlineData(4096, 4096, 2048, 2048, 2048)]
    [InlineData(4096, 1024, 2048, 2048, 512)]
    [InlineData(4096, 3, 1024, 1024, 1)]
    [InlineData(9, 9, 4, 3, 3)]
    [InlineData(2049, 1, 2048, 1025, 1)]
    public void ABiggerImage_IsHalvedUntilItFits(int width, int height, int maxSize, int expectedWidth, int expectedHeight)
    {
        ImageData fitted = new ImageData(width, height, new byte[width * height * 4]).FitWithin(maxSize);

        Assert.Equal((expectedWidth, expectedHeight), (fitted.Width, fitted.Height));
    }

    [Fact]
    public void FitWithin_NeedsAtLeastOnePixel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageData(1, 1, [0, 0, 0, 0]).FitWithin(0));
    }
}

// La cara de atrás de un objeto de doble cara también se puede elegir con un clic, como se ve.
public class DoubleSidedPickingTests
{
    [Fact]
    public void TheBackOfADoubleSidedPlane_IsPicked()
    {
        var scene = new GameScene();
        GameObject plane = scene.CreateObject("Hoja");
        var renderer = plane.AddComponent(new MeshRenderer(Primitives.CreatePlane()));
        var fromBelow = new Ray(new Vector3(0f, -5f, 0f), Vector3.UnitY);

        Assert.Null(ScenePicker.Pick(scene, fromBelow));

        renderer.Material.DoubleSided = true;

        Assert.Same(plane, ScenePicker.Pick(scene, fromBelow));
        Assert.Same(plane, ScenePicker.Pick(scene, new Ray(new Vector3(0f, 5f, 0f), -Vector3.UnitY)));
    }

    [Fact]
    public void AMirroredDoubleSidedPlane_IsPickedFromBothSides()
    {
        var scene = new GameScene();
        GameObject plane = scene.CreateObject("Hoja");
        plane.AddComponent(new MeshRenderer(Primitives.CreatePlane())).Material.DoubleSided = true;
        plane.Transform.Scale = new Vector3(-1f, 1f, 1f);

        Assert.Same(plane, ScenePicker.Pick(scene, new Ray(new Vector3(0.1f, 5f, 0.1f), -Vector3.UnitY)));
        Assert.Same(plane, ScenePicker.Pick(scene, new Ray(new Vector3(0.1f, -5f, 0.1f), Vector3.UnitY)));
    }
}

// Los materiales de un modelo, al importarlo y al cambiarlos en el editor.
public class ModelMaterialImportTests
{
    private const string ModelPath = @"C:\modelos\Cartel.glb";

    // Una malla de dos partes: la primera con el material 1 (con textura y emisión), la segunda sin material.
    private static ModelData Model() => new(
        [new ModelMesh("Cartel", [Primitives.CreatePlane(), Primitives.CreateCube()], [1, null])],
        [new ModelNode("Cartel", Vector3.Zero, Quaternion.Identity, Vector3.One, 0, [])],
        [0],
        [],
        [
            new ModelMaterial("Sin uso", Vector3.One, 0f, null, Vector3.Zero, null, false, null),
            new ModelMaterial("Letrero", new Vector3(0.8f, 0.5f, 0.2f), 0.4f, 1, new Vector3(0.1f, 0.1f, 0f), 0, true, 0.5f),
        ],
        [new ModelTexture(0, TextureSampling.Default), new ModelTexture(0, TextureSampling.Default)],
        [new ModelImage("imagen", new byte[] { 1 })]);

    [Fact]
    public void ImportingAModel_GivesEachPartItsMaterial()
    {
        var editor = new SceneEditor();

        GameObject root = editor.ImportModel(Model(), ModelPath, Vector3.Zero);

        Material sign = root.Children[0].Children[0].GetComponent<MeshRenderer>()!.Material;
        Assert.Equal(new Vector3(0.8f, 0.5f, 0.2f), sign.Color);
        Assert.Equal(0.4f, sign.Glossiness);
        Assert.Equal(new ModelTextureReference(ModelPath, 1), sign.ModelTexture);
        Assert.Null(sign.TexturePath);
        Assert.Equal(new Vector3(0.1f, 0.1f, 0f), sign.Emission);
        Assert.Equal(new ModelTextureReference(ModelPath, 0), sign.EmissionTexture);
        Assert.True(sign.DoubleSided);
        Assert.Equal(0.5f, sign.AlphaCutoff);

        // Sin material, el de siempre.
        Assert.Equal(new Material().Capture(), root.Children[0].Children[1].GetComponent<MeshRenderer>()!.Material.Capture());
    }

    [Fact]
    public void MaterialFromModel_WithoutMaterial_IsTheDefault()
    {
        Assert.Equal(new Material().Capture(), SceneEditor.MaterialFromModel(Model(), null, ModelPath));
        Assert.Equal("Letrero", Model().Materials[1].Name);
        Assert.Null(SceneEditor.MaterialFromModel(Model(), 0, ModelPath).ModelTexture);
    }

    [Fact]
    public void AFileTexture_ReplacesTheModelTexture_AndUndoBringsItBack()
    {
        var editor = new SceneEditor();
        GameObject sign = editor.ImportModel(Model(), ModelPath, Vector3.Zero).Children[0].Children[0];
        Material material = sign.GetComponent<MeshRenderer>()!.Material;

        editor.SetTexture(sign, @"C:\texturas\piedra.png");

        Assert.Null(material.ModelTexture);
        Assert.Equal(@"C:\texturas\piedra.png", material.TexturePath);

        editor.History.Undo();

        Assert.Equal(new ModelTextureReference(ModelPath, 1), material.ModelTexture);
        Assert.Null(material.TexturePath);
    }

    [Fact]
    public void ABadFileTexture_LeavesTheModelTextureInPlace()
    {
        var editor = new SceneEditor();
        GameObject sign = editor.ImportModel(Model(), ModelPath, Vector3.Zero).Children[0].Children[0];
        editor.History.Clear();

        Assert.Throws<ArgumentException>(() => editor.SetTexture(sign, "piedra.png"));

        Assert.Equal(new ModelTextureReference(ModelPath, 1), sign.GetComponent<MeshRenderer>()!.Material.ModelTexture);
        Assert.False(editor.History.CanUndo);
    }

    [Fact]
    public void SetMaterial_ChangesEverythingAtOnce_AndCanBeUndone()
    {
        var editor = new SceneEditor();
        GameObject sign = editor.ImportModel(Model(), ModelPath, Vector3.Zero).Children[0].Children[0];
        Material material = sign.GetComponent<MeshRenderer>()!.Material;
        MaterialState before = material.Capture();
        editor.History.Clear();

        editor.SetMaterial(sign, before with { DoubleSided = false, AlphaCutoff = null, Emission = Vector3.Zero, EmissionTexture = null });

        Assert.False(material.DoubleSided);
        Assert.Null(material.AlphaCutoff);
        Assert.Equal("cambiar el material", editor.History.UndoDescription);

        editor.History.Undo();
        Assert.Equal(before, material.Capture());

        editor.History.Redo();
        Assert.Null(material.EmissionTexture);
    }

    [Fact]
    public void SetMaterial_WithTheSameValuesOrBadValues_RecordsNothing()
    {
        var editor = new SceneEditor();
        GameObject sign = editor.ImportModel(Model(), ModelPath, Vector3.Zero).Children[0].Children[0];
        Material material = sign.GetComponent<MeshRenderer>()!.Material;
        MaterialState before = material.Capture();
        editor.History.Clear();

        editor.SetMaterial(sign, before);
        Assert.Throws<ArgumentOutOfRangeException>(() => editor.SetMaterial(sign, before with { AlphaCutoff = -1f }));

        Assert.False(editor.History.CanUndo);
        Assert.Equal(before, material.Capture());
        Assert.Throws<ArgumentException>(() => editor.SetMaterial(editor.Scene.CreateObject("Vacío"), before));
    }

    [Fact]
    public void ModelData_RejectsAppearanceIndicesThatDoNotExist()
    {
        ModelNode node = new("Nodo", Vector3.Zero, Quaternion.Identity, Vector3.One, 0, []);
        ModelMaterial withTexture = new("M", Vector3.One, 0f, 3, Vector3.Zero, null, false, null);
        ModelMaterial withEmission = new("M", Vector3.One, 0f, null, Vector3.Zero, 3, false, null);

        Assert.Contains("usa la imagen 2", Assert.Throws<ArgumentException>(() =>
            new ModelData([], [], [], [], [], [new ModelTexture(2, TextureSampling.Default)], [])).Message, StringComparison.Ordinal);

        // Justo una más que las que hay.
        Assert.Contains("usa la imagen 1", Assert.Throws<ArgumentException>(() =>
            new ModelData([], [], [], [], [], [new ModelTexture(1, TextureSampling.Default)], [new ModelImage("i", new byte[] { 1 })])).Message, StringComparison.Ordinal);
        Assert.Contains("usa la textura 1", Assert.Throws<ArgumentException>(() =>
            new ModelData([], [], [], [], [withTexture with { Texture = 1 }], [new ModelTexture(null, TextureSampling.Default)], [])).Message, StringComparison.Ordinal);
        Assert.Contains("usa la textura 3", Assert.Throws<ArgumentException>(() =>
            new ModelData([], [], [], [], [withTexture])).Message, StringComparison.Ordinal);
        Assert.Contains("usa la textura 3", Assert.Throws<ArgumentException>(() =>
            new ModelData([], [], [], [], [withEmission])).Message, StringComparison.Ordinal);
        Assert.Contains("usa un material que no existe", Assert.Throws<ArgumentException>(() =>
            new ModelData([new ModelMesh("Malla", [Primitives.CreatePlane()], [0])], [node], [0], [])).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APartBeyondTheMaterialList_HasNoMaterial()
    {
        var mesh = new ModelMesh("Malla", [Primitives.CreatePlane(), Primitives.CreatePlane()], [0]);

        Assert.Equal(0, mesh.MaterialOf(0));
        Assert.Null(mesh.MaterialOf(1));
    }
}
