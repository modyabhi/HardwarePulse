using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using ArcPath = Microsoft.UI.Xaml.Shapes.Path;

namespace HardwarePulse.Controls;

/// <summary>Smooth rolling line graph on a black plate, auto-scaled to recent peak.</summary>
internal sealed class Sparkline
{
    private const int Capacity = 60;
    private readonly List<double> _values = new();
    private readonly double _x, _y, _w, _h;
    private readonly ArcPath _line;

    public Sparkline(Canvas host, double x, double y, double w, double h, string color)
    {
        _x = x; _y = y; _w = w; _h = h;
        Gfx.Rect(host, x, y, w, h, Gfx.Solid("#000000"));
        _line = Gfx.Stroke(host, null, Gfx.Solid(color), 2);
        _line.Clip = new RectangleGeometry { Rect = new Rect(x, y, w, h) };
        for (var i = 0; i < Capacity; i++) _values.Add(0);
        Redraw();
    }

    public void Add(double value)
    {
        _values.Add(double.IsNaN(value) ? 0 : Math.Max(0, value));
        if (_values.Count > Capacity) _values.RemoveAt(0);
        Redraw();
    }

    private void Redraw()
    {
        var n = _values.Count;
        if (n < 2) return;
        var max = Math.Max(20, _values.Max() * 1.2);
        var pts = new Point[n];
        for (var i = 0; i < n; i++)
            pts[i] = new Point(_x + _w * i / (n - 1), _y + _h - 5 - _values[i] / max * (_h - 14));

        var figure = new PathFigure { StartPoint = pts[0], IsClosed = false };
        for (var i = 0; i < n - 1; i++)
        {
            // Catmull-Rom -> cubic Bezier for a smooth curve through every sample.
            var p0 = pts[Math.Max(i - 1, 0)];
            var p1 = pts[i];
            var p2 = pts[i + 1];
            var p3 = pts[Math.Min(i + 2, n - 1)];
            figure.Segments.Add(new BezierSegment
            {
                Point1 = new Point(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6),
                Point2 = new Point(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6),
                Point3 = p2
            });
        }
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        _line.Data = geometry;
    }
}
