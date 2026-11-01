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
public sealed class EditHistory
{
    /// <summary>Cambios que se recuerdan. Los más antiguos se olvidan: un objeto eliminado sigue ocupando memoria aquí.</summary>
    public const int MaxEntries = 200;

    private readonly List<EditCommand> _undo = [];
    private readonly List<EditCommand> _redo = [];

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Lo que desharía <see cref="Undo"/>, o <c>null</c> si no hay nada.</summary>
    public string? UndoDescription => CanUndo ? _undo[^1].Description : null;

    /// <summary>Lo que rehará <see cref="Redo"/>, o <c>null</c> si no hay nada.</summary>
    public string? RedoDescription => CanRedo ? _redo[^1].Description : null;

    /// <summary>Anota un cambio que ya se hizo: aquí no se ejecuta.</summary>
    public void Record(EditCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _undo.Add(command);
        _redo.Clear();
        if (_undo.Count > MaxEntries)
        {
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

        EditCommand command = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        command.Revert();
        _redo.Add(command);
        return true;
    }

    /// <returns><c>true</c> si había algo que rehacer.</returns>
    public bool Redo()
    {
        if (!CanRedo)
        {
            return false;
        }

        EditCommand command = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        command.Apply();
        _undo.Add(command);
        return true;
    }

    /// <summary>Olvida todo. Sirve para que lo que hay al empezar no se pueda deshacer.</summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
