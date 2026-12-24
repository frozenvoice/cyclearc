using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Codex;

/// <summary>One limit the popup's ring does not show, as one compact line with a bar.</summary>
public sealed record FlyoutLimitRow(string Label, string? Note, string ShownText, string ResetText, string? ResetTooltip,
    double? FillPercent, string BarBrushKey, bool IsExhausted);

/// <summary>The limit the ring shows, in words beside it.</summary>
public sealed record FlyoutRingCaption(string Period, string ResetText, string? CountdownText, string? ResetTooltip);

/// <summary>
/// The popup's default view. It names every limit <see cref="CodexDisplayFormatting.Rows"/> names;
/// the used percentages and exact reset dates stay in those rows, which the popup folds away.
/// </summary>
public static class FlyoutLimitPresentation
{
    public static FlyoutRingCaption Ring(CodexQuotaSnapshot snapshot, CodexQuotaWindow? window, DateTimeOffset now)
    {
        if (window is null) return new(UiText.T("No limit yet", "한도 정보 없음"), "", null, null);
        var period = Label(snapshot, window);
        if (!CodexDisplayFormatting.ShowsQuotaWindows(snapshot)) return new(period, "", null, null);
        var state = window.ResetObservation?.State;
        if (window.ResetsAt is not { } resetsAt || state is ClaudeResetObservationState.Elapsed
                or ClaudeResetObservationState.Stale or ClaudeResetObservationState.NotProvided)
            return new(period, window.ResetObservation is null ? UiText.ResetNotProvided : ClaudeResetPresentation.Stamp(window, now),
                null, ResetTooltip(snapshot, window, now));
        var stamp = CodexDisplayFormatting.ResetStamp(resetsAt, now);
        return new(period, UiText.T($"Resets {stamp}", $"{stamp}에 리셋"), Countdown(window, now), ResetTooltip(snapshot, window, now));
    }

    public static IReadOnlyList<FlyoutLimitRow> Others(CodexQuotaSnapshot snapshot, CodexQuotaWindow? ringWindow, DateTimeOffset now)
    {
        if (!CodexDisplayFormatting.ShowsQuotaWindows(snapshot)) return [];
        var cursor = CursorUsagePresentation.IsCursor(snapshot);
        var rows = new List<FlyoutLimitRow>();
        foreach (var window in snapshot.Windows)
        {
            // Cursor's on-demand spending has its own section.
            if (ReferenceEquals(window, ringWindow) || cursor && window.LimitId == "cursor-on-demand") continue;
            var known = UsagePercentFormatting.IsValid(window.UsedPercent)
                && window.IsEnabled != false && !window.IsUnlimited && window.RemainingAmount is null;
            // A rounded Codex 100% is not a confirmed stop, so it reads as close to the limit, like the ring.
            var approximate = UsagePercentFormatting.IsApproximateZero(window, snapshot);
            var effectiveUsed = UsagePercentFormatting.EffectiveUsedPercent(window, snapshot);
            var effectiveRemaining = UsagePercentFormatting.EffectiveRemainingPercent(window, snapshot);
            rows.Add(new(Label(snapshot, window), null,
                cursor ? CursorUsagePresentation.ShownDetailText(window) : UsageDisplay.Detail(window, snapshot),
                Countdown(window, now), ResetTooltip(snapshot, window, now), known ? UsageDisplay.Fill(effectiveRemaining) : null,
                UsageRingBands.ArcBrushKey(approximate ? UsageRingBand.NearLimit : UsageRingBands.From(effectiveUsed)),
                !approximate && (cursor && window.RemainingAmount is { } amount ? amount == 0 : effectiveUsed >= 100)));
        }
        // Same rule as the detail rows: a model limit whose reset has passed is out of date.
        if (snapshot.Provider == UsageProviderId.Claude && snapshot.ClaudeModelLimits is { } models)
            foreach (var limit in models.Where(limit => limit.ResetsAt is null || limit.ResetsAt > now))
            {
                var name = CodexDisplayFormatting.ModelLimitName(limit.Model);
                rows.Add(new(UiText.T($"{name} weekly", $"{name} 주간"),
                    limit.WeeklySharePercent is { } share ? UiText.ModelWeeklyShare(share) : null,
                    UsagePercentFormatting.Detail(UsageDisplay.Fill(100 - limit.UsedPercentage)),
                    CodexDeadlineFormatting.ResetCountdown(limit.ResetsAt, now), CodexDeadlineFormatting.ResetStampTooltip(limit.ResetsAt),
                    UsageDisplay.Fill(100 - limit.UsedPercentage), UsageRingBands.ArcBrushKey(UsageRingBands.From(limit.UsedPercentage)),
                    limit.UsedPercentage >= 100));
            }
        return rows;
    }

    private static string Label(CodexQuotaSnapshot snapshot, CodexQuotaWindow window) => CursorUsagePresentation.IsCursor(snapshot)
        ? CursorUsagePresentation.QuotaLabel(window.LimitId) : CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes);

    private static string Countdown(CodexQuotaWindow window, DateTimeOffset now) => window.ResetObservation is null
        ? CodexDeadlineFormatting.ResetCountdown(window.ResetsAt, now) : ClaudeResetPresentation.Countdown(window, now);

    private static string? ResetTooltip(CodexQuotaSnapshot snapshot, CodexQuotaWindow window, DateTimeOffset now) =>
        window.ResetObservation is null ? CodexDeadlineFormatting.ResetStampTooltip(window.ResetsAt)
            : ClaudeResetPresentation.Tooltip(window, now, snapshot);
}
