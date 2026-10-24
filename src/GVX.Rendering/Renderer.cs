using System.Numerics;
using GVX.Rendering.OpenGL;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering;

/// <summary>
/// Punto de entrada del renderizado: prepara el área de dibujo, limpia cada fotograma y dibuja mallas.
/// </summary>
public sealed class Renderer
{
    /// <summary>Color de fondo del editor (gris azulado oscuro), en RGBA de 0 a 1.</summary>
    public static readonly Vector4 BackgroundColor = new(0.11f, 0.12f, 0.15f, 1f);

    // Al leer un píxel, cada canal llega como un byte (0-255): se tolera el redondeo de esa conversión.
    private const float ColorTolerance = 2f / 255f;

    public Renderer(GLInfo info)
    {
        Info = info;
        GL.ClearColor(BackgroundColor.X, BackgroundColor.Y, BackgroundColor.Z, BackgroundColor.W);
    }

    public GLInfo Info { get; }

    /// <summary>Indica si un color leído de la pantalla coincide con el color de fondo.</summary>
    public static bool IsBackgroundColor(Vector3 color)
    {
        Vector3 difference = Vector3.Abs(color - new Vector3(BackgroundColor.X, BackgroundColor.Y, BackgroundColor.Z));
        return difference.X <= ColorTolerance && difference.Y <= ColorTolerance && difference.Z <= ColorTolerance;
    }

    /// <summary>Ajusta el área de dibujo al nuevo tamaño en píxeles de la ventana.</summary>
    public void Resize(int width, int height) => GL.Viewport(0, 0, width, height);

    /// <summary>Empieza un fotograma nuevo borrando la imagen anterior.</summary>
    public void BeginFrame() => GL.Clear(ClearBufferMask.ColorBufferBit);

    /// <summary>Dibuja una malla con un programa de shaders.</summary>
    public void Draw(GpuMesh mesh, Shader shader)
    {
        shader.Use();
        mesh.Draw();
    }

    /// <summary>
    /// Lee el color de un píxel de la imagen que se está dibujando (antes de presentarla).
    /// En OpenGL el origen (0, 0) es la esquina inferior izquierda.
    /// </summary>
    public Vector3 ReadPixel(int x, int y)
    {
        byte[] rgba = new byte[4];
        GL.ReadPixels(x, y, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
        return new Vector3(rgba[0], rgba[1], rgba[2]) / 255f;
    }
}
