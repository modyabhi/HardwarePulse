using Microsoft.UI.Xaml.Controls;
using Windows.UI;
using ArcPath = Microsoft.UI.Xaml.Shapes.Path;

namespace HardwarePulse.Controls;

/// <summary>
/// A dark track with a progress arc that ramps yellow -> orange -> red along its length, plus a soft glow.
/// The ramp is built from many short solid-colour segments, which renders the same on every GPU/driver
/// (an absolute-mapped gradient on a path did not).
/// </summary>
internal sealed class ArcMeter
{
    private const int Segments = 48;
    private static readonly Color Start = Gfx.Hex("#FFC247");
    private static readonly Color Mid = Gfx.Hex("#FF8A1F");
    private static readonly Color End = Gfx.Hex("#FF3D12");

    private readonly double _cx, _cy, _radius, _start, _sweep;
    private readonly ArcPath[] _glow;
    private readonly ArcPath[] _segments = new ArcPath[Segments];

    public ArcMeter(Canvas host, double cx, double cy, double radius, double startDeg, double sweepDeg, double thickness)
    {
        _cx = cx; _cy = cy; _radius = radius; _start = startDeg; _sweep = sweepDeg;

        Gfx.Stroke(host, Gfx.Arc(cx, cy, radius, startDeg, sweepDeg), Gfx.Solid("#040405"), thickness);
        _glow = Gfx.GlowStrokes(host, () => null, "#FF6A1A", thickness);

        for (var i = 0; i < Segments; i++)
        {
            var t = (i + 0.5) / Segments;
            var color = t < 0.5 ? Gfx.Lerp(Start, Mid, t * 2) : Gfx.Lerp(Mid, End, (t - 0.5) * 2);
            _segments[i] = Gfx.Stroke(host, null, new Microsoft.UI.Xaml.Media.SolidColorBrush(color), thickness);
        }
    }

    /// <summary>Set the fill, 0..1. Null or NaN empties the meter.</summary>
    public void Set(double? fraction)
    {
        var f = fraction.HasValue && !double.IsNaN(fraction.Value) ? Math.Clamp(fraction.Value, 0, 1) : 0;
        var filled = f * Segments;
        var segSweep = _sweep / Segments;

        for (var i = 0; i < Segments; i++)
        {
            var portion = Math.Clamp(filled - i, 0, 1);
            _segments[i].Data = portion <= 0.001
                ? null
                : Gfx.Arc(_cx, _cy, _radius, _start + segSweep * i, segSweep * portion);
        }

        foreach (var layer in _glow)
            layer.Data = f < 0.004 ? null : Gfx.Arc(_cx, _cy, _radius, _start, Math.Clamp(_sweep * f, -359.5, 359.5));
    }
}
