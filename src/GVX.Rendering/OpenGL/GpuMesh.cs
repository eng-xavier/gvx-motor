using GVX.Engine.Geometry;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Una malla subida a la GPU. Usa tres objetos de OpenGL:
/// <list type="bullet">
///   <item><b>VBO</b> (Vertex Buffer Object): los bytes de los vértices.</item>
///   <item><b>EBO</b> (Element Buffer Object): los índices que forman los triángulos o las líneas.</item>
///   <item><b>VAO</b> (Vertex Array Object): la "receta" para leer el VBO y qué EBO usar.</item>
/// </list>
/// </summary>
public sealed class GpuMesh : IDisposable
{
    // Deben coincidir con layout(location = N) en los shaders.
    public const int PositionAttribute = 0;
    public const int ColorAttribute = 1;
    public const int NormalAttribute = 2;
    public const int TexCoordAttribute = 3;

    private readonly int _vertexArray;
    private readonly int _vertexBuffer;
    private readonly int _elementBuffer;
    private readonly PrimitiveType _primitiveType;

    // Lo que ocupa en la GPU, para descontarlo al liberarla (ver GpuMemory).
    private readonly long _bytes;
    private bool _disposed;

    public GpuMesh(MeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        _primitiveType = ToPrimitiveType(mesh.Topology);

        // El VAO activo "graba" la configuración que se hace a continuación.
        _vertexArray = GL.GenVertexArray();
        GL.BindVertexArray(_vertexArray);

        _vertexBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vertexBuffer);
        GL.BufferData(
            BufferTarget.ArrayBuffer,
            mesh.VertexCount * Vertex.SizeInBytes,
            mesh.Vertices.ToArray(),
            BufferUsageHint.StaticDraw);

        _elementBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _elementBuffer);
        GL.BufferData(
            BufferTarget.ElementArrayBuffer,
            mesh.IndexCount * sizeof(uint),
            mesh.Indices.ToArray(),
            BufferUsageHint.StaticDraw);

        // Cómo leer cada vértice: 3 floats de posición desde el byte 0, 3 de color desde el byte 12, 3 de normal desde el
        // byte 24 y 2 de coordenadas de textura desde el byte 36, saltando 44 bytes (el tamaño de un vértice) para pasar
        // al siguiente. Un shader que no usa la normal o las coordenadas de textura las ignora.
        GL.VertexAttribPointer(PositionAttribute, 3, VertexAttribPointerType.Float, false, Vertex.SizeInBytes, Vertex.PositionOffset);
        GL.EnableVertexAttribArray(PositionAttribute);
        GL.VertexAttribPointer(ColorAttribute, 3, VertexAttribPointerType.Float, false, Vertex.SizeInBytes, Vertex.ColorOffset);
        GL.EnableVertexAttribArray(ColorAttribute);
        GL.VertexAttribPointer(NormalAttribute, 3, VertexAttribPointerType.Float, false, Vertex.SizeInBytes, Vertex.NormalOffset);
        GL.EnableVertexAttribArray(NormalAttribute);
        GL.VertexAttribPointer(TexCoordAttribute, 2, VertexAttribPointerType.Float, false, Vertex.SizeInBytes, Vertex.TexCoordOffset);
        GL.EnableVertexAttribArray(TexCoordAttribute);

        // Se desactiva primero el VAO para que conserve su EBO.
        GL.BindVertexArray(0);

        IndexCount = mesh.IndexCount;
        GLResources.OnCreated(3);
        _bytes = GpuMemory.MeshBytes(mesh.VertexCount, mesh.IndexCount);
        GpuMemory.Add(GpuMemoryKind.Meshes, _bytes);
    }

    public int IndexCount { get; }

    /// <summary>Traduce el tipo de malla del motor al tipo de figura que entiende OpenGL.</summary>
    public static PrimitiveType ToPrimitiveType(MeshTopology topology) => topology switch
    {
        MeshTopology.Triangles => PrimitiveType.Triangles,
        MeshTopology.Lines => PrimitiveType.Lines,
        _ => throw new ArgumentOutOfRangeException(nameof(topology), topology, "Tipo de malla desconocido."),
    };

    /// <summary>Dibuja la malla con el programa de shaders que esté activo.</summary>
    public void Draw()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GL.BindVertexArray(_vertexArray);
        GL.DrawElements(_primitiveType, IndexCount, DrawElementsType.UnsignedInt, 0);
        DrawCounter.Count(_primitiveType == PrimitiveType.Triangles, IndexCount);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteVertexArray(_vertexArray);
        GL.DeleteBuffer(_vertexBuffer);
        GL.DeleteBuffer(_elementBuffer);
        GLResources.OnReleased(3);
        GpuMemory.Remove(GpuMemoryKind.Meshes, _bytes);
        _disposed = true;
    }
}
