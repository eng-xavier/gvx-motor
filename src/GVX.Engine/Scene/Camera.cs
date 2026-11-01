using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Cámara en perspectiva: desde dónde se mira (vista) y cómo se proyecta lo que se ve (proyección).
/// </summary>
public sealed class Camera
{
    public Vector3 Position { get; set; } = new(0f, 0f, 5f);

    /// <summary>Punto al que mira la cámara.</summary>
    public Vector3 Target { get; set; } = Vector3.Zero;

    /// <summary>Dirección que la cámara considera "arriba".</summary>
    public Vector3 Up { get; set; } = Vector3.UnitY;

    /// <summary>Ángulo de visión vertical en grados.</summary>
    public float FieldOfViewDegrees { get; set; } = 60f;

    /// <summary>Distancia mínima visible: lo que esté más cerca se recorta.</summary>
    public float NearPlane { get; set; } = 0.1f;

    /// <summary>Distancia máxima visible: lo que esté más lejos se recorta.</summary>
    public float FarPlane { get; set; } = 100f;

    /// <summary>Proporción ancho / alto de la imagen.</summary>
    public float AspectRatio { get; private set; } = 16f / 9f;

    /// <summary>
    /// Ajusta la proporción al tamaño de la ventana. Un tamaño 0 (ventana minimizada) se ignora.
    /// </summary>
    public void SetViewportSize(int width, int height)
    {
        if (width > 0 && height > 0)
        {
            AspectRatio = (float)width / height;
        }
    }

    /// <summary>Matriz de vista: mueve el mundo para que la cámara quede en el origen mirando hacia -Z.</summary>
    public Matrix4x4 ViewMatrix => Matrix4x4.CreateLookAt(Position, Target, Up);

    /// <summary>
    /// Matriz de proyección en perspectiva. La profundidad resultante va de 0 (plano cercano) a 1
    /// (plano lejano), por eso Renderer activa glClipControl(ZERO_TO_ONE) (ver docs/DECISIONS.md, D-020).
    /// </summary>
    public Matrix4x4 ProjectionMatrix => Matrix4x4.CreatePerspectiveFieldOfView(
        float.DegreesToRadians(FieldOfViewDegrees), AspectRatio, NearPlane, FarPlane);

    /// <summary>
    /// Calcula en qué lugar de la imagen se ve un punto del mundo que esté delante de la cámara. Hace lo mismo
    /// que la GPU: vista, proyección y división de perspectiva. Como en OpenGL, el origen (0, 0) es la esquina
    /// inferior izquierda.
    /// </summary>
    public Vector2 WorldToPixel(Vector3 point, int width, int height)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1f), ViewMatrix * ProjectionMatrix);
        return new Vector2(
            ((clip.X / clip.W) + 1f) * 0.5f * width,
            ((clip.Y / clip.W) + 1f) * 0.5f * height);
    }

    /// <summary>Indica si un punto está delante del plano cercano. Si no lo está, <see cref="WorldToPixel"/> no tiene sentido.</summary>
    public bool IsInFront(Vector3 point) =>
        Vector3.Dot(point - Position, Vector3.Normalize(Target - Position)) > NearPlane;

    /// <summary>
    /// Lo contrario de <see cref="WorldToPixel"/>: el rayo de todos los puntos del mundo que se ven en un lugar de la
    /// imagen, desde el plano cercano hacia el lejano. El origen (0, 0) es la esquina inferior izquierda.
    /// </summary>
    public Ray PixelToRay(Vector2 pixel, int width, int height)
    {
        Matrix4x4.Invert(ViewMatrix * ProjectionMatrix, out Matrix4x4 clipToWorld);

        float x = (pixel.X / width * 2f) - 1f;
        float y = (pixel.Y / height * 2f) - 1f;
        Vector3 near = Unproject(new Vector4(x, y, 0f, 1f), clipToWorld);
        Vector3 far = Unproject(new Vector4(x, y, 1f, 1f), clipToWorld);

        return new Ray(near, Vector3.Normalize(far - near));
    }

    private static Vector3 Unproject(Vector4 clip, Matrix4x4 clipToWorld)
    {
        Vector4 world = Vector4.Transform(clip, clipToWorld);
        return new Vector3(world.X, world.Y, world.Z) / world.W;
    }
}
