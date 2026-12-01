using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
// System.IO.Path and Shapes.Path would otherwise be ambiguous.
using ArcPath = Microsoft.UI.Xaml.Shapes.Path;

namespace HardwarePulse.Controls;

/// <summary>Small drawing helpers. Everything is positioned in absolute "stage" coordinates.</summary>
internal static class Gfx
{
    // Palette taken from the reference dashboard.
    public const string Orange = "#F7931E";
    public const string OrangeLabel = "#F59A2F";
    public const string White = "#FFFFFF";

    public static Color Hex(string s)
    {
        s = s.TrimStart('#');
        byte a = 255;
        var i = 0;
        if (s.Length == 8) { a = Convert.ToByte(s.Substring(0, 2), 16); i = 2; }
        return Color.FromArgb(a,
            Convert.ToByte(s.Substring(i, 2), 16),
            Convert.ToByte(s.Substring(i + 2, 2), 16),
            Convert.ToByte(s.Substring(i + 4, 2), 16));
    }

    public static SolidColorBrush Solid(string hex) => new SolidColorBrush(Hex(hex));

    /// <summary>Gradient in relative (0..1) bounding-box coordinates.</summary>
    public static LinearGradientBrush Linear(Point start, Point end, params (double Offset, string Hex)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
        foreach (var (offset, hex) in stops)
            brush.GradientStops.Add(new GradientStop { Offset = offset, Color = Hex(hex) });
        return brush;
    }

    /// <summary>Gradient in absolute stage coordinates (so a partly filled arc shows only the start of the ramp).</summary>
    public static LinearGradientBrush LinearAbs(Point start, Point end, params (double Offset, string Hex)[] stops)
    {
        var brush = Linear(start, end, stops);
        brush.MappingMode = BrushMappingMode.Absolute;
        return brush;
    }

    public static Point Polar(double cx, double cy, double r, double degrees)
    {
        var a = degrees * Math.PI / 180d;
        return new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a));
    }

    /// <summary>Arc on a circle. Angles are screen degrees (0 = right, 90 = down). Positive sweep is clockwise.</summary>
    public static PathGeometry Arc(double cx, double cy, double r, double startDeg, double sweepDeg)
    {
        var figure = new PathFigure { StartPoint = Polar(cx, cy, r, startDeg), IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = Polar(cx, cy, r, startDeg + sweepDeg),
            Size = new Size(r, r),
            IsLargeArc = Math.Abs(sweepDeg) > 180,
            SweepDirection = sweepDeg >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise
        });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    public static ArcPath Stroke(Canvas host, Geometry? data, Brush stroke, double thickness, bool round = true)
    {
        var p = new ArcPath
        {
            Data = data,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = round ? PenLineCap.Round : PenLineCap.Flat,
            StrokeEndLineCap = round ? PenLineCap.Round : PenLineCap.Flat,
            StrokeLineJoin = PenLineJoin.Round
        };
        host.Children.Add(p);
        return p;
    }

    // Soft glow = several wide, very faint strokes stacked under the crisp one (widest first).
    private static readonly (double Extra, byte Alpha)[] GlowLayers = { (17, 0x0A), (11, 0x14), (6, 0x24), (2, 0x38) };

    private static SolidColorBrush WithAlpha(string rgb, byte alpha)
    {
        var c = Hex(rgb);
        return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
    }

    public static ArcPath[] GlowStrokes(Canvas host, Func<Geometry?> geometry, string rgb, double thickness)
    {
        var layers = new ArcPath[GlowLayers.Length];
        for (var i = 0; i < layers.Length; i++)
            layers[i] = Stroke(host, geometry(), WithAlpha(rgb, GlowLayers[i].Alpha), thickness + GlowLayers[i].Extra);
        return layers;
    }

    public static void GlowCircle(Canvas host, double cx, double cy, double r, string rgb, double thickness)
    {
        foreach (var (extra, alpha) in GlowLayers)
            Circle(host, cx, cy, r, null, WithAlpha(rgb, alpha), thickness + extra);
    }

    public static Color Lerp(Color a, Color b, double t)
        => Color.FromArgb(255,
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));

    public static Ellipse Circle(Canvas host, double cx, double cy, double r, Brush? fill, Brush? stroke, double thickness = 0)
    {
        var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = fill, Stroke = stroke, StrokeThickness = thickness };
        Canvas.SetLeft(e, cx - r);
        Canvas.SetTop(e, cy - r);
        host.Children.Add(e);
        return e;
    }

    public static Rectangle Rect(Canvas host, double x, double y, double w, double h, Brush? fill, double radius = 0,
        Brush? stroke = null, double thickness = 0)
    {
        var r = new Rectangle { Width = w, Height = h, Fill = fill, RadiusX = radius, RadiusY = radius, Stroke = stroke, StrokeThickness = thickness };
        Canvas.SetLeft(r, x);
        Canvas.SetTop(r, y);
        host.Children.Add(r);
        return r;
    }

    public static Border Panel(Canvas host, double x, double y, double w, double h, double radius, Brush fill, Brush? border)
    {
        var b = new Border
        {
            Width = w,
            Height = h,
            CornerRadius = new CornerRadius(radius),
            Background = fill,
            BorderBrush = border,
            BorderThickness = new Thickness(border is null ? 0 : 1.5)
        };
        Canvas.SetLeft(b, x);
        Canvas.SetTop(b, y);
        host.Children.Add(b);
        return b;
    }

    public static TextBlock Text(Canvas host, string text, double size, string color, double x, double y,
        bool bold = false, double width = double.NaN, TextAlignment align = TextAlignment.Left)
    {
        var t = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = Solid(color),
            TextAlignment = align,
            IsHitTestVisible = false
        };
        if (!double.IsNaN(width)) t.Width = width;
        Canvas.SetLeft(t, x);
        Canvas.SetTop(t, y);
        host.Children.Add(t);
        return t;
    }

    public static TextBlock CenteredText(Canvas host, string text, double size, string color, double cx, double y,
        bool bold = false, double width = 240)
        => Text(host, text, size, color, cx - width / 2, y, bold, width, TextAlignment.Center);

    public static Run MakeRun(string text, double size, string color, bool bold)
        => new Run
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = Solid(color)
        };

    /// <summary>A centred "82 %" style label: white bold number plus a smaller orange unit. Returns the number run.</summary>
    public static Run BigValue(Canvas host, double cx, double top, double numberSize, double unitSize, string unit, double width = 160)
    {
        var tb = new TextBlock
        {
            Width = width,
            TextAlignment = TextAlignment.Center,
            FontFamily = new FontFamily("Segoe UI"),
            IsHitTestVisible = false
        };
        var number = MakeRun("--", numberSize, White, true);
        tb.Inlines.Add(number);
        tb.Inlines.Add(MakeRun(unit, unitSize, Orange, false));
        Canvas.SetLeft(tb, cx - width / 2);
        Canvas.SetTop(tb, top);
        host.Children.Add(tb);
        return number;
    }
}
