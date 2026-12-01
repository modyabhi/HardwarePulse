namespace HardwarePulse.Models;

public sealed class HardwareSnapshot
{
    public string CpuName { get; init; } = "CPU";
    public string GpuName { get; init; } = "GPU";

    public double? CpuUsage { get; init; }
    public double? CpuTemperature { get; init; }
    public double? CpuClockMhz { get; init; }
    public double? CpuFanRpm { get; init; }

    public double? GpuUsage { get; init; }
    public double? GpuTemperature { get; init; }
    public double? GpuClockMhz { get; init; }
    public double? GpuFanRpm { get; init; }
    public double? GpuFanPercent { get; init; }

    public double? MemoryUsedGb { get; init; }
    public double? MemoryTotalGb { get; init; }
    public double? DiskUsedGb { get; init; }
    public double? DiskTotalGb { get; init; }

    public double? DownloadKBps { get; init; }
    public double? UploadKBps { get; init; }

    /// <summary>Short status or problem description shown at the bottom of the window.</summary>
    public string? SensorNote { get; init; }
}
