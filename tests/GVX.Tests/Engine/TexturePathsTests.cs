using GVX.Engine.Imaging;

namespace GVX.Tests.Engine;

// Una ruta de textura puede venir de un archivo de escena que escribió otra persona: solo valen rutas completas de un
// disco de este equipo.
public class TexturePathsTests
{
    [Theory]
    [InlineData(@"C:\texturas\ladrillo.png")]
    [InlineData(@"D:/proyecto/texturas/madera.png")]
    [InlineData(@"c:\a\..\b.png")]
    [InlineData(@"C:\carpeta con espacios\imagen (1).png")]
    [InlineData(@"C:\texturas\ñandú_áéíóú.png")]
    [InlineData("C:\\texturas\\\U0001F600.png")]
    [InlineData(@"C:\x\console.png")]
    [InlineData(@"C:\x\COM10.png")]
    [InlineData(@"C:\x\com.png")]
    [InlineData(@"C:\x\connect\a.png")]
    [InlineData(@"C:\imagen")]
    public void AFullPathOnALocalDisk_IsValid(string path)
    {
        Assert.Null(TexturePaths.DescribeProblem(path));
        Assert.True(TexturePaths.IsValid(path));
    }

    [Fact]
    public void APathOfExactlyTheMaximumLength_IsValid()
    {
        string path = @"C:\" + new string('a', TexturePaths.MaxLength - 7) + ".png";

        Assert.Equal(TexturePaths.MaxLength, path.Length);
        Assert.True(TexturePaths.IsValid(path));
    }

    [Fact]
    public void APathLongerThanTheMaximum_IsNotValid()
    {
        string path = @"C:\" + new string('a', TexturePaths.MaxLength - 6) + ".png";

        Assert.Contains($"{TexturePaths.MaxLength + 1} caracteres", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AnEmptyPath_IsNotValid(string? path)
    {
        Assert.Contains("vacía", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
        Assert.False(TexturePaths.IsValid(path));
    }

    [Theory]
    [InlineData(@"\\servidor\carpeta\imagen.png")]
    [InlineData(@"//servidor/carpeta/imagen.png")]
    [InlineData(@"\/servidor\imagen.png")]
    [InlineData(@"\\.\COM1")]
    [InlineData(@"\\?\C:\imagen.png")]
    [InlineData(@"\\?\UNC\servidor\imagen.png")]
    public void ANetworkOrDevicePath_IsNotValid(string path)
    {
        // Solo con intentar abrir una ruta de red, Windows se conectaría a ese equipo.
        Assert.Contains("otro equipo de la red", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("C:\\a\tb.png")]
    [InlineData("C:\\a\nb.png")]
    [InlineData("C:\\a\0b.png")]
    [InlineData(@"C:\a<b.png")]
    [InlineData(@"C:\a>b.png")]
    [InlineData("C:\\a\"b.png")]
    [InlineData(@"C:\a|b.png")]
    [InlineData(@"C:\a?.png")]
    [InlineData(@"C:\*.png")]
    public void CharactersThatCannotBeInAFileName_AreNotValid(string path)
    {
        Assert.Contains("caracteres que no pueden estar", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
    }

    [Fact]
    public void HalfOfACharacter_IsNotValid()
    {
        // No se podría escribir en el archivo de la escena, que es UTF-8. (Las rutas se crean aquí y no como datos de una
        // teoría: al pasarlas así, xUnit cambia cada mitad suelta por un carácter de sustitución.)
        string[] paths = ["C:\\a\uD800.png", "C:\\a\uDC00b.png", "C:\\a\uDC00\uD800.png", "C:\\a.png\uD83D"];

        Assert.All(paths, path => Assert.Contains("mal formados", TexturePaths.DescribeProblem(path), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("imagen.png")]
    [InlineData(@"texturas\imagen.png")]
    [InlineData(@"..\imagen.png")]
    [InlineData(@"\imagen.png")]
    [InlineData("/imagen.png")]
    [InlineData("C:imagen.png")]
    [InlineData("C:")]
    [InlineData("1:\\imagen.png")]
    [InlineData(@"C:\imagen.png:oculto")]
    [InlineData(@"C:\imagen.png::$DATA")]
    [InlineData(@"C:\a\C:\b.png")]
    public void APathThatIsNotFull_OrHasMoreColons_IsNotValid(string path)
    {
        Assert.Contains("tiene que ser completa", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\CON")]
    [InlineData(@"C:\x\nul.png")]
    [InlineData(@"C:\x\COM1.txt")]
    [InlineData(@"C:\x\com9.png")]
    [InlineData(@"C:\LPT1\imagen.png")]
    [InlineData(@"C:\x\Aux .png")]
    [InlineData(@"C:\x\PRN.")]
    [InlineData(@"C:\x\con.tar.png")]
    public void AWindowsDeviceName_IsNotValid(string path)
    {
        Assert.Contains("reserva para un dispositivo", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\texturas\")]
    [InlineData("C:/texturas/")]
    [InlineData(@"C:\")]
    public void AFolder_IsNotValid(string path)
    {
        Assert.Contains("es una carpeta", TexturePaths.DescribeProblem(path), StringComparison.Ordinal);
    }
}
