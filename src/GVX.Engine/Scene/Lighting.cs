using System.Numerics;

namespace GVX.Engine.Scene;

/// <summary>Una luz tal como la usa el dibujo.</summary>
/// <param name="Kind">Direccional o puntual.</param>
/// <param name="Direction">Hacia dónde viaja la luz (solo direccionales), de longitud 1.</param>
/// <param name="Position">Dónde está la luz (solo puntuales).</param>
/// <param name="Radiance">Color por intensidad: lo que aporta la luz a una superficie de frente.</param>
/// <param name="Range">Distancia a la que se apaga (solo puntuales).</param>
/// <param name="CastsShadows">Si da sombra (ver <see cref="Shadows"/>).</param>
public readonly record struct ActiveLight(LightKind Kind, Vector3 Direction, Vector3 Position, Vector3 Radiance, float Range, bool CastsShadows = false);

/// <summary>
/// Iluminación de Blinn-Phong: qué luces se usan y de qué color se ve un punto. El shader <c>lit_color</c> hace el mismo
/// cálculo en la GPU; este, en C#, sirve para probarlo: la prueba de humo compara cada píxel con lo que dice aquí.
/// </summary>
/// <remarks>
/// El color de un punto es la suma de tres partes:
/// <list type="bullet">
///   <item><b>Ambiente:</b> una luz uniforme que llega a todo, para que lo que no da a ninguna luz no se vea negro.</item>
///   <item><b>Difusa:</b> tanto mayor cuanto más de frente da la luz (el coseno del ángulo entre la normal y la luz).</item>
///   <item><b>Especular:</b> el reflejo, que depende también de desde dónde se mira.</item>
/// </list>
/// </remarks>
public static class Lighting
{
    /// <summary>Luces que se usan a la vez. Si hay más, se usan las primeras en el orden de la jerarquía.</summary>
    public const int MaxLights = 4;

    /// <summary>Luz ambiente de una escena nueva: un gris oscuro.</summary>
    public static Vector3 DefaultAmbient => new(0.25f, 0.25f, 0.25f);

    /// <summary>
    /// La luz que se usa si la escena no tiene ninguna, para que nada se vea negro: blanca y direccional, desde arriba y
    /// desde el lado de la vista inicial, de modo que cada cara visible del cubo inicial recibe una luz distinta. Da sombra,
    /// como el sol de una escena nueva de Unity.
    /// </summary>
    public static ActiveLight DefaultLight { get; } =
        new(LightKind.Directional, -Vector3.Normalize(new Vector3(0.5f, 1f, 0.8f)), Vector3.Zero, Vector3.One, 0f, CastsShadows: true);

    /// <summary>
    /// Las luces que se usan para dibujar la escena: las de los objetos, en el orden de la jerarquía y como mucho
    /// <see cref="MaxLights"/>; o <see cref="DefaultLight"/> si la escena no tiene ninguna.
    /// </summary>
    /// <param name="scene">La escena.</param>
    /// <param name="sceneLightCount">Cuántas luces tiene la escena en total, incluidas las que no caben.</param>
    public static IReadOnlyList<ActiveLight> Collect(GameScene scene, out int sceneLightCount)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var lights = new List<ActiveLight>(MaxLights);
        sceneLightCount = 0;
        foreach (GameObject root in scene.Roots)
        {
            foreach (GameObject gameObject in root.Descendants.Prepend(root))
            {
                if (gameObject.GetComponent<Light>() is not Light light)
                {
                    continue;
                }

                sceneLightCount++;
                if (lights.Count < MaxLights)
                {
                    lights.Add(new ActiveLight(
                        light.Kind, light.WorldDirection, light.WorldPosition, light.Color * light.Intensity, light.Range, light.CastsShadows));
                }
            }
        }

        return sceneLightCount == 0 ? [DefaultLight] : lights;
    }

    /// <summary>
    /// Cuánto llega de una luz puntual a esa distancia, de 1 (en la propia luz) a 0 (en su alcance y más allá). Decrece
    /// suavemente y llega a 0 justo en el alcance, sin cortes.
    /// </summary>
    public static float Attenuation(float distance, float range)
    {
        if (range <= 0f)
        {
            return 0f;
        }

        float ratio = distance / range;
        float window = Math.Clamp(1f - (ratio * ratio), 0f, 1f);
        return window * window;
    }

    /// <summary>El color con el que se ve un punto de una superficie. Igual que el shader <c>lit_color</c>.</summary>
    /// <param name="baseColor">Color del vértice por color del material.</param>
    /// <param name="normal">Hacia dónde mira la superficie en el mundo; no hace falta que mida 1.</param>
    /// <param name="point">El punto, en el mundo.</param>
    /// <param name="cameraPosition">Desde dónde se mira.</param>
    /// <param name="material">Intensidad y exponente del reflejo.</param>
    /// <param name="ambient">Luz ambiente de la escena.</param>
    /// <param name="lights">Las luces de <see cref="Collect"/>.</param>
    /// <param name="emission">La luz propia del punto (la emisión del material por su imagen): se suma al final.</param>
    /// <param name="visibility">
    /// Cuánto llega de cada luz al punto, de 0 (a la sombra) a 1 (sin nada en medio), en el orden de <paramref name="lights"/>;
    /// sin lista, todas llegan enteras. La sombra quita la luz difusa y el reflejo de esa luz, nunca el ambiente.
    /// </param>
    /// <returns>El color, con cada componente limitada a 1: la imagen no puede guardar más.</returns>
    public static Vector3 Shade(
        Vector3 baseColor,
        Vector3 normal,
        Vector3 point,
        Vector3 cameraPosition,
        Material material,
        Vector3 ambient,
        IReadOnlyList<ActiveLight> lights,
        Vector3 emission = default,
        IReadOnlyList<float>? visibility = null)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(lights);

        Vector3 n = Vector3.Normalize(normal);
        Vector3 toCamera = Vector3.Normalize(cameraPosition - point);
        Vector3 color = ambient * baseColor;

        for (int i = 0; i < lights.Count && i < MaxLights; i++)
        {
            ActiveLight light = lights[i];
            Vector3 toLight;
            float attenuation = 1f;
            if (light.Kind == LightKind.Directional)
            {
                toLight = -light.Direction;
            }
            else
            {
                Vector3 offset = light.Position - point;
                float distance = offset.Length();
                toLight = distance > 1e-4f ? offset / distance : n;
                attenuation = Attenuation(distance, light.Range);
            }

            float diffuse = MathF.Max(Vector3.Dot(n, toLight), 0f);
            float specular = 0f;
            if (diffuse > 0f)
            {
                // Blinn-Phong: el reflejo es más fuerte cuanto más se parece la normal a la dirección intermedia entre la luz y el ojo.
                Vector3 halfway = toLight + toCamera;
                halfway = halfway.LengthSquared() > 1e-12f ? Vector3.Normalize(halfway) : n;
                specular = material.SpecularStrength * MathF.Pow(MathF.Max(Vector3.Dot(n, halfway), 0f), material.SpecularExponent);
            }

            float reaches = visibility is not null && i < visibility.Count ? Math.Clamp(visibility[i], 0f, 1f) : 1f;
            color += light.Radiance * attenuation * reaches * ((baseColor * diffuse) + new Vector3(specular));
        }

        return Vector3.Clamp(color + emission, Vector3.Zero, Vector3.One);
    }
}
