using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Ilot;

// Background of the island: a floating pill, or a notch hanging from the top edge like on a MacBook.
public class IslandSurface : Border
{
    public const double Ear = 9; // concave corners that join the notch to the screen edge

    bool _notch;

    public bool Notch
    {
        get => _notch;
        set { _notch = value; InvalidateVisual(); }
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!_notch) { base.OnRender(dc); return; }
        double w = RenderSize.Width, h = RenderSize.Height;
        double ear = Math.Min(Ear, h / 2);
        if (w <= 2 * ear) return;
        double r = Math.Max(0, Math.Min(CornerRadius.BottomLeft, Math.Min(h - ear, w / 2 - ear)));

        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            const SweepDirection inward = SweepDirection.Counterclockwise, outward = SweepDirection.Clockwise;
            g.BeginFigure(new(0, 0), true, true);
            g.LineTo(new(w, 0), false, false);
            g.ArcTo(new(w - ear, ear), new(ear, ear), 0, false, inward, false, false);
            g.LineTo(new(w - ear, h - r), false, false);
            g.ArcTo(new(w - ear - r, h), new(r, r), 0, false, outward, false, false);
            g.LineTo(new(ear + r, h), false, false);
            g.ArcTo(new(ear, h - r), new(r, r), 0, false, outward, false, false);
            g.LineTo(new(ear, ear), false, false);
            g.ArcTo(new(0, 0), new(ear, ear), 0, false, inward, false, false);
        }
        shape.Freeze();
        dc.DrawGeometry(Background, null, shape);
    }
}
