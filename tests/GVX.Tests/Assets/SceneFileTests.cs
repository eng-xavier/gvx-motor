using System.Numerics;
using System.Text;
using GVX.Assets;
using GVX.Assets.Scenes;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

/// <summary>Archivos de verdad, en una carpeta temporal propia que se borra al terminar.</summary>
public sealed class SceneFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GVX.Tests", Guid.NewGuid().ToString("N"));

    public SceneFileTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_folder))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_folder, recursive: true);
    }

    private string PathOf(string name) => Path.Combine(_folder, name);

    private static GameScene SampleScene()
    {
        var editor = new SceneEditor();
        editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        GameObject sphere = editor.CreatePrimitive(PrimitiveShape.Sphere, Vector3.Zero);
        sphere.Transform.RotationDegrees = new Vector3(10f, 200f, 0f);
        return editor.Scene;
    }

    private string[] FilesInFolder() => Directory.GetFiles(_folder).Select(Path.GetFileName).ToArray()!;

    [Fact]
    public void SaveAndLoad_GiveBackTheSameScene()
    {
        GameScene scene = SampleScene();
        string path = PathOf("nivel" + SceneFile.Extension);

        SceneFile.Save(scene, path);
        SceneLoadResult result = SceneFile.Load(path);

        Assert.Equal(scene.Objects.Select(o => o.Name), result.Scene.Objects.Select(o => o.Name));
        Assert.Equal(scene.Objects.Select(o => o.Transform.Capture()), result.Scene.Objects.Select(o => o.Transform.Capture()));
        Assert.Empty(result.Warnings);
        Assert.Equal(["nivel.gvxscene"], FilesInFolder());
    }

    [Fact]
    public void Save_WritesUtf8WithoutTheByteOrderMark()
    {
        var scene = new GameScene();
        scene.CreateObject("Vacío");
        string path = PathOf("a.gvxscene");

        SceneFile.Save(scene, path);

        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal((byte)'{', bytes[0]);
        Assert.Contains("\"Vacío\"", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void Load_AcceptsTheByteOrderMark()
    {
        string path = PathOf("con-bom.gvxscene");
        File.WriteAllText(path, SceneSerializer.Serialize(SampleScene()), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Assert.Equal(2, SceneFile.Load(path).Scene.Objects.Count);
    }

    [Fact]
    public void Save_ReplacesAnExistingFile()
    {
        string path = PathOf("a.gvxscene");
        File.WriteAllText(path, "contenido anterior");

        SceneFile.Save(SampleScene(), path);

        Assert.Equal(2, SceneFile.Load(path).Scene.Objects.Count);
        Assert.Equal(["a.gvxscene"], FilesInFolder());
    }

    [Fact]
    public void ASceneThatCannotBeSaved_DoesNotTouchTheFile()
    {
        string path = PathOf("a.gvxscene");
        File.WriteAllText(path, "contenido anterior");
        var scene = new GameScene();
        scene.CreateObject("Roto").Transform.Position = new Vector3(float.NaN, 0f, 0f);

        Assert.Throws<SceneFileException>(() => SceneFile.Save(scene, path));

        Assert.Equal("contenido anterior", File.ReadAllText(path));
        Assert.Equal(["a.gvxscene"], FilesInFolder());
    }

    [Fact]
    public void Save_OverAFileInUse_KeepsTheOldOne_AndLeavesNoTemporaryFiles()
    {
        string path = PathOf("abierto.gvxscene");
        File.WriteAllText(path, "contenido anterior");

        SceneFileException error;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            error = Assert.Throws<SceneFileException>(() => SceneFile.Save(SampleScene(), path));
        }

        // Windows lo cuenta como "acceso denegado": el mensaje debe mencionar que otro programa puede tenerlo abierto.
        Assert.Contains("No se pudo guardar en", error.Message, StringComparison.Ordinal);
        Assert.Contains("lo tiene abierto otro programa", error.Message, StringComparison.Ordinal);
        Assert.Equal("contenido anterior", File.ReadAllText(path));
        Assert.Equal(["abierto.gvxscene"], FilesInFolder());
    }

    [Fact]
    public void Save_OverAReadOnlyFile_Fails_AndKeepsIt()
    {
        string path = PathOf("solo-lectura.gvxscene");
        File.WriteAllText(path, "contenido anterior");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneFile.Save(SampleScene(), path));

        Assert.Contains("solo lectura", error.Message, StringComparison.Ordinal);
        Assert.Equal("contenido anterior", File.ReadAllText(path));
        Assert.Equal(["solo-lectura.gvxscene"], FilesInFolder());
    }

    [Fact]
    public void Save_IntoAMissingFolder_SaysSo()
    {
        SceneFileException error = Assert.Throws<SceneFileException>(
            () => SceneFile.Save(SampleScene(), Path.Combine(_folder, "no-existe", "a.gvxscene")));

        Assert.Contains("la carpeta no existe", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_AMissingFile_SaysSo()
    {
        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneFile.Load(PathOf("no-existe.gvxscene")));

        Assert.Contains("el archivo no existe", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_AFileThatIsNotUtf8_IsRejected()
    {
        string path = PathOf("binario.gvxscene");
        File.WriteAllBytes(path, [0x7B, 0xFF, 0xFE, 0x7D]);

        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneFile.Load(path));

        Assert.Contains("no es un texto UTF-8 válido", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_AHugeFile_IsRejectedWithoutReadingIt()
    {
        string path = PathOf("enorme.gvxscene");
        using (var stream = new FileStream(path, FileMode.CreateNew))
        {
            stream.SetLength(SceneFile.MaxFileBytes + 1);
        }

        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneFile.Load(path));

        Assert.Contains("una escena puede ocupar como mucho 16 MB", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ABrokenFile_ExplainsWhy()
    {
        string path = PathOf("roto.gvxscene");
        File.WriteAllText(path, "{ \"format\": \"gvx-scene\", \"version\": 9, \"objects\": [] }");

        SceneFileException error = Assert.Throws<SceneFileException>(() => SceneFile.Load(path));

        Assert.Contains("versión 9 del formato", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SafeFile_AFailureHalfway_KeepsTheOldFile()
    {
        // Lo que más importa del guardado seguro: si escribir falla a medias, lo anterior no se pierde.
        string path = PathOf("a.gvxscene");
        File.WriteAllText(path, "contenido anterior");

        Assert.Throws<IOException>(() => SafeFile.Write(path, stream =>
        {
            stream.Write("{ a medias"u8);
            throw new IOException("disco lleno (simulado)");
        }));

        Assert.Equal("contenido anterior", File.ReadAllText(path));
        Assert.Equal(["a.gvxscene"], FilesInFolder());
    }

    [Fact]
    public void SafeFile_CreatesANewFile()
    {
        string path = PathOf("nuevo.txt");

        SafeFile.Write(path, stream => stream.Write("hola"u8));

        Assert.Equal("hola", File.ReadAllText(path));
        Assert.Equal(["nuevo.txt"], FilesInFolder());
    }
}
