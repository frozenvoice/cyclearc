using CycleArc.Codex;
using CycleArc.Providers.Cursor;
using CycleArc.Services;

namespace CycleArc.Providers.Usage;

/// <summary>
/// Which account of the same service has the most room right now, for people who move work
/// between several logins. Only current values compare: stale, failed, refreshing-without-value
/// and unknown limits never win, and different services are never compared with each other
/// because their limits measure different things.
/// </summary>
public sealed record AccountRecommendation(CodexAccountView Account, double RemainingPercent, string LimitLabel)
{
    public string Text => UiText.T(
        $"Most room · {LimitLabel} · {Account.DisplayName} ({Amount})",
        $"잔량이 가장 많은 계정 · {LimitLabel} · {Account.DisplayName} ({Amount})");

    private string Amount => UsageDisplay.Phrase(UsagePercentFormatting.Detail(UsageDisplay.Fill(RemainingPercent)));

    public static AccountRecommendation? For(UsageAccountOverview overview)
    {
        if (overview.Selected is not { } selected || !Current(selected)) return null;
        var now = DateTimeOffset.Now;
        var current = CodexRingPresentation.For(selected, overview.Preference, now);
        if (current is not { Window: { IsEnabled: not false, IsUnlimited: false } shown, RemainingPercent: { } mine })
            return null;

        // Compare what the popup actually shows, including a recent Cursor request's pool.
        // Auto and unavailable period fallbacks can otherwise compare a week with five hours.
        var cursor = selected.Profile.Provider == UsageProviderId.Cursor;
        if (cursor ? string.IsNullOrEmpty(shown.LimitId) : shown.WindowDurationMinutes is not > 0) return null;
        var best = overview.Accounts
            .Where(account => account.Profile.Id != selected.Profile.Id && account.Profile.Provider == selected.Profile.Provider
                && Current(account) && !account.Snapshot.OrdinaryUsageBlocked)
            .Select(account => (Account: account, Ring: CodexRingPresentation.For(account, overview.Preference, now)))
            .Where(candidate => candidate.Ring.Window is { IsEnabled: not false, IsUnlimited: false } window
                && window.Kind == shown.Kind && window.WindowDurationMinutes == shown.WindowDurationMinutes
                && (!cursor || window.LimitId == shown.LimitId)
                && candidate.Ring.RemainingPercent is > 0)
            .OrderByDescending(candidate => candidate.Ring.RemainingPercent)
            .ThenBy(candidate => candidate.Ring.Window!.ResetsAt ?? DateTimeOffset.MaxValue)
            .FirstOrDefault();
        if (best.Ring?.RemainingPercent is not { } remaining || remaining - mine < 10) return null;
        var label = cursor ? CursorUsagePresentation.QuotaDisplayLabel(shown.LimitId)
            : CodexDisplayFormatting.DurationLabel(shown.WindowDurationMinutes);
        return new(best.Account, remaining, label);
    }

    private static bool Current(CodexAccountView account) => !account.IsSigningIn
        && account.Snapshot.Provider == account.Profile.Provider && WidgetAccountModel.HasHealthyServerSample(account.Snapshot);
}
