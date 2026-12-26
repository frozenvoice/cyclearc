using CycleArc.Codex;
using CycleArc.Services;

namespace CycleArc.Monitoring;

public static class AccountAlertNotice
{
    /// <summary>
    /// Evaluate both policies from the same observation. A locked desktop consumes no marks.
    /// The next unlocked evaluation uses current accounts, never a queued message or an old binding.
    /// Returns true if the caller needs to persist updated marks.
    /// </summary>
    public static bool Deliver(IReadOnlyList<CodexAccountView> accounts, AppSettings settings, DateTimeOffset now,
        Func<bool> paused, Action<string, string, string> show)
    {
        if (paused()) return false;
        var financial = FinancialAlerts.Evaluate(accounts, settings.FinancialAlertMarks, settings.FinancialAlerts ?? new(), now);
        (string Title, string Body, string ProfileId)? usageNotice = null;
        var usageMarks = settings.UsageAlertMarks;
        if (settings.UsageAlertsEnabled)
        {
            var options = new UsageAlertOptions(settings.UsageAlertNearLimitPercent, settings.UsageAlertRestoredEnabled,
                settings.UsageAlertPaceEnabled) { MaximumAge = FinancialAlerts.MaximumAge };
            var usage = UsageAlerts.Evaluate(accounts, usageMarks, options, now);
            usageMarks = usage.Marks;
            // Suppress only the same Cursor event in this batch. Both policies retain their marks,
            // separate thresholds, fallbacks and the available-again notification.
            var alerts = usage.Alerts.Where(a => a.LimitId != "cursor-on-demand" ||
                !financial.Alerts.Any(f => f.ProfileId == a.ProfileId && f.Kind == FinancialAlertKind.SpendingLimit
                    && (f.Value >= f.Limit) == (a.Level == UsageAlertLevel.LimitReached))).ToArray();
            if (alerts.Length != 0) usageNotice = UsageAlerts.Summary(alerts);
        }
        var combined = Combine(usageNotice, financial.Alerts.Count == 0 ? null : FinancialAlerts.Summary(financial.Alerts));
        if (paused()) return false;
        if (combined is { } notice) show(notice.Title, notice.Body, notice.ProfileId);
        if (Same(settings.UsageAlertMarks, usageMarks) && Same(settings.FinancialAlertMarks, financial.Marks)) return false;
        settings.UsageAlertMarks = usageMarks ?? [];
        settings.FinancialAlertMarks = financial.Marks;
        return true;

        static bool Same(Dictionary<string, string>? old, Dictionary<string, string>? next) =>
            ReferenceEquals(old, next) || old is not null && next is not null && old.Count == next.Count
                && next.All(pair => old.TryGetValue(pair.Key, out var value) && value == pair.Value);
    }

    public static (string Title, string Body, string ProfileId)? Combine(
        (string Title, string Body, string ProfileId)? usage,
        (string Title, string Body, string ProfileId)? financial)
    {
        if (usage is not { } first) return financial;
        if (financial is not { } second) return first;
        return (UiText.T("CycleArc account alerts", "CycleArc 계정 알림"),
            Clip(first.Title, 48) + ": " + Clip(first.Body, 75) + "\n"
                + Clip(second.Title, 48) + ": " + Clip(second.Body, 75),
            first.ProfileId);
    }

    // NOTIFYICONDATA has a 256-character, null-terminated body. Reserve space for
    // both policies before handing it to Windows, so the second warning cannot vanish.
    private static string Clip(string value, int maximum) => value.Length <= maximum ? value : value[..(maximum - 1)] + "…";
}
