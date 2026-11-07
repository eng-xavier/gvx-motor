namespace GVX.Engine.Scene;

/// <summary>Lo que se pide desde el menú Archivo o con sus atajos.</summary>
public enum DocumentCommand
{
    New,
    Open,
    Save,
    SaveAs,
    Exit,
}

/// <summary>Respuesta a "¿Guardar los cambios?".</summary>
public enum SaveChoice
{
    Save,
    DontSave,
    Cancel,
}

/// <summary>
/// Lo que <see cref="SceneDocument"/> necesita del editor: elegir archivos, leerlos y escribirlos, y preguntar al usuario.
/// Gracias a esto, la lógica de no perder trabajo se prueba sin ventanas ni archivos.
/// </summary>
public interface ISceneDocumentHost
{
    /// <summary>Pregunta dónde guardar.</summary>
    /// <param name="currentPath">El archivo actual, si lo hay, para proponerlo.</param>
    /// <returns>La ruta elegida, o <c>null</c> si el usuario canceló.</returns>
    string? ChooseSavePath(string? currentPath);

    /// <summary>Pregunta qué archivo abrir.</summary>
    /// <returns>La ruta elegida, o <c>null</c> si el usuario canceló.</returns>
    string? ChooseOpenPath();

    /// <summary>Guarda la escena en ese archivo.</summary>
    /// <returns><c>false</c> si no se pudo; el editor ya habrá explicado por qué.</returns>
    bool TrySave(string path);

    /// <summary>Carga ese archivo y, solo si todo fue bien, lo pone en lugar de la escena actual.</summary>
    /// <returns><c>false</c> si no se pudo; la escena actual no cambia y el editor ya habrá explicado por qué.</returns>
    bool TryOpen(string path);

    /// <summary>Pone una escena nueva, la misma que al arrancar, en lugar de la actual.</summary>
    void StartNewScene();

    /// <summary>Cierra el editor sin volver a preguntar.</summary>
    void Exit();

    /// <summary>
    /// Pregunta si se guardan los cambios. No espera la respuesta: llegará después con
    /// <see cref="SceneDocument.Answer"/>.
    /// </summary>
    void AskToSave(string sceneName);
}

/// <summary>
/// La escena como documento: de qué archivo salió, si tiene cambios sin guardar y qué hacer antes de perderlos. Abrir otra
/// escena, empezar una nueva o salir con cambios sin guardar primero pregunta; mientras se espera la respuesta, no se
/// atiende ninguna otra orden. Si se elige guardar y no se llega a guardar (se cancela o falla), no se sigue adelante.
/// </summary>
public sealed class SceneDocument
{
    /// <summary>Nombre que se muestra mientras la escena no se ha guardado nunca.</summary>
    public const string UntitledName = "Sin título";

    private readonly EditHistory _history;
    private readonly ISceneDocumentHost _host;

    /// <param name="history">El historial de la escena: dice si hay cambios desde el último guardado.</param>
    /// <param name="host">El editor, que elige, lee y escribe los archivos y pregunta al usuario.</param>
    public SceneDocument(EditHistory history, ISceneDocumentHost host)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(host);

        _history = history;
        _host = host;
    }

    /// <summary>El archivo de la escena, o <c>null</c> si nunca se guardó.</summary>
    public string? FilePath { get; private set; }

    /// <summary>El nombre del archivo, sin carpeta, o "Sin título".</summary>
    public string DisplayName => FilePath is null ? UntitledName : Path.GetFileName(FilePath);

    public bool HasUnsavedChanges => _history.HasUnsavedChanges;

    /// <summary>Título de la ventana: el nombre de la escena y un asterisco si tiene cambios sin guardar.</summary>
    public string Title => $"{EngineInfo.Name} - {DisplayName}{(HasUnsavedChanges ? "*" : string.Empty)}";

    /// <summary>La orden que espera la respuesta a "¿Guardar los cambios?", o <c>null</c> si no se espera nada.</summary>
    public DocumentCommand? PendingCommand { get; private set; }

    /// <summary>Atiende una orden del menú Archivo. Mientras se espera una respuesta, no hace nada.</summary>
    public void Execute(DocumentCommand command)
    {
        if (PendingCommand is not null)
        {
            return;
        }

        switch (command)
        {
            case DocumentCommand.Save:
                Save();
                break;

            case DocumentCommand.SaveAs:
                SaveAs();
                break;

            case DocumentCommand.New or DocumentCommand.Open or DocumentCommand.Exit:
                if (HasUnsavedChanges)
                {
                    PendingCommand = command;
                    _host.AskToSave(DisplayName);
                }
                else
                {
                    Continue(command);
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(command), command, "Orden desconocida.");
        }
    }

    /// <summary>Recibe la respuesta a "¿Guardar los cambios?" y, según ella, sigue con la orden o la abandona.</summary>
    public void Answer(SaveChoice choice)
    {
        if (!Enum.IsDefined(choice))
        {
            throw new ArgumentOutOfRangeException(nameof(choice), choice, "Respuesta desconocida.");
        }

        if (PendingCommand is not DocumentCommand command)
        {
            return;
        }

        PendingCommand = null;
        if (choice == SaveChoice.Cancel)
        {
            return;
        }

        // Si se eligió guardar y no se guardó (se canceló o falló), seguir perdería justo lo que se quería conservar.
        if (choice == SaveChoice.Save && !Save())
        {
            return;
        }

        Continue(command);
    }

    /// <summary>Guarda en el archivo actual o, si aún no tiene, pregunta dónde.</summary>
    /// <returns><c>true</c> si quedó guardada.</returns>
    public bool Save() => FilePath is string path ? SaveTo(path) : SaveAs();

    /// <summary>Pregunta dónde guardar y guarda allí.</summary>
    /// <returns><c>true</c> si quedó guardada.</returns>
    public bool SaveAs() => _host.ChooseSavePath(FilePath) is string path && SaveTo(path);

    /// <summary>
    /// Abre un archivo concreto sin preguntar por los cambios. Sirve para abrir la escena que se indica al arrancar,
    /// cuando aún no hay nada que perder.
    /// </summary>
    /// <returns><c>true</c> si se abrió.</returns>
    public bool OpenWithoutAsking(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!_host.TryOpen(path))
        {
            return false;
        }

        FilePath = path;
        return true;
    }

    private bool SaveTo(string path)
    {
        if (!_host.TrySave(path))
        {
            return false;
        }

        FilePath = path;
        _history.MarkSaved();
        return true;
    }

    private void Continue(DocumentCommand command)
    {
        switch (command)
        {
            case DocumentCommand.New:
                _host.StartNewScene();
                FilePath = null;
                break;

            case DocumentCommand.Open:
                if (_host.ChooseOpenPath() is string path)
                {
                    OpenWithoutAsking(path);
                }

                break;

            case DocumentCommand.Exit:
                _host.Exit();
                break;
        }
    }
}
