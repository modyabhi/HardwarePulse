using HardwarePulse.Models;
using HardwarePulse.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HardwarePulse;

public sealed partial class MainWindow : Window
{
    private readonly HardwareMonitor _monitor;
    private readonly DispatcherQueueTimer _timer;
    private int _reading;

    public MainWindow()
    {
        InitializeComponent();
        Title = "Hardware Pulse";
        CpuTempGauge.Configure("Temperature", 110, "°", true);
        GpuTempGauge.Configure("Temperature", 110, "°", true);
        CpuLoadGauge.Configure("Usage", 100, "%", false);
        GpuLoadGauge.Configure("Usage", 100, "%", false);
        UsageChart.Configure("CPU", "GPU", "%", 100);
        TemperatureChart.Configure("CPU", "GPU", "°C", 110);
        _monitor = new HardwareMonitor();
        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.IsRepeating = true;
        _timer.Tick += OnTick;
        _timer.Start();
        Closed += (_, _) => { _timer.Stop(); _monitor.Dispose(); };
        _ = RefreshAsync();
    }

    private async void OnTick(DispatcherQueueTimer sender, object args) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _reading, 1) == 1) return;
        try
        {
            var snapshot = await Task.Run(_monitor.Read);
            Apply(snapshot);
        }
        catch (Exception ex)
        {
            StatusText.Text = "SENSOR ERROR";
            FooterText.Text = $"Unable to read one or more sensors: {ex.Message}";
        }
        finally { Interlocked.Exchange(ref _reading, 0); }
    }

    private void Apply(HardwareSnapshot s)
    {
        CpuNameText.Text = s.CpuName;
        GpuNameText.Text = s.GpuName;
        CpuTempGauge.SetValue(s.CpuTemperature);
        GpuTempGauge.SetValue(s.GpuTemperature);
        CpuLoadGauge.SetValue(s.CpuUsage);
        GpuLoadGauge.SetValue(s.GpuUsage);
        CpuLoadMetric.Text = Format(s.CpuUsage, "%");
        CpuTempMetric.Text = Format(s.CpuTemperature, " °C");
        GpuMemoryMetric.Text = s.GpuMemoryUsedGb.HasValue && s.GpuMemoryTotalGb.HasValue
            ? $"{s.GpuMemoryUsedGb:0.0} / {s.GpuMemoryTotalGb:0.0} GB" : "Unavailable";
        GpuPowerMetric.Text = s.GpuPowerWatts.HasValue ? $"{s.GpuPowerWatts:0} W" : "Unavailable";
        CpuClockText.Text = s.CpuClockMhz.HasValue ? $"Clock: {s.CpuClockMhz:0} MHz" : "Clock: --";
        GpuClockText.Text = s.GpuClockMhz.HasValue ? $"Clock: {s.GpuClockMhz:0} MHz" : "Clock: --";
        UsageChart.Add(s.CpuUsage, s.GpuUsage);
        TemperatureChart.Add(s.CpuTemperature, s.GpuTemperature);
        StatusText.Text = s.CpuTemperature.HasValue || s.GpuTemperature.HasValue ? "MONITORING" : "SENSORS LIMITED";
        FooterText.Text = s.SensorNote ?? "Sensor data updates every second";
        UpdatedText.Text = $"Updated {DateTime.Now:HH:mm:ss}";
    }

    private static string Format(double? value, string suffix) => value.HasValue ? $"{value:0}{suffix}" : "--" + suffix;
}
