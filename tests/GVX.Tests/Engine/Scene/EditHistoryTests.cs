using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class EditHistoryTests
{
    // Un cambio de prueba: suma y resta sobre un contador, como si fuera un valor de la escena.
    private sealed class Counter
    {
        public int Value { get; set; }

        public EditCommand Add(int amount, string description = "sumar")
        {
            Value += amount;
            return new EditCommand(description, () => Value += amount, () => Value -= amount);
        }
    }

    [Fact]
    public void New_HasNothingToDo()
    {
        var history = new EditHistory();

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Null(history.UndoDescription);
        Assert.Null(history.RedoDescription);
        Assert.False(history.Undo());
        Assert.False(history.Redo());
    }

    [Fact]
    public void Record_DoesNotRunTheCommand()
    {
        var history = new EditHistory();
        int runs = 0;

        history.Record(new EditCommand("cambio", () => runs++, () => runs++));

        Assert.Equal(0, runs);
        Assert.True(history.CanUndo);
    }

    [Fact]
    public void Undo_AndRedo_GoBackAndForth()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(5));

        Assert.True(history.Undo());
        Assert.Equal(0, counter.Value);
        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);

        Assert.True(history.Redo());
        Assert.Equal(5, counter.Value);
        Assert.True(history.CanUndo);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void Undo_GoesFromTheLastToTheFirst()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1));
        history.Record(counter.Add(10));
        history.Record(counter.Add(100));

        history.Undo();
        Assert.Equal(11, counter.Value);
        history.Undo();
        Assert.Equal(1, counter.Value);
        history.Redo();
        Assert.Equal(11, counter.Value);
    }

    [Fact]
    public void Descriptions_SayWhatComesNext()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1, "primero"));
        history.Record(counter.Add(1, "segundo"));

        Assert.Equal("segundo", history.UndoDescription);

        history.Undo();

        Assert.Equal("primero", history.UndoDescription);
        Assert.Equal("segundo", history.RedoDescription);
    }

    [Fact]
    public void Record_AfterUndo_ForgetsWhatWasUndone()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1));
        history.Undo();

        history.Record(counter.Add(10));

        Assert.False(history.CanRedo);
        Assert.False(history.Redo());
        Assert.Equal(10, counter.Value);
    }

    [Fact]
    public void Clear_ForgetsEverything()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1));
        history.Record(counter.Add(1));
        history.Undo();

        history.Clear();

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void TheOldestChanges_AreForgottenAtTheLimit()
    {
        var counter = new Counter();
        var history = new EditHistory();
        for (int i = 0; i < EditHistory.MaxEntries + 5; i++)
        {
            history.Record(counter.Add(1));
        }

        int undone = 0;
        while (history.Undo())
        {
            undone++;
        }

        Assert.Equal(EditHistory.MaxEntries, undone);
        Assert.Equal(5, counter.Value);
    }

    [Fact]
    public void New_HasNoUnsavedChanges()
    {
        Assert.False(new EditHistory().HasUnsavedChanges);
    }

    [Fact]
    public void Record_LeavesUnsavedChanges_UntilMarkSaved()
    {
        var counter = new Counter();
        var history = new EditHistory();

        history.Record(counter.Add(1));
        Assert.True(history.HasUnsavedChanges);

        history.MarkSaved();
        Assert.False(history.HasUnsavedChanges);
    }

    [Fact]
    public void UndoAndRedo_BackToTheSavedPoint_LeaveNothingUnsaved()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1));
        history.MarkSaved();
        history.Record(counter.Add(10));

        Assert.True(history.HasUnsavedChanges);
        history.Undo();
        Assert.False(history.HasUnsavedChanges);
        history.Undo();
        Assert.True(history.HasUnsavedChanges);
        history.Redo();
        Assert.False(history.HasUnsavedChanges);
        history.Redo();
        Assert.True(history.HasUnsavedChanges);
    }

    [Fact]
    public void ANewChange_AfterUndo_IsNeverTheSavedOne()
    {
        // Se guarda tras "sumar 10", se deshace y se hace otro cambio: aunque haya el mismo número de pasos, es otra escena.
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1));
        history.Record(counter.Add(10));
        history.MarkSaved();
        history.Undo();

        history.Record(counter.Add(100));

        Assert.True(history.HasUnsavedChanges);
        history.Undo();
        Assert.True(history.HasUnsavedChanges);
    }

    [Fact]
    public void Clear_TakesWhatThereIsAsTheStartingPoint()
    {
        var counter = new Counter();
        var history = new EditHistory();
        history.Record(counter.Add(1));

        history.Clear();
        Assert.False(history.HasUnsavedChanges);

        history.Record(counter.Add(1));
        Assert.True(history.HasUnsavedChanges);
        history.Undo();
        Assert.False(history.HasUnsavedChanges);
    }

    [Fact]
    public void ForgottenChanges_CannotLeadBackToTheSavedPoint()
    {
        // Guardado al principio; después, más cambios de los que se recuerdan. Deshacerlo todo ya no llega al principio.
        var counter = new Counter();
        var history = new EditHistory();
        history.MarkSaved();
        for (int i = 0; i < EditHistory.MaxEntries + 1; i++)
        {
            history.Record(counter.Add(1));
        }

        while (history.Undo())
        {
        }

        Assert.Equal(1, counter.Value);
        Assert.True(history.HasUnsavedChanges);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void EditCommand_RequiresADescription(string description)
    {
        Assert.Throws<ArgumentException>(() => new EditCommand(description, () => { }, () => { }));
    }
}
