using System.Globalization;

namespace GVX.Engine.Core;

/// <summary>Gravedad de un mensaje del registro.</summary>
public enum LogLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>
/// Registro de mensajes del motor. Escribe en la consola con hora y nivel,
/// por ejemplo: <c>[14:05:09.123] [INFO] Ventana creada</c>, y guarda las últimas líneas en <see cref="History"/>
/// para mostrarlas dentro del editor.
/// </summary>
public static class Log
{
    // Los mensajes pueden llegar desde varios hilos (por ejemplo, el driver de OpenGL);
    // el candado evita que dos líneas se mezclen en la consola.
    private static readonly Lock WriteLock = new();

    /// <summary>Las últimas líneas escritas, para el panel Consola del editor.</summary>
    public static LogHistory History { get; } = new();

    public static void Info(string message) => Write(LogLevel.Info, message);

    public static void Warning(string message) => Write(LogLevel.Warning, message);

    public static void Error(string message) => Write(LogLevel.Error, message);

    /// <summary>Construye el texto de una línea del registro. Es público para poder probarlo.</summary>
    public static string Format(DateTime time, LogLevel level, string message)
    {
        string timeText = time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        return $"[{timeText}] [{LevelTag(level)}] {message}";
    }

    private static string LevelTag(LogLevel level) => level switch
    {
        LogLevel.Info => "INFO",
        LogLevel.Warning => "AVISO",
        LogLevel.Error => "ERROR",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };

    private static void Write(LogLevel level, string message)
    {
        DateTime now = DateTime.Now;
        string line = Format(now, level, message);
        TextWriter output = level == LogLevel.Error ? Console.Error : Console.Out;

        lock (WriteLock)
        {
            output.WriteLine(line);
            History.Add(new LogEntry(now, level, message));
        }
    }
}
