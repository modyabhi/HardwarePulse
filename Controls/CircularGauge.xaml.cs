using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace HardwarePulse.Controls;

public sealed partial class CircularGauge : UserControl
{
    private double _maximum = 100;
    private string _suffix = "°";
    private bool _temperature;

    public CircularGauge() { InitializeComponent(); SizeChanged += (_, _) => UpdateArc(0); }

    public void Configure(string caption, double maximum, string suffix, bool temperature)
    {
        CaptionText.Text = caption.ToUpperInvariant();
        _maximum = maximum;
        _suffix = suffix;
        _temperature = temperature;
        UpdateArc(0);
    }

    public void SetValue(double? value, string? subText = null)
    {
        if (value is null || double.IsNaN(value.Value))
        {
            ValueText.Text = "--" + _suffix;
            SubText.Text = subText ?? "NOT AVAILABLE";
            UpdateArc(0);
            return;
        }

        var v = Math.Max(0, value.Value);
        ValueText.Text = $"{v:0}{_suffix}";
        SubText.Text = subText ?? ( _temperature ? TemperatureState(v) : "CURRENT LOAD");
        UpdateArc(Math.Clamp(v / _maximum, 0, 1));
    }

    private string TemperatureState(double v) => v < 55 ? "COOL" : v < 75 ? "WARM" : v < 88 ? "HOT" : "CRITICAL";

    private void UpdateArc(double fraction)
    {
        var w = Root.ActualWidth > 0 ? Root.ActualWidth : 190;
        var h = Root.ActualHeight > 0 ? Root.ActualHeight : 190;
        var radius = Math.Min(w, h) / 2 - 12;
        var center = new Windows.Foundation.Point(w / 2, h / 2);
        Track.Data = MakeArc(center, radius, 135, 405);
        Progress.Data = fraction <= 0 ? new PathGeometry() : MakeArc(center, radius, 135, 135 + 270 * fraction);
        var color = _temperature
            ? fraction < 0.62 ? Color.FromArgb(255, 87, 214, 160) : fraction < 0.82 ? Color.FromArgb(255, 255, 190, 92) : Color.FromArgb(255, 255, 104, 112)
            : Color.FromArgb(255, 85, 184, 255);
        Progress.Stroke = new SolidColorBrush(color);
    }

    private static PathGeometry MakeArc(Windows.Foundation.Point center, double radius, double start, double end)
    {
        static Windows.Foundation.Point P(Windows.Foundation.Point c, double r, double degrees)
        {
            var a = degrees * Math.PI / 180;
            return new Windows.Foundation.Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
        }
        var figure = new PathFigure { StartPoint = P(center, radius, start), IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = P(center, radius, end),
            Size = new Windows.Foundation.Size(radius, radius),
            IsLargeArc = Math.Abs(end - start) > 180,
            SweepDirection = SweepDirection.Clockwise
        });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
