using CycleArc.Codex;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace CycleArc.UI;

/// <summary>
/// One account's mark in the mini widget, a small ring that grows from its collapsed (0) to its open size (1)
/// with the same share filled, so a switch never seems to change the amount.
/// </summary>
public sealed class WidgetMiniMark : FrameworkElement
{
    private const double MiniRing = 18;
    private const double MinimumArc = 2;
    private readonly double _ring;
    private readonly double _cell;
    private WidgetMiniModel? _model;
    private string _trackKey = "LineBrush";

    public static readonly DependencyProperty OpenProperty = Register(nameof(Open), typeof(double), 0d);
    private static readonly DependencyProperty DotBrushProperty = Register("DotBrush", typeof(Brush), null);
    private static readonly DependencyProperty ArcBrushProperty = Register("ArcBrush", typeof(Brush), null);
    private static readonly DependencyProperty TrackBrushProperty = Register("TrackBrush", typeof(Brush), null);
    private static readonly DependencyProperty GroundBrushProperty = Register("GroundBrush", typeof(Brush), null);

    // Brushes are properties so a theme change repaints the mark like any other themed element.
    private static DependencyProperty Register(string name, Type type, object? value) => DependencyProperty.Register(
        name, type, typeof(WidgetMiniMark), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    /// 0 is a collapsed account's small ring, 1 the expanded one. Both fill the same share.
    public double Open { get => (double)GetValue(OpenProperty); set => SetValue(OpenProperty, value); }

    public WidgetMiniMark() : this(MiniRing) { }

    /// The same mark at a larger ring, for the account list.
    public WidgetMiniMark(double ring)
    {
        _ring = ring;
        _cell = WidgetMiniLayout.DotWidth + ring - MiniRing;
        Width = _cell;
        Height = WidgetMiniLayout.Height - 2 + ring - MiniRing;
        SetResourceReference(GroundBrushProperty, "BgBrush");
    }

    /// The surface behind the mark, for the gap around its worse-limit badge, and a track that shows on it.
    public void SetGround(string brushKey, string trackKey)
    {
        SetResourceReference(GroundBrushProperty, brushKey);
        _trackKey = trackKey;
    }

    public void Bind(WidgetMiniModel model)
    {
        _model = model;
        SetResourceReference(DotBrushProperty, model.DotBrushKey);
        SetResourceReference(ArcBrushProperty, UsageRingBands.ArcBrushKey(model.RingBand));
        SetResourceReference(TrackBrushProperty, model.TintsTrack ? UsageRingBands.ArcBrushKey(model.RingBand)
            : model.IsAvailable ? _trackKey : "DisabledBrush");
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_model is not { } model) return;
        var open = Math.Clamp(Open, 0, 1);
        var centre = new Point(_cell / 2, Height / 2);
        var diameter = WidgetMiniLayout.CollapsedRing + (_ring - WidgetMiniLayout.CollapsedRing) * open;
        // A collapsed account has no room for the warning triangle, so numbers that could not be
        // checked again turn gray there. Opening it brings their color back beside the triangle.
        if (model.IsWarning && open < 1)
        {
            drawing.PushOpacity(1 - open);
            DrawRing(drawing, model, centre, diameter, muted: true);
            drawing.Pop();
            if (open <= 0) return;
            drawing.PushOpacity(open);
            DrawRing(drawing, model, centre, diameter, muted: false);
            drawing.Pop();
        }
        else DrawRing(drawing, model, centre, diameter, muted: false);
    }

    private void DrawRing(DrawingContext drawing, WidgetMiniModel model, Point centre, double diameter, bool muted)
    {
        // A larger ring keeps a slimmer band, as the full widget does.
        var thickness = diameter * (_ring > MiniRing ? 5 : 7) / 32;
        var radius = (diameter - thickness) / 2;
        drawing.PushOpacity(!model.TintsTrack ? 1 : model.IsExhausted ? 0.45 : 0.35);
        drawing.DrawEllipse(null, new Pen(Themed(muted && model.TintsTrack ? DotBrushProperty : TrackBrushProperty), thickness), centre, radius, radius);
        drawing.Pop();

        var pen = new Pen(Themed(muted ? DotBrushProperty : ArcBrushProperty), thickness);
        // One percent is a fraction of a pixel here; anything above zero stays visible.
        var fill = model.FillPercent is > 0 and { } share ? Math.Max(share, MinimumArc / (Math.PI * 2 * radius) * 100) : model.FillPercent;
        var arc = RingGeometry.ComputeFillArc(fill, centre.X, centre.Y, radius);
        if (arc.IsFullCircle) drawing.DrawEllipse(null, pen, centre, radius, radius);
        else if (arc.Visible)
        {
            var figure = new PathFigure(new Point(arc.Start.X, arc.Start.Y),
                [new ArcSegment(new Point(arc.End.X, arc.End.Y), new Size(radius, radius), 0, arc.IsLargeArc,
                    SweepDirection.Clockwise, isStroked: true)], closed: false);
            drawing.DrawGeometry(null, pen, new PathGeometry([figure]));
        }

        if (!model.HasWorseLimit) return;
        // The most urgent limit's color, with a gap so it stays apart from the ring it sits on.
        var badge = new Point(centre.X + diameter / 2 - 1.5, centre.Y - diameter / 2 + 1.5);
        drawing.DrawEllipse(Themed(GroundBrushProperty), null, badge, 4.5, 4.5);
        drawing.DrawEllipse(Themed(DotBrushProperty), null, badge, 3, 3);
    }

    private Brush? Themed(DependencyProperty property) => (Brush?)GetValue(property);
}
