using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Codex;

public enum WidgetMiniDot { Normal, Caution, NearLimit, Exhausted, Unverified }

/// <summary>One limit in an account's preview.</summary>
public sealed record WidgetMiniLimit(string Label, string ShownText, string ResetText, string BrushKey)
{
    /// This limit runs out well before its reset at the current pace.
    public bool RunsOutEarly { get; init; }
    /// The reset time as drawn, with the mark of an early end.
    public string ShownResetText => RunsOutEarly ? WidgetPeriodLine.PaceMark + ResetText : ResetText;
}

/// <summary>
/// One account in the mini widget, projected from the same <see cref="WidgetAccountModel"/> the
/// full widget shows. The expanded account follows the shared selection, so the pill, the popup
/// and the tray always name the same account.
/// </summary>
public sealed record WidgetMiniModel(
    string ProfileId,
    string Name,
    bool IsExpanded,
    string ShownText,
    double? FillPercent,
    string ResetText,
    UsageRingBand RingBand,
    UsageRingBand WorstBand,
    WidgetMiniDot Dot,
    bool IsAvailable,
    bool IsExhausted,
    bool IsWarning,
    bool IsRefreshing,
    string AccessibleName)
{
    /// <summary>Every limit, not only the one the ring shows: the badge takes the most urgent one's color.</summary>
    public IReadOnlyList<WidgetMiniLimit> Limits { get; init; } = [];

    public string StatusText { get; init; } = "";

    /// <summary>The limit in the ring runs out well before its reset at the current pace.</summary>
    public bool RunsOutEarly { get; init; }

    /// <summary>A limit the ring does not show is in a more urgent band than the one it does.</summary>
    public bool HasWorseLimit => IsAvailable && !IsWarning && WorstBand > RingBand;

    /// <summary>
    /// A ring that empties toward the limit has almost nothing left to color just when it matters,
    /// so its track takes the color instead. One that fills up is already loud by then.
    /// </summary>
    public bool TintsTrack { get; init; }

    public string DotBrushKey => Dot == WidgetMiniDot.Unverified ? "MutedBrush" : UsageRingBands.ArcBrushKey(WorstBand);

    /// <summary>
    /// The account became more urgent. The first sample, and anything lost or regained after a
    /// failed check, is not news about usage.
    /// </summary>
    public bool IsMoreUrgentThan(WidgetMiniModel? previous) =>
        previous is not null && previous.ProfileId == ProfileId
        && Dot != WidgetMiniDot.Unverified && previous.Dot != WidgetMiniDot.Unverified && Dot > previous.Dot;

    /// <summary>In the pill only a collapsed account asks for a look; the open one shows its numbers.</summary>
    public bool WorsenedFrom(WidgetMiniModel? previous) => !IsExpanded && IsMoreUrgentThan(previous);

    public static WidgetMiniModel From(WidgetAccountModel model)
    {
        var ring = model.Ring;
        var warning = model.StatusPresentation?.IsWarning ?? model.IsStale;
        var ringBand = ring.ShownBand;
        var worst = model.Periods.Select(period => period.Band ?? UsageRingBand.Normal).Append(ringBand).Max();
        var dot = warning || !ring.IsAvailable ? WidgetMiniDot.Unverified : worst switch
        {
            UsageRingBand.Caution => WidgetMiniDot.Caution,
            UsageRingBand.NearLimit => WidgetMiniDot.NearLimit,
            UsageRingBand.Exhausted => WidgetMiniDot.Exhausted,
            _ => WidgetMiniDot.Normal
        };
        var lines = new List<string> { model.DisplayName + " · " + model.Provider.Name() };
        lines.AddRange(model.Periods.Select(PeriodText));
        if (model.ShowStatusRow && model.StatusText.Length > 0) lines.Add(model.StatusText);
        return new WidgetMiniModel(model.ProfileId, model.DisplayName, model.IsSelected,
            model.RingShownValueText, ring.IsAvailable ? ring.FillPercent : null,
            model.Periods.FirstOrDefault(period => period.IsRepresentative)?.ShortResetText ?? CodexDeadlineFormatting.NoShortReset,
            ringBand, worst, dot, ring.IsAvailable, ring.IsAvailable && ring.IsExhausted, warning, model.IsRefreshing,
            string.Join(", ", lines))
        {
            Limits = model.Periods.Select(period => new WidgetMiniLimit(period.PeriodLabel, period.ShownWidgetText, period.ResetText,
                warning || period.Band is not { } band ? "MutedBrush" : UsageRingBands.ArcBrushKey(band)) { RunsOutEarly = period.PaceWarning is not null }).ToArray(),
            RunsOutEarly = model.Periods.Any(period => period.IsRepresentative && period.PaceWarning is not null),
            StatusText = model.ShowStatusRow ? model.StatusText : "",
            TintsTrack = ring.IsAvailable && !UsageDisplay.ShowsUsed && ringBand >= UsageRingBand.NearLimit
        };
    }

    private static string PeriodText(WidgetPeriodLine period)
    {
        var text = period.PeriodLabel + " · " + period.ShownWidgetText;
        if (!string.IsNullOrEmpty(period.ResetText)) text += " · " + UiText.WidgetReset + " " + period.ResetText;
        var label = period.Band is { } band ? UsageRingBands.Label(band) : "";
        if (label.Length > 0) text += " · " + label;
        return period.PaceWarning is { } pace ? text + " · " + pace : text;
    }
}

public enum WidgetTraySide { Left, Right, Above, Below }

/// <summary>Sizes of the mini widget and where its tool tray opens, in unscaled DIP.</summary>
public static class WidgetMiniLayout
{
    public const double Height = 28;
    public const double ExpandedWidth = 132;
    public const double DotWidth = 24;
    /// A collapsed account's ring: the open ring's shape, a little smaller.
    public const double CollapsedRing = 14;
    public const double ChromeWidth = 10; // 4 padding and 1 border on each side
    public const double TrayWidth = 145;
    public const double TrayGap = 4;
    /// The full widget's tools add Settings and Close.
    public const double FullTrayWidth = TrayWidth + 52;

    /// <summary>One account is always expanded, so switching accounts never changes the width.</summary>
    public static double Width(int accounts) => ChromeWidth + ExpandedWidth + Math.Max(0, accounts - 1) * DotWidth;

    /// <summary>
    /// Keeps the preferred side while the tray fits there, then the other, then the roomier one.
    /// The pill itself never moves to make room.
    /// </summary>
    public static WidgetTraySide TraySide(double left, double width, double scale, ScreenRect workArea,
        WidgetTraySide preferred = WidgetTraySide.Left)
    {
        var need = (TrayWidth + TrayGap) * scale;
        var roomLeft = left - workArea.X;
        var roomRight = workArea.Right - (left + width);
        var fitsLeft = roomLeft >= need;
        var fitsRight = roomRight >= need;
        if (preferred == WidgetTraySide.Left ? fitsLeft : fitsRight) return preferred;
        if (fitsLeft) return WidgetTraySide.Left;
        if (fitsRight) return WidgetTraySide.Right;
        return roomLeft >= roomRight ? WidgetTraySide.Left : WidgetTraySide.Right;
    }

    /// <summary>The full widget's tools sit above it, or below when the screen edge is too close.</summary>
    public static WidgetTraySide FullTraySide(double top, double height, double scale, ScreenRect workArea)
    {
        var need = (Height + TrayGap) * scale;
        return top - workArea.Y >= need || workArea.Bottom - (top + height) < need ? WidgetTraySide.Above : WidgetTraySide.Below;
    }
}
