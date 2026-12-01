using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using HardwarePulse.Models;
using LibreHardwareMonitor.Hardware;

namespace HardwarePulse.Services;

/// <summary>
/// Detects the installed CPU and GPU and reads usage, temperature, clock and fan speed.
/// Not thread-safe: call Read() from one thread at a time.
/// </summary>
internal sealed class HardwareMonitor : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime { public uint Low; public uint High; public ulong Value => ((ulong)High << 32) | Low; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length; public uint MemoryLoad;
        public ulong TotalPhys; public ulong AvailPhys;
        public ulong TotalPageFile; public ulong AvailPageFile;
        public ulong TotalVirtual; public ulong AvailVirtual; public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    private const double GiB = 1073741824d;

    private readonly Computer _computer;
    private readonly NvmlService _nvml;
    private readonly bool _computerOpen;
    private readonly string? _openError;
    private readonly bool _elevated;

    private ulong _lastIdle, _lastKernel, _lastUser;
    private string _cpuName = "CPU";
    private string _gpuFallbackName = "GPU";

    private long _lastRx, _lastTx, _lastNetStamp;

    private int _thermalZoneFailures;
    private readonly string _pawnIo;

    public HardwareMonitor()
    {
        try { _elevated = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { _elevated = false; }

        _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true,
            IsControllerEnabled = true }; // fan/AIO controllers (Corsair, NZXT, Aquacomputer...)
        try
        {
            _computer.Open();
            _computerOpen = true;
        }
        catch (Exception ex)
        {
            // Never let a driver/sensor problem stop the app from starting.
            _openError = ex.Message;
        }

        _nvml = new NvmlService();

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
            _pawnIo = key is null ? "service not found" : "service found";
        }
        catch { _pawnIo = "unknown"; }

        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            _lastIdle = idle.Value; _lastKernel = kernel.Value; _lastUser = user.Value;
        }
        ReadNetworkTotals(out _lastRx, out _lastTx);
        _lastNetStamp = Stopwatch.GetTimestamp();
    }

    public HardwareSnapshot Read()
    {
        double? cpuTemp = null, cpuClock = null, cpuFan = null;
        double? gpuTemp = null, gpuLoad = null, gpuFan = null;
        double? bestFanScore = null, pumpRpm = null;
        var hardwareLines = new List<string>();
        var fanList = new List<string>();
        string? gpuName = null;
        var gpuRank = 0; // prefer a discrete GPU over an integrated one

        if (_computerOpen)
        {
            foreach (var hw in _computer.Hardware)
            {
                try
                {
                    hw.Update();
                    foreach (var sub in hw.SubHardware) sub.Update();
                }
                catch { continue; }

                var sensors = EnumerateSensors(hw).ToList();

                int Count(SensorType t) => sensors.Count(s => s.SensorType == t && s.Value.HasValue);
                hardwareLines.Add($"{hw.HardwareType} '{hw.Name}' temps:{Count(SensorType.Temperature)} clocks:{Count(SensorType.Clock)} fans:{Count(SensorType.Fan)}");
                fanList.AddRange(sensors.Where(s => s.SensorType == SensorType.Fan)
                    .Select(s => $"{s.Name}={(s.Value.HasValue ? s.Value.Value.ToString("0") : "n/a")}"));

                if (hw.HardwareType == HardwareType.Cpu)
                {
                    _cpuName = hw.Name;

                    var temps = sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value > 0).ToList();
                    var package = temps.FirstOrDefault(s => Has(s.Name, "Package") || Has(s.Name, "Tctl") || Has(s.Name, "Tdie"));
                    if (package is not null) cpuTemp = package.Value;
                    else if (temps.Count > 0) cpuTemp = temps.Max(s => s.Value!.Value);

                    var clocks = sensors.Where(s => s.SensorType == SensorType.Clock && s.Value.HasValue).ToList();
                    var cores = clocks.Where(s => Has(s.Name, "Core")).ToList();
                    if (cores.Count > 0) cpuClock = cores.Average(s => s.Value!.Value);
                    else if (clocks.Count > 0) cpuClock = clocks.Max(s => s.Value!.Value);
                }
                else if (hw.HardwareType is not (HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel))
                {
                    // Motherboard SuperIO headers and AIO/fan controllers. Radiator fans are often not on the
                    // "CPU" header, so take the fastest spinning fan that is not a pump.
                    foreach (var fan in sensors.Where(s => s.SensorType == SensorType.Fan && s.Value.GetValueOrDefault() > 0))
                    {
                        var rpm = fan.Value!.Value;
                        if (Has(fan.Name, "pump")) { pumpRpm = Math.Max(pumpRpm ?? 0, rpm); continue; }
                        var score = Has(fan.Name, "CPU") ? rpm + 100000 : rpm; // an explicit CPU fan wins
                        if (bestFanScore is null || score > bestFanScore) { bestFanScore = score; cpuFan = rpm; }
                    }
                }
                else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                {
                    var rank = hw.HardwareType == HardwareType.GpuNvidia ? 3 : hw.HardwareType == HardwareType.GpuAmd ? 2 : 1;
                    if (rank <= gpuRank) continue;
                    gpuRank = rank;
                    gpuName = hw.Name;

                    var temps = sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue).ToList();
                    var core = temps.FirstOrDefault(s => Has(s.Name, "Core")) ?? temps.FirstOrDefault();
                    gpuTemp = core?.Value;

                    var loads = sensors.Where(s => s.SensorType == SensorType.Load && s.Value.HasValue).ToList();
                    var coreLoad = loads.FirstOrDefault(s => Has(s.Name, "GPU Core")) ?? loads.FirstOrDefault();
                    gpuLoad = coreLoad?.Value;

                    var fans = sensors.Where(s => s.SensorType == SensorType.Fan && s.Value.GetValueOrDefault() > 0).ToList();
                    gpuFan = fans.Count > 0 ? fans.Max(s => s.Value!.Value) : null;
                }
            }
        }
        if (gpuName is not null) _gpuFallbackName = gpuName;

        // Fallbacks that need no sensor driver: Windows thermal zone for temperature, and the same
        // performance counters Task Manager uses for the clock speed.
        // If the sensor library returned neither temperature nor clock, its driver is not working.
        var driverProblem = cpuTemp is null && cpuClock is null;
        var tempApprox = false;
        if (cpuTemp is null)
        {
            cpuTemp = ReadThermalZone();
            tempApprox = cpuTemp is not null;
        }
        cpuClock ??= ReadCpuClockFallback();
        if (cpuFan is null && pumpRpm is not null) cpuFan = pumpRpm; // only a pump reported: better than nothing
        var note = driverProblem || cpuTemp is null ? CpuTempHelp() : null;

        var cpuUsage = ReadCpuUsage();
        var nv = _nvml.Read();
        ReadMemory(out var memUsed, out var memTotal);
        ReadDisk(out var diskUsed, out var diskTotal);
        ReadNetwork(out var down, out var up);

        return new HardwareSnapshot
        {
            CpuName = _cpuName,
            GpuName = _nvml.IsAvailable ? _nvml.DeviceName : _gpuFallbackName,
            CpuUsage = cpuUsage,
            CpuTemperature = cpuTemp,
            CpuClockMhz = cpuClock,
            CpuFanRpm = cpuFan,
            CpuTempApprox = tempApprox,
            GpuUsage = nv.Usage ?? gpuLoad,
            GpuTemperature = nv.Temperature ?? gpuTemp,
            GpuClockMhz = nv.ClockMhz,
            GpuFanRpm = gpuFan,
            GpuFanPercent = nv.Fan,
            MemoryUsedGb = memUsed,
            MemoryTotalGb = memTotal,
            DiskUsedGb = diskUsed,
            DiskTotalGb = diskTotal,
            DownloadKBps = down,
            UploadKBps = up,
            SensorNote = note,
            Diagnostics = BuildDiagnostics(hardwareLines, fanList)
        };
    }

    private string BuildDiagnostics(List<string> hardware, List<string> fans)
    {
        var head = $"admin: {(_elevated ? "yes" : "no")}  |  sensor library: {(_computerOpen ? "opened" : "failed")}  |  PawnIO: {_pawnIo}";
        var hw = hardware.Count > 0 ? string.Join("  |  ", hardware) : "no hardware reported";
        var fanText = fans.Count > 0 ? string.Join(", ", fans) : "none found";
        return $"{head}\n{hw}\nFans: {fanText}";
    }

    private string CpuTempHelp()
    {
        const string approx = "Showing approximate Windows values until then.";
        if (!_computerOpen)
            return $"Sensor driver failed to start ({_openError}). Install PawnIO: winget install namazso.PawnIO. {approx}";
        if (!_elevated)
            return $"CPU sensors need Administrator rights: right-click the app and choose Run as administrator. {approx}";
        return $"CPU sensor driver not responding. Install or repair PawnIO (winget install namazso.PawnIO), then restart the app. {approx}";
    }

    private PerformanceCounter? _perfCounter;
    private double _baseMhz;
    private bool _clockFallbackFailed;

    /// <summary>Current CPU speed = base MHz x "% Processor Performance" (what Task Manager shows). No driver needed.</summary>
    private double? ReadCpuClockFallback()
    {
        if (_clockFallbackFailed) return null;
        try
        {
            if (_perfCounter is null)
            {
                _baseMhz = Convert.ToDouble(Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0) ?? 0);
                _perfCounter = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
                _perfCounter.NextValue(); // first sample is always 0
                return null;
            }
            if (_baseMhz <= 0) { _clockFallbackFailed = true; return null; }
            var performance = _perfCounter.NextValue();
            return performance > 0 ? _baseMhz * performance / 100d : null;
        }
        catch
        {
            _clockFallbackFailed = true;
            return null;
        }
    }

    private double? ReadCpuUsage()
    {
        if (!GetSystemTimes(out var idleNow, out var kernelNow, out var userNow)) return null;
        var idleDelta = idleNow.Value - _lastIdle;
        var total = (kernelNow.Value - _lastKernel) + (userNow.Value - _lastUser); // kernel time includes idle
        _lastIdle = idleNow.Value; _lastKernel = kernelNow.Value; _lastUser = userNow.Value;
        return total > 0 ? Math.Clamp((total - idleDelta) * 100d / total, 0, 100) : null;
    }

    private static void ReadMemory(out double? used, out double? total)
    {
        used = total = null;
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return;
        total = status.TotalPhys / GiB;
        used = (status.TotalPhys - status.AvailPhys) / GiB;
    }

    private static void ReadDisk(out double? used, out double? total)
    {
        used = total = null;
        try
        {
            var root = System.IO.Path.GetPathRoot(Environment.SystemDirectory);
            if (root is null) return;
            var drive = new DriveInfo(root);
            if (!drive.IsReady) return;
            total = drive.TotalSize / GiB;
            used = (drive.TotalSize - drive.TotalFreeSpace) / GiB;
        }
        catch { }
    }

    private static void ReadNetworkTotals(out long received, out long sent)
    {
        received = sent = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                try
                {
                    var stats = nic.GetIPv4Statistics();
                    received += stats.BytesReceived;
                    sent += stats.BytesSent;
                }
                catch { }
            }
        }
        catch { }
    }

    private void ReadNetwork(out double? downKBps, out double? upKBps)
    {
        ReadNetworkTotals(out var rx, out var tx);
        var seconds = Stopwatch.GetElapsedTime(_lastNetStamp).TotalSeconds;
        _lastNetStamp = Stopwatch.GetTimestamp();
        downKBps = upKBps = 0;
        if (seconds > 0.05)
        {
            downKBps = rx >= _lastRx ? (rx - _lastRx) / 1024d / seconds : 0;
            upKBps = tx >= _lastTx ? (tx - _lastTx) / 1024d / seconds : 0;
        }
        _lastRx = rx; _lastTx = tx;
    }

    private double? ReadThermalZone()
    {
        if (_thermalZoneFailures >= 3) return null; // stop retrying a query that does not work on this PC
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            double? best = null;
            foreach (var obj in searcher.Get())
            {
                var celsius = Convert.ToDouble(obj["CurrentTemperature"]) / 10d - 273.15; // tenths of Kelvin
                if (celsius is > 10 and < 120 && (best is null || celsius > best)) best = celsius;
            }
            if (best is null) _thermalZoneFailures++;
            return best;
        }
        catch
        {
            _thermalZoneFailures++;
            return null;
        }
    }

    private static bool Has(string name, string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<ISensor> EnumerateSensors(IHardware hardware)
    {
        foreach (var sensor in hardware.Sensors) yield return sensor;
        foreach (var child in hardware.SubHardware)
            foreach (var sensor in EnumerateSensors(child)) yield return sensor;
    }

    public void Dispose()
    {
        try { if (_computerOpen) _computer.Close(); } catch { }
        try { _perfCounter?.Dispose(); } catch { }
        _nvml.Dispose();
    }
}
