using GVX.Rendering;

namespace GVX.Tests.Rendering;

public class DrawCounterTests
{
    [Fact]
    public void Take_ReturnsTheDrawCallsAndTrianglesSinceTheLastTime_AndStartsOver()
    {
        DrawCounter.Take();

        DrawCounter.Count(triangles: true, 36);
        DrawCounter.Count(triangles: true, 6);
        DrawCounter.Count(triangles: false, 84);

        Assert.Equal(new PassCounts(3, 14), DrawCounter.Take());
        Assert.Equal(new PassCounts(0, 0), DrawCounter.Take());
    }

    [Fact]
    public void Count_OfLines_AddsACallButNoTriangles()
    {
        DrawCounter.Take();
        DrawCounter.Count(triangles: false, 2);

        Assert.Equal(new PassCounts(1, 0), DrawCounter.Take());
    }

    [Fact]
    public void Count_RejectsANegativeIndexCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DrawCounter.Count(triangles: true, -3));
    }
}

public class RenderStatisticsTests
{
    [Fact]
    public void GpuMilliseconds_IsTheAverageOfThePass_InMilliseconds()
    {
        var statistics = new RenderStatistics(windowSize: 4);
        statistics.AddGpuTime(RenderPass.Scene, 0.001);
        statistics.AddGpuTime(RenderPass.Scene, 0.003);
        statistics.AddGpuTime(RenderPass.Shadows, 0.010);

        Assert.Equal(2.0, statistics.GpuMilliseconds(RenderPass.Scene), 9);
        Assert.Equal(10.0, statistics.GpuMilliseconds(RenderPass.Shadows), 9);
        Assert.Equal(0.0, statistics.GpuMilliseconds(RenderPass.Interface));
        Assert.Equal(2, statistics.GpuSamples(RenderPass.Scene));
        Assert.Equal(0, statistics.GpuSamples(RenderPass.Interface));
    }

    [Fact]
    public void GpuMilliseconds_OnlyAveragesTheLastFrames()
    {
        var statistics = new RenderStatistics(windowSize: 2);
        statistics.AddGpuTime(RenderPass.Interface, 1.0);
        statistics.AddGpuTime(RenderPass.Interface, 0.002);
        statistics.AddGpuTime(RenderPass.Interface, 0.004);

        Assert.Equal(3.0, statistics.GpuMilliseconds(RenderPass.Interface), 9);
    }

    [Fact]
    public void Counts_AreKeptPerPass()
    {
        var statistics = new RenderStatistics();
        statistics.SetCounts(RenderPass.Shadows, new PassCounts(7, 1002));
        statistics.SetCounts(RenderPass.Scene, new PassCounts(9, 1002));

        Assert.Equal(new PassCounts(7, 1002), statistics.Counts(RenderPass.Shadows));
        Assert.Equal(new PassCounts(9, 1002), statistics.Counts(RenderPass.Scene));
        Assert.Equal(default, statistics.Counts(RenderPass.Interface));
    }

    [Fact]
    public void AnUnknownPass_IsRejected()
    {
        var statistics = new RenderStatistics();

        Assert.Throws<ArgumentOutOfRangeException>(() => statistics.Counts((RenderPass)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => statistics.AddGpuTime((RenderPass)(-1), 1.0));
    }
}
