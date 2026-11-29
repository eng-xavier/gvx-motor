using GVX.Engine.Core;

namespace GVX.Tests.Engine.Core;

public class LogHistoryTests
{
    private static readonly DateTime Time = new(2026, 11, 29, 9, 30, 0);

    private static LogEntry Entry(string message, LogLevel level = LogLevel.Info) => new(Time, level, message);

    [Fact]
    public void Snapshot_KeepsTheOrderInWhichLinesArrived()
    {
        var history = new LogHistory(5);
        history.Add(Entry("uno"));
        history.Add(Entry("dos", LogLevel.Warning));
        history.Add(Entry("tres", LogLevel.Error));

        Assert.Equal(["uno", "dos", "tres"], history.Snapshot().Select(entry => entry.Message));
        Assert.Equal([LogLevel.Info, LogLevel.Warning, LogLevel.Error], history.Snapshot().Select(entry => entry.Level));
        Assert.Equal(3, history.Count);
        Assert.Equal(0, history.Dropped);
    }

    [Fact]
    public void WhenFull_EachNewLineTakesThePlaceOfTheOldest()
    {
        var history = new LogHistory(3);
        foreach (string message in new[] { "1", "2", "3", "4", "5" })
        {
            history.Add(Entry(message));
        }

        Assert.Equal(["3", "4", "5"], history.Snapshot().Select(entry => entry.Message));
        Assert.Equal(3, history.Count);
        Assert.Equal(2, history.Dropped);
    }

    [Fact]
    public void WhenFull_TheOrderStaysRightAfterManyTurns()
    {
        var history = new LogHistory(4);
        for (int i = 0; i < 23; i++)
        {
            history.Add(Entry(i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        Assert.Equal(["19", "20", "21", "22"], history.Snapshot().Select(entry => entry.Message));
        Assert.Equal(19, history.Dropped);
    }

    [Fact]
    public void Clear_ForgetsEverything_AndLinesArriveInOrderAgain()
    {
        var history = new LogHistory(3);
        foreach (string message in new[] { "1", "2", "3", "4" })
        {
            history.Add(Entry(message));
        }

        history.Clear();
        Assert.Empty(history.Snapshot());
        Assert.Equal(0, history.Count);
        Assert.Equal(0, history.Dropped);

        history.Add(Entry("a"));
        history.Add(Entry("b"));
        Assert.Equal(["a", "b"], history.Snapshot().Select(entry => entry.Message));
    }

    [Fact]
    public void Version_ChangesWithEveryLineAndWithClear_AndNotWhenReading()
    {
        var history = new LogHistory(2);
        long start = history.Version;

        history.Add(Entry("a"));
        long afterAdd = history.Version;
        history.Snapshot();
        Assert.Equal(afterAdd, history.Version);

        history.Add(Entry("b"));
        history.Add(Entry("c"));
        long afterFull = history.Version;
        history.Clear();

        Assert.NotEqual(start, afterAdd);
        Assert.NotEqual(afterAdd, afterFull);
        Assert.NotEqual(afterFull, history.Version);
    }

    [Fact]
    public void Snapshot_IsACopy()
    {
        var history = new LogHistory(3);
        history.Add(Entry("a"));
        IReadOnlyList<LogEntry> before = history.Snapshot();

        history.Add(Entry("b"));
        history.Clear();

        Assert.Equal(["a"], before.Select(entry => entry.Message));
    }

    [Fact]
    public void Add_FromManyThreadsAtOnce_KeepsEveryLine()
    {
        const int Lines = 20_000;
        var history = new LogHistory(Lines);

        Parallel.For(0, Lines, i => history.Add(Entry(i.ToString(System.Globalization.CultureInfo.InvariantCulture))));

        IReadOnlyList<LogEntry> lines = history.Snapshot();
        Assert.Equal(Lines, lines.Count);
        Assert.Equal(Lines, lines.Select(entry => entry.Message).Distinct().Count());
        Assert.Equal(0, history.Dropped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsACapacityThatIsNotPositive(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LogHistory(capacity));
    }

    [Fact]
    public void Add_RejectsALineWithoutMessage()
    {
        Assert.Throws<ArgumentNullException>(() => new LogHistory().Add(new LogEntry(Time, LogLevel.Info, null!)));
    }

    [Fact]
    public void TheDefaultCapacity_IsAThousandLines()
    {
        Assert.Equal(1000, new LogHistory().Capacity);
        Assert.Equal(LogHistory.DefaultCapacity, Log.History.Capacity);
    }

    [Fact]
    public void Log_KeepsWhatItWritesInItsHistory()
    {
        string message = $"Prueba del historial {Guid.NewGuid():N}";

        Log.Warning(message);

        LogEntry entry = Assert.Single(Log.History.Snapshot(), item => item.Message == message);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.True((DateTime.Now - entry.Time).Duration() < TimeSpan.FromMinutes(1));
    }
}

public class ConsoleFilterTests
{
    private static readonly DateTime Time = new(2026, 11, 29, 9, 30, 0);

    [Theory]
    [InlineData(LogLevel.Info, true, false, false)]
    [InlineData(LogLevel.Warning, false, true, false)]
    [InlineData(LogLevel.Error, false, false, true)]
    public void Shows_OnlyTheMarkedLevels(LogLevel level, bool info, bool warnings, bool errors)
    {
        Assert.True(new ConsoleFilter(info, warnings, errors).Shows(level));
        Assert.False(new ConsoleFilter(!info, !warnings, !errors).Shows(level));
    }

    [Fact]
    public void All_ShowsEveryLevel()
    {
        Assert.All(Enum.GetValues<LogLevel>(), level => Assert.True(ConsoleFilter.All.Shows(level)));
    }

    [Fact]
    public void Apply_KeepsTheShownLinesInTheirOrder()
    {
        LogEntry[] entries =
        [
            new(Time, LogLevel.Info, "a"),
            new(Time, LogLevel.Error, "b"),
            new(Time, LogLevel.Warning, "c"),
            new(Time, LogLevel.Info, "d"),
            new(Time, LogLevel.Error, "e"),
        ];

        Assert.Equal(["b", "c", "e"], new ConsoleFilter(false, true, true).Apply(entries).Select(entry => entry.Message));
        Assert.Equal(["a", "d"], new ConsoleFilter(true, false, false).Apply(entries).Select(entry => entry.Message));
        Assert.Empty(new ConsoleFilter(false, false, false).Apply(entries));
    }

    [Fact]
    public void Shows_RejectsAnUnknownLevel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ConsoleFilter.All.Shows((LogLevel)99));
    }
}
