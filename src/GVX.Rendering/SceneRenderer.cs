using GVX.Engine.Geometry;
using GVX.Engine.Models;
using GVX.Engine.Scene;
using GVX.Rendering.OpenGL;

namespace GVX.Rendering;

/// <summary>
/// Dibuja los objetos de una escena. Cada malla se sube a la GPU la primera vez que hace falta y después se
/// reutiliza: cien cubos ocupan lo mismo en la GPU que uno. Las texturas, igual, mediante una <see cref="TextureCache"/>.
/// </summary>
public sealed class SceneRenderer : IDisposable
{
    private readonly Renderer _renderer;
    private readonly Shader _shader;
    private readonly TextureCache _textures;
    private readonly Dictionary<MeshData, GpuMesh> _meshes = [];
    private bool _disposed;

    // El material del cubo de un modelo perdido: el de siempre (el tablero de aviso pone el color).
    private static readonly Material Placeholder = new();

    /// <param name="renderer">El renderer.</param>
    /// <param name="shader">El shader con luz (<see cref="Renderer.LitShaderName"/>).</param>
    /// <param name="textures">De dónde sacar las texturas de los materiales. No se libera con este objeto: es de quien la creó.</param>
    public SceneRenderer(Renderer renderer, Shader shader, TextureCache textures)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(textures);

        _renderer = renderer;
        _shader = shader;
        _textures = textures;
    }

    /// <summary>Número de mallas distintas que hay en la GPU.</summary>
    public int MeshCount => _meshes.Count;

    /// <summary>
    /// Dibuja en el destino activo cada objeto que tenga un <see cref="MeshRenderer"/>, iluminado por las luces de la escena (o
    /// por la luz por defecto si no tiene ninguna) y con su material y su textura.
    /// </summary>
    public void Draw(GameScene scene, Camera camera)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(scene);

        IReadOnlyList<ActiveLight> lights = Lighting.Collect(scene, out _);
        Renderer.SetLighting(_shader, camera, scene.AmbientColor, lights);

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

                Texture2D texture = material.ModelTexture is ModelTextureReference modelTexture
                    ? _textures.Get(modelTexture)
                    : _textures.Get(material.TexturePath);
                Texture2D emission = _textures.Get(material.EmissionTexture);
                _renderer.DrawLit(GetMesh(meshRenderer.Mesh), _shader, gameObject.WorldMatrix, camera, material, texture, emission);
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
        _disposed = true;
    }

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
