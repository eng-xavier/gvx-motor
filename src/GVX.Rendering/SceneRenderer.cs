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

    public SceneRenderer(Renderer renderer, Shader shader)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(shader);

        _renderer = renderer;
        _shader = shader;
    }

    /// <summary>Número de mallas distintas que hay en la GPU.</summary>
    public int MeshCount => _meshes.Count;

    /// <summary>Dibuja en el destino activo cada objeto que tenga un <see cref="MeshRenderer"/>.</summary>
    public void Draw(GameScene scene, Camera camera)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        foreach (GameObject gameObject in scene.Objects)
        {
            if (gameObject.GetComponent<MeshRenderer>() is MeshRenderer meshRenderer)
            {
                _renderer.Draw(GetMesh(meshRenderer.Mesh), _shader, gameObject.Transform.LocalMatrix, camera);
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
