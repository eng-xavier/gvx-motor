namespace GVX.Editor;

/// <summary>
/// Códigos con los que termina el editor. Permiten comprobar el resultado desde scripts y pruebas.
/// </summary>
internal static class ExitCodes
{
    /// <summary>El editor se cerró normalmente.</summary>
    public const int Success = 0;

    /// <summary>No se pudo crear la ventana o la GPU no cumple OpenGL 4.5.</summary>
    public const int StartupFailed = 1;

    /// <summary>OpenGL informó errores durante la ejecución (solo se detectan en Debug).</summary>
    public const int OpenGLErrors = 2;

    /// <summary>Los argumentos de la línea de comandos no son válidos.</summary>
    public const int InvalidArguments = 3;
}
