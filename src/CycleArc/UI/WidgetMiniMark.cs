using CycleArc.Codex;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace CycleArc.UI;

/// <summary>
/// One account's mark in the mini widget, drawn between a dot (0) and a remaining-usage ring (1)
/// so a switch grows one into the other instead of swapping two pictures.
/// </summary>
public sealed class WidgetMiniMark : FrameworkElement
{
    private const double MiniRing = 18;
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

    /// 0 is the collapsed dot, 1 the expanded ring.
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
        SetResourceReference(TrackBrushProperty,
            model.IsExhausted ? "RingExhaustedBrush" : model.IsAvailable ? _trackKey : "DisabledBrush");
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_model is not { } model) return;
        var open = Math.Clamp(Open, 0, 1);
        var centre = new Point(_cell / 2, Height / 2);
        var diameter = model.DotDiameter + (_ring - model.DotDiameter) * open;
        if (open < 1)
        {
            drawing.PushOpacity(1 - open);
            DrawDot(drawing, model, centre, diameter);
            drawing.Pop();
        }
        if (open <= 0) return;
        drawing.PushOpacity(open);
        DrawRing(drawing, model, centre, diameter);
        drawing.Pop();
    }

    private void DrawDot(DrawingContext drawing, WidgetMiniModel model, Point centre, double diameter)
    {
        const double stroke = 2;
        var brush = Themed(DotBrushProperty);
        if (model.IsHollow)
            drawing.DrawEllipse(null, new Pen(brush, stroke), centre, (diameter - stroke) / 2, (diameter - stroke) / 2);
        else
            drawing.DrawEllipse(brush, null, centre, diameter / 2, diameter / 2);
    }

    private void DrawRing(DrawingContext drawing, WidgetMiniModel model, Point centre, double diameter)
    {
        // A larger ring keeps a slimmer band, as the full widget does.
        var thickness = diameter * (_ring > MiniRing ? 5 : 7) / 32;
        var radius = (diameter - thickness) / 2;
        drawing.PushOpacity(model.IsExhausted ? 0.5 : 1);
        drawing.DrawEllipse(null, new Pen(Themed(TrackBrushProperty), thickness), centre, radius, radius);
        drawing.Pop();

        var pen = new Pen(Themed(ArcBrushProperty), thickness);
        var arc = RingGeometry.ComputeFillArc(model.RemainingPercent, centre.X, centre.Y, radius);
        if (arc.IsFullCircle) drawing.DrawEllipse(null, pen, centre, radius, radius);
        else if (arc.Visible)
        {
            var figure = new PathFigure(new Point(arc.Start.X, arc.Start.Y),
                [new ArcSegment(new Point(arc.End.X, arc.End.Y), new Size(radius, radius), 0, arc.IsLargeArc,
                    SweepDirection.Clockwise, isStroked: true)], closed: false);
            drawing.DrawGeometry(null, pen, new PathGeometry([figure]));
        }

        if (!model.HasWorseLimit) return;
        // The color this account's dot would have, with a gap so it stays apart from the ring.
        var badge = new Point(_cell - 4.5, 5.5);
        drawing.DrawEllipse(Themed(GroundBrushProperty), null, badge, 4.5, 4.5);
        drawing.DrawEllipse(Themed(DotBrushProperty), null, badge, 3, 3);
    }

    private Brush? Themed(DependencyProperty property) => (Brush?)GetValue(property);
}
