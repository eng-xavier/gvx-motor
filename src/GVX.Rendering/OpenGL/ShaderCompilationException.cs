namespace GVX.Rendering.OpenGL;

/// <summary>
/// Un shader no compiló o no se pudo enlazar. El mensaje incluye el texto del driver,
/// que indica la línea del error (por ejemplo "ERROR: 0:12: ...").
/// </summary>
public sealed class ShaderCompilationException : Exception
{
    public ShaderCompilationException(string shaderName, string stage, string driverLog)
        : base($"Error en el shader '{shaderName}' (etapa: {stage}):{Environment.NewLine}{driverLog.Trim()}")
    {
        ShaderName = shaderName;
        Stage = stage;
        DriverLog = driverLog;
    }

    public string ShaderName { get; }

    public string Stage { get; }

    public string DriverLog { get; }
}
