using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Services;

namespace CycleArc.Codex;

public enum UsagePaceTone
{
    /// <summary>At the observed rate the limit lasts until reset with room to spare.</summary>
    Ahead,
    /// <summary>At the observed rate the limit lasts until reset, but only just.</summary>
    Tight,
    /// <summary>At the observed rate the limit runs out before it resets.</summary>
    RunsOut
}

/// <summary>
/// How the shown limit is being spent compared with an even pace through its window.
/// <c>EvenRemainingPercent</c> is what would be left now if the window were spent evenly; the
/// popup marks it on the ring. The projection extends the average rate since the window began,
/// measured at the sample's own time, so it never assumes usage the server did not report.
/// </summary>
public sealed record UsagePace(
    UsagePaceTone Tone,
    double EvenRemainingPercent,
    DateTimeOffset? RunsOutAt,
    double? RemainingAtResetPercent,
    string Text,
    string MarkerText)
{
    /// <summary>The estimate alone, for a two-line layout. Null when the limit lasts until reset.</summary>
    public string? RunsOutText { get; init; }

    /// <summary>How long before the reset it runs out, alone. Null when the limit lasts until reset.</summary>
    public string? BeforeResetText { get; init; }
}

public static class UsagePacePresentation
{
    // A projection from the first minutes of a window is mostly noise.
    private static readonly TimeSpan MinimumElapsed = TimeSpan.FromMinutes(30);
    private const double MinimumElapsedShare = 0.10;
    // Below this share left at reset the projection is called tight rather than comfortable.
    public const double TightRemainingPercent = 15;

    /// <summary>
    /// The pace of <paramref name="window"/>, or null when it cannot be stated honestly: no
    /// healthy server sample (a Desktop history or failed sample), Cursor's allowances, an
    /// unknown percentage, duration or reset, a reset that has passed or is unconfirmed, an
    /// unused or exhausted limit, or a window too young for its rate to mean anything
    /// (under 10% of its length, and never under 30 minutes).
    /// </summary>
    public static UsagePace? From(CodexQuotaSnapshot snapshot, CodexQuotaWindow? window, DateTimeOffset now)
    {
        // A check in progress keeps describing the sample it started from.
        var basis = snapshot.Status == CodexQuotaStatus.Refreshing && snapshot.RefreshOriginStatus is { } origin
            ? snapshot with { Status = origin }
            : snapshot;
        if (window is null || basis.OrdinaryUsageBlocked || CursorUsagePresentation.IsCursor(basis.Provider)
            || !WidgetStatusPresentation.HasHealthyServerSample(basis)
            || basis.LastSuccessfulRefresh is not { } observedAt || observedAt > now
            || window.UsedPercent is not { } used || !double.IsFinite(used)
            || window.WindowDurationMinutes is not ({ } minutes and > 0)
            || window.ResetsAt is not { } resetsAt || resetsAt <= now
            || window.ResetObservation?.State is ClaudeResetObservationState.Elapsed or ClaudeResetObservationState.Stale)
        {
            return null;
        }

        var duration = TimeSpan.FromMinutes(minutes);
        var elapsed = duration - (resetsAt - observedAt);
        var minimum = TimeSpan.FromTicks(Math.Max(MinimumElapsed.Ticks, (long)(duration.Ticks * MinimumElapsedShare)));
        if (elapsed < minimum || elapsed > duration) return null;

        var usedShare = Math.Clamp(used, 0, 100);
        var remaining = 100 - usedShare;
        if (usedShare <= 0 || remaining <= 0) return null;

        var even = Math.Clamp((resetsAt - now).TotalMinutes / duration.TotalMinutes * 100, 0, 100);
        var shownEven = UsageDisplay.Fill(Math.Round(even));
        var marker = UsageDisplay.ShowsUsed
            ? UiText.T($"Even-pace mark: {shownEven:0}% used by now", $"적정 사용량 눈금: 지금 {shownEven:0}%")
            : UiText.T($"Even-pace mark: {shownEven:0}% left by now", $"적정 잔량 눈금: 지금 {shownEven:0}%");

        var ratePerMinute = usedShare / elapsed.TotalMinutes;
        var minutesLeft = remaining / ratePerMinute;
        var minutesToReset = (resetsAt - observedAt).TotalMinutes;
        // A tiny rate lasts for millennia, past what a date can hold. Compare lengths first, so a
        // date exists only for a limit that runs out before its reset.
        var runsOutAt = minutesLeft < minutesToReset
            ? observedAt.ToUniversalTime() + TimeSpan.FromMinutes(minutesLeft) : resetsAt;
        if (runsOutAt < resetsAt)
        {
            var at = runsOutAt > now ? runsOutAt : now;
            var gap = Span(resetsAt - at);
            var estimate = runsOutAt > now
                ? UiText.T($"Runs out around {CodexDisplayFormatting.ResetStamp(runsOutAt, now)}",
                    $"{CodexDisplayFormatting.ResetStamp(runsOutAt, now)}쯤 소진 예상")
                : UiText.T("Runs out soon", "곧 소진 예상");
            var beforeReset = UiText.T($"{gap} before reset", $"리셋 {gap} 전");
            return new UsagePace(UsagePaceTone.RunsOut, even, runsOutAt, null, $"{estimate} · {beforeReset}", marker)
            {
                RunsOutText = estimate,
                BeforeResetText = beforeReset
            };
        }

        var atReset = Math.Clamp(remaining - ratePerMinute * minutesToReset, 0, 100);
        var expected = UsageDisplay.Phrase($"{UsageDisplay.Fill(Math.Round(atReset)):0}%");
        var tight = atReset < TightRemainingPercent;
        var summary = tight
            ? UiText.T($"Tight · about {expected} at reset", $"빠듯함 · 리셋 때 약 {expected}")
            : UiText.T($"On track · about {expected} at reset", $"여유 · 리셋 때 약 {expected}");
        return new UsagePace(tight ? UsagePaceTone.Tight : UsagePaceTone.Ahead, even, null, atReset, summary, marker);
    }

    // Early in a window a short burst projects far ahead, and a limit that lasts almost until its
    // reset costs little. The popup still states those; only a clear case interrupts or marks.
    private const double WarningUsedPercent = 30;
    private const double WarningGapShare = 0.10;

    /// <summary>
    /// The pace when it deserves attention outside the popup: at least 30% is used and the limit
    /// runs out before its reset by at least 10% of the window. Null otherwise.
    /// </summary>
    public static UsagePace? Warning(CodexQuotaSnapshot snapshot, CodexQuotaWindow? window, DateTimeOffset now) =>
        From(snapshot, window, now) is { Tone: UsagePaceTone.RunsOut, RunsOutAt: { } runsOutAt } pace
            && window!.UsedPercent >= WarningUsedPercent
            && (window.ResetsAt!.Value - runsOutAt).TotalMinutes >= window.WindowDurationMinutes!.Value * WarningGapShare
                ? pace : null;

    // "38m", "2h 5m", "3d 4h": the gap alone, without "left" or "in".
    internal static string Span(TimeSpan span)
    {
        if (span < TimeSpan.FromMinutes(1)) return UiText.T("under a minute", "1분 미만");
        if (span.TotalDays >= 1)
            return span.Hours == 0 ? UiText.T($"{span.Days}d", $"{span.Days}일")
                : UiText.T($"{span.Days}d {span.Hours}h", $"{span.Days}일 {span.Hours}시간");
        if (span.TotalHours >= 1)
            return span.Minutes == 0 ? UiText.T($"{span.Hours}h", $"{span.Hours}시간")
                : UiText.T($"{span.Hours}h {span.Minutes}m", $"{span.Hours}시간 {span.Minutes}분");
        return UiText.T($"{span.Minutes}m", $"{span.Minutes}분");
    }
}
