using GVX.Engine.Core;

namespace GVX.Tests.Engine.Core;

public class FrameStatsTests
{
    [Fact]
    public void NewStats_ReportZeroWithoutFailing()
    {
        var stats = new FrameStats();

        Assert.Equal(0, stats.SampleCount);
        Assert.Equal(0.0, stats.FramesPerSecond);
        Assert.Equal(0.0, stats.AverageMilliseconds);
    }

    [Fact]
    public void AddFrame_ComputesFramesPerSecondAndMilliseconds()
    {
        var stats = new FrameStats();

        for (int i = 0; i < 10; i++)
        {
            stats.AddFrame(0.01);
        }

        Assert.Equal(10, stats.SampleCount);
        Assert.Equal(100.0, stats.FramesPerSecond, 1e-6);
        Assert.Equal(10.0, stats.AverageMilliseconds, 1e-6);
    }

    [Fact]
    public void AddFrame_AveragesDifferentDurations()
    {
        var stats = new FrameStats();

        stats.AddFrame(0.01);
        stats.AddFrame(0.03);

        Assert.Equal(20.0, stats.AverageMilliseconds, 1e-6);
        Assert.Equal(50.0, stats.FramesPerSecond, 1e-6);
    }

    [Fact]
    public void AddFrame_ForgetsTheOldestFramesWhenTheWindowIsFull()
    {
        var stats = new FrameStats(windowSize: 2);

        stats.AddFrame(1.0);
        stats.AddFrame(0.01);
        stats.AddFrame(0.01);

        Assert.Equal(2, stats.SampleCount);
        Assert.Equal(10.0, stats.AverageMilliseconds, 1e-6);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-0.01)]
    public void AddFrame_IgnoresInvalidDurations(double seconds)
    {
        var stats = new FrameStats();
        stats.AddFrame(0.01);

        stats.AddFrame(seconds);

        Assert.Equal(1, stats.SampleCount);
        Assert.Equal(10.0, stats.AverageMilliseconds, 1e-6);
    }

    [Fact]
    public void AddFrame_AcceptsAFrameOfZeroSecondsWithoutDividingByZero()
    {
        var stats = new FrameStats();

        stats.AddFrame(0.0);

        Assert.Equal(1, stats.SampleCount);
        Assert.Equal(0.0, stats.FramesPerSecond);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsAnInvalidWindowSize(int windowSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameStats(windowSize));
    }
}
