namespace HardwarePulse.Models;

public sealed class HardwareSnapshot
{
    public string CpuName { get; init; } = "CPU sensor unavailable";
    public string GpuName { get; init; } = "NVIDIA GPU not detected";
    public double? CpuUsage { get; init; }
    public double? CpuTemperature { get; init; }
    public double? CpuClockMhz { get; init; }
    public double? GpuUsage { get; init; }
    public double? GpuTemperature { get; init; }
    public double? GpuClockMhz { get; init; }
    public double? GpuMemoryUsedGb { get; init; }
    public double? GpuMemoryTotalGb { get; init; }
    public double? GpuPowerWatts { get; init; }
    public double? GpuFanPercent { get; init; }
    public string? SensorNote { get; init; }
}
