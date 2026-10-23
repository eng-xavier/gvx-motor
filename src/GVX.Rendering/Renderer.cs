using System.Numerics;
using GVX.Rendering.OpenGL;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering;

/// <summary>
/// Punto de entrada del renderizado. En la Fase 2 solo prepara el área de dibujo y la limpia;
/// en las fases siguientes dibujará la escena.
/// </summary>
public sealed class Renderer
{
    /// <summary>Color de fondo del editor (gris azulado oscuro), en RGBA de 0 a 1.</summary>
    public static readonly Vector4 BackgroundColor = new(0.11f, 0.12f, 0.15f, 1f);

    public Renderer(GLInfo info)
    {
        Info = info;
        GL.ClearColor(BackgroundColor.X, BackgroundColor.Y, BackgroundColor.Z, BackgroundColor.W);
    }

    public GLInfo Info { get; }

    /// <summary>Ajusta el área de dibujo al nuevo tamaño en píxeles de la ventana.</summary>
    public void Resize(int width, int height) => GL.Viewport(0, 0, width, height);

    /// <summary>Empieza un fotograma nuevo borrando la imagen anterior.</summary>
    public void BeginFrame() => GL.Clear(ClearBufferMask.ColorBufferBit);
}
