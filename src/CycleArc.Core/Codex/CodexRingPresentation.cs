using CycleArc.Services;
using CycleArc.Models;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;

namespace CycleArc.Codex;

/// <summary>
/// Everything the Flyout Codex ring needs, computed once so the WPF code-behind only
/// assigns values instead of re-deriving Codex display policy.
/// </summary>
public sealed record CodexRingPresentation(
    double? UsedPercent,
    bool IsAvailable,
    bool IsDangerLevel,
    string CenterValueText,
    string CenterSubLabel)
{
    public CodexQuotaWindow? Window { get; init; }
    // Color band of this ring's own limit, from the unrounded value; unknown stays Normal.
    public UsageRingBand Band { get; init; }

    // The popup and widget rings fill with what is left of this limit. The color band above
    // still comes from the unrounded usage, so an almost empty ring reads as a warning.
    // Only a valid source value (0-100) has a remainder: an out-of-range value keeps its
    // clamped usage for the tray, but draws no fill here, matching its "?" text.
    public double? RemainingPercent { get; init; }
    public bool IsApproximateZero { get; init; }
    // A rounded Codex 100% is not a confirmed stop, so its arc keeps the near-limit color.
    public UsageRingBand ShownBand => IsApproximateZero ? UsageRingBand.NearLimit : Band;
    public bool IsExhausted => RemainingPercent == 0 && !IsApproximateZero;
    // Remaining text uses the shared validation: invalid or absent usage stays unknown.
    public string RemainingValueText { get; init; } = "?";
    public string RemainingSubLabel { get; init; } = UiText.CodexLegendRemaining;

    // The same limit in the basis the person chose (UsageDisplay): what the ring fills, its
    // number and its caption. The remainder above stays what exhaustion and comparisons use.
    public double? FillPercent { get; init; }
    public string ShownValueText { get; init; } = "?";
    public string ShownSubLabel { get; init; } = UsageDisplay.Caption;

    public static CodexRingPresentation FromDetail(CodexQuotaSnapshot snapshot,
        UsagePeriodPreference preference = UsagePeriodPreference.Auto, CodexQuotaWindow? representative = null)
    {
        var ring = From(snapshot, preference, representative);
        return ring with
        {
            // Format the original value, not the clamped geometry or widget glyph.
            CenterValueText = UsagePercentFormatting.Detail(ring.IsAvailable && ring.Window is not null
                ? UsagePercentFormatting.EffectiveUsedPercent(ring.Window, snapshot) : null)
        };
    }

    /// <summary>
    /// The ring of the snapshot's representative window. A <paramref name="representative"/>
    /// chosen by a shared policy (Cursor's recent-request pool) is used only when it is one of
    /// this snapshot's own windows; otherwise the period preference decides as before.
    /// </summary>
    public static CodexRingPresentation From(CodexQuotaSnapshot snapshot, UsagePeriodPreference preference = UsagePeriodPreference.Auto,
        CodexQuotaWindow? representative = null)
    {
        var window = representative is not null && snapshot.Windows.Any(candidate => ReferenceEquals(candidate, representative))
            ? representative
            : snapshot.DisplayWindow(preference);
        var rawUsed = snapshot.Status is CodexQuotaStatus.Available or CodexQuotaStatus.Stale or CodexQuotaStatus.Refreshing
            ? window?.UsedPercent : null;
        if (rawUsed is double raw && !double.IsFinite(raw)) rawUsed = null;
        var used = rawUsed is not null && window is not null
            ? UsagePercentFormatting.EffectiveUsedPercent(window, snapshot) : rawUsed;
        var clamped = used is double value ? Math.Clamp(value, 0, 100) : (double?)null;
        var remaining = used is >= 0 and <= 100 ? 100 - used : null;
        var usedLabel = window is null ? UiText.CodexLegendUsed :
            CursorUsagePresentation.IsCursor(snapshot.Provider) ? CursorUsagePresentation.RingLabel(window.LimitId) :
            window.Kind == CodexWindowKind.Weekly ? UiText.T("Weekly used", "주간 사용") :
            UiText.T($"{CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes)} used",
                $"{CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes)} 사용");
        var remainingLabel = RemainingLabel(window, snapshot.Provider);
        return new CodexRingPresentation(
            UsedPercent: clamped,
            IsAvailable: clamped is not null,
            IsDangerLevel: clamped is >= 100,
            CenterValueText: CodexDisplayFormatting.PercentText(used, snapshot.Provider),
            CenterSubLabel: usedLabel)
        {
            Window = window,
            Band = clamped is null ? UsageRingBand.Normal : UsageRingBands.From(used),
            RemainingPercent = remaining,
            IsApproximateZero = used.HasValue && window is not null && UsagePercentFormatting.IsApproximateZero(window, snapshot),
            RemainingValueText = clamped is not null && window is not null
                ? UsagePercentFormatting.DetailRemaining(window, snapshot) : "?",
            RemainingSubLabel = remainingLabel,
            FillPercent = UsageDisplay.Fill(remaining),
            ShownValueText = clamped is not null && window is not null ? UsageDisplay.Detail(window, snapshot) : "?",
            ShownSubLabel = UsageDisplay.ShowsUsed ? usedLabel : remainingLabel
        };
    }

    /// <summary>An account's ring, with the Cursor recent-request pool rule the popup and widget also apply.</summary>
    public static CodexRingPresentation For(CodexAccountView account, UsagePeriodPreference preference, DateTimeOffset now) =>
        From(account.Snapshot, preference, CursorRingPolicy.Resolve(account.Snapshot, account.CursorActivity, now).Window);

    private static string RemainingLabel(CodexQuotaWindow? window, UsageProviderId provider)
    {
        if (window is null) return UiText.CodexLegendRemaining;
        if (CursorUsagePresentation.IsCursor(provider))
        {
            var period = CursorUsagePresentation.QuotaPeriodLabel(window.LimitId);
            return CursorUsagePresentation.QuotaLabel(window.LimitId) + Environment.NewLine
                + (period is null ? UiText.CodexLegendRemaining : UiText.T($"{period} left", $"{period} 남음"));
        }
        return window.Kind == CodexWindowKind.Weekly
            ? UiText.T("Weekly left", "주간 남음")
            : UiText.T($"{CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes)} left",
                $"{CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes)} 남음");
    }
}
