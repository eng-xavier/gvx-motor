using GVX.Engine.Geometry;
using GVX.Engine.Scene;
using GVX.Rendering.OpenGL;

namespace GVX.Rendering;

/// <summary>
/// Dibuja los objetos de una escena. Cada malla se sube a la GPU la primera vez que hace falta y después se
/// reutiliza: cien cubos ocupan lo mismo en la GPU que uno.
/// </summary>
public sealed class SceneRenderer : IDisposable
{
    private readonly Renderer _renderer;
    private readonly Shader _shader;
    private readonly Dictionary<MeshData, GpuMesh> _meshes = [];
    private bool _disposed;

    /// <param name="renderer">El renderer.</param>
    /// <param name="shader">El shader con luz (<see cref="Renderer.LitShaderName"/>).</param>
    public SceneRenderer(Renderer renderer, Shader shader)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(shader);

        _renderer = renderer;
        _shader = shader;
    }

    /// <summary>Número de mallas distintas que hay en la GPU.</summary>
    public int MeshCount => _meshes.Count;

    /// <summary>
    /// Dibuja en el destino activo cada objeto que tenga un <see cref="MeshRenderer"/>, iluminado por las luces de la escena (o
    /// por la luz por defecto si no tiene ninguna) y con su material.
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
                _renderer.DrawLit(GetMesh(meshRenderer.Mesh), _shader, gameObject.WorldMatrix, camera, meshRenderer.Material);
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
