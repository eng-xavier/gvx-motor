using System.Numerics;
using GVX.Assets.Models;
using GVX.Assets.Scenes;
using GVX.Engine.Models;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

/// <summary>Modelos y escenas con archivos de verdad, en una carpeta temporal propia que se borra al terminar.</summary>
public sealed class ModelFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GVX.Tests", Guid.NewGuid().ToString("N"));

    public ModelFileTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    private string PathOf(params string[] parts) => Path.Combine([_folder, .. parts]);

    private string WriteGlb(params string[] parts)
    {
        string path = PathOf(parts);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, GltfBuilder.Quad().ToGlb());
        return path;
    }

    [Fact]
    public void AGlb_IsLoaded()
    {
        ModelData model = ModelFile.Load(WriteGlb("cuadrado.glb"));

        Assert.Equal(2, model.TriangleCount);
    }

    [Fact]
    public void AGltf_FindsItsDataFile_InASubfolder_WithSpacesInItsName()
    {
        (byte[] json, byte[] binary) = GltfBuilder.Quad().ToGltfWithFile("datos/mi%20cuadrado.bin");
        Directory.CreateDirectory(PathOf("datos"));
        File.WriteAllBytes(PathOf("cuadrado.gltf"), json);
        File.WriteAllBytes(PathOf("datos", "mi cuadrado.bin"), binary);

        Assert.Equal(2, ModelFile.Load(PathOf("cuadrado.gltf")).TriangleCount);
    }

    [Fact]
    public void AGltf_CanUseADataFileInTheFolderAbove()
    {
        (byte[] json, byte[] binary) = GltfBuilder.Quad().ToGltfWithFile("../compartido.bin");
        Directory.CreateDirectory(PathOf("modelos"));
        File.WriteAllBytes(PathOf("modelos", "cuadrado.gltf"), json);
        File.WriteAllBytes(PathOf("compartido.bin"), binary);

        Assert.Equal(2, ModelFile.Load(PathOf("modelos", "cuadrado.gltf")).TriangleCount);
    }

    [Fact]
    public void AMissingDataFile_IsExplained_WithBothFiles()
    {
        (byte[] json, _) = GltfBuilder.Quad().ToGltfWithFile("falta.bin");
        File.WriteAllBytes(PathOf("cuadrado.gltf"), json);

        ModelFileException exception = Assert.Throws<ModelFileException>(() => ModelFile.Load(PathOf("cuadrado.gltf")));

        Assert.Contains(PathOf("cuadrado.gltf"), exception.Message, StringComparison.Ordinal);
        Assert.Contains("'falta.bin': el archivo no existe", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADataFileWithAReservedName_IsNotOpened()
    {
        (byte[] json, _) = GltfBuilder.Quad().ToGltfWithFile("CON.bin");
        File.WriteAllBytes(PathOf("cuadrado.gltf"), json);

        ModelFileException exception = Assert.Throws<ModelFileException>(() => ModelFile.Load(PathOf("cuadrado.gltf")));

        Assert.Contains("reserva para un dispositivo", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TryLoad_GivesTheReason_WithoutThrowing()
    {
        ModelLoadResult missing = ModelFile.TryLoad(PathOf("no-existe.glb"));
        File.WriteAllBytes(PathOf("roto.glb"), [0x67, 0x6C, 0x54, 0x46, 2, 0, 0, 0, 1]);
        ModelLoadResult broken = ModelFile.TryLoad(PathOf("roto.glb"));

        Assert.Null(missing.Model);
        Assert.Contains("el archivo no existe", missing.Problem, StringComparison.Ordinal);
        Assert.Null(broken.Model);
        Assert.Contains(PathOf("roto.glb"), broken.Problem, StringComparison.Ordinal);
        Assert.Contains("más corto que su cabecera", broken.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ASceneWithAModel_IsSavedRelative_AndOpenedAgain()
    {
        string modelPath = WriteGlb("modelos", "cuadrado.glb");
        var editor = new SceneEditor();
        ModelData model = ModelFile.Load(modelPath);
        editor.ImportModel(model, modelPath, Vector3.Zero);
        string scenePath = PathOf("nivel.gvxscene");

        SceneFile.Save(editor.Scene, scenePath);
        SceneLoadResult loaded = SceneFile.Load(scenePath);

        Assert.Contains("\"model\": \"modelos/cuadrado.glb\"", File.ReadAllText(scenePath), StringComparison.Ordinal);
        Assert.Empty(loaded.Warnings);
        Assert.Equal(["cuadrado", "Cuadrado"], loaded.Scene.Objects.Select(o => o.Name));
        MeshRenderer renderer = loaded.Scene.Objects[1].GetComponent<MeshRenderer>()!;
        Assert.Equal(2, renderer.Mesh.TriangleCount);
        Assert.Equal(new ModelMeshReference(modelPath, 0, 0), renderer.Source);
    }

    [Fact]
    public void ASceneWhoseModelWasDeleted_StillOpens()
    {
        string modelPath = WriteGlb("cuadrado.glb");
        var editor = new SceneEditor();
        editor.ImportModel(ModelFile.Load(modelPath), modelPath, Vector3.Zero);
        SceneFile.Save(editor.Scene, PathOf("nivel.gvxscene"));
        File.Delete(modelPath);

        SceneLoadResult loaded = SceneFile.Load(PathOf("nivel.gvxscene"));

        Assert.True(ModelPlaceholder.Is(loaded.Scene.Objects[1].GetComponent<MeshRenderer>()!.Mesh));
        Assert.Contains("el archivo no existe", Assert.Single(loaded.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void OpeningAScene_ReadsEachModelOnce_AndItsObjectsShareTheMeshes()
    {
        string modelPath = WriteGlb("cuadrado.glb");
        var editor = new SceneEditor();
        ModelData model = ModelFile.Load(modelPath);
        editor.ImportModel(model, modelPath, Vector3.Zero);
        editor.ImportModel(model, modelPath, Vector3.Zero);
        SceneFile.Save(editor.Scene, PathOf("nivel.gvxscene"));
        int reads = 0;

        SceneLoadResult loaded = SceneFile.Load(PathOf("nivel.gvxscene"), new ModelLibrary(path =>
        {
            reads++;
            return ModelFile.TryLoad(path);
        }).Get);

        MeshRenderer[] renderers = [.. loaded.Scene.Objects.Select(o => o.GetComponent<MeshRenderer>()).OfType<MeshRenderer>()];
        Assert.Equal(1, reads);
        Assert.Equal(2, renderers.Length);
        Assert.Same(renderers[0].Mesh, renderers[1].Mesh);
    }

    [Fact]
    public void AFileLargerThanTheLimit_IsRejectedWithoutReadingIt()
    {
        // SetLength no escribe los bytes: el archivo ocupa su tamaño al instante, y se borra al terminar.
        string path = PathOf("enorme.glb");
        using (var stream = new FileStream(path, FileMode.CreateNew))
        {
            stream.SetLength(ModelFile.MaxFileBytes + 1);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        ModelFileException exception = Assert.Throws<ModelFileException>(() => ModelFile.Load(path));

        Assert.Contains("un modelo puede ocupar como mucho 256 MB", exception.Message, StringComparison.Ordinal);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000, "Leyó el archivo antes de rechazarlo.");
    }

    [Fact]
    public void Loading_DoesNotWriteAnything()
    {
        string modelPath = WriteGlb("cuadrado.glb");
        DateTime written = File.GetLastWriteTimeUtc(modelPath);

        ModelFile.Load(modelPath);

        Assert.Equal(written, File.GetLastWriteTimeUtc(modelPath));
        Assert.Equal(["cuadrado.glb"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }
}

public class ModelLibraryTests
{
    private static readonly ModelData Empty = new([], [new ModelNode("A", Vector3.Zero, Quaternion.Identity, Vector3.One, null, [])], [0], []);

    [Fact]
    public void EachPath_IsReadOnce_IgnoringCase()
    {
        int reads = 0;
        var library = new ModelLibrary(_ =>
        {
            reads++;
            return ModelLoadResult.Loaded(Empty);
        });

        ModelLoadResult first = library.Get(@"C:\a\robot.glb");
        ModelLoadResult second = library.Get(@"c:\A\ROBOT.GLB");

        Assert.Equal(1, reads);
        Assert.Same(first.Model, second.Model);
        Assert.Equal(1, library.Count);
    }

    [Fact]
    public void AFailure_IsAlsoRemembered()
    {
        int reads = 0;
        var library = new ModelLibrary(_ =>
        {
            reads++;
            return ModelLoadResult.Failed("No se pudo leer el modelo 'x': el archivo no existe.");
        });

        library.Get(@"C:\x.glb");
        ModelLoadResult result = library.Get(@"C:\x.glb");

        Assert.Equal(1, reads);
        Assert.Contains("no existe", result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ForgetAndClear_MakeItReadAgain()
    {
        int reads = 0;
        var library = new ModelLibrary(_ =>
        {
            reads++;
            return ModelLoadResult.Loaded(Empty);
        });

        library.Get(@"C:\a.glb");
        library.Forget(@"C:\A.GLB");
        library.Get(@"C:\a.glb");
        library.Clear();
        library.Get(@"C:\a.glb");

        Assert.Equal(3, reads);
    }

    [Fact]
    public void ALoaderThatGivesNothing_CountsAsAFailure()
    {
        var library = new ModelLibrary(_ => default);

        Assert.Contains(@"C:\a.glb", library.Get(@"C:\a.glb").Problem, StringComparison.Ordinal);
    }
}
