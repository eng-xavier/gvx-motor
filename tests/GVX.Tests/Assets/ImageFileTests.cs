using GVX.Assets;
using GVX.Assets.Images;
using GVX.Engine.Imaging;

namespace GVX.Tests.Assets;

/// <summary>Archivos de verdad, en una carpeta temporal propia que se borra al terminar.</summary>
public sealed class ImageFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GVX.Tests", Guid.NewGuid().ToString("N"));

    public ImageFileTests()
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

    private static ImageData SampleImage()
    {
        var pixels = new byte[7 * 5 * ImageData.BytesPerPixel];
        new Random(11).NextBytes(pixels);
        return new ImageData(7, 5, pixels);
    }

    private string[] FilesInFolder() => Directory.GetFiles(_folder).Select(Path.GetFileName).ToArray()!;

    [Fact]
    public void SaveAndLoad_GiveBackTheSameImage()
    {
        ImageData image = SampleImage();
        string path = PathOf("ladrillo.png");

        ImageFile.Save(image, path);
        ImageData loaded = ImageFile.Load(path);

        Assert.Equal(7, loaded.Width);
        Assert.Equal(5, loaded.Height);
        Assert.True(image.Pixels.SequenceEqual(loaded.Pixels));
        Assert.Equal(["ladrillo.png"], FilesInFolder());
    }

    [Fact]
    public void Load_ReadsAnyVariantOfTheFormat()
    {
        var image = new PngTestImage(13, 7, PngTestImage.Palette, 4, interlaced: true, seed: 5) { FilterOfRow = row => row % 5 };
        string path = PathOf("paleta.png");
        File.WriteAllBytes(path, image.ToPng());

        ImageData loaded = ImageFile.Load(path);

        Assert.True(image.ExpectedRgba().AsSpan().SequenceEqual(loaded.Pixels));
    }

    [Fact]
    public void Load_MissingFile_SaysSo()
    {
        string path = PathOf("no-existe.png");

        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(path));

        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
        Assert.Contains("el archivo no existe", ex.Message, StringComparison.Ordinal);
        Assert.IsType<FileNotFoundException>(ex.InnerException);
    }

    [Fact]
    public void Load_MissingFolder_SaysSo()
    {
        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(PathOf(@"otra\imagen.png")));

        Assert.Contains("la carpeta no existe", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_AFolder_IsRejected()
    {
        Assert.Throws<ImageFileException>(() => ImageFile.Load(_folder));
    }

    [Fact]
    public void Load_FileThatIsNotAPngNorAJpeg_NamesTheFileAndTheReason()
    {
        // Desde la Fase 10B los JPEG se leen: el ejemplo de formato que no se lee es un GIF.
        string path = PathOf("foto.png");
        File.WriteAllBytes(path, [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0, 1, 0]);

        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(path));

        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
        Assert.Contains("es una imagen GIF", ex.Message, StringComparison.Ordinal);
        Assert.IsType<ImageFileException>(ex.InnerException);
    }

    [Fact]
    public void Load_DamagedFile_NamesTheFileAndTheReason()
    {
        string path = PathOf("rota.png");
        byte[] bytes = PngWriter.Encode(SampleImage());
        bytes[20] ^= 0x10;
        File.WriteAllBytes(path, bytes);

        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(path));

        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
        Assert.Contains("suma de comprobación", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_EmptyFile_IsRejected()
    {
        string path = PathOf("vacia.png");
        File.WriteAllBytes(path, []);

        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(path));

        Assert.Contains("está vacío", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_FileLargerThanTheLimit_IsRejectedBeforeReadingIt()
    {
        // Un archivo de 64 MB y un byte, sin escribir su contenido: solo se le da el tamaño.
        string path = PathOf("enorme.png");
        using (var stream = new FileStream(path, FileMode.CreateNew))
        {
            stream.SetLength(ImageFile.MaxFileBytes + 1);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(path));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Contains("como mucho 64 MB", ex.Message, StringComparison.Ordinal);
        Assert.True(allocated < 1024 * 1024, $"Se reservaron {allocated} bytes.");
    }

    [Fact]
    public void Load_FileOpenForWritingByAnotherProgram_IsReportedAsUnavailable()
    {
        string path = PathOf("ocupada.png");
        ImageFile.Save(SampleImage(), path);

        using var other = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Load(path));

        Assert.Contains("No se pudo leer", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_DoesNotChangeTheFile()
    {
        string path = PathOf("intacta.png");
        ImageFile.Save(SampleImage(), path);
        byte[] before = File.ReadAllBytes(path);
        DateTime written = File.GetLastWriteTimeUtc(path);

        ImageFile.Load(path);

        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(written, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void Save_ReplacesAnExistingFileAndLeavesNoTemporaryFiles()
    {
        string path = PathOf("textura.png");
        File.WriteAllText(path, "contenido anterior");

        ImageFile.Save(SampleImage(), path);

        Assert.True(PngReader.HasSignature(File.ReadAllBytes(path)));
        Assert.Equal(["textura.png"], FilesInFolder());
    }

    [Fact]
    public void Save_OverAReadOnlyFile_FailsAndKeepsIt()
    {
        string path = PathOf("protegida.png");
        File.WriteAllText(path, "contenido anterior");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Save(SampleImage(), path));

        Assert.Contains("No se pudo guardar", ex.Message, StringComparison.Ordinal);
        Assert.Equal("contenido anterior", File.ReadAllText(path));
        Assert.DoesNotContain(FilesInFolder(), name => name.EndsWith(SafeFile.TemporaryExtension, StringComparison.Ordinal));
    }

    [Fact]
    public void Save_InAMissingFolder_Fails()
    {
        ImageFileException ex = Assert.Throws<ImageFileException>(() => ImageFile.Save(SampleImage(), PathOf(@"otra\a.png")));

        Assert.Contains("la carpeta no existe", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void LoadAndSave_RejectAnEmptyPath(string path)
    {
        Assert.Throws<ArgumentException>(() => ImageFile.Load(path));
        Assert.Throws<ArgumentException>(() => ImageFile.Save(SampleImage(), path));
    }
}
