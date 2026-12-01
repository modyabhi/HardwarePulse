using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using ArcPath = Microsoft.UI.Xaml.Shapes.Path;

namespace HardwarePulse.Controls;

/// <summary>A dark track with an orange gradient progress arc and a soft glow.</summary>
internal sealed class ArcMeter
{
    private readonly double _cx, _cy, _radius, _start, _sweep;
    private readonly ArcPath _glow;
    private readonly ArcPath _progress;

    public ArcMeter(Canvas host, double cx, double cy, double radius, double startDeg, double sweepDeg, double thickness)
    {
        _cx = cx; _cy = cy; _radius = radius; _start = startDeg; _sweep = sweepDeg;

        Gfx.Stroke(host, Gfx.Arc(cx, cy, radius, startDeg, sweepDeg), Gfx.Solid("#040405"), thickness);
        _glow = Gfx.Stroke(host, null, Gfx.Solid("#40FF6A1A"), thickness + 10);

        var from = Gfx.Polar(cx, cy, radius, startDeg);
        var to = Gfx.Polar(cx, cy, radius, startDeg + sweepDeg);
        // Ramp runs start -> end of the full arc: yellow-orange into red-orange.
        var brush = Gfx.LinearAbs(from, to, (0.0, "#FFC247"), (0.5, "#FF8A1F"), (1.0, "#FF3D12"));
        _progress = Gfx.Stroke(host, null, brush, thickness);
    }

    /// <summary>Set the fill, 0..1. Null or NaN empties the meter.</summary>
    public void Set(double? fraction)
    {
        var f = fraction.HasValue && !double.IsNaN(fraction.Value) ? Math.Clamp(fraction.Value, 0, 1) : 0;
        if (f < 0.004)
        {
            _progress.Data = null;
            _glow.Data = null;
            return;
        }
        // A full 360 degree arc is degenerate for ArcSegment, so keep just under.
        var sweep = Math.Clamp(_sweep * f, -359.5, 359.5);
        _progress.Data = Gfx.Arc(_cx, _cy, _radius, _start, sweep);
        _glow.Data = Gfx.Arc(_cx, _cy, _radius, _start, sweep);
    }
}
