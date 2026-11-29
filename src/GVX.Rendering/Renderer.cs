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

    /// <summary>Shader de los objetos iluminados (<c>lit_color.vert</c> y <c>lit_color.frag</c>).</summary>
    public const string LitShaderName = "lit_color";

    /// <summary>Shader de lo que no se ilumina: la cuadrícula y el resaltado.</summary>
    public const string UnlitShaderName = "vertex_color";

    public const string NormalMatrixUniform = "u_NormalMatrix";
    public const string MaterialColorUniform = "u_MaterialColor";
    public const string SpecularStrengthUniform = "u_SpecularStrength";
    public const string SpecularExponentUniform = "u_SpecularExponent";
    public const string AmbientUniform = "u_Ambient";
    public const string CameraPositionUniform = "u_CameraPosition";
    public const string LightCountUniform = "u_LightCount";
    public const string LightVectorsUniform = "u_LightVectors";
    public const string LightRadianceUniform = "u_LightRadiance";
    public const string LightRangesUniform = "u_LightRanges";
    public const string TextureUniform = "u_Texture";
    public const string EmissionTextureUniform = "u_EmissionTexture";
    public const string EmissionUniform = "u_Emission";
    public const string AlphaCutoffUniform = "u_AlphaCutoff";
    public const string DoubleSidedUniform = "u_DoubleSided";
    public const string ShadowMapUniform = "u_ShadowMap";
    public const string LightViewProjectionUniform = "u_LightViewProjection";
    public const string ShadowLightUniform = "u_ShadowLight";
    public const string ShadowTexelUniform = "u_ShadowTexel";
    public const string ShadowNormalOffsetUniform = "u_ShadowNormalOffset";
    public const string ShadowBiasUniform = "u_ShadowBias";
    public const string ShadingUniform = "u_Shading";
    public const string FlatColorUniform = "u_FlatColor";

    /// <summary>Uniforms que necesita el shader con luz: los de <see cref="RequiredUniforms"/> y los de la luz, el material, la sombra y el modo de vista.</summary>
    public static IReadOnlyList<string> LitUniforms { get; } =
    [
        ModelUniform, ViewUniform, ProjectionUniform, NormalMatrixUniform, MaterialColorUniform, SpecularStrengthUniform,
        SpecularExponentUniform, AmbientUniform, CameraPositionUniform, LightCountUniform, LightVectorsUniform,
        LightRadianceUniform, LightRangesUniform, TextureUniform, EmissionTextureUniform, EmissionUniform, AlphaCutoffUniform, DoubleSidedUniform,
        ShadowMapUniform, LightViewProjectionUniform, ShadowLightUniform, ShadowTexelUniform, ShadowNormalOffsetUniform, ShadowBiasUniform,
        ShadingUniform, FlatColorUniform,
    ];

    /// <summary>Color de las aristas en el modo Alambre: claro, sobre el fondo oscuro.</summary>
    public static Vector3 WireframeColor { get; } = new(0.85f, 0.85f, 0.85f);

    /// <summary>Color de las aristas en el modo Sombreado con alambre: negro, sobre los objetos ya iluminados.</summary>
    public static Vector3 WireOverlayColor { get; } = Vector3.Zero;

    /// <summary>Shader del mapa de sombras (<c>shadow_depth.vert</c> y <c>shadow_depth.frag</c>).</summary>
    public const string ShadowShaderName = "shadow_depth";

    /// <summary>Uniforms que necesita el shader del mapa de sombras.</summary>
    public static IReadOnlyList<string> ShadowUniforms { get; } = [ModelUniform, LightViewProjectionUniform, TextureUniform, AlphaCutoffUniform];

    // La textura del material se lee de la primera unidad de texturas, la de su emisión, de la segunda, y el mapa de
    // sombras, de la tercera.
    private const int TextureSlot = 0;
    private const int EmissionTextureSlot = 1;
    private const int ShadowMapSlot = 2;

    // Cuánto se adelanta un punto según su normal antes de mirar el mapa, en píxeles del mapa, y el margen de profundidad
    // (de 0 a 1). Sin ellos, cada superficie iluminada se taparía a sí misma a rayas ("acné"); con demasiado, la sombra
    // se separa del objeto que la da.
    private const float ShadowNormalOffsetTexels = 1.5f;
    private const float ShadowDepthBias = 0.0005f;

    // Al dibujar el mapa, cada cara se retira un poco más cuanto más inclinada la ve la luz.
    private const float ShadowPolygonOffsetFactor = 1.5f;
    private const float ShadowPolygonOffsetUnits = 2f;

    // Al leer un píxel, cada canal llega como un byte (0-255): se tolera el redondeo de esa conversión.
    private const float ColorTolerance = 2f / 255f;

    /// <summary>
    /// Cómo colorea el shader con luz cada punto (el uniform <see cref="ShadingUniform"/>). Los modos de vista se arman con
    /// estos: el alambre es <see cref="Flat"/> dibujando solo las aristas.
    /// </summary>
    public enum Shading
    {
        /// <summary>Con la luz, las sombras y la emisión.</summary>
        Lit = 0,

        /// <summary>El color del material, del vértice y de la textura, sin luz.</summary>
        Unlit = 1,

        /// <summary>La normal como color (ver <see cref="NormalToColor"/>).</summary>
        Normals = 2,

        /// <summary>Un solo color para todo (<see cref="FlatColorUniform"/>).</summary>
        Flat = 3,
    }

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

    /// <summary>El color con que el modo Normales pinta una normal: cada componente pasa de −1..1 a 0..1.</summary>
    public static Vector3 NormalToColor(Vector3 normal) => (normal * 0.5f) + new Vector3(0.5f);

    /// <summary>Elige cómo colorea el shader con luz cada punto, y el color de <see cref="Shading.Flat"/>.</summary>
    public static void SetShading(Shader shader, Shading shading, Vector3 flatColor)
    {
        ArgumentNullException.ThrowIfNull(shader);
        if (!Enum.IsDefined(shading))
        {
            throw new ArgumentOutOfRangeException(nameof(shading), shading, "Modo de color desconocido.");
        }

        shader.Use();
        shader.SetInt(ShadingUniform, (int)shading);
        shader.SetVector3(FlatColorUniform, flatColor);
    }

    /// <summary>
    /// Con <c>true</c>, los triángulos se dibujan solo con sus aristas (las dos caras y todos los objetos); con <c>false</c>,
    /// rellenos, como siempre.
    /// </summary>
    public static void SetWireframe(bool wireframe) =>
        GL.PolygonMode(TriangleFace.FrontAndBack, wireframe ? PolygonMode.Line : PolygonMode.Fill);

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
        // cubo sobre la cuadrícula) gana siempre la línea; sin esto, se pelean y la línea se ve punteada. (El mapa de
        // sombras usa otros valores: aquí se vuelven a fijar.)
        GL.Enable(EnableCap.PolygonOffsetFill);
        GL.PolygonOffset(1f, 1f);

        // La escena es opaca y ocupa toda la imagen. Con el recorte activo, glClear solo borraría una parte.
        GL.Disable(EnableCap.Blend);
        GL.Disable(EnableCap.ScissorTest);

        // Triángulos rellenos: el modo Alambre los cambia solo mientras dibuja los objetos.
        SetWireframe(false);

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    /// <summary>Dibuja una malla en la posición que indica <paramref name="model"/>, vista desde la cámara.</summary>
    public void Draw(GpuMesh mesh, Shader shader, Matrix4x4 model, Camera camera)
    {
        // Sin esto, un objeto reflejado se vería del revés: se descartarían sus caras delanteras.
        GL.FrontFace(Transform.IsMirrored(model) ? FrontFaceDirection.Cw : FrontFaceDirection.Ccw);

        shader.Use();
        shader.SetMatrix4(ModelUniform, model);
        shader.SetMatrix4(ViewUniform, camera.ViewMatrix);
        shader.SetMatrix4(ProjectionUniform, camera.ProjectionMatrix);
        mesh.Draw();
    }

    /// <summary>
    /// Empieza a dibujar el mapa de sombras: lo ocupa entero, borra su profundidad y prepara el estado (con profundidad, sin
    /// color, y con las caras más retiradas cuanto más inclinadas). Después se dibuja cada objeto con <see cref="DrawShadowCaster"/>.
    /// </summary>
    public void BeginShadowPass(ShadowMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        map.Bind();
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.CullFace);
        GL.Disable(EnableCap.Blend);
        GL.Disable(EnableCap.ScissorTest);
        GL.Enable(EnableCap.PolygonOffsetFill);
        GL.PolygonOffset(ShadowPolygonOffsetFactor, ShadowPolygonOffsetUnits);
        SetWireframe(false);
        GL.Clear(ClearBufferMask.DepthBufferBit);
    }

    /// <summary>Deja el sentido de las caras y su descarte como al empezar. El resto del estado lo vuelve a fijar <see cref="BeginPass"/>.</summary>
    public void EndShadowPass()
    {
        GL.FrontFace(FrontFaceDirection.Ccw);
        GL.Enable(EnableCap.CullFace);
    }

    /// <summary>
    /// Dibuja un objeto en el mapa de sombras, visto desde la luz. Lo que la luz ve de espaldas no tapa (salvo en un
    /// material de doble cara), y lo recortado tampoco.
    /// </summary>
    public void DrawShadowCaster(GpuMesh mesh, Shader shader, Matrix4x4 model, Matrix4x4 lightViewProjection, Material material, Texture2D texture)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(texture);

        GL.FrontFace(Transform.IsMirrored(model) ? FrontFaceDirection.Cw : FrontFaceDirection.Ccw);
        if (material.DoubleSided)
        {
            GL.Disable(EnableCap.CullFace);
        }
        else
        {
            GL.Enable(EnableCap.CullFace);
        }

        shader.Use();
        shader.SetMatrix4(ModelUniform, model);
        shader.SetMatrix4(LightViewProjectionUniform, lightViewProjection);
        GL.ActiveTexture(TextureUnit.Texture0 + TextureSlot);
        GL.BindTexture(TextureTarget.Texture2D, texture.Handle);
        shader.SetInt(TextureUniform, TextureSlot);
        shader.SetFloat(AlphaCutoffUniform, material.AlphaCutoff ?? -1f);
        mesh.Draw();
    }

    /// <summary>
    /// Envía al shader con luz el mapa de sombras y cómo leerlo. Sin vista (<paramref name="view"/> nula) o sin luz con
    /// sombra, nada queda a la sombra.
    /// </summary>
    /// <param name="shader">El shader con luz.</param>
    /// <param name="map">El mapa de sombras (se enlaza siempre, aunque no se use).</param>
    /// <param name="view">La cámara de la luz con la que se dibujó el mapa, o <c>null</c>.</param>
    /// <param name="shadowLight">El número de la luz con sombra en la lista de <see cref="SetLighting"/>, o <c>null</c>.</param>
    public static void SetShadows(Shader shader, ShadowMap map, ShadowView? view, int? shadowLight)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(map);

        shader.Use();
        GL.ActiveTexture(TextureUnit.Texture0 + ShadowMapSlot);
        GL.BindTexture(TextureTarget.Texture2D, map.TextureHandle);
        shader.SetInt(ShadowMapUniform, ShadowMapSlot);
        GL.ActiveTexture(TextureUnit.Texture0 + TextureSlot);

        bool active = view is not null && shadowLight is not null;
        shader.SetInt(ShadowLightUniform, active ? shadowLight!.Value : -1);
        shader.SetMatrix4(LightViewProjectionUniform, view?.ViewProjection ?? Matrix4x4.Identity);
        shader.SetFloat(ShadowTexelUniform, 1f / map.Size);
        shader.SetFloat(ShadowNormalOffsetUniform, (view?.TexelSize ?? 0f) * ShadowNormalOffsetTexels);
        shader.SetFloat(ShadowBiasUniform, ShadowDepthBias);
    }

    /// <summary>
    /// Envía al shader con luz lo que es igual para toda la escena: la luz ambiente, las luces y desde dónde se mira. Se
    /// llama una vez antes de dibujar los objetos con <see cref="DrawLit"/>.
    /// </summary>
    /// <param name="shader">El shader con luz.</param>
    /// <param name="camera">La cámara: su posición decide dónde se ven los reflejos.</param>
    /// <param name="ambient">Luz ambiente de la escena.</param>
    /// <param name="lights">Las luces, de <see cref="Lighting.Collect"/>. Solo se usan las <see cref="Lighting.MaxLights"/> primeras.</param>
    public static void SetLighting(Shader shader, Camera camera, Vector3 ambient, IReadOnlyList<ActiveLight> lights)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(lights);

        int count = Math.Min(lights.Count, Lighting.MaxLights);
        var vectors = new Vector4[Lighting.MaxLights];
        var radiance = new Vector3[Lighting.MaxLights];
        var ranges = new float[Lighting.MaxLights];
        for (int i = 0; i < count; i++)
        {
            ActiveLight light = lights[i];
            vectors[i] = light.Kind == LightKind.Directional ? new Vector4(light.Direction, 0f) : new Vector4(light.Position, 1f);
            radiance[i] = light.Radiance;
            ranges[i] = light.Kind == LightKind.Point ? light.Range : 1f;
        }

        shader.Use();
        shader.SetVector3(AmbientUniform, ambient);
        shader.SetVector3(CameraPositionUniform, camera.Position);
        shader.SetInt(LightCountUniform, count);
        shader.SetVector4Array(LightVectorsUniform, vectors);
        shader.SetVector3Array(LightRadianceUniform, radiance);
        shader.SetFloatArray(LightRangesUniform, ranges);
    }

    /// <summary>Dibuja una malla iluminada, con su material. Antes hay que llamar a <see cref="SetLighting"/>.</summary>
    /// <param name="mesh">La malla.</param>
    /// <param name="shader">El shader con luz.</param>
    /// <param name="model">Dónde está el objeto.</param>
    /// <param name="camera">Desde dónde se mira.</param>
    /// <param name="material">El color y el brillo.</param>
    /// <param name="texture">
    /// La textura del material, de <see cref="TextureCache.Get"/>: la blanca si no tiene, así el color no cambia.
    /// </param>
    /// <param name="emissionTexture">La imagen de su emisión: la blanca si no tiene.</param>
    public void DrawLit(
        GpuMesh mesh, Shader shader, Matrix4x4 model, Camera camera, Material material, Texture2D texture, Texture2D emissionTexture)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(emissionTexture);

        GL.FrontFace(Transform.IsMirrored(model) ? FrontFaceDirection.Cw : FrontFaceDirection.Ccw);

        shader.Use();
        shader.SetMatrix4(ModelUniform, model);
        shader.SetMatrix4(ViewUniform, camera.ViewMatrix);
        shader.SetMatrix4(ProjectionUniform, camera.ProjectionMatrix);
        shader.SetMatrix3(NormalMatrixUniform, Transform.NormalMatrix(model));
        shader.SetVector3(MaterialColorUniform, material.Color);
        shader.SetFloat(SpecularStrengthUniform, material.SpecularStrength);
        shader.SetFloat(SpecularExponentUniform, material.SpecularExponent);

        // El shader no recibe la textura, sino el número de la unidad de la que leerla.
        GL.ActiveTexture(TextureUnit.Texture0 + TextureSlot);
        GL.BindTexture(TextureTarget.Texture2D, texture.Handle);
        shader.SetInt(TextureUniform, TextureSlot);
        GL.ActiveTexture(TextureUnit.Texture0 + EmissionTextureSlot);
        GL.BindTexture(TextureTarget.Texture2D, emissionTexture.Handle);
        shader.SetInt(EmissionTextureUniform, EmissionTextureSlot);
        GL.ActiveTexture(TextureUnit.Texture0 + TextureSlot);

        shader.SetVector3(EmissionUniform, material.Emission);
        shader.SetFloat(AlphaCutoffUniform, material.AlphaCutoff ?? -1f);
        shader.SetInt(DoubleSidedUniform, material.DoubleSided ? 1 : 0);

        // De doble cara: la de atrás no se descarta (y el shader le da la vuelta a la normal). Después, como siempre.
        if (material.DoubleSided)
        {
            GL.Disable(EnableCap.CullFace);
        }

        mesh.Draw();

        if (material.DoubleSided)
        {
            GL.Enable(EnableCap.CullFace);
        }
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
