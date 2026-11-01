using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// El lugar de la ventana donde se muestra la escena. Traduce entre las unidades de ventana (las del ratón y de la
/// interfaz, con el origen arriba a la izquierda) y los píxeles de la imagen de la escena (con el origen abajo a
/// la izquierda, como en OpenGL).
/// </summary>
public readonly record struct SceneViewport
{
    /// <param name="windowPosition">Esquina superior izquierda, en unidades de ventana.</param>
    /// <param name="availableSize">Espacio disponible, en unidades de ventana.</param>
    /// <param name="framebufferScale">Píxeles de imagen por cada unidad de ventana.</param>
    public SceneViewport(Vector2 windowPosition, Vector2 availableSize, Vector2 framebufferScale)
    {
        WindowPosition = windowPosition;
        Scale = framebufferScale;

        // Se redondea hacia abajo: la imagen nunca se sale del espacio disponible.
        PixelWidth = Math.Max((int)(availableSize.X * framebufferScale.X), 0);
        PixelHeight = Math.Max((int)(availableSize.Y * framebufferScale.Y), 0);
    }

    /// <summary>Esquina superior izquierda, en unidades de ventana.</summary>
    public Vector2 WindowPosition { get; }

    /// <summary>Píxeles de imagen por cada unidad de ventana.</summary>
    public Vector2 Scale { get; }

    public int PixelWidth { get; }

    public int PixelHeight { get; }

    /// <summary>Indica si no hay espacio para dibujar: el panel está oculto o no tiene tamaño.</summary>
    public bool IsEmpty => PixelWidth <= 0 || PixelHeight <= 0;

    /// <summary>Tamaño en unidades de ventana, ajustado para que cada píxel de imagen ocupe un píxel en pantalla.</summary>
    public Vector2 WindowSize => IsEmpty ? Vector2.Zero : new Vector2(PixelWidth / Scale.X, PixelHeight / Scale.Y);

    /// <summary>Lugar de la ventana donde se ve un píxel de la imagen de la escena.</summary>
    public Vector2 PixelToWindow(int x, int y) =>
        WindowPosition + new Vector2(x / Scale.X, (PixelHeight - 1 - y) / Scale.Y);

    /// <summary>
    /// Lugar de la ventana donde se ve un punto cualquiera de la imagen, no necesariamente el centro de un píxel. Lo
    /// contrario de <see cref="WindowToPixel"/>. Sirve para dibujar encima de la escena.
    /// </summary>
    public Vector2 ImagePointToWindow(Vector2 point) =>
        WindowPosition + new Vector2((point.X - 0.5f) / Scale.X, (PixelHeight - point.Y - 0.5f) / Scale.Y);

    /// <summary>
    /// Lo contrario de <see cref="PixelToWindow"/>: el lugar de la imagen de la escena que se ve bajo un punto de la
    /// ventana. El resultado es el centro de ese píxel: en la imagen, el píxel (x, y) ocupa de x a x + 1 y de y a y + 1.
    /// </summary>
    public Vector2 WindowToPixel(Vector2 window)
    {
        Vector2 fromTopLeft = (window - WindowPosition) * Scale;
        return new Vector2(fromTopLeft.X + 0.5f, PixelHeight - fromTopLeft.Y - 0.5f);
    }
}
