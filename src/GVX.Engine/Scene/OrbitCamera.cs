using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Maneja una <see cref="Camera"/> que gira alrededor de un punto, como la vista de escena de un editor.
/// La posición no se guarda: se calcula con dos ángulos y una distancia (coordenadas esféricas), de modo que
/// orbitar nunca cambia la distancia y el ángulo vertical se puede limitar directamente.
/// Solo recibe números: no sabe nada del ratón ni de la ventana.
/// </summary>
public sealed class OrbitCamera
{
    /// <summary>
    /// Límite del ángulo vertical, hacia arriba y hacia abajo. A 90 grados la cámara miraría justo en la
    /// dirección de "arriba" y la matriz de vista dejaría de estar definida.
    /// </summary>
    public const float MaxElevationDegrees = 89f;

    /// <summary>Distancia mínima al objetivo. Mayor que la media diagonal del cubo de la escena (0,87).</summary>
    public const float MinDistance = 1f;

    /// <summary>Distancia máxima al objetivo. Deja la cuadrícula dentro del plano lejano de la cámara.</summary>
    public const float MaxDistance = 60f;

    /// <summary>Grados que gira la vista por cada píxel que se arrastra el ratón.</summary>
    public const float DegreesPerPixel = 0.4f;

    /// <summary>Cada paso de la rueda multiplica la distancia por este factor (o la divide, al alejarse).</summary>
    public const float ZoomFactorPerStep = 0.9f;

    public OrbitCamera(Vector3 target, float distance, float azimuthDegrees, float elevationDegrees)
    {
        Target = target;
        Distance = float.Clamp(distance, MinDistance, MaxDistance);
        AzimuthDegrees = WrapDegrees(azimuthDegrees);
        ElevationDegrees = float.Clamp(elevationDegrees, -MaxElevationDegrees, MaxElevationDegrees);
        UpdateCamera();
    }

    /// <summary>La cámara que se está manejando. Su posición y su objetivo los fija esta clase.</summary>
    public Camera Camera { get; } = new();

    /// <summary>Punto alrededor del que se gira y al que se mira.</summary>
    public Vector3 Target { get; private set; }

    /// <summary>Distancia entre la cámara y el objetivo.</summary>
    public float Distance { get; private set; }

    /// <summary>Ángulo horizontal, de 0 a 360 grados: 0 es el lado +Z del objetivo y 90, el lado +X.</summary>
    public float AzimuthDegrees { get; private set; }

    /// <summary>Ángulo vertical: 0 es a la altura del objetivo y los valores positivos, por encima.</summary>
    public float ElevationDegrees { get; private set; }

    /// <summary>Gira la cámara alrededor del objetivo. La distancia no cambia.</summary>
    public void Orbit(float azimuthDegrees, float elevationDegrees)
    {
        AzimuthDegrees = WrapDegrees(AzimuthDegrees + azimuthDegrees);
        ElevationDegrees = float.Clamp(ElevationDegrees + elevationDegrees, -MaxElevationDegrees, MaxElevationDegrees);
        UpdateCamera();
    }

    /// <summary>
    /// Órbita a partir de un arrastre del ratón, en píxeles de ventana (la Y crece hacia abajo).
    /// La escena sigue a la mano: al arrastrar a la derecha, lo que está delante del objetivo va a la derecha.
    /// </summary>
    public void OrbitByPixels(float deltaX, float deltaY) =>
        Orbit(-deltaX * DegreesPerPixel, deltaY * DegreesPerPixel);

    /// <summary>
    /// Desplaza la cámara y el objetivo de lado, sin girar, a partir de un arrastre del ratón en píxeles de
    /// ventana (la Y crece hacia abajo). Un punto a la distancia del objetivo se mueve en pantalla justo lo mismo
    /// que el cursor, por eso importa conocer la altura de la ventana.
    /// </summary>
    public void PanByPixels(float deltaX, float deltaY, int viewportHeight)
    {
        if (viewportHeight <= 0)
        {
            return;
        }

        // Altura del mundo que cabe en la pantalla a la distancia del objetivo, repartida entre sus píxeles.
        float visibleHeight = 2f * Distance * MathF.Tan(float.DegreesToRadians(Camera.FieldOfViewDegrees) / 2f);
        float worldPerPixel = visibleHeight / viewportHeight;

        Vector3 forward = Vector3.Normalize(Target - Camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Camera.Up));
        Vector3 up = Vector3.Cross(right, forward);

        // La cámara se mueve al revés que la escena: para que la escena vaya a la derecha, ella va a la izquierda.
        Target += ((-deltaX * right) + (deltaY * up)) * worldPerPixel;
        UpdateCamera();
    }

    /// <summary>
    /// Acerca (pasos positivos) o aleja (negativos) la cámara. Es proporcional a la distancia: cada paso de la
    /// rueda se percibe igual tanto de cerca como de lejos.
    /// </summary>
    public void Zoom(float steps)
    {
        Distance = float.Clamp(Distance * MathF.Pow(ZoomFactorPerStep, steps), MinDistance, MaxDistance);
        UpdateCamera();
    }

    /// <summary>Encuadra un punto: cambia el objetivo y la distancia, pero conserva el ángulo de la vista.</summary>
    public void Frame(Vector3 target, float distance)
    {
        Target = target;
        Distance = float.Clamp(distance, MinDistance, MaxDistance);
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        float azimuth = float.DegreesToRadians(AzimuthDegrees);
        float elevation = float.DegreesToRadians(ElevationDegrees);
        var offset = new Vector3(
            MathF.Cos(elevation) * MathF.Sin(azimuth),
            MathF.Sin(elevation),
            MathF.Cos(elevation) * MathF.Cos(azimuth));

        Camera.Target = Target;
        Camera.Position = Target + (offset * Distance);
    }

    private static float WrapDegrees(float degrees)
    {
        float wrapped = degrees % 360f;
        return wrapped < 0f ? wrapped + 360f : wrapped;
    }
}
