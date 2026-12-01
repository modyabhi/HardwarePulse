using HardwarePulse.Controls;
using HardwarePulse.Models;
using HardwarePulse.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace HardwarePulse;

public sealed partial class MainWindow : Window
{
    // Layout anchors on the 890 x 715 stage.
    private const double LeftX = 176, RightX = 714, DialY = 237, MidX = 445;

    private HardwareMonitor? _monitor;
    private readonly DispatcherQueueTimer _timer;
    private int _reading;
    private bool _closed;

    private ArcMeter _cpuMeter = null!, _gpuMeter = null!, _memMeter = null!, _diskMeter = null!;
    private Run _cpuNumber = null!, _gpuNumber = null!, _memNumber = null!, _diskNumber = null!;
    private TextBlock _memDetail = null!, _diskDetail = null!, _note = null!, _diag = null!;
    private StatRow _cpuTemp = null!, _cpuClock = null!, _cpuFan = null!, _gpuTemp = null!, _gpuClock = null!, _gpuFan = null!;
    private Sparkline _downGraph = null!, _upGraph = null!;
    private Run _downValue = null!, _downUnit = null!, _upValue = null!, _upUnit = null!;

    public MainWindow()
    {
        InitializeComponent();
        Title = "Hardware Pulse";
        try { AppWindow.Resize(new Windows.Graphics.SizeInt32(920, 835)); } catch { }

        BuildStage();

        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.IsRepeating = true;
        _timer.Tick += async (_, _) => await RefreshAsync();

        Closed += (_, _) =>
        {
            _closed = true;
            _timer.Stop();
            _monitor?.Dispose();
        };

        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            // Opening the sensor driver can take a moment, so keep it off the UI thread.
            var monitor = await Task.Run(() => new HardwareMonitor());
            if (_closed) { monitor.Dispose(); return; }
            _monitor = monitor;
            _timer.Start();
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _note.Text = "Could not start hardware monitoring: " + ex.Message;
        }
    }

    private async Task RefreshAsync()
    {
        var monitor = _monitor;
        if (monitor is null || _closed) return;
        if (Interlocked.Exchange(ref _reading, 1) == 1) return;
        try
        {
            var snapshot = await Task.Run(monitor.Read);
            if (!_closed) Apply(snapshot);
        }
        catch (Exception ex)
        {
            _note.Text = "Unable to read one or more sensors: " + ex.Message;
        }
        finally { Interlocked.Exchange(ref _reading, 0); }
    }

    // ------------------------------------------------------------------ live data

    private void Apply(HardwareSnapshot s)
    {
        _cpuMeter.Set(s.CpuUsage / 100);
        _cpuNumber.Text = Num(s.CpuUsage);
        _gpuMeter.Set(s.GpuUsage / 100);
        _gpuNumber.Text = Num(s.GpuUsage);

        double? memPct = s.MemoryUsedGb.HasValue && s.MemoryTotalGb > 0 ? s.MemoryUsedGb / s.MemoryTotalGb * 100 : null;
        _memMeter.Set(memPct / 100);
        _memNumber.Text = Num(memPct);
        _memDetail.Text = s.MemoryUsedGb.HasValue && s.MemoryTotalGb.HasValue ? $"{s.MemoryUsedGb:0}G/{s.MemoryTotalGb:0}G" : "--";

        double? diskPct = s.DiskUsedGb.HasValue && s.DiskTotalGb > 0 ? s.DiskUsedGb / s.DiskTotalGb * 100 : null;
        _diskMeter.Set(diskPct / 100);
        _diskNumber.Text = Num(diskPct);
        _diskDetail.Text = s.DiskUsedGb.HasValue && s.DiskTotalGb.HasValue ? $"{s.DiskUsedGb:0}G/{s.DiskTotalGb:0}G" : "--";

        _cpuTemp.SetLabel(s.CpuTempApprox ? "CPU Temp (Windows ACPI zone, approx.)" : "CPU Temperature");
        _cpuTemp.Set(s.CpuTemperature);
        _cpuClock.Set(s.CpuClockMhz);
        _cpuFan.Set(s.CpuFanRpm);

        _gpuTemp.Set(s.GpuTemperature);
        _gpuClock.Set(s.GpuClockMhz);
        if (s.GpuFanRpm.HasValue)
        {
            _gpuFan.SetLabel("Fan");
            _gpuFan.Set(s.GpuFanRpm);
        }
        else
        {
            _gpuFan.SetLabel("Fan (speed %)"); // NVML only reports a percentage
            _gpuFan.Set(s.GpuFanPercent, "%", 100);
        }

        var (dv, du) = Speed(s.DownloadKBps ?? 0);
        var (uv, uu) = Speed(s.UploadKBps ?? 0);
        _downValue.Text = dv; _downUnit.Text = " " + du;
        _upValue.Text = uv; _upUnit.Text = " " + uu;
        _downGraph.Add(s.DownloadKBps ?? 0);
        _upGraph.Add(s.UploadKBps ?? 0);

        _note.Text = s.SensorNote ?? $"{s.CpuName}  |  {s.GpuName}";
        _diag.Text = s.Diagnostics ?? "";
    }

    private static string Num(double? v) => v.HasValue && !double.IsNaN(v.Value) ? v.Value.ToString("0") : "--";

    private static (string Value, string Unit) Speed(double kbps)
        => kbps >= 1024 ? ((kbps / 1024).ToString("0.0"), "MB/s") : (kbps.ToString("0"), "KB/s");

    // ------------------------------------------------------------------ drawing

    private void BuildStage()
    {
        var c = Stage;
        c.Background = Gfx.Linear(new Point(0, 0), new Point(0, 1),
            (0.00, "#000000"), (0.06, "#050506"), (0.09, "#2B0E08"), (0.20, "#0E0605"), (0.40, "#000000"));

        // Title and header rule with the angled tab on the right.
        Gfx.Text(c, "Overview", 28, Gfx.Orange, 10, 4, bold: true);
        Gfx.Rect(c, 0, 47, 890, 2, Gfx.Solid("#2B2E3A"));
        c.Children.Add(new Microsoft.UI.Xaml.Shapes.Polygon
        {
            Points = new PointCollection { new Point(765, 48), new Point(790, 33), new Point(890, 33), new Point(890, 48) },
            Fill = Gfx.Solid("#1B1D27")
        });

        // Dark arch panels behind each big dial.
        var panelFill = Gfx.Linear(new Point(0, 0), new Point(0, 1), (0, "#191B24"), (1, "#0A0B10"));
        var panelEdge = Gfx.Solid("#2A2D3A");
        Gfx.Panel(c, LeftX - 141, 75, 282, 300, 141, panelFill, panelEdge);
        Gfx.Panel(c, RightX - 141, 75, 282, 300, 141, panelFill, panelEdge);

        // Centre: disk pill underneath, memory shield on top.
        Gfx.Panel(c, MidX - 110, 262, 220, 240, 110, panelFill, panelEdge);
        BuildShield(c);

        // Big CPU and GPU dials.
        _cpuMeter = BuildDial(c, LeftX, goldR: 127, progressR: 97, thickness: 14, ringR: 97, tickIn: 68, tickOut: 77);
        _gpuMeter = BuildDial(c, RightX, goldR: 128, progressR: 113, thickness: 18, ringR: 88, tickIn: 62, tickOut: 70);

        _cpuNumber = Gfx.BigValue(c, LeftX, DialY - 34, 38, 17, " %");
        Gfx.CenteredText(c, "CPU Usage", 14, Gfx.OrangeLabel, LeftX, 253);
        _gpuNumber = Gfx.BigValue(c, RightX, DialY - 34, 38, 17, " %");
        Gfx.CenteredText(c, "GPU Usage", 14, Gfx.OrangeLabel, RightX, 253);

        // Memory (top arc inside the shield).
        _memMeter = new ArcMeter(c, MidX, 240, 72, 200, 140, 14);
        _memNumber = Gfx.BigValue(c, MidX, 193, 30, 15, " %");
        Gfx.CenteredText(c, "Memory Usage", 14, Gfx.OrangeLabel, MidX, 234);
        _memDetail = Gfx.CenteredText(c, "--", 12, Gfx.White, MidX, 256);

        // Hard disk (bottom arc inside the pill).
        Gfx.Text(c, "Hard disk usage", 13, Gfx.OrangeLabel, 357, 379);
        _diskDetail = Gfx.Text(c, "--", 12, Gfx.White, 468, 380);
        _diskMeter = new ArcMeter(c, MidX, 400, 60, 157, -134, 14);
        _diskNumber = Gfx.BigValue(c, MidX - 4, 400, 28, 15, "%");

        // Stat rows.
        const double r0 = 392, step = 33;
        _cpuTemp = new StatRow(c, 70, r0, "CPU Temperature", "°C", 110);
        _cpuClock = new StatRow(c, 70, r0 + step, "CPU HZ", "MHz", 5500);
        _cpuFan = new StatRow(c, 70, r0 + step * 2, "Fan", "RPM", 4000);
        _gpuTemp = new StatRow(c, 617, r0, "GPU Temperature", "°C", 110);
        _gpuClock = new StatRow(c, 617, r0 + step, "GPU HZ", "MHz", 3000);
        _gpuFan = new StatRow(c, 617, r0 + step * 2, "Fan", "RPM", 3500);

        // Network panel.
        Gfx.Panel(c, 17, 528, 855, 157, 10, Gfx.Solid("#0A0B10"), Gfx.Solid("#2A2D38"));
        Gfx.Circle(c, 32, 546, 6, Gfx.Solid("#3A3D48"), null);
        Gfx.Text(c, "NET", 14, Gfx.White, 51, 536);
        _downGraph = new Sparkline(c, 80, 566, 354, 57, "#FF3B1E");
        _upGraph = new Sparkline(c, 456, 566, 354, 57, "#FFB347");
        (_downValue, _downUnit) = SpeedLabel(c, 80, "↓", "#FF3B1E", "Download Speed:");
        (_upValue, _upUnit) = SpeedLabel(c, 456, "↑", "#FFB347", "Upload Speed:");

        // Sensor status / help line.
        _note = Gfx.CenteredText(c, "Detecting hardware…", 11, "#8A8F9E", 445, 690, false, 860);
        _diag = Gfx.CenteredText(c, "", 9, "#5E6372", 445, 706, false, 860);
        _diag.TextWrapping = TextWrapping.Wrap;
    }

    private static (Run Value, Run Unit) SpeedLabel(Canvas host, double x, string arrow, string arrowColor, string caption)
    {
        var tb = new TextBlock { FontFamily = new FontFamily("Segoe UI"), IsHitTestVisible = false };
        tb.Inlines.Add(Gfx.MakeRun(arrow + " ", 13, arrowColor, true));
        tb.Inlines.Add(Gfx.MakeRun(caption + " ", 12, Gfx.White, false));
        var value = Gfx.MakeRun("0", 12, Gfx.White, false);
        var unit = Gfx.MakeRun(" KB/s", 10, Gfx.OrangeLabel, false);
        tb.Inlines.Add(value);
        tb.Inlines.Add(unit);
        Canvas.SetLeft(tb, x);
        Canvas.SetTop(tb, 632);
        host.Children.Add(tb);
        return (value, unit);
    }

    private static void BuildShield(Canvas c)
    {
        static PathGeometry Shape(Action<PathFigure> build, Point start, bool closed)
        {
            var figure = new PathFigure { StartPoint = start, IsClosed = closed };
            build(figure);
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }
        static void Bez(PathFigure f, double x1, double y1, double x2, double y2, double x3, double y3)
            => f.Segments.Add(new BezierSegment { Point1 = new Point(x1, y1), Point2 = new Point(x2, y2), Point3 = new Point(x3, y3) });

        // Golden rim light along the top edge.
        PathGeometry Rim() => Shape(f => Bez(f, 405, 130, 485, 130, 540, 145), new Point(350, 145), false);
        Gfx.GlowStrokes(c, Rim, "#FFB347", 3);
        Gfx.Stroke(c, Rim(), Gfx.Solid("#E0FFC247"), 3);

        var body = Shape(f =>
        {
            Bez(f, 405, 130, 485, 130, 540, 145);
            Bez(f, 570, 160, 575, 200, 553, 235);
            Bez(f, 525, 285, 485, 325, 445, 342);
            Bez(f, 405, 325, 365, 285, 337, 235);
            Bez(f, 315, 200, 320, 160, 350, 145);
        }, new Point(350, 145), true);
        // Fill with no outline, so the lower point melts into the disk pill instead of showing a seam...
        var fill = Gfx.Stroke(c, body, Gfx.Solid("#00000000"), 0);
        fill.Fill = Gfx.Linear(new Point(0, 0), new Point(0, 1), (0, "#1F212C"), (0.75, "#161821"), (1, "#12141B"));
        // ...and outline only the shoulders and top edge.
        var edge = Shape(f =>
        {
            Bez(f, 315, 200, 320, 160, 350, 145);
            Bez(f, 405, 130, 485, 130, 540, 145);
            Bez(f, 570, 160, 575, 200, 553, 235);
        }, new Point(337, 235), false);
        Gfx.Stroke(c, edge, Gfx.Solid("#2C2F3C"), 1.5);
    }

    private static ArcMeter BuildDial(Canvas c, double cx, double goldR, double progressR, double thickness,
        double ringR, double tickIn, double tickOut)
    {
        const double cy = DialY;

        // Thin gold outer ring with a soft glow.
        Gfx.GlowStrokes(c, () => Gfx.Arc(cx, cy, goldR, 120, 300), "#FFB347", 2);
        Gfx.Stroke(c, Gfx.Arc(cx, cy, goldR, 120, 300),
            Gfx.Linear(new Point(0, 0), new Point(0, 1), (0, "#FFD27A"), (1, "#C77A22")), 2.5);

        // Dark face.
        Gfx.Circle(c, cx, cy, progressR - thickness / 2 - 2, Gfx.Solid("#0B0C12"), Gfx.Solid("#1B1E2A"), 1.5);

        // Tick marks over the 270 degree sweep.
        const int ticks = 36;
        for (var i = 0; i <= ticks; i++)
        {
            var deg = 135 + 270.0 * i / ticks;
            var a = Gfx.Polar(cx, cy, tickIn, deg);
            var b = Gfx.Polar(cx, cy, tickOut, deg);
            c.Children.Add(new Microsoft.UI.Xaml.Shapes.Line
            {
                X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y,
                Stroke = Gfx.Solid("#B8FF5A22"),
                StrokeThickness = 1.5
            });
        }

        var meter = new ArcMeter(c, cx, cy, progressR, 135, 270, thickness);

        // Glowing red ring on top.
        Gfx.GlowCircle(c, cx, cy, ringR, "#FF3D12", 1.6);
        Gfx.Circle(c, cx, cy, ringR, null, Gfx.Solid("#E0FF4A1C"), 1.6);
        return meter;
    }
}
