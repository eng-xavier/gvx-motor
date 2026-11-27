namespace GVX.Engine.Imaging;

/// <summary>Qué pasa fuera de la imagen (coordenadas de textura menores que 0 o mayores que 1).</summary>
public enum TextureWrap
{
    /// <summary>La imagen se repite, como un mosaico.</summary>
    Repeat,

    /// <summary>Se alarga el borde: fuera de la imagen vale el píxel del borde más cercano.</summary>
    ClampToEdge,

    /// <summary>La imagen se repite reflejada cada vez.</summary>
    MirroredRepeat,
}

/// <summary>
/// Cómo se lee una textura: qué pasa fuera de la imagen, a lo ancho (S) y a lo alto (T), y si al ampliarla se ven los
/// píxeles (como en el pixel art) o se suaviza. Las texturas que se eligen a mano usan <see cref="Default"/>; las de un
/// modelo, lo que diga el modelo.
/// </summary>
/// <param name="WrapS">Fuera de la imagen a lo ancho.</param>
/// <param name="WrapT">Fuera de la imagen a lo alto.</param>
/// <param name="Pixelated">Si al ampliar se ven los píxeles en lugar de suavizarse.</param>
public readonly record struct TextureSampling(TextureWrap WrapS, TextureWrap WrapT, bool Pixelated)
{
    /// <summary>Se repite en las dos direcciones y se suaviza.</summary>
    public static TextureSampling Default => new(TextureWrap.Repeat, TextureWrap.Repeat, Pixelated: false);
}
