namespace GVX.Engine.Core;

/// <summary>
/// Media de la duración de los últimos fotogramas. Cada fotograma por separado varía tanto que, en pantalla,
/// la cifra no se podría leer.
/// </summary>
public sealed class FrameStats
{
    /// <summary>Número de fotogramas que se promedian por defecto.</summary>
    public const int DefaultWindowSize = 60;

    private readonly double[] _samples;
    private int _next;
    private double _total;

    public FrameStats(int windowSize = DefaultWindowSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSize);
        _samples = new double[windowSize];
    }

    /// <summary>Fotogramas que entran ahora mismo en la media.</summary>
    public int SampleCount { get; private set; }

    /// <summary>Duración media de un fotograma, en milisegundos; 0 si aún no hay datos.</summary>
    public double AverageMilliseconds => SampleCount > 0 ? _total / SampleCount * 1000.0 : 0.0;

    /// <summary>Fotogramas por segundo; 0 si aún no hay datos.</summary>
    public double FramesPerSecond => _total > 0.0 ? SampleCount / _total : 0.0;

    /// <summary>Añade la duración de un fotograma, en segundos. Los valores que no sean válidos se ignoran.</summary>
    public void AddFrame(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0.0)
        {
            return;
        }

        // Búfer circular: el dato nuevo ocupa el lugar del más antiguo, que deja de contar en el total.
        _total += seconds - _samples[_next];
        _samples[_next] = seconds;
        _next = (_next + 1) % _samples.Length;
        SampleCount = Math.Min(SampleCount + 1, _samples.Length);
    }
}
