using OpenTK.Graphics.OpenGL4;

namespace GVX.Rendering.OpenGL;

/// <summary>
/// Mide cuánto tarda la GPU en cada pasada, con consultas de tiempo de OpenGL (<c>GL_TIME_ELAPSED</c>). La GPU trabaja por
/// detrás de la CPU: la respuesta de un fotograma llega uno o dos después. Esperarla pararía el programa, así que cada pasada
/// tiene una consulta por cada uno de los últimos <see cref="FramesInFlight"/> fotogramas, y cada fotograma recoge solo las
/// respuestas que ya llegaron. Una que todavía no llegó se pierde (se cuenta en <see cref="Missed"/>).
/// </summary>
public sealed class GpuTimer : IDisposable
{
    /// <summary>Fotogramas cuyas consultas pueden estar esperando respuesta a la vez.</summary>
    public const int FramesInFlight = 4;

    private static readonly int PassCount = Enum.GetValues<RenderPass>().Length;

    private readonly int[] _queries;
    private readonly bool[] _issued;
    private int _frame = -1;
    private RenderPass? _open;
    private bool _disposed;

    public GpuTimer()
    {
        _queries = new int[FramesInFlight * PassCount];
        _issued = new bool[_queries.Length];
        GL.GenQueries(_queries.Length, _queries);
        GLResources.OnCreated(_queries.Length);
    }

    /// <summary>Respuestas que no habían llegado cuando hubo que reutilizar su consulta.</summary>
    public int Missed { get; private set; }

    /// <summary>
    /// Empieza un fotograma: recoge las respuestas de las consultas que va a reutilizar (las de hace
    /// <see cref="FramesInFlight"/> fotogramas) y entrega cada tiempo, en segundos, a <paramref name="onResult"/>.
    /// </summary>
    public void BeginFrame(Action<RenderPass, double> onResult)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(onResult);
        if (_open is not null)
        {
            throw new InvalidOperationException($"La medida de la pasada {_open} sigue abierta.");
        }

        _frame = (_frame + 1) % FramesInFlight;
        foreach (RenderPass pass in Enum.GetValues<RenderPass>())
        {
            int slot = Slot(pass);
            if (!_issued[slot])
            {
                continue;
            }

            _issued[slot] = false;
            GL.GetQueryObject(_queries[slot], GetQueryObjectParam.QueryResultAvailable, out int available);
            if (available == 0)
            {
                Missed++;
                continue;
            }

            GL.GetQueryObject(_queries[slot], GetQueryObjectParam.QueryResult, out long nanoseconds);
            onResult(pass, nanoseconds / 1e9);
        }
    }

    /// <summary>Empieza a medir una pasada. Solo puede haber una abierta: las medidas de tiempo de OpenGL no se anidan.</summary>
    public void Begin(RenderPass pass)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_frame < 0)
        {
            throw new InvalidOperationException("Falta llamar a BeginFrame.");
        }

        if (_open is not null)
        {
            throw new InvalidOperationException($"La medida de la pasada {_open} sigue abierta.");
        }

        int slot = Slot(pass);
        GL.BeginQuery(QueryTarget.TimeElapsed, _queries[slot]);
        _issued[slot] = true;
        _open = pass;
    }

    /// <summary>Termina la medida abierta.</summary>
    public void End()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_open is null)
        {
            throw new InvalidOperationException("No hay ninguna medida abierta.");
        }

        GL.EndQuery(QueryTarget.TimeElapsed);
        _open = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_open is not null)
        {
            GL.EndQuery(QueryTarget.TimeElapsed);
            _open = null;
        }

        GL.DeleteQueries(_queries.Length, _queries);
        GLResources.OnReleased(_queries.Length);
        _disposed = true;
    }

    private int Slot(RenderPass pass) =>
        Enum.IsDefined(pass)
            ? (_frame * PassCount) + (int)pass
            : throw new ArgumentOutOfRangeException(nameof(pass), pass, "Pasada desconocida.");
}
