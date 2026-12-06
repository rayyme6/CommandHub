using CommandHub.Layout;
using CommandHub.Tiles.SystemPulse;

namespace CommandHub.Tests;

public class LinuxStatsTests
{
    [Fact]
    public void CpuCountersDoNotDoubleCountGuest()
    {
        var before = LinuxSystemStats.ParseCpu("cpu 100 10 20 300 40 5 6 7 10 1");
        var after = LinuxSystemStats.ParseCpu("cpu 120 10 30 340 50 5 6 7 20 1");
        Assert.Equal(37.5, SystemStats.CpuPercent(before, after), 5);
    }

    [Fact]
    public void AvailableMemoryIsUsedInsteadOfFree()
    {
        var result = LinuxSystemStats.ParseMemory("MemTotal: 1048576 kB\nMemFree: 100 kB\nMemAvailable: 524288 kB\n");
        Assert.Equal(1, result.TotalGb);
        Assert.Equal(0.5, result.UsedGb);
        Assert.Equal(50, result.Percent);
    }

    [Fact]
    public void BoardGeometryMatchesWindows()
    {
        var b = BoardGrid.CellBounds(1, 1, TileSize.Large);
        Assert.Equal((172d, 152d, 332d, 292d), b);
    }
}
