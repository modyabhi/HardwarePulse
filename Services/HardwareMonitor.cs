using System.Runtime.InteropServices;
using HardwarePulse.Models;
using LibreHardwareMonitor.Hardware;

namespace HardwarePulse.Services;

internal sealed class HardwareMonitor : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct FileTime { public uint Low; public uint High; public ulong Value => ((ulong)High << 32) | Low; }
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    private readonly Computer _computer;
    private readonly NvmlService _nvml;
    private ulong _lastIdle, _lastKernel, _lastUser;
    private string _cpuName = "CPU";
    private string _gpuFallbackName = "GPU";

    public HardwareMonitor()
    {
        _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true };
        _computer.Open();
        _nvml = new NvmlService();
        GetSystemTimes(out var idle, out var kernel, out var user);
        _lastIdle = idle.Value; _lastKernel = kernel.Value; _lastUser = user.Value;
    }

    public HardwareSnapshot Read()
    {
        double? cpuTemp = null, cpuClock = null, gpuTempFallback = null, gpuUsageFallback = null;
        foreach (var hw in _computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware) sub.Update();
            var sensors = EnumerateSensors(hw).ToList();
            if (hw.HardwareType == HardwareType.Cpu)
            {
                _cpuName = hw.Name;
                var temps = sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue).ToList();
                var package = temps.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase));
                cpuTemp = package?.Value ?? (temps.Count > 0 ? temps.Max(s => s.Value!.Value) : null);
                cpuClock = sensors.Where(s => s.SensorType == SensorType.Clock && s.Value.HasValue).Select(s => (double?)s.Value!.Value).DefaultIfEmpty(null).Max();
            }
            else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                _gpuFallbackName = hw.Name;
                var temps = sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue).Select(s => (double?)s.Value!.Value).ToList();
                gpuTempFallback = temps.Count > 0 ? temps.Max() : null;
                gpuUsageFallback = sensors.Where(s => s.SensorType == SensorType.Load && s.Value.HasValue).Select(s => (double?)s.Value!.Value).FirstOrDefault();
            }
        }

        double? cpuUsage = null;
        if (GetSystemTimes(out var idleNow, out var kernelNow, out var userNow))
        {
            var idleDelta = idleNow.Value - _lastIdle;
            var kernelDelta = kernelNow.Value - _lastKernel;
            var userDelta = userNow.Value - _lastUser;
            var total = kernelDelta + userDelta;
            if (total > 0) cpuUsage = Math.Clamp((total - idleDelta) * 100d / total, 0, 100);
            _lastIdle = idleNow.Value; _lastKernel = kernelNow.Value; _lastUser = userNow.Value;
        }

        var nv = _nvml.Read();
        return new HardwareSnapshot
        {
            CpuName = _cpuName,
            GpuName = _nvml.IsAvailable ? _nvml.DeviceName : _gpuFallbackName,
            CpuUsage = cpuUsage,
            CpuTemperature = cpuTemp,
            CpuClockMhz = cpuClock,
            GpuUsage = nv.Usage ?? gpuUsageFallback,
            GpuTemperature = nv.Temperature ?? gpuTempFallback,
            GpuClockMhz = nv.ClockMhz,
            GpuMemoryUsedGb = nv.MemoryUsedGb,
            GpuMemoryTotalGb = nv.MemoryTotalGb,
            GpuPowerWatts = nv.PowerWatts,
            GpuFanPercent = nv.Fan,
            SensorNote = _nvml.IsAvailable ? "NVIDIA NVML connected" : "NVIDIA NVML unavailable — using available sensor fallback"
        };
    }

    private static IEnumerable<ISensor> EnumerateSensors(IHardware hardware)
    {
        foreach (var sensor in hardware.Sensors) yield return sensor;
        foreach (var child in hardware.SubHardware)
            foreach (var sensor in EnumerateSensors(child)) yield return sensor;
    }

    public void Dispose() { _computer.Close(); _nvml.Dispose(); }
}
