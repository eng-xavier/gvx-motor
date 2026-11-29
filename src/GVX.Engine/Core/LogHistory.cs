namespace GVX.Engine.Core;

/// <summary>Una línea del registro: cuándo, de qué gravedad y qué dice.</summary>
public readonly record struct LogEntry(DateTime Time, LogLevel Level, string Message);

/// <summary>
/// Las últimas líneas del registro, en memoria, para mostrarlas dentro del editor (el panel Consola). Guarda como mucho
/// <see cref="Capacity"/>: cuando se llena, cada línea nueva ocupa el lugar de la más antigua. Se puede usar desde varios
/// hilos a la vez (el driver de OpenGL escribe en el registro desde el suyo).
/// </summary>
public sealed class LogHistory
{
    /// <summary>Líneas que se guardan por defecto.</summary>
    public const int DefaultCapacity = 1000;

    private readonly Lock _lock = new();
    private readonly LogEntry[] _entries;
    private int _start;
    private int _count;
    private long _version;
    private long _dropped;

    public LogHistory(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _entries = new LogEntry[capacity];
    }

    /// <summary>Cuántas líneas se guardan como mucho.</summary>
    public int Capacity => _entries.Length;

    /// <summary>Líneas guardadas ahora mismo.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _count;
            }
        }
    }

    /// <summary>Líneas que se perdieron por falta de sitio desde la última vez que se vació.</summary>
    public long Dropped
    {
        get
        {
            lock (_lock)
            {
                return _dropped;
            }
        }
    }

    /// <summary>
    /// Cambia cada vez que se añade una línea o se vacía: quien muestra las líneas solo tiene que copiarlas de nuevo si cambió.
    /// </summary>
    public long Version
    {
        get
        {
            lock (_lock)
            {
                return _version;
            }
        }
    }

    public void Add(LogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry.Message);

        lock (_lock)
        {
            if (_count < _entries.Length)
            {
                _entries[(_start + _count) % _entries.Length] = entry;
                _count++;
            }
            else
            {
                // Lleno: la nueva ocupa el lugar de la más antigua, que pasa a ser la siguiente.
                _entries[_start] = entry;
                _start = (_start + 1) % _entries.Length;
                _dropped++;
            }

            _version++;
        }
    }

    /// <summary>Una copia de las líneas guardadas, de la más antigua a la más reciente.</summary>
    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_lock)
        {
            var copy = new LogEntry[_count];
            for (int i = 0; i < _count; i++)
            {
                copy[i] = _entries[(_start + i) % _entries.Length];
            }

            return copy;
        }
    }

    /// <summary>Olvida todas las líneas guardadas.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            Array.Clear(_entries);
            _start = 0;
            _count = 0;
            _dropped = 0;
            _version++;
        }
    }
}

/// <summary>Qué gravedades muestra el panel Consola.</summary>
public readonly record struct ConsoleFilter(bool Info, bool Warnings, bool Errors)
{
    /// <summary>Todas las gravedades.</summary>
    public static ConsoleFilter All { get; } = new(true, true, true);

    /// <summary>Indica si una línea de esa gravedad se muestra.</summary>
    public bool Shows(LogLevel level) => level switch
    {
        LogLevel.Info => Info,
        LogLevel.Warning => Warnings,
        LogLevel.Error => Errors,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };

    /// <summary>Las líneas que se muestran, en el mismo orden.</summary>
    public IReadOnlyList<LogEntry> Apply(IEnumerable<LogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ConsoleFilter filter = this;
        return entries.Where(entry => filter.Shows(entry.Level)).ToArray();
    }
}
