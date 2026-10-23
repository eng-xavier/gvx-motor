using System.Runtime.InteropServices;
using GVX.Engine.Core;
using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Activa los mensajes de depuración de OpenGL (KHR_debug, en el núcleo desde OpenGL 4.3):
/// el driver avisa de errores y usos incorrectos en el momento en que ocurren.
/// </summary>
public static class GLDebug
{
    // OpenGL guarda solo un puntero nativo a esta función. Si no la guardáramos en un campo,
    // el recolector de basura de .NET podría liberarla y el driver llamaría a memoria inválida.
    private static DebugProc? s_callback;

    private static int s_errorCount;

    /// <summary>Número de errores que OpenGL ha informado desde que se activó la depuración.</summary>
    public static int ErrorCount => Volatile.Read(ref s_errorCount);

    /// <summary>Activa la depuración. Necesita un contexto OpenGL creado con la marca de depuración.</summary>
    public static void Enable()
    {
        s_callback = OnDebugMessage;
        GL.Enable(EnableCap.DebugOutput);
        // Síncrono: el mensaje llega dentro de la llamada que lo causó, así la pila de llamadas es útil.
        GL.Enable(EnableCap.DebugOutputSynchronous);
        GL.DebugMessageCallback(s_callback, IntPtr.Zero);
    }

    private static void OnDebugMessage(
        DebugSource source,
        DebugType type,
        int id,
        DebugSeverity severity,
        int length,
        IntPtr message,
        IntPtr userParam)
    {
        // Las notificaciones son informativas y muy frecuentes en algunos drivers.
        if (severity == DebugSeverity.DebugSeverityNotification)
        {
            return;
        }

        string text = Marshal.PtrToStringAnsi(message, length);
        string line = $"OpenGL [{source} / {type} / {severity}] #{id}: {text}";

        if (type is DebugType.DebugTypeError or DebugType.DebugTypeUndefinedBehavior)
        {
            Interlocked.Increment(ref s_errorCount);
            Log.Error(line);
        }
        else
        {
            Log.Warning(line);
        }
    }
}
