using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sentium.Vigil.Features.Metrics;

internal sealed class VigilService : IVigil
{
    private const double BytesPerMb = 1024.0 * 1024.0;

    private readonly Lock _cpuGate = new();
    private CpuSample? _lastCpuSample;

    public SystemMetrics GetMetrics()
    {
        using var process = Process.GetCurrentProcess();

        return new SystemMetrics
        {
            Host = new HostInfo
            {
                MachineName = Environment.MachineName,
                OsDescription = RuntimeInformation.OSDescription,
                OsArchitecture = RuntimeInformation.OSArchitecture.ToString(),
                ProcessorCount = Environment.ProcessorCount,
                RuntimeVersion = RuntimeInformation.FrameworkDescription,
                Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64)
            },
            Memory = GetMemoryInfo(),
            Cpu = GetCpuInfo(process),
            Disks = GetDiskInfo(),
            Process = new ProcessInfo
            {
                Id = process.Id,
                Name = process.ProcessName,
                WorkingSetMb = process.WorkingSet64 / (1024.0 * 1024.0),
                PrivateMemoryMb = process.PrivateMemorySize64 / (1024.0 * 1024.0),
                ThreadCount = process.Threads.Count,
                HandleCount = process.HandleCount,
                StartTime = process.StartTime.ToUniversalTime(),
                CpuTime = process.TotalProcessorTime
            }
        };
    }

    private static MemoryInfo GetMemoryInfo()
    {
        var gcInfo = GC.GetGCMemoryInfo();
        var totalAvailable = gcInfo.TotalAvailableMemoryBytes;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // MemoryLoadBytes is the machine's memory in use; HighMemoryLoadThresholdBytes is only the GC's 90% mark.
            return new MemoryInfo
            {
                TotalMb = totalAvailable / BytesPerMb,
                UsedMb = gcInfo.MemoryLoadBytes / BytesPerMb,
                AvailableMb = (totalAvailable - gcInfo.MemoryLoadBytes) / BytesPerMb,
                MemoryLoadPercent = gcInfo.MemoryLoadBytes * 100.0 / totalAvailable,
                GcHeapSizeMb = gcInfo.HeapSizeBytes / (1024.0 * 1024.0),
                GcGen0Collections = GC.CollectionCount(0),
                GcGen1Collections = GC.CollectionCount(1),
                GcGen2Collections = GC.CollectionCount(2)
            };
        }

        // Linux: parse /proc/meminfo
        try
        {
            var memInfo = File.ReadAllLines("/proc/meminfo");
            long totalKb = 0, availableKb = 0;
            foreach (var line in memInfo)
            {
                if (line.StartsWith("MemTotal:"))
                {
                    totalKb = ParseMemInfoValue(line);
                }
                else if (line.StartsWith("MemAvailable:"))
                {
                    availableKb = ParseMemInfoValue(line);
                }
            }

            return new MemoryInfo
            {
                TotalMb = totalKb / 1024.0,
                AvailableMb = availableKb / 1024.0,
                UsedMb = (totalKb - availableKb) / 1024.0,
                MemoryLoadPercent = totalKb > 0 ? (totalKb - availableKb) * 100.0 / totalKb : 0,
                GcHeapSizeMb = gcInfo.HeapSizeBytes / (1024.0 * 1024.0),
                GcGen0Collections = GC.CollectionCount(0),
                GcGen1Collections = GC.CollectionCount(1),
                GcGen2Collections = GC.CollectionCount(2)
            };
        }
        catch
        {
            return new MemoryInfo
            {
                TotalMb = totalAvailable / (1024.0 * 1024.0),
                MemoryLoadPercent = gcInfo.MemoryLoadBytes * 100.0 / totalAvailable,
                GcHeapSizeMb = gcInfo.HeapSizeBytes / (1024.0 * 1024.0),
                GcGen0Collections = GC.CollectionCount(0),
                GcGen1Collections = GC.CollectionCount(1),
                GcGen2Collections = GC.CollectionCount(2)
            };
        }
    }

    /// <summary>
    /// CPU use since the previous reading (the panel polls every few seconds), so a busy minute shows as busy; the very
    /// first reading falls back to the average since the process started.
    /// </summary>
    private CpuInfo GetCpuInfo(Process process)
    {
        var now = new CpuSample(Stopwatch.GetTimestamp(), process.TotalProcessorTime);

        CpuSample since;
        lock (_cpuGate)
        {
            since = _lastCpuSample ?? new CpuSample(StartTimestamp(process), TimeSpan.Zero);
            _lastCpuSample = now;
        }

        var wall = Stopwatch.GetElapsedTime(since.Timestamp, now.Timestamp);
        var cpuUsage = wall > TimeSpan.Zero
            ? (now.CpuTime - since.CpuTime).TotalMilliseconds / (wall.TotalMilliseconds * Environment.ProcessorCount) * 100.0
            : 0;

        return new CpuInfo
        {
            ProcessorCount = Environment.ProcessorCount,
            ProcessCpuPercent = Math.Round(Math.Clamp(cpuUsage, 0, 100), 2),
            Architecture = RuntimeInformation.ProcessArchitecture.ToString()
        };
    }

    public static List<DiskInfo> GetDiskInfo()
    {
        return DriveInfo.GetDrives()
            .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
            .Select(d => new DiskInfo
            {
                Name = d.Name,
                Label = d.VolumeLabel,
                FileSystem = d.DriveFormat,
                TotalGb = d.TotalSize / (1024.0 * 1024.0 * 1024.0),
                AvailableGb = d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0),
                UsedGb = (d.TotalSize - d.AvailableFreeSpace) / (1024.0 * 1024.0 * 1024.0),
                UsagePercent = d.TotalSize > 0
                    ? (d.TotalSize - d.AvailableFreeSpace) * 100.0 / d.TotalSize
                    : 0
            })
            .ToList();
    }

    private static long StartTimestamp(Process process)
    {
        var runningFor = DateTime.UtcNow - process.StartTime.ToUniversalTime();
        return Stopwatch.GetTimestamp() - (long)(runningFor.TotalSeconds * Stopwatch.Frequency);
    }

    private static long ParseMemInfoValue(string line)
    {
        var parts = line.Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return 0;
        }
        var valStr = parts[1].Replace("kB", "").Trim();
        return long.TryParse(valStr, out var val) ? val : 0;
    }

    private readonly record struct CpuSample(long Timestamp, TimeSpan CpuTime);
}
