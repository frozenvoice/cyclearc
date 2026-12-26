using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Codex;

/// <summary>One provided limit window, as one compact line inside a widget module.</summary>
public sealed record WidgetPeriodLine(
    CodexWindowKind Kind,
    int? WindowDurationMinutes,
    string PeriodLabel,
    string ShownText,
    string ResetText,
    string? ResetTooltip,
    bool IsRepresentative)
{
    public string? CadenceLabel { get; init; }
    // Cursor headings may share a countdown only for the same reported deadline,
    // including its full precision; missing timestamps never inherit a sibling's date.
    public DateTimeOffset? ResetsAt { get; init; }
    public string? Tooltip { get; init; }
    public string ShownWidgetText { get; init; } = ShownText;
    /// The number alone, for the widget line; the ring beside it already says what it counts.
    public string ValueText { get => _valueText ?? ShownWidgetText; init => _valueText = value; }
    private readonly string? _valueText;
    // Validated remainder of this limit for its small bar; unknown usage draws no bar.
    public double? RemainingPercent { get; init; }
    // Usage band of the unrounded value, the same rule the rings use.
    public string BarBrushKey { get; init; } = UsageRingBands.ArcBrushKey(UsageRingBand.Normal);
    // Urgency of this limit, or null when its usage is unknown. An approximate zero is near the
    // limit, never exhausted, matching the ring's own label.
    public UsageRingBand? Band { get; init; }
    // One-unit countdown for the mini widget; ResetText and the tooltip keep the full wording.
    public string ShortResetText { get; init; } = CodexDeadlineFormatting.NoShortReset;
    /// Marks a countdown this limit is not expected to last until. The words are in PaceWarning.
    public const string PaceMark = "↘ ";
    /// The popup's pace sentence when the limit runs out well before its reset; otherwise null.
    public string? PaceWarning { get; init; }

    /// <summary>
    /// The countdown as drawn. The mark takes the place of "in" / "후", so a warned row needs no
    /// more width than a plain one and never wraps because of it.
    /// </summary>
    public string ShownResetText
    {
        get
        {
            if (PaceWarning is null || string.IsNullOrEmpty(ResetText)) return ResetText;
            var bare = ResetText.StartsWith("in ", StringComparison.Ordinal) ? ResetText[3..]
                : ResetText.EndsWith(" 후", StringComparison.Ordinal) ? ResetText[..^2] : ResetText;
            return PaceMark + bare;
        }
    }
}

/// <summary>
/// One account as the floating widget shows it: the identity, the representative ring and
/// a compact summary of the periods the provider reported. Computed from the same
/// <see cref="CodexAccountView"/> the popup and tray use, so the widget never collects usage
/// of its own and cannot disagree with them.
/// </summary>
public sealed record WidgetAccountModel(
    string ProfileId,
    string DisplayName,
    UsageProviderId Provider,
    CodexRingPresentation Ring,
    IReadOnlyList<WidgetPeriodLine> Periods,
    string StatusText,
    bool IsStale,
    bool IsSelected,
    string Tooltip)
{
    public string? RingTargetLabel { get; init; }
    public WidgetStatusPresentation? StatusPresentation { get; init; }
    public bool IsRefreshing { get; init; }
    // Keep the full status for tooltips/accessibility even when the healthy footer is folded.
    public bool ShowStatusRow { get; init; } = !string.IsNullOrEmpty(StatusText);
    // Widget glyphs only: keep the shared ring's precise text, percentage and danger state.
    public string RingValueText
    {
        get => _ringValueText ?? UsagePercentFormatting.Widget(Ring.IsAvailable ? Ring.Window?.UsedPercent : null);
        init => _ringValueText = value;
    }
    private readonly string? _ringValueText;
    // The ring's own number in the chosen basis at widget precision. What is left shares its
    // rounding with the used value above.
    public string RingShownValueText { get; init; } = "?";

    public static WidgetAccountModel From(CodexAccountView account, bool selected,
        UsagePeriodPreference preference = UsagePeriodPreference.Auto, DateTimeOffset? now = null)
    {
        var at = now ?? DateTimeOffset.Now;
        var snapshot = account.Snapshot;
        var statusPresentation = WidgetStatusPresentation.From(snapshot, at, account.IsSigningIn);
        var refreshing = account.IsRefreshing || snapshot.Status == CodexQuotaStatus.Refreshing;
        if (refreshing)
        {
            var checking = UiText.T("Checking…", "확인 중…");
            // A retry must retain its previous failure and observation time. Activity only
            // adds context to the display; it never changes the source snapshot or quota.
            statusPresentation = statusPresentation with
            {
                Summary = statusPresentation.IsWarning ? statusPresentation.Summary : checking,
                Severity = statusPresentation.IsWarning ? WidgetStatusSeverity.Warning : WidgetStatusSeverity.Pending,
                DetailText = checking + Environment.NewLine + statusPresentation.DetailText,
                ShowRow = true
            };
        }
        var protectedIdentity = WidgetStatusPresentation.HidesQuota(snapshot);
        var cursorProtected = CursorUsagePresentation.IsCursor(snapshot)
            && CursorIdentityRequiresReconnection(snapshot);
        var ringSnapshot = snapshot;
        if (protectedIdentity) ringSnapshot = snapshot with { Windows = [] };
        if (CursorUsagePresentation.IsCursor(snapshot))
        {
            var visibleWindows = cursorProtected ? [] : CursorPeriodWindows(snapshot);
            // The ring must not introduce a fourth allowance omitted from the summary.
            // Retain the shared selection/calculation among eligible source windows,
            // without mutating the full snapshot used by the popup, tray and tooltip.
            ringSnapshot = snapshot with
            {
                // CursorPeriodWindows is deliberately canonical (Cursor Models, Other Models,
                // Grok Bot). Keep that order for the shared DisplayWindow known-value fallback
                // even when the provider returns its windows in a different order.
                Windows = visibleWindows
            };
        }
        // The shared Cursor rule may name the latest request's pool; it is one of the
        // canonical windows above, so the summary below highlights the same limit.
        var cursorLink = CursorUsagePresentation.IsCursor(snapshot) && !cursorProtected
            ? CursorRingPolicy.Resolve(snapshot, account.CursorActivity, at)
            : CursorRingLink.None;
        var ring = CodexRingPresentation.FromDetail(ringSnapshot, preference, cursorLink.Window);

        // A mismatched or unverified identity must never surface the previous binding's numbers,
        // so its module shows the reconnection status alone.
        var periods = CodexDisplayFormatting.ShowsQuotaWindows(snapshot)
            && !CodexIdentityPresentation.NeedsReconnection(snapshot)
            && !cursorProtected
            && !protectedIdentity
            ? Lines(snapshot, ring, at)
            : [];

        var status = statusPresentation.Summary;

        var model = new WidgetAccountModel(
            account.Profile.Id,
            account.DisplayName,
            account.Profile.Provider,
            ring,
            periods,
            status,
            snapshot.Status == CodexQuotaStatus.Stale
                && snapshot.TechnicalDetail is not (CursorSession.ExpiredFailure or ClaudeDesktopSession.ExpiredFailure),
            selected,
            CursorUsagePresentation.IsCursor(snapshot)
                ? account.DisplayName + Environment.NewLine + CursorTooltip(snapshot, ring, at, cursorProtected, account.CursorActivity, cursorLink)
                : account.DisplayName + Environment.NewLine + CycleArcPresentation.Tooltip(ringSnapshot, preference));

        return model with
        {
            StatusPresentation = statusPresentation,
            IsRefreshing = refreshing,
            ShowStatusRow = statusPresentation.ShowRow,
            RingValueText = ring.IsAvailable && ring.Window is { } usedWindow
                ? UsagePercentFormatting.Widget(UsagePercentFormatting.EffectiveUsedPercent(usedWindow, ringSnapshot)) : "?",
            RingShownValueText = ring.IsApproximateZero ? ring.ShownValueText
                : ring.IsAvailable && ring.Window is { } shown ? UsageDisplay.Widget(shown, ringSnapshot) : "?",
            Tooltip = model.Tooltip + Environment.NewLine + statusPresentation.DetailText,
            RingTargetLabel = CursorUsagePresentation.IsCursor(snapshot) && !cursorProtected && ring.Window is not null
                ? CursorUsagePresentation.QuotaLabel(ring.Window.LimitId)
                : null
        };
    }

    // Shared with the popup detail, which folds the same healthy status text.
    public static bool HasHealthyServerSample(CodexQuotaSnapshot snapshot) =>
        WidgetStatusPresentation.HasHealthyServerSample(snapshot);

    public static IReadOnlyList<WidgetAccountModel> All(IReadOnlyList<CodexAccountView> accounts, string selectedId,
        UsagePeriodPreference preference = UsagePeriodPreference.Auto, DateTimeOffset? now = null) =>
        // Account management owns the order; the widget never re-sorts by urgency or usage.
        accounts.Select(account => From(account, account.Profile.Id == selectedId, preference, now)).ToArray();

    private static IReadOnlyList<WidgetPeriodLine> Lines(CodexQuotaSnapshot snapshot, CodexRingPresentation ring,
        DateTimeOffset at)
    {
        if (CursorUsagePresentation.IsCursor(snapshot))
        {
            var cursorWindows = CursorPeriodWindows(snapshot);
            return cursorWindows.Select(window => CursorLine(window, ring, at)).ToArray();
        }

        // The represented period leads so the ring and its line read together; every other
        // period the response carried keeps the provider's own order below it. Periods the
        // response did not carry are never invented.
        var ordered = snapshot.Windows.Where(window => ReferenceEquals(window, ring.Window))
            .Concat(snapshot.Windows.Where(window => !ReferenceEquals(window, ring.Window)));
        return ordered.Select(window => new WidgetPeriodLine(
            window.Kind,
            window.WindowDurationMinutes,
            CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes),
            UsageDisplay.Labeled(UsageDisplay.Detail(window, snapshot)),
            window.ResetObservation is null ? CodexDeadlineFormatting.ResetCountdown(window.ResetsAt, at)
                : ClaudeResetPresentation.Countdown(window, at),
            window.ResetObservation is null ? CodexDeadlineFormatting.ResetStampTooltip(window.ResetsAt)
                : ClaudeResetPresentation.Tooltip(window, at, snapshot),
            ReferenceEquals(window, ring.Window))
        {
            ShownWidgetText = UsageDisplay.Labeled(UsageDisplay.Widget(window, snapshot)),
            ValueText = UsageDisplay.Widget(window, snapshot),
            RemainingPercent = UsagePercentFormatting.EffectiveRemainingPercent(window, snapshot),
            BarBrushKey = UsageRingBands.ArcBrushKey(UsageRingBands.From(UsagePercentFormatting.EffectiveUsedPercent(window, snapshot))),
            Band = LimitBand(window, snapshot),
            ShortResetText = window.ResetObservation is null ? CodexDeadlineFormatting.ShortReset(window.ResetsAt, at)
                : ClaudeResetPresentation.ShortCountdown(window, at),
            PaceWarning = UsagePacePresentation.Warning(snapshot, window, at)?.Text
        }).ToArray();
    }

    private static UsageRingBand? LimitBand(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        window.IsEnabled == false || window.IsUnlimited || !UsagePercentFormatting.IsValid(window.UsedPercent) ? null
            : UsagePercentFormatting.IsApproximateZero(window, snapshot) ? UsageRingBand.NearLimit
            : UsageRingBands.From(UsagePercentFormatting.EffectiveUsedPercent(window, snapshot));

    private static WidgetPeriodLine CursorLine(CodexQuotaWindow window, CodexRingPresentation ring, DateTimeOffset at)
    {
        var resetTooltip = CodexDeadlineFormatting.ResetStampTooltip(window.ResetsAt);
        return new WidgetPeriodLine(
            window.Kind,
            window.WindowDurationMinutes,
            CursorUsagePresentation.QuotaLabel(window.LimitId),
            CursorUsagePresentation.ShownText(window),
            CodexDeadlineFormatting.ResetCountdown(window.ResetsAt, at),
            resetTooltip,
            ReferenceEquals(window, ring.Window))
        {
            CadenceLabel = CursorUsagePresentation.QuotaPeriodLabel(window.LimitId),
            ResetsAt = window.ResetsAt,
            Tooltip = CursorWindowTooltip(window),
            // Round directly from the percentage, never from an already formatted string.
            // Amounts, disabled/unlimited states and all tooltip text retain their own format.
            ShownWidgetText = window.IsEnabled != false && !window.IsUnlimited && CursorUsagePresentation.CurrentBalance(window) is null
                ? UsageDisplay.Widget(window)
                : CursorUsagePresentation.ShownText(window),
            // A percentage allowance gets the same small bar as other providers; money,
            // unlimited and disabled allowances keep their text only.
            RemainingPercent = window.IsEnabled != false && !window.IsUnlimited && CursorUsagePresentation.CurrentBalance(window) is null
                && window.UsedPercent is >= 0 and <= 100 ? window.RemainingPercent : null,
            BarBrushKey = UsageRingBands.ArcBrushKey(UsageRingBands.From(window.UsedPercent)),
            Band = LimitBand(window),
            ShortResetText = CodexDeadlineFormatting.ShortReset(window.ResetsAt, at)
        };
    }

    private static IReadOnlyList<CodexQuotaWindow> CursorPeriodWindows(CodexQuotaSnapshot snapshot)
    {
        var result = new List<CodexQuotaWindow>(3);
        foreach (var key in new[] { "auto", "api", "sand" })
        {
            var window = snapshot.Windows.FirstOrDefault(candidate =>
                candidate.IsEnabled != false && CursorUsagePresentation.AllowanceKey(candidate.LimitId) == key);
            if (window is not null) result.Add(window);
        }

        return result;
    }

    private static string CursorStatusText(CodexQuotaSnapshot snapshot, DateTimeOffset now)
    {
        if (snapshot.Status == CodexQuotaStatus.Stale && snapshot.TechnicalDetail == CursorSession.ExpiredFailure)
        {
            var waiting = CursorUsagePresentation.FailureText(snapshot.TechnicalDetail);
            return CodexDeadlineFormatting.Elapsed(snapshot.LastSuccessfulRefresh, now) is { } waitingElapsed
                ? waiting + " · " + waitingElapsed : waiting;
        }
        if (snapshot.Status == CodexQuotaStatus.Stale)
        {
            var stale = UiText.T("Stale data", "오래된 데이터");
            if (CursorUsagePresentation.FailureText(snapshot.TechnicalDetail) is { Length: > 0 } staleFailure)
                stale += " · " + staleFailure;
            if (CodexDeadlineFormatting.Elapsed(snapshot.LastSuccessfulRefresh, now) is { } staleElapsed)
                stale += " · " + staleElapsed;
            return stale;
        }

        var status = CycleArcPresentation.StatusLabel(snapshot);
        if (snapshot.Status == CodexQuotaStatus.Available
            && status == UiText.T("Updated", "업데이트됨")
            && CodexDeadlineFormatting.Elapsed(snapshot.LastSuccessfulRefresh, now) is { } elapsed)
        {
            return status + " · " + elapsed;
        }

        return status;
    }

    private static string CursorTooltip(CodexQuotaSnapshot snapshot, CodexRingPresentation ring,
        DateTimeOffset at, bool protectedSnapshot, CursorActivityView? activity, CursorRingLink link)
    {
        var lines = new List<string>();
        var status = CursorStatusText(snapshot, at);
        if (!string.IsNullOrWhiteSpace(status)) lines.Add(UiText.T($"Status: {status}", $"상태: {status}"));
        if (CursorUsagePresentation.FailureText(snapshot.TechnicalDetail) is { Length: > 0 } failure
            && !status.Contains(failure, StringComparison.Ordinal))
            lines.Add(failure);
        lines.Add(CursorUsagePresentation.UpdatedText(snapshot));

        var ringTarget = !protectedSnapshot && ring.Window is not null
            ? CursorUsagePresentation.QuotaLabel(ring.Window.LimitId)
            : UiText.T("unknown", "확인 불가");
        lines.Add(link.State == CursorRingLinkState.Linked && ReferenceEquals(link.Window, ring.Window)
            ? UiText.T($"Ring target: {ringTarget} · from the last request's model", $"링 대상: {ringTarget} · 최근 요청 모델 기준")
            : UiText.T($"Ring target: {ringTarget}", $"링 대상: {ringTarget}"));
        if (CursorActivityPresentation.TooltipLine(activity, link, at) is { } recent) lines.Add(recent);

        if (!protectedSnapshot)
            lines.AddRange(snapshot.Windows.Select(CursorWindowTooltip));

        return string.Join(Environment.NewLine, lines);
    }

    private static string CursorWindowTooltip(CodexQuotaWindow window)
    {
        var reset = CodexDeadlineFormatting.ResetStampTooltip(window.ResetsAt) ?? UiText.ResetNotProvided;
        return UiText.T(
            $"{CursorUsagePresentation.QuotaDisplayLabel(window.LimitId)} · {CursorUsagePresentation.ShownLabel(window)} {CursorUsagePresentation.ShownText(window)} · Reset {reset}",
            $"{CursorUsagePresentation.QuotaDisplayLabel(window.LimitId)} · {CursorUsagePresentation.ShownLabel(window)} {CursorUsagePresentation.ShownText(window)} · 리셋 {reset}");
    }

    private static bool CursorIdentityRequiresReconnection(CodexQuotaSnapshot snapshot) =>
        snapshot.Status is CodexQuotaStatus.SignedOut
        || snapshot.TechnicalDetail is "cursor-identity-mismatch" or "cursor-live-identity-mismatch";
}
