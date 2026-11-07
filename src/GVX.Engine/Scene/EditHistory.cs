namespace GVX.Engine.Scene;

/// <summary>Un cambio ya hecho, con lo necesario para deshacerlo y volver a hacerlo.</summary>
public sealed class EditCommand
{
    private readonly Action _apply;
    private readonly Action _revert;

    /// <param name="description">Qué hace, para mostrarlo en el menú: "crear", "eliminar"...</param>
    /// <param name="apply">Vuelve a hacer el cambio.</param>
    /// <param name="revert">Lo deshace.</param>
    public EditCommand(string description, Action apply, Action revert)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(revert);

        Description = description;
        _apply = apply;
        _revert = revert;
    }

    public string Description { get; }

    internal void Apply() => _apply();

    internal void Revert() => _revert();
}

/// <summary>
/// Lo que se puede deshacer y rehacer. Son dos pilas: deshacer pasa un cambio de la primera a la segunda, y rehacer lo
/// devuelve. Un cambio nuevo vacía la segunda, porque lo deshecho ya no encaja con lo que hay.
/// </summary>
/// <remarks>
/// También sabe si hay cambios sin guardar. Cada cambio anotado recibe un número que no se repite, y ese número nombra
/// el estado en que deja la escena. Guardar recuerda el estado actual; si después se deshace y se rehace hasta volver a
/// él, no hay nada sin guardar. Un cambio nuevo siempre lleva un número nuevo, así que nunca se confunde con uno guardado.
/// </remarks>
public sealed class EditHistory
{
    /// <summary>Cambios que se recuerdan. Los más antiguos se olvidan: un objeto eliminado sigue ocupando memoria aquí.</summary>
    public const int MaxEntries = 200;

    private readonly List<Entry> _undo = [];
    private readonly List<Entry> _redo = [];

    // Último número dado a un estado.
    private long _lastState;

    // Estado al que se llega deshaciendo todo lo que se recuerda.
    private long _baseState;

    // Estado en el último guardado.
    private long _savedState;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Lo que desharía <see cref="Undo"/>, o <c>null</c> si no hay nada.</summary>
    public string? UndoDescription => CanUndo ? _undo[^1].Command.Description : null;

    /// <summary>Lo que rehará <see cref="Redo"/>, o <c>null</c> si no hay nada.</summary>
    public string? RedoDescription => CanRedo ? _redo[^1].Command.Description : null;

    /// <summary>Indica si la escena cambió desde el último <see cref="MarkSaved"/> o <see cref="Clear"/>.</summary>
    public bool HasUnsavedChanges => CurrentState != _savedState;

    private long CurrentState => CanUndo ? _undo[^1].State : _baseState;

    /// <summary>Anota un cambio que ya se hizo: aquí no se ejecuta.</summary>
    public void Record(EditCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _undo.Add(new Entry(command, ++_lastState));
        _redo.Clear();
        if (_undo.Count > MaxEntries)
        {
            // Ya no se puede volver a antes de este cambio: deshaciéndolo todo se llega a como quedó tras él.
            _baseState = _undo[0].State;
            _undo.RemoveAt(0);
        }
    }

    /// <returns><c>true</c> si había algo que deshacer.</returns>
    public bool Undo()
    {
        if (!CanUndo)
        {
            return false;
        }

        Entry entry = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        entry.Command.Revert();
        _redo.Add(entry);
        return true;
    }

    /// <returns><c>true</c> si había algo que rehacer.</returns>
    public bool Redo()
    {
        if (!CanRedo)
        {
            return false;
        }

        Entry entry = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        entry.Command.Apply();
        _undo.Add(entry);
        return true;
    }

    /// <summary>
    /// Olvida todo y toma lo que hay como punto de partida, sin cambios. Sirve para que lo que hay al empezar, al abrir una
    /// escena o al crear una nueva no se pueda deshacer.
    /// </summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _baseState = ++_lastState;
        _savedState = _baseState;
    }

    /// <summary>Anota que la escena se acaba de guardar tal como está.</summary>
    public void MarkSaved() => _savedState = CurrentState;

    // Un cambio y el número del estado en que deja la escena.
    private readonly record struct Entry(EditCommand Command, long State);
}
