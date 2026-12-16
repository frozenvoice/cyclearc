namespace CycleArc.Codex;

public enum TaskbarEdge
{
    Bottom,
    Top,
    Left,
    Right
}

public enum TaskbarStripMode
{
    Full,
    Compact,
    UltraCompact,
    AboveTaskbar,
    Hidden
}

public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    public bool Intersects(ScreenRect other) =>
        X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;

    public bool Contains(ScreenRect other) =>
        X <= other.X && Y <= other.Y && Right >= other.Right && Bottom >= other.Bottom;

    public ScreenRect Inflate(int dx, int dy) => new(X - dx, Y - dy, Width + (dx * 2), Height + (dy * 2));
}

public static class FlyoutPlacement
{
    public static (double Left, double Top) PlaceNear(
        ScreenRect anchor,
        TaskbarEdge edge,
        double flyoutWidth,
        double flyoutHeight,
        ScreenRect workArea)
    {
        double left;
        double top;
        switch (edge)
        {
            case TaskbarEdge.Top:
                left = anchor.Right - flyoutWidth;
                top = anchor.Bottom + 8;
                break;
            case TaskbarEdge.Left:
                left = anchor.Right + 8;
                top = anchor.Bottom - flyoutHeight;
                break;
            case TaskbarEdge.Right:
                left = anchor.X - flyoutWidth - 8;
                top = anchor.Bottom - flyoutHeight;
                break;
            default:
                left = anchor.Right - flyoutWidth;
                top = anchor.Y - flyoutHeight - 8;
                break;
        }

        left = Math.Clamp(left, workArea.X + 8, workArea.Right - flyoutWidth - 8);
        top = Math.Clamp(top, workArea.Y + 8, workArea.Bottom - flyoutHeight - 8);
        return (left, top);
    }

    public static ScreenRect SelectWorkArea(
        double left,
        double top,
        double width,
        double height,
        IReadOnlyList<ScreenRect> workAreas)
    {
        if (workAreas.Count == 0)
        {
            return new ScreenRect(0, 0, 1920, 1080);
        }

        var placed = new ScreenRect(
            (int)Math.Round(left),
            (int)Math.Round(top),
            Math.Max(1, (int)Math.Round(width)),
            Math.Max(1, (int)Math.Round(height)));
        // The monitor holding most of the window, like Windows' own MonitorFromRect. Taking
        // the first intersecting area let a sliver over the primary pull the window across.
        ScreenRect? best = null;
        long bestOverlap = 0;
        foreach (var area in workAreas)
        {
            if (!area.Intersects(placed))
            {
                continue;
            }

            var overlap = (long)(Math.Min(area.Right, placed.Right) - Math.Max(area.X, placed.X))
                * (Math.Min(area.Bottom, placed.Bottom) - Math.Max(area.Y, placed.Y));
            if (overlap > bestOverlap)
            {
                bestOverlap = overlap;
                best = area;
            }
        }

        return best ?? workAreas[0];
    }

    public static (double Left, double Top) ClampToWorkArea(
        double left,
        double top,
        double width,
        double height,
        ScreenRect workArea)
    {
        var minLeft = workArea.X + 8.0;
        var minTop = workArea.Y + 8.0;
        var maxLeft = workArea.Right - width - 8;
        var maxTop = workArea.Bottom - height - 8;
        left = maxLeft < minLeft ? minLeft : Math.Clamp(left, minLeft, maxLeft);
        top = maxTop < minTop ? minTop : Math.Clamp(top, minTop, maxTop);
        return (left, top);
    }
}
