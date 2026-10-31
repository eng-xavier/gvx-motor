namespace GVX.Engine;

/// <summary>
/// Identidad oficial del motor. Se usa en títulos de ventana, registros y documentación,
/// para que el nombre se escriba siempre igual en todo el proyecto.
/// </summary>
public static class EngineInfo
{
    /// <summary>Nombre oficial del motor. Se escribe GVX, sin Z.</summary>
    public const string Name = "GVX Motor";

    /// <summary>
    /// Versión actual del motor: 0.&lt;fase&gt;.&lt;subfase&gt; (la Fase 3A es 0.3.0, la 3B es 0.3.1 y la 4 es 0.4.0).
    /// </summary>
    public const string Version = "0.4.0";
}
