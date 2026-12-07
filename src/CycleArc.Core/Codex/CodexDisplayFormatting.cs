using System.Globalization;
using CycleArc.Services;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc.Codex;

public sealed record CodexDisplayRow(string Label, string Value, bool EmphasizeDanger, string? Detail = null, string? Tooltip = null);

public static class CodexDisplayFormatting
{
    private static string FormatStale(CodexQuotaSnapshot snapshot)
    {
        var recent = RecentFailureText(snapshot.TechnicalDetail);
        return string.IsNullOrWhiteSpace(recent)
            ? UiText.CodexDataStale
            : $"{UiText.CodexDataStale}{Environment.NewLine}{UiText.CodexRecentRefreshError}: {recent}";
    }

    public static string? RecentFailureText(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        if (detail.Contains("protocol", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("response-error", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("root-keys", StringComparison.OrdinalIgnoreCase))
        {
            return UiText.CodexProtocolChanged;
        }

        if (detail.Contains("timed-out", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            return UiText.CodexTimedOut;
        }

        if (detail.Contains("cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return UiText.CodexCancelled;
        }

        return null;
    }

    public static string SectionTitle => "CODEX";

    public static string StatusText(CodexQuotaSnapshot snapshot) => CodexIdentityPresentation.NeedsReconnection(snapshot)
        ? CodexIdentityPresentation.Explanation(snapshot) : snapshot.Provider == UsageProviderId.Claude
        ? ClaudeUsagePresentation.StatusText(snapshot) : CursorUsagePresentation.IsCursor(snapshot)
        ? CursorUsagePresentation.FailureText(snapshot.TechnicalDetail) is { Length: > 0 } failure
            ? failure : CursorUsagePresentation.StatusText(snapshot)
        : snapshot.Status switch
    {
        CodexQuotaStatus.Refreshing when !snapshot.HasUsablePercentages => UiText.CodexRefreshing,
        CodexQuotaStatus.Refreshing => UiText.CodexRefreshing,
        CodexQuotaStatus.Stale => FormatStale(snapshot),
        CodexQuotaStatus.CodexNotFound => UiText.CodexNotFound,
        CodexQuotaStatus.SignedOut => UiText.CodexSignIn,
        CodexQuotaStatus.ProtocolMismatch => UiText.CodexProtocolChanged,
        CodexQuotaStatus.TimedOut => UiText.CodexTimedOut,
        CodexQuotaStatus.Cancelled => UiText.CodexCancelled,
        CodexQuotaStatus.Unavailable => UiText.CodexUnavailable,
        CodexQuotaStatus.Available => "",
        _ => CursorUsagePresentation.IsCursor(snapshot)
            ? CursorUsagePresentation.StatusText(snapshot)
            : UiText.CodexUnavailable
    };

    /// <summary>
    /// Whether this snapshot's quota windows may be shown at all. A signed-out or not-found
    /// account never shows windows, and a failed refresh shows them only while it still holds
    /// last-good percentages. Shared so the detail rows and the widget modules cannot drift.
    /// </summary>
    public static bool ShowsQuotaWindows(CodexQuotaSnapshot snapshot) =>
        snapshot.Status is not (CodexQuotaStatus.CodexNotFound or CodexQuotaStatus.SignedOut)
        && (snapshot.HasUsablePercentages || snapshot.Windows.Any(HasDisplayableQuota)
            || snapshot.Status is not (CodexQuotaStatus.Unavailable
                or CodexQuotaStatus.ProtocolMismatch
                or CodexQuotaStatus.TimedOut
                or CodexQuotaStatus.Cancelled
                or CodexQuotaStatus.Refreshing));

    public static IReadOnlyList<CodexDisplayRow> Rows(CodexQuotaSnapshot snapshot, DateTimeOffset? now = null, bool includeResetCredits = true)
    {
        if (!ShowsQuotaWindows(snapshot))
        {
            return [];
        }

        var at = now ?? DateTimeOffset.Now;
        var rows = new List<CodexDisplayRow>();
        foreach (var window in snapshot.Windows)
        {
            if (CursorUsagePresentation.IsCursor(snapshot.Provider))
            {
                rows.Add(new CodexDisplayRow(
                    CursorUsagePresentation.QuotaDisplayLabel(window.LimitId),
                    CursorUsagePresentation.DetailRemainingSummary(window),
                    window.RemainingAmount is 0,
                    window.ResetsAt is { } cursorReset ? CursorResetDetail(cursorReset, at) : null,
                    window.ResetsAt is { } cursorResetTooltip ? CodexDeadlineFormatting.ResetStampTooltip(cursorResetTooltip) : null));
                continue;
            }
            var usedLabel = UsedLabel(window);
            var hasRemaining = window.RemainingPercent is not null;
            var label = hasRemaining ? $"{usedLabel} / {UiText.T("left", "남음")}" : usedLabel;
            var value = hasRemaining
                ? $"{UsagePercentFormatting.Detail(window.UsedPercent)} / {UsagePercentFormatting.DetailRemaining(window, snapshot)}"
                : UsagePercentFormatting.Detail(window.UsedPercent);
            rows.Add(new CodexDisplayRow(label, value, window.UsedPercent >= 100));

            if (WindowRowCount(snapshot, window) == 2)
                rows.Add(new CodexDisplayRow(UiText.Reset,
                    window.ResetObservation is null ? ResetStamp(window.ResetsAt) : ClaudeResetPresentation.Stamp(window, at), false,
                    window.ResetObservation?.State is ClaudeResetObservationState.Elapsed or ClaudeResetObservationState.Stale ? null
                        : CodexDeadlineFormatting.Remaining(window.ResetsAt, at),
                    window.ResetObservation is null ? null : ClaudeResetPresentation.Tooltip(window, at, snapshot)));
        }

        // Claude's per-model weekly limits follow the shared windows in the same two-row shape.
        // One whose reset has passed is known to be out of date and is left out until the next check.
        if (snapshot.Provider == UsageProviderId.Claude && snapshot.ClaudeModelLimits is { } modelLimits)
            foreach (var limit in modelLimits.Where(limit => limit.ResetsAt is null || limit.ResetsAt > at))
            {
                var model = ModelLimitName(limit.Model);
                rows.Add(new CodexDisplayRow(
                    $"{UiText.ModelWeeklyUsed(model)} / {UiText.T("left", "남음")}",
                    $"{UsagePercentFormatting.Detail(limit.UsedPercentage)} / {UsagePercentFormatting.Detail(100 - limit.UsedPercentage)}",
                    limit.UsedPercentage >= 100,
                    limit.WeeklySharePercent is { } share ? UiText.ModelWeeklyShare(share) : null));
                if (limit.ResetsAt is { } modelReset)
                    rows.Add(new CodexDisplayRow(UiText.ModelReset(model), ResetStamp(modelReset), false,
                        CodexDeadlineFormatting.Remaining(modelReset, at)));
            }

        if (includeResetCredits && snapshot.ResetCreditsAvailable is int credits)
        {
            var expiry = CodexDeadlineFormatting.CreditExpiry(snapshot, at);
            rows.Add(new CodexDisplayRow(UiText.ResetCredits, credits.ToString(CultureInfo.InvariantCulture), false, expiry.Detail, expiry.Tooltip));
        }

        if (snapshot.LastSuccessfulRefresh is { } checkedAt)
        {
            // One shape for every provider: the stamp (a date only when it is not today) and its age.
            // Claude keeps "Last received" for a statusLine or Desktop history sample.
            var elapsed = CodexDeadlineFormatting.Elapsed(checkedAt, at);
            var stamp = ResetStamp(checkedAt, at);
            var value = elapsed is null ? stamp : $"{stamp} · {elapsed}";
            rows.Add(snapshot.Provider == UsageProviderId.Claude
                ? new CodexDisplayRow(ClaudeUsagePresentation.ReceiptLabel(snapshot), value, false,
                    Tooltip: ClaudeUsagePresentation.LastReceivedText(snapshot))
                : new CodexDisplayRow(UiText.LastChecked, value, false));
        }

        return rows;
    }

    /// <summary>A model name as a row label shows it: a long one is cut so the value beside it keeps its place.</summary>
    public static string ModelLimitName(string model) => model.Length <= 16 ? model : model[..15].TrimEnd() + "…";

    /// <summary>
    /// The popup detail's rows, split by place. <c>Primary</c> is the limit the ring shows
    /// (its usage and reset) and sits beside the ring; <c>Secondary</c> holds every other
    /// reported limit and the check time, full width below. Order within and across both
    /// lists is exactly <see cref="Rows"/>; nothing is dropped. Without a ring window every
    /// row stays primary, as before.
    /// </summary>
    public static (IReadOnlyList<CodexDisplayRow> Primary, IReadOnlyList<CodexDisplayRow> Secondary, int PrimaryStart) DetailSections(
        CodexQuotaSnapshot snapshot, CodexQuotaWindow? ringWindow, DateTimeOffset? now = null)
    {
        var rows = Rows(snapshot, now, includeResetCredits: false);
        var index = ringWindow is null ? -1 : IndexOfWindow(snapshot, ringWindow);
        if (index < 0 || !ShowsQuotaWindows(snapshot)) return (rows, [], 0);
        var perWindow = WindowRowCount(snapshot, ringWindow!);
        var start = snapshot.Windows.Take(index).Sum(window => WindowRowCount(snapshot, window));
        if (start + perWindow > rows.Count) return (rows, [], 0);
        var primary = rows.Skip(start).Take(perWindow).ToArray();
        var secondary = rows.Take(start).Concat(rows.Skip(start + perWindow)).ToArray();
        return (primary, secondary, start);
    }

    // Cursor has one row per limit, carrying its reset. The others have a usage row and a reset
    // row each, except a Claude Desktop history sample: that source never reports a reset, so a
    // "Not available" row per limit would say nothing the source notice does not.
    private static int WindowRowCount(CodexQuotaSnapshot snapshot, CodexQuotaWindow window) =>
        CursorUsagePresentation.IsCursor(snapshot.Provider)
        || (snapshot.Provider == UsageProviderId.Claude && snapshot.TechnicalDetail == "claude-desktop-history"
            && window.ResetsAt is null && window.ResetObservation?.LastKnownResetAt is null)
            ? 1 : 2;

    private static int IndexOfWindow(CodexQuotaSnapshot snapshot, CodexQuotaWindow window)
    {
        for (var i = 0; i < snapshot.Windows.Count; i++)
            if (ReferenceEquals(snapshot.Windows[i], window)) return i;
        return -1;
    }

    public static string OverviewText(CodexQuotaSnapshot snapshot)
    {
        var status = StatusText(snapshot);
        var rows = Rows(snapshot);
        if (rows.Count == 0)
        {
            return string.IsNullOrWhiteSpace(status) ? UiText.CodexUnavailable : status;
        }

        var body = string.Join("   ", rows.Select(row => $"{row.Label} {row.Value}"));
        return string.IsNullOrWhiteSpace(status) ? body : $"{status}   ·   {body}";
    }

    public static IReadOnlyList<string> DiagnosticLines(CodexQuotaSnapshot snapshot, bool executableFound)
    {
        return
        [
            $"{UiText.CodexExecutable}: {(executableFound ? UiText.Found : UiText.NotFound)}",
            $"{UiText.CodexSignInState}: {SignInLabel(snapshot)}",
            $"{UiText.CodexFreshness}: {FreshnessLabel(snapshot)}",
            $"{UiText.LastChecked}: {(snapshot.LastSuccessfulRefresh is { } success ? TimeOfDay(success) : UiText.Never)}",
            $"{UiText.CodexWindows}: {WindowSummary(snapshot)}",
            $"{UiText.CodexFailureCategory}: {snapshot.TechnicalDetail ?? snapshot.Status.ToString()}"
        ];
    }

    public static string DurationLabel(int? minutes)
    {
        if (minutes is null or <= 0)
        {
            return UiText.T("Unknown duration", "알 수 없는 기간");
        }

        if (minutes == CodexWindowClassifier.FiveHourMinutes)
        {
            return UiText.T("5-hour", "5시간");
        }

        if (minutes == CodexWindowClassifier.WeeklyMinutes)
        {
            return UiText.T("Weekly", "주간");
        }

        if (minutes % 1440 == 0)
        {
            var days = minutes.Value / 1440;
            return days == 1
                ? UiText.T("24-hour", "24시간")
                : UiText.T($"{days}-day", $"{days}일");
        }

        if (minutes % 60 == 0)
        {
            var hours = minutes.Value / 60;
            return UiText.T($"{hours}-hour", $"{hours}시간");
        }

        return UiText.T($"{minutes} min", $"{minutes}분");
    }

    // Cursor's allowance rows carry their reset under the value, so it is named and counted down
    // there like the other providers' separate Reset rows.
    private static string CursorResetDetail(DateTimeOffset resetsAt, DateTimeOffset now) =>
        CodexDeadlineFormatting.Remaining(resetsAt, now) is { } left
            ? $"{UiText.Reset} {ResetStamp(resetsAt, now)} · {left}"
            : $"{UiText.Reset} {ResetStamp(resetsAt, now)}";

    public static string ResetStamp(DateTimeOffset? resetsAt) => ResetStamp(resetsAt, DateTimeOffset.Now);

    /// <summary>Time only on the day of <paramref name="now"/>; otherwise the short date too.</summary>
    public static string ResetStamp(DateTimeOffset? resetsAt, DateTimeOffset now)
    {
        if (resetsAt is null)
        {
            return UiText.NotAvailable;
        }

        var local = resetsAt.Value.ToLocalTime();
        if (local.Date == now.ToLocalTime().Date)
        {
            return DisplayFormatting.FormatTime(local);
        }

        return DisplayFormatting.FormatStamp(local);
    }

    public static string TimeOfDay(DateTimeOffset value) =>
        DisplayFormatting.FormatTime(value);

    public static string PercentText(double? value, UsageProviderId provider = UsageProviderId.Codex) =>
        value is { } percent && double.IsFinite(percent)
            ? (provider == UsageProviderId.Claude || CursorUsagePresentation.IsCursor(provider)
                ? Math.Clamp(percent, 0, 100).ToString("0.##", CultureInfo.InvariantCulture)
                : Math.Round(Math.Clamp(percent, 0, 100), MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)) + "%"
            : "?";

    public static string CompactWindowKindLabel(CodexQuotaWindow? window, UsageProviderId provider = UsageProviderId.Codex)
    {
        if (CursorUsagePresentation.IsCursor(provider))
            return CursorUsagePresentation.QuotaDisplayLabel(window?.LimitId);
        var name = provider.Name();
        if (window is null)
        {
            return UiText.T($"{name} usage", $"{name} 사용량");
        }

        return window.Kind switch
        {
            CodexWindowKind.Weekly => UiText.T($"{name} weekly usage", $"{name} 주간 사용"),
            CodexWindowKind.FiveHour => UiText.T($"{name} 5-hour usage", $"{name} 5시간 사용"),
            _ => UiText.T($"{name} {DurationLabel(window.WindowDurationMinutes)} usage", $"{name} {DurationLabel(window.WindowDurationMinutes)} 사용")
        };
    }

    private static string UsedLabel(CodexQuotaWindow window) => window.Kind switch
    {
        CodexWindowKind.FiveHour => UiText.FiveHourUsed,
        CodexWindowKind.Weekly => UiText.WeeklyUsed,
        _ => UiText.T($"{DurationLabel(window.WindowDurationMinutes)} used", $"{DurationLabel(window.WindowDurationMinutes)} 사용량")
    };

    public static bool HasDisplayableQuota(CodexQuotaWindow window) =>
        window.UsedPercent is { } used && double.IsFinite(used)
        || CursorUsagePresentation.HasKnownAmount(window)
        || window.LimitId?.StartsWith("cursor-", StringComparison.OrdinalIgnoreCase) == true;

    public static string RemainingText(CodexQuotaWindow window, UsageProviderId provider = UsageProviderId.Codex) =>
        CursorUsagePresentation.IsCursor(provider)
            ? CursorUsagePresentation.RemainingText(window)
            : PercentText(window.RemainingPercent, provider);

    public static string QuotaSummaryText(CodexQuotaWindow window, CodexQuotaSnapshot snapshot) =>
        CursorUsagePresentation.IsCursor(snapshot.Provider)
            ? CursorUsagePresentation.DetailRemainingSummary(window)
            : UiText.T($"Used {UsagePercentFormatting.Detail(window.UsedPercent)} · Left {UsagePercentFormatting.DetailRemaining(window, snapshot)}",
                $"사용 {UsagePercentFormatting.Detail(window.UsedPercent)} · 남음 {UsagePercentFormatting.DetailRemaining(window, snapshot)}");

    private static string SignInLabel(CodexQuotaSnapshot snapshot) => snapshot.Status switch
    {
        CodexQuotaStatus.SignedOut => UiText.SignedOut,
        CodexQuotaStatus.CodexNotFound => UiText.NotFound,
        CodexQuotaStatus.Available or CodexQuotaStatus.Stale or CodexQuotaStatus.Refreshing => UiText.T("Signed in", "로그인됨"),
        _ => UiText.Unavailable
    };

    private static string FreshnessLabel(CodexQuotaSnapshot snapshot) => snapshot.Status switch
    {
        CodexQuotaStatus.Available => UiText.T("Fresh", "최신"),
        CodexQuotaStatus.Stale => UiText.T("Stale", "오래됨"),
        CodexQuotaStatus.Refreshing => UiText.CodexRefreshing,
        _ => UiText.Unavailable
    };

    private static string WindowSummary(CodexQuotaSnapshot snapshot)
    {
        if (snapshot.Windows.Count == 0)
        {
            return UiText.NotAvailable;
        }

        return string.Join(
            ", ",
            snapshot.Windows.Select(window =>
                $"{DurationLabel(window.WindowDurationMinutes)} {PercentText(window.UsedPercent)}"));
    }
}
