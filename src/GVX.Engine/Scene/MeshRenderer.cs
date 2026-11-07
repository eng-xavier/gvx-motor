using System.Numerics;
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

    /// <summary>Cómo responde la superficie a la luz. Cada objeto tiene el suyo: cambiarlo no afecta a otros.</summary>
    public Material Material { get; } = new();

    /// <summary>
    /// Matriz que convierte un cubo de arista 1 centrado en el origen en la caja que envuelve a la malla, en el lugar
    /// del mundo donde está el objeto. Sirve para dibujar el resaltado del objeto seleccionado.
    /// </summary>
    public Matrix4x4 BoundsMatrix
    {
        get
        {
            Vector3 size = Mesh.BoundsMax - Mesh.BoundsMin;
            Vector3 center = (Mesh.BoundsMax + Mesh.BoundsMin) / 2f;
            Matrix4x4 world = Owner?.WorldMatrix ?? Matrix4x4.Identity;
            return Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(center) * world;
        }
    }
}
