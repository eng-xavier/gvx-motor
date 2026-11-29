using System.Numerics;
using GVX.Rendering.OpenGL;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering;

/// <summary>
/// Dibuja la interfaz en 2D sobre la escena: triángulos con textura y transparencia, cada grupo con su propio
/// recorte. No sabe qué biblioteca genera esos triángulos: recibe direcciones de memoria y números.
/// </summary>
public sealed class UiRenderer : IDisposable
{
    /// <summary>Nombres de los uniforms del shader de interfaz. Deben coincidir con el GLSL.</summary>
    public const string ProjectionUniform = "u_Projection";
    public const string TextureUniform = "u_Texture";

    /// <summary>Nombre del shader de interfaz en la biblioteca de shaders.</summary>
    public const string ShaderName = "ui";

    /// <summary>Uniforms que necesita el shader de interfaz.</summary>
    public static IReadOnlyList<string> RequiredUniforms { get; } = [ProjectionUniform, TextureUniform];

    // Deben coincidir con layout(location = N) en ui.vert.
    private const int PositionAttribute = 0;
    private const int TexCoordAttribute = 1;
    private const int ColorAttribute = 2;

    // La textura siempre se lee de la primera unidad.
    private const int TextureSlot = 0;

    private readonly Shader _shader;
    private readonly int _vertexArray;
    private readonly int _vertexBuffer;
    private readonly int _elementBuffer;
    private int _framebufferHeight;
    private bool _disposed;

    /// <exception cref="ShaderCompilationException">Si el shader de interfaz no compila.</exception>
    /// <exception cref="MissingUniformException">Si al shader le falta algún uniform.</exception>
    public UiRenderer()
    {
        _shader = Shader.FromLibrary(ShaderName);
        try
        {
            _shader.RequireUniforms([.. RequiredUniforms]);
        }
        catch
        {
            _shader.Dispose();
            throw;
        }

        _vertexArray = GL.GenVertexArray();
        GL.BindVertexArray(_vertexArray);

        _vertexBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vertexBuffer);
        _elementBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _elementBuffer);

        GL.VertexAttribPointer(PositionAttribute, 2, VertexAttribPointerType.Float, false, UiVertex.SizeInBytes, UiVertex.PositionOffset);
        GL.EnableVertexAttribArray(PositionAttribute);
        GL.VertexAttribPointer(TexCoordAttribute, 2, VertexAttribPointerType.Float, false, UiVertex.SizeInBytes, UiVertex.TexCoordOffset);
        GL.EnableVertexAttribArray(TexCoordAttribute);

        // El color son 4 bytes de 0 a 255: "normalizado" hace que el shader los reciba de 0 a 1.
        GL.VertexAttribPointer(ColorAttribute, 4, VertexAttribPointerType.UnsignedByte, true, UiVertex.SizeInBytes, UiVertex.ColorOffset);
        GL.EnableVertexAttribArray(ColorAttribute);

        GL.BindVertexArray(0);
        GLResources.OnCreated(3);
    }

    /// <summary>
    /// Matriz que lleva los píxeles de ventana (origen arriba a la izquierda, Y hacia abajo) a coordenadas
    /// normalizadas de OpenGL.
    /// </summary>
    public static Matrix4x4 CreateProjection(Vector2 displaySize) =>
        Matrix4x4.CreateOrthographicOffCenter(0f, displaySize.X, displaySize.Y, 0f, -1f, 1f);

    /// <summary>
    /// Convierte un recorte (izquierda, arriba, derecha, abajo) con el origen arriba a la izquierda en el
    /// rectángulo que espera OpenGL, con el origen abajo a la izquierda.
    /// </summary>
    /// <returns><c>false</c> si el recorte está vacío y no hay nada que dibujar.</returns>
    public static bool TryGetScissor(Vector4 clipRect, int framebufferHeight, out ScissorRect scissor)
    {
        int width = (int)(clipRect.Z - clipRect.X);
        int height = (int)(clipRect.W - clipRect.Y);

        if (width <= 0 || height <= 0)
        {
            scissor = default;
            return false;
        }

        scissor = new ScissorRect((int)clipRect.X, framebufferHeight - (int)clipRect.W, width, height);
        return true;
    }

    /// <summary>
    /// Prepara el dibujo de la interfaz: transparencia y recorte activados; profundidad y descarte de caras
    /// desactivados, porque la interfaz siempre queda por encima y sus triángulos no tienen un orden fijo.
    /// </summary>
    public void Begin(Vector2 displaySize, int framebufferHeight)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _framebufferHeight = framebufferHeight;

        GL.Enable(EnableCap.Blend);
        GL.BlendEquation(BlendEquationMode.FuncAdd);
        GL.BlendFuncSeparate(
            BlendingFactorSrc.SrcAlpha,
            BlendingFactorDest.OneMinusSrcAlpha,
            BlendingFactorSrc.One,
            BlendingFactorDest.OneMinusSrcAlpha);
        GL.Disable(EnableCap.CullFace);
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.ScissorTest);

        _shader.Use();
        _shader.SetMatrix4(ProjectionUniform, CreateProjection(displaySize));
        _shader.SetInt(TextureUniform, TextureSlot);

        GL.ActiveTexture(TextureUnit.Texture0 + TextureSlot);
        GL.BindVertexArray(_vertexArray);
    }

    /// <summary>
    /// Sube a la GPU un grupo de vértices (con la disposición de <see cref="UiVertex"/>) y sus índices de 16 bits.
    /// </summary>
    public void Upload(IntPtr vertices, int vertexCount, IntPtr indices, int indexCount)
    {
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vertexBuffer);
        GL.BufferData(BufferTarget.ArrayBuffer, vertexCount * UiVertex.SizeInBytes, vertices, BufferUsageHint.StreamDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _elementBuffer);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indexCount * sizeof(ushort), indices, BufferUsageHint.StreamDraw);
    }

    /// <summary>Dibuja una parte de lo último que se subió, con una textura y un recorte en píxeles de imagen.</summary>
    public void Draw(int textureHandle, Vector4 clipRect, int indexCount, int indexOffset, int vertexOffset)
    {
        if (!TryGetScissor(clipRect, _framebufferHeight, out ScissorRect scissor))
        {
            return;
        }

        GL.Scissor(scissor.X, scissor.Y, scissor.Width, scissor.Height);
        GL.BindTexture(TextureTarget.Texture2D, textureHandle);
        GL.DrawElementsBaseVertex(
            PrimitiveType.Triangles,
            indexCount,
            DrawElementsType.UnsignedShort,
            indexOffset * sizeof(ushort),
            vertexOffset);
        DrawCounter.Count(triangles: true, indexCount);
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
        _shader.Dispose();
        _disposed = true;
    }
}
