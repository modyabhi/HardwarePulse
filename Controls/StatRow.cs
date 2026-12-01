using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace HardwarePulse.Controls;

/// <summary>"CPU Temperature  ▬▬▬▬▬  59 °C" row: label, thin gradient bar, value and orange unit.</summary>
internal sealed class StatRow
{
    private const double BarWidth = 152;
    private readonly TextBlock _label;
    private readonly Rectangle _fill;
    private readonly Run _value;
    private readonly Run _unit;
    private readonly double _max;
    private readonly string _defaultUnit;

    public StatRow(Canvas host, double x, double y, string label, string unit, double max)
    {
        _max = max;
        _defaultUnit = unit;

        _label = Gfx.Text(host, label, 11.5, Gfx.White, x, y);
        Gfx.Rect(host, x, y + 19, BarWidth, 5, Gfx.Solid("#1B1D28"), 2.5);
        _fill = Gfx.Rect(host, x, y + 19, 0, 5,
            Gfx.Linear(new Point(0, 0), new Point(1, 0), (0.0, "#FFC247"), (1.0, "#FF4D1A")), 2.5);

        var tb = new TextBlock { FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe UI"), IsHitTestVisible = false };
        _value = Gfx.MakeRun("--", 15, Gfx.White, false);
        _unit = Gfx.MakeRun(" " + unit, 11, Gfx.OrangeLabel, true);
        tb.Inlines.Add(_value);
        tb.Inlines.Add(_unit);
        Canvas.SetLeft(tb, x + BarWidth + 14);
        Canvas.SetTop(tb, y + 4);
        host.Children.Add(tb);
    }

    public void SetLabel(string label) => _label.Text = label;

    public void Set(double? value, string? unit = null, double? max = null)
    {
        _unit.Text = " " + (unit ?? _defaultUnit);
        if (value is null || double.IsNaN(value.Value))
        {
            _value.Text = "--";
            _fill.Width = 0;
            return;
        }
        _value.Text = value.Value.ToString("0");
        _fill.Width = BarWidth * Math.Clamp(value.Value / (max ?? _max), 0, 1);
    }
}
