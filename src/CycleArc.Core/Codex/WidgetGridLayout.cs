namespace CycleArc.Codex;

/// <summary>
/// How many account modules the widget puts on one row, and how the rest wrap, for the work
/// area the widget currently sits on. Pure DIP arithmetic with no WPF type, so the wrapping
/// rule can be tested without a desktop. Physical pixels never reach this: callers convert
/// monitor rectangles to DIP first, exactly as <see cref="WidgetPlacement"/> expects them.
/// </summary>
public sealed record WidgetGridLayout(int Columns, int Rows, double Width, double Height, bool Scrolls)
{
    /// One account module. Wide enough for a display name, a ring and two period lines.
    public const double ModuleWidth = 240;

    /// A compact module: identity and ring only, for people who want the widget small.
    public const double CompactModuleWidth = 150;

    /// The gap between neighbouring modules, horizontally and between wrapped rows.
    /// Four is a whole number of pixels at 100, 125, 150, 175 and 200%, so no account is cut.
    public const double SeparatorThickness = 4;

    /// The rounded panel's own border and padding, added around the module grid.
    public const double ChromeWidth = 12;
    public const double ChromeHeight = 12;

    /// The widget keeps this much clear of the work-area edge before it wraps or scrolls.
    public const double EdgeMargin = 8;

    /// Height available to the module grid once the panel chrome and header are taken out.
    public double ModuleViewportHeight { get; init; }

    /// <summary>
    /// Extra DIP a WPF measure may occupy beyond <see cref="Width"/> after 1 DIP hairlines
    /// (the panel's two vertical borders and each inter-column separator) snap to whole
    /// device pixels. At 150% DPI those 1.5 px lines become 2 px, so three modules measure
    /// 1⅓ DIP wider than the DIP formula (721⅓ vs 720). Wrapping still uses <see cref="Width"/>.
    /// </summary>
    public double HairlineRoundingSlack(double dpiScaleX)
    {
        var scale = dpiScaleX > 0 && double.IsFinite(dpiScaleX) ? dpiScaleX : 1;
        var snapped = Math.Round(scale, MidpointRounding.AwayFromZero);
        var extraDipPerHairline = Math.Max(0, (snapped - scale) / scale);
        return extraDipPerHairline * (2 + Math.Max(Columns - 1, 0));
    }

    public static WidgetGridLayout For(int accountCount, double headerHeight, double moduleHeight, ScreenRect workArea) =>
        For(accountCount, headerHeight, Repeat(accountCount, moduleHeight), workArea);

    /// <param name="moduleHeights">
    /// One measured height per account, in account-management order. Row height is the tallest
    /// module on that row; a short first account cannot hide later taller rows from scrolling.
    /// </param>
    /// <param name="scrollbarWidth">
    /// Reserved when the grid scrolls so the last column's numbers are not clipped by the
    /// vertical bar. Ignored while the grid still fits. DIP, like every other length here.
    /// </param>
    public static WidgetGridLayout For(int accountCount, double headerHeight, IReadOnlyList<double> moduleHeights,
        ScreenRect workArea, double scrollbarWidth = 0, double moduleWidth = ModuleWidth)
    {
        var count = Math.Max(accountCount, 1);
        headerHeight = double.IsFinite(headerHeight) && headerHeight > 0 ? headerHeight : 0;
        scrollbarWidth = double.IsFinite(scrollbarWidth) && scrollbarWidth > 0 ? scrollbarWidth : 0;
        var heights = Normalize(count, moduleHeights);
        var tallest = heights.Max();

        // One module always fits, even on a work area narrower than the module: the placement
        // clamp then anchors the panel inside the monitor instead of shrinking the text.
        moduleWidth = double.IsFinite(moduleWidth) && moduleWidth > 0 ? moduleWidth : ModuleWidth;
        var usable = Math.Max(workArea.Width - (2 * EdgeMargin) - ChromeWidth, moduleWidth);
        var columns = ColumnsFor(usable, count, moduleWidth);
        var (rows, grid) = GridHeight(count, columns, heights);
        var height = ChromeHeight + headerHeight + grid;

        // Above the work area the module grid scrolls; the header and the panel stay put.
        // The floor keeps one full (tallest) module readable inside the scrolling viewport.
        var maximum = Math.Max(workArea.Height - (2 * EdgeMargin), ChromeHeight + headerHeight + tallest);
        var scrolls = height > maximum;
        if (scrolls && scrollbarWidth > 0)
        {
            var columnsWithBar = ColumnsFor(Math.Max(usable - scrollbarWidth, moduleWidth), count, moduleWidth);
            if (columnsWithBar != columns)
            {
                columns = columnsWithBar;
                (rows, grid) = GridHeight(count, columns, heights);
                height = ChromeHeight + headerHeight + grid;
                scrolls = height > maximum;
            }
        }

        var width = ChromeWidth + (columns * moduleWidth) + ((columns - 1) * SeparatorThickness)
            + (scrolls ? scrollbarWidth : 0);
        var outer = scrolls ? maximum : height;
        return new WidgetGridLayout(columns, rows, width, outer, scrolls)
        {
            ModuleViewportHeight = Math.Max(outer - ChromeHeight - headerHeight, tallest)
        };
    }

    private static int ColumnsFor(double usableWidth, int count, double moduleWidth)
    {
        var fits = (int)Math.Floor((usableWidth + SeparatorThickness) / (moduleWidth + SeparatorThickness));
        return Math.Clamp(fits, 1, count);
    }

    private static (int Rows, double Grid) GridHeight(int count, int columns, double[] heights)
    {
        var rows = (int)Math.Ceiling(count / (double)columns);
        var grid = 0d;
        for (var row = 0; row < rows; row++)
        {
            var start = row * columns;
            var end = Math.Min(start + columns, count);
            var rowHeight = 1d;
            for (var i = start; i < end; i++) rowHeight = Math.Max(rowHeight, heights[i]);
            grid += rowHeight;
        }
        return (rows, grid + ((rows - 1) * SeparatorThickness));
    }

    private static double[] Repeat(int accountCount, double moduleHeight)
    {
        var count = Math.Max(accountCount, 1);
        var height = double.IsFinite(moduleHeight) && moduleHeight > 0 ? moduleHeight : 1;
        var heights = new double[count];
        Array.Fill(heights, height);
        return heights;
    }

    private static double[] Normalize(int count, IReadOnlyList<double> moduleHeights)
    {
        var heights = new double[count];
        for (var i = 0; i < count; i++)
        {
            var value = i < moduleHeights.Count ? moduleHeights[i] : 0;
            heights[i] = double.IsFinite(value) && value > 0 ? value : 1;
        }
        return heights;
    }
}
