using GVX.Engine.Core;

namespace GVX.Tests.Engine;

public class LogTests
{
    private static readonly DateTime SampleTime = new(2026, 10, 23, 14, 5, 9, 123);

    [Theory]
    [InlineData(LogLevel.Info, "[14:05:09.123] [INFO] Ventana creada")]
    [InlineData(LogLevel.Warning, "[14:05:09.123] [AVISO] Ventana creada")]
    [InlineData(LogLevel.Error, "[14:05:09.123] [ERROR] Ventana creada")]
    public void Format_IncludesTimeLevelAndMessage(LogLevel level, string expected)
    {
        Assert.Equal(expected, Log.Format(SampleTime, level, "Ventana creada"));
    }

    [Fact]
    public void Format_RejectsUnknownLevel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Log.Format(SampleTime, (LogLevel)99, "x"));
    }
}
