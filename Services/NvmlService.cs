using System.Runtime.InteropServices;
using System.Text;

namespace HardwarePulse.Services;

/// <summary>Small dynamic NVML binding. NVML is supplied by the installed NVIDIA driver.</summary>
internal sealed class NvmlService : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Utilization { public uint Gpu; public uint Memory; }
    [StructLayout(LayoutKind.Sequential)] private struct MemoryInfo { public ulong Total; public ulong Free; public ulong Used; }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int InitDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int ShutdownDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DeviceByIndexDelegate(uint index, out IntPtr device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)] private delegate int DeviceNameDelegate(IntPtr device, StringBuilder name, uint length);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int UtilizationDelegate(IntPtr device, out Utilization utilization);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int TemperatureDelegate(IntPtr device, uint sensorType, out uint temperature);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int MemoryDelegate(IntPtr device, out MemoryInfo memory);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int ValueDelegate(IntPtr device, out uint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int ClockDelegate(IntPtr device, uint clockType, out uint clock);

    private IntPtr _library;
    private IntPtr _device;
    private ShutdownDelegate? _shutdown;
    private DeviceNameDelegate? _getName;
    private UtilizationDelegate? _getUtilization;
    private TemperatureDelegate? _getTemperature;
    private MemoryDelegate? _getMemory;
    private ValueDelegate? _getPower;
    private ValueDelegate? _getFan;
    private ClockDelegate? _getClock;

    public bool IsAvailable { get; private set; }
    public string DeviceName { get; private set; } = "NVIDIA GPU";

    public NvmlService()
    {
        var candidates = new List<string> { "nvml.dll", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvml.dll") };
        foreach (var path in candidates)
            if (NativeLibrary.TryLoad(path, out _library)) break;
        if (_library == IntPtr.Zero) return;
        try
        {
            var init = Get<InitDelegate>("nvmlInit_v2");
            _shutdown = Get<ShutdownDelegate>("nvmlShutdown");
            var getDevice = Get<DeviceByIndexDelegate>("nvmlDeviceGetHandleByIndex_v2");
            _getName = Get<DeviceNameDelegate>("nvmlDeviceGetName");
            _getUtilization = Get<UtilizationDelegate>("nvmlDeviceGetUtilizationRates");
            _getTemperature = Get<TemperatureDelegate>("nvmlDeviceGetTemperature");
            _getMemory = Get<MemoryDelegate>("nvmlDeviceGetMemoryInfo");
            _getPower = TryGet<ValueDelegate>("nvmlDeviceGetPowerUsage");
            _getFan = TryGet<ValueDelegate>("nvmlDeviceGetFanSpeed");
            _getClock = TryGet<ClockDelegate>("nvmlDeviceGetClockInfo");
            if (init() != 0 || getDevice(0, out _device) != 0) return;
            var name = new StringBuilder(128);
            if (_getName(_device, name, (uint)name.Capacity) == 0 && name.Length > 0) DeviceName = name.ToString();
            IsAvailable = true;
        }
        catch { IsAvailable = false; }
    }

    private T Get<T>(string name) where T : Delegate => TryGet<T>(name) ?? throw new EntryPointNotFoundException(name);
    private T? TryGet<T>(string name) where T : Delegate
    {
        if (_library == IntPtr.Zero || !NativeLibrary.TryGetExport(_library, name, out var ptr)) return null;
        return Marshal.GetDelegateForFunctionPointer<T>(ptr);
    }

    public (double? Usage, double? Temperature, double? MemoryUsedGb, double? MemoryTotalGb, double? PowerWatts, double? Fan, double? ClockMhz) Read()
    {
        if (!IsAvailable || _device == IntPtr.Zero) return (null, null, null, null, null, null, null);
        double? usage = null, temperature = null, used = null, total = null, power = null, fan = null, clock = null;
        if (_getUtilization is not null && _getUtilization(_device, out var u) == 0) usage = u.Gpu;
        if (_getTemperature is not null && _getTemperature(_device, 0, out var t) == 0) temperature = t;
        if (_getMemory is not null && _getMemory(_device, out var m) == 0) { used = m.Used / 1073741824d; total = m.Total / 1073741824d; }
        if (_getPower is not null && _getPower(_device, out var p) == 0) power = p / 1000d;
        if (_getFan is not null && _getFan(_device, out var f) == 0) fan = f;
        if (_getClock is not null && _getClock(_device, 0, out var c) == 0) clock = c;
        return (usage, temperature, used, total, power, fan, clock);
    }

    public void Dispose()
    {
        try { if (IsAvailable) _shutdown?.Invoke(); } catch { }
        if (_library != IntPtr.Zero) { NativeLibrary.Free(_library); _library = IntPtr.Zero; }
    }
}
