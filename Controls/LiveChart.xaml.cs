using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace HardwarePulse.Controls;

public sealed partial class LiveChart : UserControl
{
    private readonly List<double> _a = new();
    private readonly List<double> _b = new();
    private string _aName = "CPU";
    private string _bName = "GPU";
    private Color _aColor = Color.FromArgb(255, 85, 184, 255);
    private Color _bColor = Color.FromArgb(255, 87, 214, 160);
    private double _max = 100;

    public LiveChart() => InitializeComponent();

    public void Configure(string firstName, string secondName, string unit, double maximum)
    {
        _aName = firstName; _bName = secondName; _max = maximum;
        Redraw();
    }

    public void Add(double? first, double? second)
    {
        _a.Add(first ?? double.NaN); _b.Add(second ?? double.NaN);
        if (_a.Count > 60) { _a.RemoveAt(0); _b.RemoveAt(0); }
        Redraw();
    }

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e) => Redraw();

    private void Redraw()
    {
        if (Plot is null) return;
        Plot.Children.Clear();
        var width = Root.ActualWidth;
        var height = Root.ActualHeight;
        if (width < 10 || height < 10) return;
        const double left = 5, right = 5, top = 8, bottom = 8;
        var plotW = width - left - right;
        var plotH = height - top - bottom;
        for (var i = 0; i < 4; i++)
        {
            var y = top + plotH * i / 3;
            var line = new Line { X1 = left, X2 = left + plotW, Y1 = y, Y2 = y, Stroke = new SolidColorBrush(Color.FromArgb(255, 39, 56, 75)), StrokeThickness = 1 };
            Plot.Children.Add(line);
        }
        AddSeries(_a, _aColor, left, top, plotW, plotH);
        AddSeries(_b, _bColor, left, top, plotW, plotH);
    }

    private void AddSeries(List<double> values, Color color, double left, double top, double plotW, double plotH)
    {
        if (values.Count < 2) return;
        var points = new PointCollection();
        var step = plotW / Math.Max(1, values.Count - 1);
        for (var i = 0; i < values.Count; i++)
        {
            var value = values[i];
            if (double.IsNaN(value)) value = 0;
            points.Add(new Point(left + i * step, top + plotH * (1 - Math.Clamp(value / _max, 0, 1))));
        }
        Plot.Children.Add(new Polyline { Points = points, Stroke = new SolidColorBrush(color), StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round });
    }
}
