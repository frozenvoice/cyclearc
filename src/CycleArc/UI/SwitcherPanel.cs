using Panel = System.Windows.Controls.Panel;
using Size = System.Windows.Size;

namespace CycleArc.UI;

/// <summary>
/// Lays out the popup's account segments. A single row gives a long name the width a short one
/// does not need; several rows share equal columns so the accounts line up.
/// </summary>
public sealed class SwitcherPanel : Panel
{
    private double[] _widths = [];

    private int _perRow = 1;

    /// <summary>Up to three share one row. More pair up unless three whole names fit beside each other.</summary>
    internal static int PerRow(double[] natural, double width) => natural.Length <= 3 ? Math.Max(1, natural.Length)
        : natural.Length == 4 || natural.Max() > width / 3 ? 2 : 3;

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = InternalChildren.Count;
        if (count == 0) return new Size();
        var natural = new double[count];
        for (var index = 0; index < count; index++)
        {
            InternalChildren[index].Measure(new Size(double.PositiveInfinity, availableSize.Height));
            natural[index] = InternalChildren[index].DesiredSize.Width;
        }
        var width = double.IsInfinity(availableSize.Width) ? natural.Max() * Math.Min(count, 3) : availableSize.Width;
        _perRow = PerRow(natural, width);
        _widths = count <= _perRow ? Share(natural, width) : Enumerable.Repeat(width / _perRow, count).ToArray();
        // One row centers each account in its share; stacked rows line up rings and values instead.
        foreach (UIElement child in InternalChildren)
            if (child is System.Windows.Controls.Control control)
                control.HorizontalContentAlignment = count <= _perRow
                    ? System.Windows.HorizontalAlignment.Center : System.Windows.HorizontalAlignment.Stretch;
        var height = 0d;
        for (var index = 0; index < count; index++)
        {
            InternalChildren[index].Measure(new Size(_widths[index], availableSize.Height));
            height = Math.Max(height, InternalChildren[index].DesiredSize.Height);
        }
        return new Size(width, height * ((count + _perRow - 1) / _perRow));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var rows = Math.Max(1, (InternalChildren.Count + _perRow - 1) / _perRow);
        var height = finalSize.Height / rows;
        var left = 0d;
        for (var index = 0; index < InternalChildren.Count; index++)
        {
            if (index % _perRow == 0) left = 0;
            InternalChildren[index].Arrange(new Rect(left, index / _perRow * height, _widths[index], height));
            left += _widths[index];
        }
        return finalSize;
    }

    /// <summary>Spare width is split evenly; a shortage is taken from the widest segments only.</summary>
    internal static double[] Share(double[] natural, double width)
    {
        var spare = width - natural.Sum();
        if (spare >= 0) return natural.Select(value => value + spare / natural.Length).ToArray();
        var cap = width / natural.Length;
        foreach (var value in natural.OrderBy(value => value))
        {
            var fitting = natural.Where(candidate => candidate <= value).ToArray();
            if (fitting.Length == natural.Length) break;
            var next = (width - fitting.Sum()) / (natural.Length - fitting.Length);
            if (next < value) break;
            cap = next;
        }
        return natural.Select(value => Math.Min(value, cap)).ToArray();
    }
}
