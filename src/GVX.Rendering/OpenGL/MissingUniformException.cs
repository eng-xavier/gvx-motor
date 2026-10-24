namespace GVX.Rendering.OpenGL;

/// <summary>
/// El código C# pidió un uniform que el shader no tiene: el nombre no coincide o el compilador
/// del driver lo eliminó porque no se usa.
/// </summary>
public sealed class MissingUniformException : Exception
{
    public MissingUniformException(string shaderName, string uniformName)
        : base($"El shader '{shaderName}' no tiene el uniform '{uniformName}' " +
               "(nombre distinto en GLSL y en C#, o el uniform no se usa y el driver lo eliminó).")
    {
        ShaderName = shaderName;
        UniformName = uniformName;
    }

    public string ShaderName { get; }

    public string UniformName { get; }
}
