using System.Numerics;
using GVX.Assets.Images;
using GVX.Assets.Scenes;
using GVX.Engine.Imaging;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

/// <summary>
/// Escenas con texturas y su lectura, con archivos de verdad en una carpeta temporal propia que se borra al terminar.
/// </summary>
public sealed class TextureFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GVX.Tests", Guid.NewGuid().ToString("N"));

    public TextureFileTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    private string PathOf(params string[] parts) => Path.Combine([_folder, .. parts]);

    private static ImageData TwoByTwo() => new(2, 2, [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 128]);

    private static string? TextureOf(SceneLoadResult result) =>
        result.Scene.Objects.Single(o => o.GetComponent<MeshRenderer>() is not null).GetComponent<MeshRenderer>()!.Material.TexturePath;

    private static GameScene SceneWithTexture(string texturePath)
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        editor.SetTexture(cube, texturePath);
        return editor.Scene;
    }

    [Fact]
    public void TryLoad_GivesTheImage()
    {
        string path = PathOf("ladrillo.png");
        ImageFile.Save(TwoByTwo(), path);

        ImageLoadResult result = ImageFile.TryLoad(path);

        Assert.Null(result.Problem);
        Assert.NotNull(result.Image);
        Assert.Equal(TwoByTwo().Pixels.ToArray(), result.Image.Pixels.ToArray());
    }

    [Fact]
    public void TryLoad_ExplainsAMissingFile_WithoutThrowing()
    {
        string path = PathOf("no-existe.png");

        ImageLoadResult result = ImageFile.TryLoad(path);

        Assert.Null(result.Image);
        Assert.Contains("el archivo no existe", result.Problem, StringComparison.Ordinal);
        Assert.Contains(path, result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TryLoad_ExplainsADamagedFile_WithoutThrowing()
    {
        string path = PathOf("dañado.png");
        File.WriteAllBytes(path, [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3]);

        ImageLoadResult result = ImageFile.TryLoad(path);

        Assert.Null(result.Image);
        Assert.Contains(path, result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TryLoad_ExplainsAFileThatIsNotAnImageItReads()
    {
        string path = PathOf("foto.png");
        File.WriteAllBytes(path, [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0, 1, 0]);

        ImageLoadResult result = ImageFile.TryLoad(path);

        Assert.Null(result.Image);
        Assert.Contains("GIF", result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TryLoad_ExplainsACutJpeg()
    {
        string path = PathOf("foto.jpg");
        File.WriteAllBytes(path, [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0]);

        ImageLoadResult result = ImageFile.TryLoad(path);

        Assert.Null(result.Image);
        Assert.Contains("incompleto", result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ASavedScene_KeepsItsTextureRelative_AndFindsItAgain()
    {
        string texture = PathOf("texturas", "ladrillo.png");
        Directory.CreateDirectory(Path.GetDirectoryName(texture)!);
        ImageFile.Save(TwoByTwo(), texture);
        string scenePath = PathOf("nivel" + SceneFile.Extension);

        SceneFile.Save(SceneWithTexture(texture), scenePath);
        SceneLoadResult loaded = SceneFile.Load(scenePath);

        Assert.Contains("\"texture\": \"texturas/ladrillo.png\"", File.ReadAllText(scenePath), StringComparison.Ordinal);
        Assert.Equal(texture, TextureOf(loaded));
        Assert.True(ImageFile.TryLoad(TextureOf(loaded)!).Image is not null);
        Assert.Empty(loaded.Warnings);
    }

    [Fact]
    public void ACopiedFolder_UsesTheCopiedTextures()
    {
        // Una carpeta con su escena y sus imágenes se puede copiar a otro sitio: la copia usa sus propias imágenes.
        string original = PathOf("original");
        string copy = PathOf("copia");
        Directory.CreateDirectory(Path.Combine(original, "texturas"));
        ImageFile.Save(TwoByTwo(), Path.Combine(original, "texturas", "ladrillo.png"));
        SceneFile.Save(SceneWithTexture(Path.Combine(original, "texturas", "ladrillo.png")), Path.Combine(original, "nivel.gvxscene"));

        Directory.CreateDirectory(Path.Combine(copy, "texturas"));
        File.Copy(Path.Combine(original, "nivel.gvxscene"), Path.Combine(copy, "nivel.gvxscene"));
        File.Copy(Path.Combine(original, "texturas", "ladrillo.png"), Path.Combine(copy, "texturas", "ladrillo.png"));

        Assert.Equal(Path.Combine(copy, "texturas", "ladrillo.png"), TextureOf(SceneFile.Load(Path.Combine(copy, "nivel.gvxscene"))));
    }

    [Fact]
    public void AMissingTexture_DoesNotStopTheSceneFromOpening()
    {
        // La escena se abre igual: quien la dibuja avisa de que falta la imagen.
        string scenePath = PathOf("nivel" + SceneFile.Extension);
        SceneFile.Save(SceneWithTexture(PathOf("borrada.png")), scenePath);

        SceneLoadResult loaded = SceneFile.Load(scenePath);

        Assert.Equal(PathOf("borrada.png"), TextureOf(loaded));
        Assert.Contains("el archivo no existe", ImageFile.TryLoad(TextureOf(loaded)!).Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Saving_DoesNotTouchTheTexture()
    {
        string texture = PathOf("ladrillo.png");
        ImageFile.Save(TwoByTwo(), texture);
        byte[] before = File.ReadAllBytes(texture);
        DateTime written = File.GetLastWriteTimeUtc(texture);

        SceneFile.Save(SceneWithTexture(texture), PathOf("nivel" + SceneFile.Extension));

        Assert.Equal(before, File.ReadAllBytes(texture));
        Assert.Equal(written, File.GetLastWriteTimeUtc(texture));
        Assert.Equal(["ladrillo.png", "nivel.gvxscene"], Directory.GetFiles(_folder).Select(Path.GetFileName).Order().ToArray());
    }
}
