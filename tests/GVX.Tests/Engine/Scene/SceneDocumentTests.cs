using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class SceneDocumentTests
{
    private const string SavePath = @"C:\escenas\nivel.gvxscene";
    private const string OpenPath = @"C:\escenas\otra.gvxscene";

    /// <summary>
    /// Un editor de mentira: anota lo que se le pide y responde lo que diga cada prueba. Abrir y empezar una escena nueva
    /// vacían el historial, como hace el de verdad.
    /// </summary>
    private sealed class FakeHost(EditHistory history) : ISceneDocumentHost
    {
        public List<string> Calls { get; } = [];

        public string? PathToSave { get; set; } = SavePath;

        public string? PathToOpen { get; set; } = OpenPath;

        public bool SaveWorks { get; set; } = true;

        public bool OpenWorks { get; set; } = true;

        public string? ChooseSavePath(string? currentPath)
        {
            Calls.Add($"elegir dónde guardar ({currentPath ?? "nada"})");
            return PathToSave;
        }

        public string? ChooseOpenPath()
        {
            Calls.Add("elegir qué abrir");
            return PathToOpen;
        }

        public bool TrySave(string path)
        {
            Calls.Add($"guardar {path}");
            return SaveWorks;
        }

        public bool TryOpen(string path)
        {
            Calls.Add($"abrir {path}");
            if (OpenWorks)
            {
                history.Clear();
            }

            return OpenWorks;
        }

        public void StartNewScene()
        {
            Calls.Add("escena nueva");
            history.Clear();
        }

        public void Exit() => Calls.Add("salir");

        public void AskToSave(string sceneName) => Calls.Add($"preguntar por {sceneName}");
    }

    private static (SceneDocument Document, FakeHost Host, EditHistory History) Create()
    {
        var history = new EditHistory();
        var host = new FakeHost(history);
        return (new SceneDocument(history, host), host, history);
    }

    private static void MakeAChange(EditHistory history) => history.Record(new EditCommand("cambio", () => { }, () => { }));

    [Fact]
    public void ANewDocument_IsUntitledAndUnchanged()
    {
        (SceneDocument document, _, _) = Create();

        Assert.Null(document.FilePath);
        Assert.Equal("Sin título", document.DisplayName);
        Assert.Equal("GVX Motor - Sin título", document.Title);
        Assert.Null(document.PendingCommand);
    }

    [Fact]
    public void Title_ShowsAnAsterisk_WhileThereAreUnsavedChanges()
    {
        (SceneDocument document, _, EditHistory history) = Create();

        MakeAChange(history);

        Assert.Equal("GVX Motor - Sin título*", document.Title);
    }

    [Fact]
    public void Save_WithoutAFile_AsksWhere_AndRemembersIt()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);

        document.Execute(DocumentCommand.Save);

        Assert.Equal(["elegir dónde guardar (nada)", $"guardar {SavePath}"], host.Calls);
        Assert.Equal(SavePath, document.FilePath);
        Assert.Equal("nivel.gvxscene", document.DisplayName);
        Assert.False(document.HasUnsavedChanges);
        Assert.Equal("GVX Motor - nivel.gvxscene", document.Title);
    }

    [Fact]
    public void Save_WithAFile_DoesNotAskAgain()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        document.Execute(DocumentCommand.Save);
        MakeAChange(history);
        host.Calls.Clear();

        document.Execute(DocumentCommand.Save);

        Assert.Equal([$"guardar {SavePath}"], host.Calls);
        Assert.False(document.HasUnsavedChanges);
    }

    [Fact]
    public void SaveAs_AlwaysAsks_ProposingTheCurrentFile()
    {
        (SceneDocument document, FakeHost host, _) = Create();
        document.Execute(DocumentCommand.Save);
        host.PathToSave = OpenPath;
        host.Calls.Clear();

        document.Execute(DocumentCommand.SaveAs);

        Assert.Equal([$"elegir dónde guardar ({SavePath})", $"guardar {OpenPath}"], host.Calls);
        Assert.Equal(OpenPath, document.FilePath);
    }

    [Fact]
    public void CancellingTheSaveDialog_ChangesNothing()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        host.PathToSave = null;

        document.Execute(DocumentCommand.Save);

        Assert.Equal(["elegir dónde guardar (nada)"], host.Calls);
        Assert.Null(document.FilePath);
        Assert.True(document.HasUnsavedChanges);
    }

    [Fact]
    public void AFailedSave_KeepsTheChangesUnsaved_AndTheOldFile()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        document.Execute(DocumentCommand.Save);
        MakeAChange(history);
        host.SaveWorks = false;
        host.PathToSave = OpenPath;

        document.Execute(DocumentCommand.SaveAs);

        Assert.Equal(SavePath, document.FilePath);
        Assert.True(document.HasUnsavedChanges);
    }

    [Theory]
    [InlineData(DocumentCommand.New, "escena nueva")]
    [InlineData(DocumentCommand.Open, "elegir qué abrir")]
    [InlineData(DocumentCommand.Exit, "salir")]
    public void WithoutChanges_NothingIsAsked(DocumentCommand command, string firstCall)
    {
        (SceneDocument document, FakeHost host, _) = Create();

        document.Execute(command);

        Assert.Equal(firstCall, host.Calls[0]);
        Assert.DoesNotContain(host.Calls, call => call.StartsWith("preguntar", StringComparison.Ordinal));
        Assert.Null(document.PendingCommand);
    }

    [Theory]
    [InlineData(DocumentCommand.New)]
    [InlineData(DocumentCommand.Open)]
    [InlineData(DocumentCommand.Exit)]
    public void WithChanges_ItAsksFirst_AndDoesNothingElse(DocumentCommand command)
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);

        document.Execute(command);

        Assert.Equal(["preguntar por Sin título"], host.Calls);
        Assert.Equal(command, document.PendingCommand);
    }

    [Fact]
    public void Cancel_AbandonsTheCommand()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        document.Execute(DocumentCommand.Exit);

        document.Answer(SaveChoice.Cancel);

        Assert.Equal(["preguntar por Sin título"], host.Calls);
        Assert.Null(document.PendingCommand);
        Assert.True(document.HasUnsavedChanges);
    }

    [Fact]
    public void DontSave_GoesOn_WithoutSaving()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        document.Execute(DocumentCommand.Exit);

        document.Answer(SaveChoice.DontSave);

        Assert.Equal(["preguntar por Sin título", "salir"], host.Calls);
    }

    [Fact]
    public void Save_SavesFirst_AndThenGoesOn()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        document.Execute(DocumentCommand.Exit);

        document.Answer(SaveChoice.Save);

        Assert.Equal(["preguntar por Sin título", "elegir dónde guardar (nada)", $"guardar {SavePath}", "salir"], host.Calls);
    }

    [Fact]
    public void Save_ThatIsCancelled_DoesNotGoOn()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        host.PathToSave = null;
        document.Execute(DocumentCommand.Exit);

        document.Answer(SaveChoice.Save);

        Assert.DoesNotContain("salir", host.Calls);
        Assert.True(document.HasUnsavedChanges);
    }

    [Fact]
    public void Save_ThatFails_DoesNotGoOn()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        host.SaveWorks = false;
        document.Execute(DocumentCommand.New);

        document.Answer(SaveChoice.Save);

        Assert.DoesNotContain("escena nueva", host.Calls);
        Assert.True(document.HasUnsavedChanges);
    }

    [Fact]
    public void WhileWaitingForAnAnswer_OtherCommandsAreIgnored()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        document.Execute(DocumentCommand.Open);

        document.Execute(DocumentCommand.New);
        document.Execute(DocumentCommand.Save);
        document.Execute(DocumentCommand.Exit);

        Assert.Equal(["preguntar por Sin título"], host.Calls);
        Assert.Equal(DocumentCommand.Open, document.PendingCommand);
    }

    [Fact]
    public void AnAnswerWithoutAQuestion_IsIgnored()
    {
        (SceneDocument document, FakeHost host, _) = Create();

        document.Answer(SaveChoice.DontSave);

        Assert.Empty(host.Calls);
    }

    [Fact]
    public void Open_RemembersTheFile_AndLeavesNoChanges()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);
        document.Execute(DocumentCommand.Open);

        document.Answer(SaveChoice.DontSave);

        Assert.Equal(["preguntar por Sin título", "elegir qué abrir", $"abrir {OpenPath}"], host.Calls);
        Assert.Equal(OpenPath, document.FilePath);
        Assert.False(document.HasUnsavedChanges);
    }

    [Fact]
    public void Open_Cancelled_KeepsTheCurrentFile()
    {
        (SceneDocument document, FakeHost host, _) = Create();
        document.Execute(DocumentCommand.Save);
        host.PathToOpen = null;

        document.Execute(DocumentCommand.Open);

        Assert.Equal(SavePath, document.FilePath);
        Assert.DoesNotContain(host.Calls, call => call.StartsWith("abrir", StringComparison.Ordinal));
    }

    [Fact]
    public void Open_ThatFails_KeepsTheCurrentFile()
    {
        (SceneDocument document, FakeHost host, _) = Create();
        document.Execute(DocumentCommand.Save);
        host.OpenWorks = false;

        document.Execute(DocumentCommand.Open);

        Assert.Equal(SavePath, document.FilePath);
    }

    [Fact]
    public void New_ForgetsTheFile()
    {
        (SceneDocument document, _, _) = Create();
        document.Execute(DocumentCommand.Save);

        document.Execute(DocumentCommand.New);

        Assert.Null(document.FilePath);
        Assert.Equal("GVX Motor - Sin título", document.Title);
    }

    [Fact]
    public void OpenWithoutAsking_OpensEvenWithChanges()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        MakeAChange(history);

        Assert.True(document.OpenWithoutAsking(OpenPath));

        Assert.Equal([$"abrir {OpenPath}"], host.Calls);
        Assert.Equal(OpenPath, document.FilePath);
    }

    [Fact]
    public void TheQuestion_NamesTheFile()
    {
        (SceneDocument document, FakeHost host, EditHistory history) = Create();
        document.Execute(DocumentCommand.Save);
        MakeAChange(history);
        host.Calls.Clear();

        document.Execute(DocumentCommand.Exit);

        Assert.Equal(["preguntar por nivel.gvxscene"], host.Calls);
    }

    [Fact]
    public void UnknownValues_AreRejected()
    {
        (SceneDocument document, _, _) = Create();

        Assert.Throws<ArgumentOutOfRangeException>(() => document.Execute((DocumentCommand)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Answer((SaveChoice)99));
    }
}
