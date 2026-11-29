namespace GVX.Rendering.OpenGL;

/// <summary>
/// Cuenta los objetos de GPU duraderos (programas de shaders, VAO, buffers, texturas, framebuffers, "samplers" y consultas
/// de tiempo) que se crean y se liberan. Al cerrar, ambas cifras deben coincidir: si no, algún objeto quedó sin liberar.
/// </summary>
public static class GLResources
{
    private static int s_created;
    private static int s_released;

    public static int Created => Volatile.Read(ref s_created);

    public static int Released => Volatile.Read(ref s_released);

    /// <summary>Objetos creados que todavía no se han liberado.</summary>
    public static int Alive => Created - Released;

    internal static void OnCreated(int count = 1) => Interlocked.Add(ref s_created, count);

    internal static void OnReleased(int count = 1) => Interlocked.Add(ref s_released, count);
}
