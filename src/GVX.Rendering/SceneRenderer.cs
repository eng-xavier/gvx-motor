using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Models;
using GVX.Engine.Scene;
using GVX.Rendering.OpenGL;

namespace GVX.Rendering;

/// <summary>
/// Dibuja los objetos de una escena. Cada malla se sube a la GPU la primera vez que hace falta y después se
/// reutiliza: cien cubos ocupan lo mismo en la GPU que uno. Las texturas, igual, mediante una <see cref="TextureCache"/>.
/// Antes de cada fotograma, <see cref="RenderShadows"/> dibuja el mapa de sombras de la luz que da sombra.
/// </summary>
public sealed class SceneRenderer : IDisposable
{
    private readonly Renderer _renderer;
    private readonly Shader _shader;
    private readonly Shader _shadowShader;
    private readonly TextureCache _textures;
    private readonly ShadowMap _shadowMap;
    private readonly Dictionary<MeshData, GpuMesh> _meshes = [];
    private bool _disposed;

    // El material del cubo de un modelo perdido: el de siempre (el tablero de aviso pone el color).
    private static readonly Material Placeholder = new();

    /// <param name="renderer">El renderer.</param>
    /// <param name="shader">El shader con luz (<see cref="Renderer.LitShaderName"/>).</param>
    /// <param name="shadowShader">El shader del mapa de sombras (<see cref="Renderer.ShadowShaderName"/>).</param>
    /// <param name="textures">De dónde sacar las texturas de los materiales. No se libera con este objeto: es de quien la creó.</param>
    /// <exception cref="FramebufferException">Si el driver no acepta el mapa de sombras.</exception>
    public SceneRenderer(Renderer renderer, Shader shader, Shader shadowShader, TextureCache textures)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(shadowShader);
        ArgumentNullException.ThrowIfNull(textures);

        _renderer = renderer;
        _shader = shader;
        _shadowShader = shadowShader;
        _textures = textures;
        _shadowMap = new ShadowMap(Shadows.MapSize);
    }

    /// <summary>Número de mallas distintas que hay en la GPU.</summary>
    public int MeshCount => _meshes.Count;

    /// <summary>La cámara de la luz con la que se dibujó el último mapa de sombras, o <c>null</c> si nada da sombra.</summary>
    public ShadowView? LastShadowView { get; private set; }

    /// <summary>
    /// Dibuja el mapa de sombras de la luz que da sombra (ver <see cref="Shadows"/>), abarcando todos los objetos. Deja
    /// activo el mapa: después hay que activar el destino de la escena. Si ninguna luz da sombra o no hay objetos, no dibuja.
    /// </summary>
    public void RenderShadows(GameScene scene)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(scene);

        LastShadowView = null;
        IReadOnlyList<ActiveLight> lights = Lighting.Collect(scene, out _);
        if (Shadows.CasterIndex(lights) is not int index || Shadows.SceneBounds(scene) is not (Vector3 min, Vector3 max))
        {
            return;
        }

        ShadowView view = Shadows.Fit(lights[index].Direction, min, max);
        _renderer.BeginShadowPass(_shadowMap);
        foreach (GameObject gameObject in scene.Objects)
        {
            if (gameObject.GetComponent<MeshRenderer>() is not MeshRenderer meshRenderer)
            {
                continue;
            }

            // Solo hace falta la imagen si recorta: así dibujar el mapa no descomprime imágenes que no se necesitan.
            bool placeholder = ModelPlaceholder.Is(meshRenderer.Mesh);
            Material material = placeholder ? Placeholder : meshRenderer.Material;
            Texture2D texture = material.AlphaCutoff is null ? _textures.White : TextureOf(material);
            _renderer.DrawShadowCaster(GetMesh(meshRenderer.Mesh), _shadowShader, gameObject.WorldMatrix, view.ViewProjection, material, texture);
        }

        _renderer.EndShadowPass();
        LastShadowView = view;
    }

    /// <summary>
    /// Copia el último mapa de sombras en la vista en gris (para el panel "Mapa de sombras"). Deja activa esa imagen.
    /// </summary>
    public void RenderShadowMapView(ShadowMapView view)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(view);

        view.Render(_shadowMap);
    }

    /// <summary>
    /// Dibuja en el destino activo cada objeto que tenga un <see cref="MeshRenderer"/>. En el modo
    /// <see cref="SceneViewMode.Shaded"/>, iluminado por las luces de la escena (o por la luz por defecto si no tiene
    /// ninguna), con su material y su textura, y con la sombra del último <see cref="RenderShadows"/>; los demás modos los
    /// describe <see cref="SceneViewMode"/>. Al terminar, los triángulos vuelven a dibujarse rellenos.
    /// </summary>
    public void Draw(GameScene scene, Camera camera, SceneViewMode mode = SceneViewMode.Shaded)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(scene);

        try
        {
            switch (mode)
            {
                case SceneViewMode.Shaded:
                    DrawObjects(scene, camera, Renderer.Shading.Lit, Vector3.Zero);
                    break;
                case SceneViewMode.Unlit:
                    DrawObjects(scene, camera, Renderer.Shading.Unlit, Vector3.Zero);
                    break;
                case SceneViewMode.Normals:
                    DrawObjects(scene, camera, Renderer.Shading.Normals, Vector3.Zero);
                    break;
                case SceneViewMode.Wireframe:
                    Renderer.SetWireframe(true);
                    DrawObjects(scene, camera, Renderer.Shading.Flat, Renderer.WireframeColor);
                    break;
                case SceneViewMode.ShadedWireframe:
                    // Las aristas encima: las caras rellenas ya están retiradas en profundidad (ver Renderer.BeginPass) y
                    // las líneas no, así que en el mismo sitio gana la línea.
                    DrawObjects(scene, camera, Renderer.Shading.Lit, Vector3.Zero);
                    Renderer.SetWireframe(true);
                    DrawObjects(scene, camera, Renderer.Shading.Flat, Renderer.WireOverlayColor);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, "Modo de vista desconocido.");
            }
        }
        finally
        {
            Renderer.SetWireframe(false);
        }
    }

    private void DrawObjects(GameScene scene, Camera camera, Renderer.Shading shading, Vector3 flatColor)
    {
        IReadOnlyList<ActiveLight> lights = Lighting.Collect(scene, out _);
        Renderer.SetLighting(_shader, camera, scene.AmbientColor, lights);
        Renderer.SetShadows(_shader, _shadowMap, LastShadowView, Shadows.CasterIndex(lights));
        Renderer.SetShading(_shader, shading, flatColor);

        foreach (GameObject gameObject in scene.Objects)
        {
            if (gameObject.GetComponent<MeshRenderer>() is MeshRenderer meshRenderer)
            {
                // Un objeto cuyo modelo no se pudo leer se ve como un cubo con la textura de aviso, tenga la que tenga, y sin
                // la emisión ni el recorte de su material (sus imágenes también son del modelo).
                Material material = meshRenderer.Material;
                if (ModelPlaceholder.Is(meshRenderer.Mesh))
                {
                    _renderer.DrawLit(GetMesh(meshRenderer.Mesh), _shader, gameObject.WorldMatrix, camera, Placeholder, _textures.Warning, _textures.White);
                    continue;
                }

                Texture2D emission = _textures.Get(material.EmissionTexture);
                _renderer.DrawLit(GetMesh(meshRenderer.Mesh), _shader, gameObject.WorldMatrix, camera, material, TextureOf(material), emission);
            }
        }
    }

    /// <summary>
    /// Libera todas las mallas de la GPU; se vuelven a subir cuando hagan falta. Se usa al cambiar de escena: las de los
    /// modelos de la anterior ya no se dibujarán.
    /// </summary>
    public void ForgetMeshes()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        foreach (GpuMesh mesh in _meshes.Values)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        ForgetMeshes();
        _shadowMap.Dispose();
        _disposed = true;
    }

    private Texture2D TextureOf(Material material) => material.ModelTexture is ModelTextureReference modelTexture
        ? _textures.Get(modelTexture)
        : _textures.Get(material.TexturePath);

    private GpuMesh GetMesh(MeshData mesh)
    {
        if (!_meshes.TryGetValue(mesh, out GpuMesh? gpuMesh))
        {
            gpuMesh = new GpuMesh(mesh);
            _meshes.Add(mesh, gpuMesh);
        }

        return gpuMesh;
    }
}
