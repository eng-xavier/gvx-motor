using System.Numerics;
using GVX.Engine.Geometry;

namespace GVX.Engine.Models;

/// <summary>Una malla de un modelo: una o varias partes (primitivas), cada una con sus propios vértices.</summary>
/// <param name="Name">Nombre de la malla, para los objetos que la usan.</param>
/// <param name="Primitives">
/// Las partes, en el orden del archivo. Una que se descartó al leer (por ejemplo, de puntos) es <c>null</c>: así cada parte
/// conserva su número, que es lo que guarda la escena.
/// </param>
public sealed record ModelMesh(string Name, IReadOnlyList<MeshData?> Primitives);

/// <summary>Un nodo de un modelo: su nombre, dónde está respecto a su padre, qué malla dibuja y sus hijos.</summary>
/// <param name="Name">Nombre del nodo; ya cabe como nombre de un objeto.</param>
/// <param name="Position">Posición respecto al padre.</param>
/// <param name="Rotation">Rotación respecto al padre, de longitud 1.</param>
/// <param name="Scale">Escala respecto al padre.</param>
/// <param name="Mesh">Índice de su malla en <see cref="ModelData.Meshes"/>, o <c>null</c> si no dibuja nada.</param>
/// <param name="Children">Índices de sus hijos en <see cref="ModelData.Nodes"/>, en orden.</param>
public sealed record ModelNode(string Name, Vector3 Position, Quaternion Rotation, Vector3 Scale, int? Mesh, IReadOnlyList<int> Children);

/// <summary>
/// Un modelo leído de un archivo: sus mallas y su jerarquía de nodos, listo para convertirse en objetos de una escena
/// (ver <see cref="Scene.SceneEditor.ImportModel"/>). No cambia después de crearlo.
/// </summary>
public sealed class ModelData
{
    /// <param name="meshes">Las mallas.</param>
    /// <param name="nodes">Los nodos. Cada uno tiene como mucho un padre y no hay ciclos.</param>
    /// <param name="roots">Los nodos de primer nivel de la escena del modelo, en orden.</param>
    /// <param name="warnings">Lo que el archivo traía y no se usó (animaciones, cámaras...), explicado en español.</param>
    /// <exception cref="ArgumentException">Si algún índice apunta fuera o la jerarquía no es un árbol.</exception>
    public ModelData(IReadOnlyList<ModelMesh> meshes, IReadOnlyList<ModelNode> nodes, IReadOnlyList<int> roots, IReadOnlyList<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(meshes);
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(warnings);

        Meshes = [.. meshes];
        Nodes = [.. nodes];
        Roots = [.. roots];
        Warnings = [.. warnings];

        var parents = new int[Nodes.Count];
        Array.Fill(parents, -1);
        for (int i = 0; i < Nodes.Count; i++)
        {
            ModelNode node = Nodes[i];
            if (node.Mesh is int mesh && (mesh < 0 || mesh >= Meshes.Count))
            {
                throw new ArgumentException($"El nodo {i} usa la malla {mesh}, que no existe.", nameof(nodes));
            }

            foreach (int child in node.Children)
            {
                if (child < 0 || child >= Nodes.Count || child == i || parents[child] >= 0)
                {
                    throw new ArgumentException($"El nodo {i} tiene un hijo ({child}) que no existe, es él mismo o ya tiene padre.", nameof(nodes));
                }

                parents[child] = i;
            }
        }

        // Desde las raíces se tiene que llegar a cada nodo una sola vez: si no, hay un ciclo o una raíz repetida.
        var visited = new bool[Nodes.Count];
        var pending = new Stack<int>();
        foreach (int root in Roots)
        {
            if (root < 0 || root >= Nodes.Count || parents[root] >= 0)
            {
                throw new ArgumentException($"La raíz {root} no existe o tiene padre.", nameof(roots));
            }

            pending.Push(root);
        }

        while (pending.Count > 0)
        {
            int index = pending.Pop();
            if (visited[index])
            {
                throw new ArgumentException($"Al nodo {index} se llega dos veces.", nameof(roots));
            }

            visited[index] = true;
            foreach (int child in Nodes[index].Children)
            {
                pending.Push(child);
            }
        }
    }

    public IReadOnlyList<ModelMesh> Meshes { get; }

    public IReadOnlyList<ModelNode> Nodes { get; }

    public IReadOnlyList<int> Roots { get; }

    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Triángulos de todas las mallas, una vez cada una (aunque varios nodos usen la misma).</summary>
    public int TriangleCount => Meshes.Sum(mesh => mesh.Primitives.Sum(primitive => primitive?.TriangleCount ?? 0));
}
