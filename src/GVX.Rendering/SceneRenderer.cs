using GVX.Engine.Geometry;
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
                Material material = meshRenderer.Material;
                _renderer.DrawLit(
                    GetMesh(meshRenderer.Mesh),
                    _shader,
                    gameObject.WorldMatrix,
                    camera,
                    material,
                    _textures.Get(material.TexturePath));
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        foreach (GpuMesh mesh in _meshes.Values)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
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
