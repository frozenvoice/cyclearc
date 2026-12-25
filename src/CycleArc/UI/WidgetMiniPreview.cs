using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CycleArc.Codex;
using Point = System.Windows.Point;
using ToolTip = System.Windows.Controls.ToolTip;

namespace CycleArc.UI;

/// <summary>
/// What an account has left, beside its dot or its open segment. It is their tooltip, so it never takes
/// focus or a click, and it opens above or below the pill because the tools use its left and right.
/// </summary>
internal sealed class WidgetMiniPreview
{
    public const int OpenDelay = 300; // milliseconds
    private const double Gap = 5;

    private readonly WidgetMiniSegment _dot;
    // Outside the grid, so a long name cannot push the columns apart.
    private readonly TextBlock _name = Text("", "TextBrush", FontWeights.SemiBold, 12);
    private readonly TextBlock _status = Text("", "StaleBrush", FontWeights.Normal, 11);
    private readonly Grid _rows = new();
    private readonly ScaleTransform _scale = new();

    public ToolTip Tip { get; }

    public WidgetMiniPreview(WidgetMiniSegment dot)
    {
        _dot = dot;
        // Mark, label, gap, value, gap, reset. The gaps are columns because a margin that is half a
        // pixel at 125% rounds differently in measure and arrange, pushing the text past its column.
        foreach (var width in new[] { GridLength.Auto, GridLength.Auto, new GridLength(12), GridLength.Auto, new GridLength(10), GridLength.Auto })
            _rows.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        _name.MaxWidth = _status.MaxWidth = 220;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 3, 0, 0);
        var body = new StackPanel { LayoutTransform = _scale };
        foreach (var part in new FrameworkElement[] { _name, _rows, _status })
        {
            if (part is TextBlock) part.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            body.Children.Add(part);
        }
        Tip = new ToolTip
        {
            Content = body, PlacementTarget = dot, Placement = PlacementMode.Custom, CustomPopupPlacementCallback = Place,
            Padding = new Thickness(9, 6, 9, 7), MaxWidth = double.PositiveInfinity, MaxHeight = double.PositiveInfinity
        };
        Tip.Opened += (_, _) =>
        {
            // The dot already carries the widget's own zoom; a popup starts without it.
            if (Window.GetWindow(dot) is { } window) _scale.ScaleX = _scale.ScaleY = dot.TransformToAncestor(window).TransformBounds(new Rect(0, 0, 1, 1)).Width;
        };
    }

    public void Bind(WidgetMiniModel model)
    {
        _name.Text = model.Name;
        // A healthy account's status is not news here.
        _status.Text = model.IsWarning || model.Limits.Count == 0 ? model.StatusText : "";
        _status.Visibility = _status.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _rows.Children.Clear();
        _rows.RowDefinitions.Clear();
        foreach (var limit in model.Limits)
        {
            var row = AddRow();
            // The same color as the ring or its badge, so the limit behind either can be told apart.
            var mark = new System.Windows.Shapes.Ellipse
            {
                Width = 6, Height = 6, Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Center
            };
            mark.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, limit.BrushKey);
            Add(mark, row, 0);
            Add(Text(limit.Label, "MutedBrush", FontWeights.Normal, 11), row, 1);
            var value = Text(limit.ShownText, "TextBrush", FontWeights.SemiBold, 11);
            value.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            Add(value, row, 3);
            var reset = Text(limit.ShownResetText, limit.RunsOutEarly ? "NearLimitTextBrush" : "MutedBrush", FontWeights.Normal, 11);
            reset.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            Add(reset, row, 5);
        }
    }

    public void Close() => Tip.IsOpen = false;

    private int AddRow()
    {
        _rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        return _rows.RowDefinitions.Count - 1;
    }

    private void Add(FrameworkElement part, int row, int column)
    {
        part.Margin = new Thickness(part.Margin.Left, part.Margin.Top + 3, part.Margin.Right, 0);
        Grid.SetRow(part, row);
        Grid.SetColumn(part, column);
        _rows.Children.Add(part);
    }

    private static TextBlock Text(string text, string brush, FontWeight weight, double size)
    {
        var block = new TextBlock { Text = text, FontWeight = weight, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    // Above the pill, where the pointer does not cover it; below when the screen ends there.
    private CustomPopupPlacement[] Place(System.Windows.Size popup, System.Windows.Size target, Point offset)
    {
        // The callback works in device pixels; the dot's own size gives the scale.
        var scale = _dot.ActualHeight > 0 ? target.Height / _dot.ActualHeight : 1;
        var x = (target.Width - popup.Width) / 2;
        return
        [
            new(new Point(x, -popup.Height - Gap * scale), PopupPrimaryAxis.Horizontal),
            new(new Point(x, target.Height + Gap * scale), PopupPrimaryAxis.Horizontal)
        ];
    }
}
