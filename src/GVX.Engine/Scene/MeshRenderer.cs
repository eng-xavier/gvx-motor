using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Models;

namespace GVX.Engine.Scene;

/// <summary>Hace visible un objeto: indica qué malla se dibuja en su lugar. Rendering la lee y la sube a la GPU.</summary>
public sealed class MeshRenderer : Component
{
    /// <param name="mesh">La malla: una forma básica (<see cref="BuiltinMeshes"/>) o la de un modelo.</param>
    /// <param name="source">
    /// Si la malla sale de un modelo, de qué archivo y qué parte: es lo que se guarda en la escena. <c>null</c> para las
    /// formas básicas.
    /// </param>
    public MeshRenderer(MeshData mesh, ModelMeshReference? source = null)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        Mesh = mesh;
        Source = source;
    }

    public MeshData Mesh { get; }

    /// <summary>De qué modelo sale la malla, o <c>null</c> si es una forma básica.</summary>
    public ModelMeshReference? Source { get; }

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
