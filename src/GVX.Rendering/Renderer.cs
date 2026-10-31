using System.Numerics;
using GVX.Engine.Scene;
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

    /// <summary>Nombres de las matrices en los shaders. Deben coincidir con los uniforms GLSL.</summary>
    public const string ModelUniform = "u_Model";
    public const string ViewUniform = "u_View";
    public const string ProjectionUniform = "u_Projection";

    /// <summary>Uniforms que necesita cualquier shader que dibuje con <see cref="Draw"/>.</summary>
    public static IReadOnlyList<string> RequiredUniforms { get; } = [ModelUniform, ViewUniform, ProjectionUniform];

    // Al leer un píxel, cada canal llega como un byte (0-255): se tolera el redondeo de esa conversión.
    private const float ColorTolerance = 2f / 255f;

    public Renderer(GLInfo info)
    {
        Info = info;
        GL.ClearColor(BackgroundColor.X, BackgroundColor.Y, BackgroundColor.Z, BackgroundColor.W);

        // Profundidad de 0 a 1, la misma que producen las matrices de System.Numerics (Camera.ProjectionMatrix).
        GL.ClipControl(ClipOrigin.LowerLeft, ClipDepthMode.ZeroToOne);

        GL.ClearDepth(1.0);
        GL.DepthFunc(DepthFunction.Less);
        GL.CullFace(TriangleFace.Back);
        GL.FrontFace(FrontFaceDirection.Ccw);
        GL.PolygonOffset(1f, 1f);
    }

    public GLInfo Info { get; }

    /// <summary>Indica si dos colores coinciden, tolerando el redondeo a bytes de la lectura de píxeles.</summary>
    public static bool ColorsMatch(Vector3 a, Vector3 b)
    {
        Vector3 difference = Vector3.Abs(a - b);
        return difference.X <= ColorTolerance && difference.Y <= ColorTolerance && difference.Z <= ColorTolerance;
    }

    /// <summary>Indica si un color leído de la pantalla coincide con el color de fondo.</summary>
    public static bool IsBackgroundColor(Vector3 color) =>
        ColorsMatch(color, new Vector3(BackgroundColor.X, BackgroundColor.Y, BackgroundColor.Z));

    /// <summary>
    /// Empieza a dibujar en el destino activo (la ventana o un framebuffer), borrando su imagen y su profundidad.
    /// El estado de dibujo se fija aquí cada vez porque lo que se dibuja después, como la interfaz, necesita otro.
    /// </summary>
    public void BeginPass()
    {
        // Búfer de profundidad: cada píxel recuerda lo cerca que está lo ya dibujado, y un fragmento
        // solo se pinta si está más cerca. Así las caras traseras no tapan a las delanteras.
        GL.Enable(EnableCap.DepthTest);

        // Descarte de caras traseras: no se dibujan los triángulos que dan la espalda a la cámara
        // (los que se ven en sentido horario). Ahorra trabajo y exige que las mallas estén bien orientadas.
        GL.Enable(EnableCap.CullFace);

        // Las caras rellenas se retiran un poco en profundidad. Donde una línea y una cara coinciden (la base del
        // cubo sobre la cuadrícula) gana siempre la línea; sin esto, se pelean y la línea se ve punteada.
        GL.Enable(EnableCap.PolygonOffsetFill);

        // La escena es opaca y ocupa toda la imagen. Con el recorte activo, glClear solo borraría una parte.
        GL.Disable(EnableCap.Blend);
        GL.Disable(EnableCap.ScissorTest);

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    /// <summary>
    /// Indica si una matriz refleja lo que transforma, como un espejo. Pasa con un número impar de escalas
    /// negativas: los triángulos pasan a verse en el sentido contrario.
    /// </summary>
    public static bool IsMirrored(Matrix4x4 model) => model.GetDeterminant() < 0f;

    /// <summary>Dibuja una malla en la posición que indica <paramref name="model"/>, vista desde la cámara.</summary>
    public void Draw(GpuMesh mesh, Shader shader, Matrix4x4 model, Camera camera)
    {
        // Sin esto, un objeto reflejado se vería del revés: se descartarían sus caras delanteras.
        GL.FrontFace(IsMirrored(model) ? FrontFaceDirection.Cw : FrontFaceDirection.Ccw);

        shader.Use();
        shader.SetMatrix4(ModelUniform, model);
        shader.SetMatrix4(ViewUniform, camera.ViewMatrix);
        shader.SetMatrix4(ProjectionUniform, camera.ProjectionMatrix);
        mesh.Draw();
    }

    /// <summary>
    /// Lee el color de un píxel del destino activo (si es la ventana, antes de presentar la imagen).
    /// En OpenGL el origen (0, 0) es la esquina inferior izquierda.
    /// </summary>
    public Vector3 ReadPixel(int x, int y)
    {
        byte[] rgba = new byte[4];
        GL.ReadPixels(x, y, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
        return new Vector3(rgba[0], rgba[1], rgba[2]) / 255f;
    }
}
