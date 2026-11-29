using System.Numerics;
using GVX.Assets.Scenes;
using GVX.Engine.Imaging;
using GVX.Engine.Scene;

namespace GVX.Tests.Assets;

// La textura de un material en el archivo de escena (formato versión 3). Solo texto: aquí no se abre ningún archivo.
public class SceneSerializerTextureTests
{
    private const string SceneDirectory = @"C:\proyecto\escenas";

    private static GameScene SceneWithTexture(string? texturePath)
    {
        var editor = new SceneEditor();
        GameObject cube = editor.CreatePrimitive(PrimitiveShape.Cube, Vector3.Zero);
        cube.GetComponent<MeshRenderer>()!.Material.TexturePath = texturePath;
        return editor.Scene;
    }

    private static string? TextureOf(SceneLoadResult result) =>
        Assert.Single(result.Scene.Objects).GetComponent<MeshRenderer>()!.Material.TexturePath;

    private static string SceneText(string textureJson) => $$"""
        { "format": "gvx-scene", "version": 3, "objects": [
          { "id": 1, "name": "Cubo", "parent": null, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1],
            "components": [{ "type": "MeshRenderer", "mesh": "cube", "texture": {{textureJson}} }] } ] }
        """;

    [Fact]
    public void AMaterialWithoutTexture_WritesNoTextureProperty()
    {
        string text = SceneSerializer.Serialize(SceneWithTexture(null), SceneDirectory);

        Assert.DoesNotContain("texture", text, StringComparison.Ordinal);
        Assert.Contains("\"version\": 6", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\proyecto\escenas\ladrillo.png", "ladrillo.png")]
    [InlineData(@"C:\proyecto\escenas\texturas\muros\ladrillo.png", "texturas/muros/ladrillo.png")]
    [InlineData(@"C:\proyecto\texturas\ladrillo.png", "../texturas/ladrillo.png")]
    [InlineData(@"C:\otra\ladrillo.png", "../../otra/ladrillo.png")]
    [InlineData(@"c:\PROYECTO\Escenas\ladrillo.png", "ladrillo.png")]
    public void ATextureOnTheSameDrive_IsWrittenRelativeToTheSceneFolder(string texturePath, string expected)
    {
        string text = SceneSerializer.Serialize(SceneWithTexture(texturePath), SceneDirectory);

        Assert.Contains($"\"texture\": \"{expected}\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ATextureOnAnotherDrive_IsWrittenWithItsFullPath()
    {
        string text = SceneSerializer.Serialize(SceneWithTexture(@"D:\texturas\ladrillo.png"), SceneDirectory);

        // En JSON cada barra invertida se escribe doble.
        Assert.Contains(@"""texture"": ""D:\\texturas\\ladrillo.png""", text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutASceneFolder_TheFullPathIsWritten()
    {
        string text = SceneSerializer.Serialize(SceneWithTexture(@"C:\texturas\ladrillo.png"));

        Assert.Contains(@"""texture"": ""C:\\texturas\\ladrillo.png""", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\proyecto\escenas\ladrillo.png")]
    [InlineData(@"C:\proyecto\texturas\ladrillo.png")]
    [InlineData(@"D:\texturas\ladrillo.png")]
    [InlineData(@"C:\proyecto\escenas\ñandú & 'cosas' {1} [2] #3 %4 ;5.png")]
    [InlineData("C:\\proyecto\\escenas\\\U0001F600.png")]
    public void TheTexture_RoundTrips(string texturePath)
    {
        string text = SceneSerializer.Serialize(SceneWithTexture(texturePath), SceneDirectory);

        Assert.Equal(texturePath, TextureOf(SceneSerializer.Deserialize(text, SceneDirectory)));
    }

    [Fact]
    public void Accents_AreWrittenAsTheyAre()
    {
        string text = SceneSerializer.Serialize(SceneWithTexture(@"C:\proyecto\escenas\ñandú.png"), SceneDirectory);

        Assert.Contains("\"texture\": \"ñandú.png\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ARelativeTexture_FollowsTheSceneWhenTheFolderMoves()
    {
        // Se guarda en una carpeta y se abre desde otra (por ejemplo, otro equipo): la textura se busca junto a la escena.
        string text = SceneSerializer.Serialize(SceneWithTexture(@"C:\proyecto\escenas\texturas\ladrillo.png"), SceneDirectory);

        string? moved = TextureOf(SceneSerializer.Deserialize(text, @"E:\copia\escenas"));

        Assert.Equal(@"E:\copia\escenas\texturas\ladrillo.png", moved);
    }

    [Theory]
    [InlineData("\"ladrillo.png\"", @"C:\proyecto\escenas\ladrillo.png")]
    [InlineData("\"texturas/ladrillo.png\"", @"C:\proyecto\escenas\texturas\ladrillo.png")]
    [InlineData(@"""texturas\\ladrillo.png""", @"C:\proyecto\escenas\texturas\ladrillo.png")]
    [InlineData("\"./texturas/../ladrillo.png\"", @"C:\proyecto\escenas\ladrillo.png")]
    [InlineData("\"../../../../ladrillo.png\"", @"C:\ladrillo.png")]
    [InlineData(@"""D:\\texturas\\ladrillo.png""", @"D:\texturas\ladrillo.png")]
    [InlineData("\"D:/texturas/ladrillo.png\"", @"D:\texturas\ladrillo.png")]
    [InlineData(@"""D:\\a\\..\\b.png""", @"D:\b.png")]
    public void Reading_GivesTheFullNormalizedPath(string textureJson, string expected)
    {
        Assert.Equal(expected, TextureOf(SceneSerializer.Deserialize(SceneText(textureJson), SceneDirectory)));
    }

    [Fact]
    public void AFullPath_CanBeReadWithoutASceneFolder()
    {
        Assert.Equal(@"D:\texturas\ladrillo.png", TextureOf(SceneSerializer.Deserialize(SceneText(@"""D:\\texturas\\ladrillo.png"""))));
    }

    [Fact]
    public void ARelativePath_NeedsASceneFolder()
    {
        SceneFileException exception = Assert.Throws<SceneFileException>(() => SceneSerializer.Deserialize(SceneText("\"ladrillo.png\"")));

        Assert.Contains("tiene una ruta relativa", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"\"", "la ruta de la textura está vacía")]
    [InlineData("\"   \"", "la ruta de la textura está vacía")]
    [InlineData("3", "la textura debe ser un texto entre comillas")]
    [InlineData("null", "la textura debe ser un texto entre comillas")]
    [InlineData("\"\\uD800.png\"", "la textura no es un texto válido")]
    [InlineData(@"""\\ladrillo.png""", "tiene una ruta a medias")]
    [InlineData("\"/ladrillo.png\"", "tiene una ruta a medias")]
    [InlineData("\"C:ladrillo.png\"", "tiene una ruta a medias")]
    [InlineData("\"a:b.png\"", "tiene una ruta a medias")]
    [InlineData(@"""\\\\servidor\\carpeta\\ladrillo.png""", "otro equipo de la red")]
    [InlineData("\"//servidor/carpeta/ladrillo.png\"", "otro equipo de la red")]
    [InlineData(@"""\\\\.\\COM1""", "otro equipo de la red")]
    [InlineData("\"texturas/CON.png\"", "reserva para un dispositivo")]
    [InlineData("\"nul\"", "reserva para un dispositivo")]
    [InlineData("\"texturas/a\\u0001.png\"", "caracteres que no pueden estar")]
    [InlineData("\"texturas/a?.png\"", "caracteres que no pueden estar")]
    [InlineData("\"texturas/a.png:oculto\"", "tiene que ser completa")]
    [InlineData("\"texturas/\"", "es una carpeta")]
    public void AnInvalidTexture_IsRejectedWithItsReason(string textureJson, string expectedFragment)
    {
        SceneFileException exception = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(SceneText(textureJson), SceneDirectory));

        Assert.Contains(expectedFragment, exception.Message, StringComparison.Ordinal);
        Assert.Contains("Objeto 1 de la lista ('Cubo'), componente 1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ATooLongTexturePath_IsRejected()
    {
        string name = new('a', TexturePaths.MaxLength);

        SceneFileException exception = Assert.Throws<SceneFileException>(
            () => SceneSerializer.Deserialize(SceneText($"\"{name}.png\""), SceneDirectory));

        Assert.Contains($"el máximo es {TexturePaths.MaxLength}", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALight_HasNoTexture()
    {
        string text = """
            { "format": "gvx-scene", "version": 3, "objects": [
              { "id": 1, "name": "Luz", "parent": null, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1],
                "components": [{ "type": "Light", "kind": "point", "texture": "a.png" }] } ] }
            """;

        SceneFileException exception = Assert.Throws<SceneFileException>(() => SceneSerializer.Deserialize(text, SceneDirectory));

        Assert.Contains("un Light no tiene la propiedad \"texture\"", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AVersion2Scene_IsReadWithoutTextures()
    {
        string text = """
            { "format": "gvx-scene", "version": 2, "objects": [
              { "id": 1, "name": "Cubo", "parent": null, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1],
                "components": [{ "type": "MeshRenderer", "mesh": "cube", "color": [1, 0.5, 0], "glossiness": 0.7 }] } ] }
            """;

        SceneLoadResult result = SceneSerializer.Deserialize(text, SceneDirectory);

        Assert.Equal(
            new MaterialState(new Vector3(1f, 0.5f, 0f), 0.7f, null),
            Assert.Single(result.Scene.Objects).GetComponent<MeshRenderer>()!.Material.Capture());
    }

    [Theory]
    [InlineData("escenas")]
    [InlineData(@"\escenas")]
    [InlineData("C:escenas")]
    public void TheSceneFolder_MustBeAFullPath(string folder)
    {
        Assert.Throws<ArgumentException>(() => SceneSerializer.Serialize(new GameScene(), folder));
        Assert.Throws<ArgumentException>(() => SceneSerializer.Deserialize(SceneText("\"a.png\""), folder));
    }
}
