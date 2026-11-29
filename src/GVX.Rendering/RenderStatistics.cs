using GVX.Engine.Core;

namespace GVX.Rendering;

/// <summary>Las pasadas de un fotograma del editor, en el orden en que se dibujan.</summary>
public enum RenderPass
{
    /// <summary>El mapa de sombras (y su vista en gris, si el panel se ve).</summary>
    Shadows,

    /// <summary>La escena en su imagen: objetos, cuadrícula y resaltado.</summary>
    Scene,

    /// <summary>La interfaz, sobre la ventana.</summary>
    Interface,
}

/// <summary>Lo que dibujó una pasada: cuántas llamadas de dibujo y cuántos triángulos.</summary>
public readonly record struct PassCounts(int DrawCalls, long Triangles);

/// <summary>
/// Cuenta lo que se dibuja: cada llamada de dibujo y sus triángulos (las líneas no son triángulos). El editor lo recoge con
/// <see cref="Take"/> al terminar cada pasada. Solo se usa desde el hilo que dibuja.
/// </summary>
public static class DrawCounter
{
    private static int s_drawCalls;
    private static long s_triangles;

    /// <summary>Anota una llamada de dibujo de <paramref name="indexCount"/> índices, de triángulos o de líneas.</summary>
    public static void Count(bool triangles, int indexCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indexCount);

        s_drawCalls++;
        if (triangles)
        {
            s_triangles += indexCount / 3;
        }
    }

    /// <summary>Lo anotado desde la última vez, y vuelve a empezar de cero.</summary>
    public static PassCounts Take()
    {
        var counts = new PassCounts(s_drawCalls, s_triangles);
        s_drawCalls = 0;
        s_triangles = 0;
        return counts;
    }
}

/// <summary>
/// Lo que el panel Estadísticas cuenta de cada pasada: lo que dibujó en el último fotograma y su tiempo de GPU, como media
/// de los últimos fotogramas (cada uno por separado varía demasiado para leerlo).
/// </summary>
public sealed class RenderStatistics
{
    private static readonly int PassCount = Enum.GetValues<RenderPass>().Length;

    private readonly FrameStats[] _gpuTimes;
    private readonly PassCounts[] _counts = new PassCounts[PassCount];

    public RenderStatistics(int windowSize = FrameStats.DefaultWindowSize)
    {
        _gpuTimes = Enumerable.Range(0, PassCount).Select(_ => new FrameStats(windowSize)).ToArray();
    }

    /// <summary>Anota cuánto tardó la GPU en una pasada, en segundos.</summary>
    public void AddGpuTime(RenderPass pass, double seconds) => _gpuTimes[Index(pass)].AddFrame(seconds);

    /// <summary>Tiempo medio de GPU de una pasada, en milisegundos; 0 si aún no hay datos.</summary>
    public double GpuMilliseconds(RenderPass pass) => _gpuTimes[Index(pass)].AverageMilliseconds;

    /// <summary>Cuántos tiempos entran en la media de una pasada.</summary>
    public int GpuSamples(RenderPass pass) => _gpuTimes[Index(pass)].SampleCount;

    /// <summary>Lo que dibujó una pasada en el último fotograma.</summary>
    public PassCounts Counts(RenderPass pass) => _counts[Index(pass)];

    public void SetCounts(RenderPass pass, PassCounts counts) => _counts[Index(pass)] = counts;

    private static int Index(RenderPass pass) =>
        Enum.IsDefined(pass) ? (int)pass : throw new ArgumentOutOfRangeException(nameof(pass), pass, "Pasada desconocida.");
}
