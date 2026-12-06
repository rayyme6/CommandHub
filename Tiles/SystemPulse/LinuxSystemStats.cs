using System.Globalization;
using System.IO;

namespace CommandHub.Tiles.SystemPulse;

/// <summary>Linux equivalents of the Windows system counters. Reads local procfs/sysfs only.</summary>
public static class LinuxSystemStats
{
    private static string? Read(string path)
    {
        try { return File.ReadAllText(path).Trim(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static CpuTimes ParseCpu(string? line)
    {
        var fields = (line ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 5 || fields[0] != "cpu") return default;
        var n = new long[8];
        for (int i = 0; i < n.Length && i + 1 < fields.Length; i++)
            if (!long.TryParse(fields[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return default;
        // guest and guest_nice are already counted in user and nice. Idle includes iowait.
        long idle = n[3] + n[4];
        return new CpuTimes(idle, idle + n[2] + n[5] + n[6] + n[7], n[0] + n[1]);
    }

    public static CpuTimes ReadCpuTimes() => ParseCpu(Read("/proc/stat")?.Split('\n')[0]);

    public static (double TotalGb, double UsedGb, double Percent) ParseMemory(string? text)
    {
        var values = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var line in (text ?? "").Split('\n'))
        {
            var fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length >= 2 && long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out long kb))
                values[fields[0].TrimEnd(':')] = kb;
        }
        long total = values.GetValueOrDefault("MemTotal");
        if (total <= 0) return default;
        long free = Math.Clamp(values.GetValueOrDefault("MemAvailable", values.GetValueOrDefault("MemFree")), 0, total);
        return (total / 1048576.0, (total - free) / 1048576.0, (total - free) * 100.0 / total);
    }

    public static SystemSnapshot Sample()
    {
        var (total, used, percent) = ParseMemory(Read("/proc/meminfo"));
        double diskPercent = 0, diskFree = 0;
        try
        {
            var disk = new DriveInfo("/");
            if (disk.IsReady && disk.TotalSize > 0)
            {
                diskPercent = 100.0 * (disk.TotalSize - disk.AvailableFreeSpace) / disk.TotalSize;
                diskFree = disk.AvailableFreeSpace / 1073741824.0;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        int? battery = null;
        bool charging = false;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories("/sys/class/power_supply"))
            {
                if (Read(Path.Combine(dir, "type")) != "Battery") continue;
                if (int.TryParse(Read(Path.Combine(dir, "capacity")), out int capacity) && capacity is >= 0 and <= 100)
                {
                    battery = capacity;
                    charging = Read(Path.Combine(dir, "status")) is "Charging" or "Full";
                    break; // first available battery
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return new SystemSnapshot(percent, used, total, diskPercent, diskFree, battery, charging,
            TimeSpan.FromMilliseconds(Environment.TickCount64));
    }
}
