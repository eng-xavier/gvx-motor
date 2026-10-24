namespace GVX.Editor;

/// <summary>
/// Códigos con los que termina el editor. Permiten comprobar el resultado desde scripts y pruebas.
/// </summary>
internal static class ExitCodes
{
    /// <summary>El editor se cerró normalmente.</summary>
    public const int Success = 0;

    /// <summary>No se pudo crear la ventana, la GPU no cumple OpenGL 4.5 o un shader no compiló.</summary>
    public const int StartupFailed = 1;

    /// <summary>
    /// Problemas de OpenGL: errores informados por el driver (solo se detectan en Debug)
    /// o recursos de GPU que quedaron sin liberar al cerrar.
    /// </summary>
    public const int OpenGLErrors = 2;

    /// <summary>Los argumentos de la línea de comandos no son válidos.</summary>
    public const int InvalidArguments = 3;

    /// <summary>La prueba de humo (<c>--smoke-test</c>) no encontró la imagen esperada.</summary>
    public const int SmokeTestFailed = 4;
}
