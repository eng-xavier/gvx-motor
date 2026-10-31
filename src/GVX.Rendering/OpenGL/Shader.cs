using System.Numerics;
using GVX.Rendering.Shaders;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Programa de shaders en la GPU: un shader de vértices y uno de fragmentos, compilados y enlazados.
/// </summary>
public sealed class Shader : IDisposable
{
    private readonly int _program;
    private readonly Dictionary<string, int> _uniformLocations = new(StringComparer.Ordinal);
    private bool _disposed;

    private Shader(string name, int program)
    {
        Name = name;
        _program = program;
    }

    public string Name { get; }

    /// <summary>
    /// Compila los shaders embebidos "<paramref name="name"/>.vert" y "<paramref name="name"/>.frag".
    /// </summary>
    /// <exception cref="ShaderCompilationException">Si alguno no compila o no enlaza.</exception>
    public static Shader FromLibrary(string name) =>
        Compile(name, ShaderLibrary.Load(name + ".vert"), ShaderLibrary.Load(name + ".frag"));

    /// <exception cref="ShaderCompilationException">Si alguno no compila o no enlaza.</exception>
    public static Shader Compile(string name, string vertexSource, string fragmentSource)
    {
        int vertexShader = CompileStage(name, ShaderType.VertexShader, vertexSource);
        int fragmentShader;
        try
        {
            fragmentShader = CompileStage(name, ShaderType.FragmentShader, fragmentSource);
        }
        catch
        {
            GL.DeleteShader(vertexShader);
            throw;
        }

        int program = GL.CreateProgram();
        GL.AttachShader(program, vertexShader);
        GL.AttachShader(program, fragmentShader);
        GL.LinkProgram(program);

        // Una vez enlazado el programa, las etapas por separado ya no hacen falta.
        GL.DetachShader(program, vertexShader);
        GL.DetachShader(program, fragmentShader);
        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);

        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int linked);
        if (linked == 0)
        {
            string log = GL.GetProgramInfoLog(program);
            GL.DeleteProgram(program);
            throw new ShaderCompilationException(name, "enlace", log);
        }

        GLResources.OnCreated();
        return new Shader(name, program);
    }

    /// <summary>Activa este programa para los próximos dibujos.</summary>
    public void Use()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GL.UseProgram(_program);
    }

    /// <summary>
    /// Comprueba al arrancar que el shader tiene todos los uniforms que el código va a usar,
    /// para que un nombre mal escrito falle enseguida y no a mitad de un dibujo.
    /// </summary>
    /// <exception cref="MissingUniformException">Si falta alguno.</exception>
    public void RequireUniforms(params string[] names)
    {
        foreach (string name in names)
        {
            GetUniformLocation(name);
        }
    }

    /// <summary>Envía una matriz al shader. El shader debe estar activo (<see cref="Use"/>).</summary>
    /// <exception cref="MissingUniformException">Si el shader no tiene ese uniform.</exception>
    public void SetMatrix4(string name, Matrix4x4 value)
    {
        // System.Numerics guarda la matriz fila por fila y GLSL lee los 16 números columna por columna,
        // así que GLSL recibe la traspuesta. Es justo la que necesita, porque GLSL multiplica en el orden
        // contrario (M * v en lugar de v * M). Ver docs/CONCEPTS.md, sección 9.
        GL.UniformMatrix4(GetUniformLocation(name), 1, false, ref value.M11);
    }

    /// <summary>Envía un número entero al shader. El shader debe estar activo (<see cref="Use"/>).</summary>
    /// <exception cref="MissingUniformException">Si el shader no tiene ese uniform.</exception>
    public void SetInt(string name, int value) => GL.Uniform1(GetUniformLocation(name), value);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteProgram(_program);
        GLResources.OnReleased();
        _disposed = true;
    }

    private int GetUniformLocation(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_uniformLocations.TryGetValue(name, out int location))
        {
            location = GL.GetUniformLocation(_program, name);
            if (location < 0)
            {
                throw new MissingUniformException(Name, name);
            }

            _uniformLocations[name] = location;
        }

        return location;
    }

    private static int CompileStage(string name, ShaderType type, string source)
    {
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);

        GL.GetShader(shader, ShaderParameter.CompileStatus, out int compiled);
        if (compiled == 0)
        {
            string log = GL.GetShaderInfoLog(shader);
            GL.DeleteShader(shader);
            throw new ShaderCompilationException(name, StageName(type), log);
        }

        return shader;
    }

    private static string StageName(ShaderType type) => type switch
    {
        ShaderType.VertexShader => "vértices",
        ShaderType.FragmentShader => "fragmentos",
        _ => type.ToString(),
    };
}
