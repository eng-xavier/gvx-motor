using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>
/// Cómo ve la escena la luz que da sombra: una cámara ortográfica (sin perspectiva, porque los rayos del sol llegan
/// paralelos) que mira en la dirección de la luz.
/// </summary>
/// <param name="View">Del mundo a la vista de la luz.</param>
/// <param name="Projection">De la vista de la luz al mapa de sombras: x e y de -1 a 1 y la profundidad de 0 a 1.</param>
/// <param name="TexelSize">Lo que mide en el mundo un píxel del mapa de sombras (el mayor de sus dos lados).</param>
public readonly record struct ShadowView(Matrix4x4 View, Matrix4x4 Projection, float TexelSize)
{
    /// <summary>Del mundo al mapa de sombras, en un solo paso.</summary>
    public Matrix4x4 ViewProjection => View * Projection;
}

/// <summary>
/// Las sombras (Fase 11A): una sola luz direccional da sombra, la primera de la escena que la tenga activada (o la luz por
/// defecto). Antes de dibujar, la escena se dibuja desde esa luz y se guarda la profundidad de lo más cercano en una
/// imagen, el mapa de sombras; al dibujar, un punto está a la sombra si en el mapa hay algo más cerca de la luz que él.
/// El mapa abarca la caja de toda la escena: así la sombra no tiembla al mover la cámara, a cambio de perder detalle en
/// escenas muy grandes.
/// </summary>
public static class Shadows
{
    /// <summary>Lado del mapa de sombras, en píxeles.</summary>
    public const int MapSize = 2048;

    // Margen alrededor de la caja de la escena, en proporción de su lado mayor, y tamaño mínimo de la caja: un plano solo
    // no tiene grosor, y una proyección de ancho 0 no existe.
    private const float MarginRatio = 0.02f;
    private const float MinExtent = 0.01f;

    /// <summary>
    /// Qué luz da sombra: el índice de la primera direccional con sombra entre las de <see cref="Lighting.Collect"/>, o
    /// <c>null</c> si ninguna la da.
    /// </summary>
    public static int? CasterIndex(IReadOnlyList<ActiveLight> lights)
    {
        ArgumentNullException.ThrowIfNull(lights);

        for (int i = 0; i < lights.Count && i < Lighting.MaxLights; i++)
        {
            if (lights[i].CastsShadows && lights[i].Kind == LightKind.Directional)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>La caja (alineada con los ejes del mundo) que contiene todos los objetos con malla, o <c>null</c> si no hay ninguno.</summary>
    public static (Vector3 Min, Vector3 Max)? SceneBounds(GameScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (GameObject gameObject in scene.Objects)
        {
            if (gameObject.GetComponent<MeshRenderer>() is not MeshRenderer renderer)
            {
                continue;
            }

            Matrix4x4 world = gameObject.WorldMatrix;
            Vector3 a = renderer.Mesh.BoundsMin;
            Vector3 b = renderer.Mesh.BoundsMax;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? a.X : b.X, (corner & 2) == 0 ? a.Y : b.Y, (corner & 4) == 0 ? a.Z : b.Z);
                Vector3 point = Vector3.Transform(local, world);
                if (float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z))
                {
                    min = Vector3.Min(min, point);
                    max = Vector3.Max(max, point);
                }
            }
        }

        return min.X <= max.X ? (min, max) : null;
    }

    /// <summary>
    /// La cámara de la luz: mira en <paramref name="direction"/> (hacia donde viaja la luz) y abarca la caja entera, con
    /// un pequeño margen. Toda la caja queda delante de la cámara.
    /// </summary>
    /// <exception cref="ArgumentException">Si la dirección no tiene longitud o algún valor no es un número finito.</exception>
    public static ShadowView Fit(Vector3 direction, Vector3 min, Vector3 max)
    {
        if (!IsFinite(direction) || !IsFinite(min) || !IsFinite(max) || direction.LengthSquared() < 1e-12f)
        {
            throw new ArgumentException("La dirección de la luz y la caja deben ser números finitos, y la dirección no puede ser 0.");
        }

        direction = Vector3.Normalize(direction);
        Vector3 center = (min + max) / 2f;
        float radius = MathF.Max((max - min).Length() / 2f, MinExtent);

        // Desde fuera de la esfera que envuelve la caja, toda la caja queda delante.
        Vector3 up = MathF.Abs(direction.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        Vector3 eye = center - (direction * (radius * 2f));
        Matrix4x4 view = Matrix4x4.CreateLookAt(eye, center, up);

        var low = new Vector3(float.PositiveInfinity);
        var high = new Vector3(float.NegativeInfinity);
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3((corner & 1) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 4) == 0 ? min.Z : max.Z);
            Vector3 inView = Vector3.Transform(point, view);
            low = Vector3.Min(low, inView);
            high = Vector3.Max(high, inView);
        }

        float side = MathF.Max(MathF.Max(high.X - low.X, high.Y - low.Y), MinExtent);
        float margin = MathF.Max(side * MarginRatio, MinExtent);

        // La vista mira hacia -Z: lo más cercano tiene la Z mayor.
        float left = low.X - margin;
        float right = high.X + margin;
        float bottom = low.Y - margin;
        float top = high.Y + margin;
        float near = -high.Z - margin;
        float far = -low.Z + margin;
        Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(left, right, bottom, top, near, far);
        return new ShadowView(view, projection, MathF.Max(right - left, top - bottom) / MapSize);
    }

    /// <summary>
    /// Si la luz direccional llega a un punto: como la ve la luz, lo primero que encuentra un rayo que sale de la luz hacia
    /// el punto debe ser el propio punto. Sigue las reglas del dibujo (lo que da la espalda a la luz no tapa, salvo un
    /// material de doble cara), pero no mira las imágenes: una parte recortada tapa aquí como si no lo estuviera. Es el
    /// cálculo de la sombra en C#, para comprobar el de la GPU.
    /// </summary>
    /// <param name="scene">La escena.</param>
    /// <param name="point">El punto, en el mundo.</param>
    /// <param name="direction">Hacia dónde viaja la luz.</param>
    /// <param name="tolerance">Lo que algo puede estar delante del punto sin taparlo (el punto mismo, con redondeos).</param>
    /// <param name="receiver">
    /// El objeto al que pertenece el punto, si no debe contar: un objeto convexo (un cubo, una esfera, un plano) no se da
    /// sombra a sí mismo, y así un punto movido un poco no queda "dentro" de su propio objeto. <c>null</c>: cuentan todos.
    /// </param>
    public static bool IsLit(GameScene scene, Vector3 point, Vector3 direction, float tolerance, GameObject? receiver = null)
    {
        ArgumentNullException.ThrowIfNull(scene);

        if (SceneBounds(scene) is not (Vector3 min, Vector3 max) || direction.LengthSquared() < 1e-12f)
        {
            return true;
        }

        direction = Vector3.Normalize(direction);
        float reach = (max - min).Length() + (point - ((min + max) / 2f)).Length() + 1f;
        Vector3 origin = point - (direction * reach);
        return ScenePicker.Raycast(scene, new Ray(origin, direction), receiver) is not { } hit || hit.Distance >= reach - tolerance;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
