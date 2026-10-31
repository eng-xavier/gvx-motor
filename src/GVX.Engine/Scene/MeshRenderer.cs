using GVX.Engine.Geometry;

namespace GVX.Engine.Scene;

/// <summary>Hace visible un objeto: indica qué malla se dibuja en su lugar. Rendering la lee y la sube a la GPU.</summary>
public sealed class MeshRenderer : Component
{
    public MeshRenderer(MeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        Mesh = mesh;
    }

    public MeshData Mesh { get; }
}
