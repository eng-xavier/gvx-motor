using System.Numerics;
using GVX.Engine.Geometry;
using GVX.Engine.Imaging;

namespace GVX.Engine.Models;

/// <summary>Una malla de un modelo: una o varias partes (primitivas), cada una con sus propios vértices.</summary>
/// <param name="Name">Nombre de la malla, para los objetos que la usan.</param>
/// <param name="Primitives">
/// Las partes, en el orden del archivo. Una que se descartó al leer (por ejemplo, de puntos) es <c>null</c>: así cada parte
/// conserva su número, que es lo que guarda la escena.
/// </param>
/// <param name="Materials">
/// El material de cada parte (índice en <see cref="ModelData.Materials"/>), en el mismo orden; <c>null</c> si no tiene, y
/// toda la lista <c>null</c> si ninguna tiene.
/// </param>
public sealed record ModelMesh(string Name, IReadOnlyList<MeshData?> Primitives, IReadOnlyList<int?>? Materials = null)
{
    /// <summary>El material de una parte, o <c>null</c> si no tiene.</summary>
    public int? MaterialOf(int primitive) => Materials is not null && primitive < Materials.Count ? Materials[primitive] : null;
}

/// <summary>
/// Una imagen de un modelo, todavía comprimida (PNG o JPEG): se descomprime la primera vez que se dibuja. Las que el modelo
/// lleva dentro y las de archivos aparte se guardan igual.
/// </summary>
/// <param name="Name">Su nombre en el modelo, o "imagen N".</param>
/// <param name="Bytes">El archivo de la imagen; vacío si no se pudo leer.</param>
/// <param name="Problem">Por qué no se puede usar (el archivo falta, por ejemplo), o <c>null</c> si se puede.</param>
public sealed record ModelImage(string Name, ReadOnlyMemory<byte> Bytes, string? Problem = null);

/// <summary>Una textura de un modelo: qué imagen y cómo se lee (ver <see cref="TextureSampling"/>).</summary>
/// <param name="Image">Índice de la imagen en <see cref="ModelData.Images"/>, o <c>null</c> si el modelo no dice cuál (no se puede usar).</param>
/// <param name="Sampling">Repetición y filtro.</param>
public sealed record ModelTexture(int? Image, TextureSampling Sampling);

/// <summary>
/// El material de un modelo, ya traducido al del motor (Blinn-Phong): color, brillo, imagen, emisión, doble cara y
/// recorte. Los índices de textura son de <see cref="ModelData.Textures"/>.
/// </summary>
/// <param name="Name">Su nombre en el modelo.</param>
/// <param name="Color">Color base, de 0 a 1.</param>
/// <param name="Glossiness">Brillo, de 0 a 1 (lo contrario de la rugosidad de glTF).</param>
/// <param name="Texture">La imagen del color, o <c>null</c>.</param>
/// <param name="Emission">Luz propia, de 0 a 1: se suma al color iluminado.</param>
/// <param name="EmissionTexture">La imagen de la luz propia, o <c>null</c>.</param>
/// <param name="DoubleSided">Si se ven sus dos caras.</param>
/// <param name="AlphaCutoff">Recorte: lo que tenga menos opacidad no se dibuja; <c>null</c> si es opaco.</param>
public sealed record ModelMaterial(
    string Name,
    Vector3 Color,
    float Glossiness,
    int? Texture,
    Vector3 Emission,
    int? EmissionTexture,
    bool DoubleSided,
    float? AlphaCutoff);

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
    /// <param name="materials">Los materiales.</param>
    /// <param name="textures">Las texturas de los materiales.</param>
    /// <param name="images">Las imágenes de las texturas.</param>
    /// <exception cref="ArgumentException">Si algún índice apunta fuera o la jerarquía no es un árbol.</exception>
    public ModelData(
        IReadOnlyList<ModelMesh> meshes,
        IReadOnlyList<ModelNode> nodes,
        IReadOnlyList<int> roots,
        IReadOnlyList<string> warnings,
        IReadOnlyList<ModelMaterial>? materials = null,
        IReadOnlyList<ModelTexture>? textures = null,
        IReadOnlyList<ModelImage>? images = null)
    {
        ArgumentNullException.ThrowIfNull(meshes);
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(warnings);

        Meshes = [.. meshes];
        Nodes = [.. nodes];
        Roots = [.. roots];
        Warnings = [.. warnings];
        Materials = [.. materials ?? []];
        Textures = [.. textures ?? []];
        Images = [.. images ?? []];

        for (int i = 0; i < Textures.Count; i++)
        {
            if (Textures[i].Image is int image && (image < 0 || image >= Images.Count))
            {
                throw new ArgumentException($"La textura {i} usa la imagen {Textures[i].Image}, que no existe.", nameof(textures));
            }
        }

        for (int i = 0; i < Materials.Count; i++)
        {
            foreach (int? texture in new[] { Materials[i].Texture, Materials[i].EmissionTexture })
            {
                if (texture is int t && (t < 0 || t >= Textures.Count))
                {
                    throw new ArgumentException($"El material {i} usa la textura {t}, que no existe.", nameof(materials));
                }
            }
        }

        foreach (ModelMesh mesh in Meshes)
        {
            if (mesh.Materials is not null && mesh.Materials.Any(m => m is int index && (index < 0 || index >= Materials.Count)))
            {
                throw new ArgumentException($"La malla '{mesh.Name}' usa un material que no existe.", nameof(meshes));
            }
        }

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

    public IReadOnlyList<ModelMaterial> Materials { get; }

    public IReadOnlyList<ModelTexture> Textures { get; }

    public IReadOnlyList<ModelImage> Images { get; }

    /// <summary>Triángulos de todas las mallas, una vez cada una (aunque varios nodos usen la misma).</summary>
    public int TriangleCount => Meshes.Sum(mesh => mesh.Primitives.Sum(primitive => primitive?.TriangleCount ?? 0));
}
