using System.Globalization;
using CycleArc.Providers.Cursor;
using CycleArc.Monitoring;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Codex;

public enum UsageAlertLevel
{
    None,
    NearLimit,
    LimitReached
}

public sealed record UsageAlert(string ProfileId, string AccountName, string ProviderName, string LimitName,
    UsageAlertLevel Level, double UsedPercent)
{
    /// <summary>A limit announced as used up has room again in a new period.</summary>
    public bool Restored { get; init; }
    internal string? LimitId { get; init; }

    /// <summary>At the current pace the limit runs out well before its reset; the sentence the popup shows.</summary>
    public string? PaceText { get; init; }

    // An alert names the same number as the rings, widget and tray.
    internal string ShownText => UsagePercentFormatting.Detail(
        UsagePercentFormatting.IsValid(UsedPercent) ? UsageDisplay.Fill(100 - UsedPercent) : null);

    public string Title => Restored
        ? UiText.T($"{AccountName}: {LimitName} limit available again", $"{AccountName}: {LimitName} 한도 다시 사용 가능")
        : PaceText is not null
        ? UiText.T($"{AccountName}: {LimitName} may run out early", $"{AccountName}: {LimitName} 리셋 전 소진 예상")
        : Level == UsageAlertLevel.LimitReached
        ? UiText.T($"{AccountName}: {LimitName} limit reached", $"{AccountName}: {LimitName} 한도 도달")
        : UiText.T($"{AccountName}: {LimitName} limit nearly used", $"{AccountName}: {LimitName} 한도 임박");

    public string Body => Restored
        ? UsageDisplay.ShowsUsed
            ? UiText.T($"{ProviderName} · {LimitName} is at {ShownText} used after its reset. Click to open usage.",
                $"{ProviderName} · {LimitName} 리셋 후 {ShownText} 사용했습니다. 클릭하면 사용량을 엽니다.")
            : UiText.T($"{ProviderName} · {LimitName} has {ShownText} left after its reset. Click to open usage.",
                $"{ProviderName} · {LimitName} 리셋 후 {ShownText} 남았습니다. 클릭하면 사용량을 엽니다.")
        : PaceText is not null
        ? UiText.T($"{ProviderName} · {LimitName}: {PaceText}. Click to open usage.",
            $"{ProviderName} · {LimitName}: {PaceText}. 클릭하면 사용량을 엽니다.")
        : Level == UsageAlertLevel.LimitReached
        ? UiText.T($"{ProviderName} · {LimitName} is used up. Click to open usage.",
            $"{ProviderName} · {LimitName} 한도를 모두 사용했습니다. 클릭하면 사용량을 엽니다.")
        : UiText.T($"{ProviderName} · {ShownText} of {LimitName} {UsageDisplay.Caption.ToLowerInvariant()}. Click to open usage.",
            $"{ProviderName} · {LimitName} {UsageDisplay.Phrase(ShownText)}. 클릭하면 사용량을 엽니다.");
}

/// <summary>
/// The person's alert preferences. The near-limit threshold defaults to the rings' orange band;
/// a limit re-arms once usage falls 15 points below it.
/// </summary>
public sealed record UsageAlertOptions(double NearLimitPercent = UsageRingBands.NearLimitPercent, bool NotifyRestored = true,
    bool NotifyPace = true)
{
    // When evaluating a delayed desktop notification, require a recent, still-open observation.
    internal TimeSpan? MaximumAge { get; init; }
    public static IReadOnlyList<int> NearLimitChoices { get; } = [50, 70, 80, 85, 90, 95];
    public static double Normalize(double percent) =>
        NearLimitChoices.Contains((int)percent) && percent == Math.Floor(percent) ? percent : UsageRingBands.NearLimitPercent;
    internal double RearmBelow => Normalize(NearLimitPercent) - 15;
}

/// <summary>
/// Decides when a limit deserves a notification: the first time in a period that it enters the
/// near-limit band (by default the rings' orange, 85% used, or the person's chosen threshold),
/// again when it is used up (100%), and once when a used-up limit has room again. Before any of
/// those, a limit that its current pace uses up well before the reset is announced once per period.
///
/// Marks are keyed by account and limit and remember the period by its reset time, so repeated
/// refreshes and restarts do not repeat an alert while the next period starts afresh. Only current
/// values count: stale data, failures, unknown percentages and disabled or unlimited allowances
/// never alert.
/// </summary>
public static class UsageAlerts
{
    public static UsageAlertLevel LevelFor(double used) => LevelFor(used, UsageRingBands.NearLimitPercent);

    public static UsageAlertLevel LevelFor(double used, double nearLimitPercent) => used >= UsageRingBands.ExhaustedPercent
        ? UsageAlertLevel.LimitReached
        : used >= UsageAlertOptions.Normalize(nearLimitPercent) ? UsageAlertLevel.NearLimit : UsageAlertLevel.None;

    public static (IReadOnlyList<UsageAlert> Alerts, Dictionary<string, string> Marks) Evaluate(
        IEnumerable<CodexAccountView> accounts, IReadOnlyDictionary<string, string>? marks, UsageAlertOptions? options = null,
        DateTimeOffset? now = null)
    {
        options ??= new UsageAlertOptions();
        var at = now ?? DateTimeOffset.Now;
        var previous = marks ?? new Dictionary<string, string>();
        var next = new Dictionary<string, string>(StringComparer.Ordinal);
        var alerts = new List<UsageAlert>();
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var account in accounts)
        {
            present.Add(account.Profile.Id);
            var snapshot = account.Snapshot;
            if (!UsageAccountOverview.CanDisplay(account) || snapshot.Status != CodexQuotaStatus.Available)
                continue;
            if (options.MaximumAge is { } age && (snapshot.LastSuccessfulRefresh is not { } observed
                || observed > at || at - observed > age || account.IsSigningIn || account.IsRefreshing
                || WidgetStatusPresentation.HidesQuota(snapshot))) continue;
            foreach (var window in snapshot.Windows)
            {
                // The same validity rule as the rings: a value outside 0-100 is unknown, so it
                // neither alerts nor moves the mark.
                if (!UsagePercentFormatting.IsValid(window.UsedPercent)
                    || window.IsEnabled == false || window.IsUnlimited
                    || options.MaximumAge is not null && window.ResetsAt <= at)
                    continue;
                var used = UsagePercentFormatting.EffectiveUsedPercent(window, snapshot)!.Value;
                var key = account.Profile.Id + "|" + WindowKey(window);
                var level = LevelFor(used, options.NearLimitPercent);
                var (period, marked) = previous.TryGetValue(key, out var value) ? Parse(value) : (null, UsageAlertLevel.None);
                var newPeriod = !SamePeriod(period, window.ResetsAt);
                // A used-up limit that a new period (or a fall well below the threshold, when no
                // reset time is reported) brought back below the near-limit band is announced once.
                if (options.NotifyRestored && marked == UsageAlertLevel.LimitReached && level == UsageAlertLevel.None
                    && (newPeriod || used < options.RearmBelow))
                    alerts.Add(new UsageAlert(account.Profile.Id, account.DisplayName, account.ProviderName,
                        LimitName(window, snapshot.Provider), level, used) { Restored = true });
                if (newPeriod) marked = UsageAlertLevel.None;
                if (level > marked)
                    alerts.Add(new UsageAlert(account.Profile.Id, account.DisplayName, account.ProviderName,
                        LimitName(window, snapshot.Provider), level, used) { LimitId = window.LimitId });
                // Within one period the mark keeps the highest level announced, so usage wavering
                // around a threshold never repeats an alert. Only a clear fall below the threshold
                // (a reset without a reported time, or a redeemed credit) re-arms it.
                var kept = level >= marked || used < options.RearmBelow ? level : marked;
                next[key] = Format(window.ResetsAt ?? period, kept);

                // Its own mark, so it neither hides nor repeats the level alerts. A limit already in
                // the near-limit band has said more than a projection could.
                var paceKey = key + "|pace";
                if (options.NotifyPace && kept == UsageAlertLevel.None
                    && !(previous.TryGetValue(paceKey, out var paceMark) && SamePeriod(Parse(paceMark).Period, window.ResetsAt))
                    && UsagePacePresentation.Warning(snapshot, window, at) is { } pace)
                {
                    alerts.Add(new UsageAlert(account.Profile.Id, account.DisplayName, account.ProviderName,
                        LimitName(window, snapshot.Provider), level, used) { PaceText = pace.Text });
                    next[paceKey] = Format(window.ResetsAt, UsageAlertLevel.NearLimit);
                }
            }
        }
        // A listed account whose values were skipped this time (stale, failed, a limit briefly
        // missing) keeps its marks, so recovering does not repeat an alert. Removed accounts drop.
        foreach (var (key, value) in previous)
            if (!next.ContainsKey(key) && present.Contains(key.Split('|')[0]))
                next[key] = value;
        return (alerts, next);
    }

    /// <summary>
    /// One notification for everything found in one check: the most urgent limit decides the
    /// title and where a click goes, and the body names every account and limit, so nothing
    /// marked as announced is left out of what was shown.
    /// </summary>
    public static (string Title, string Body, string ProfileId) Summary(IReadOnlyList<UsageAlert> alerts)
    {
        var ordered = alerts.OrderBy(alert => alert.Restored).ThenByDescending(alert => alert.Level)
            .ThenByDescending(alert => alert.UsedPercent).ToArray();
        var first = ordered[0];
        if (ordered.Length == 1) return (Clip(first.Title, MaxTitle), Clip(first.Body, MaxBody), first.ProfileId);
        var footer = UiText.T($"Click to open {first.AccountName}.", $"클릭하면 {first.AccountName} 계정을 엽니다.");
        var lines = new List<string>();
        for (var i = 0; i < ordered.Length; i++)
        {
            var alert = ordered[i];
            var line = Clip(alert.Restored
                ? UiText.T($"{alert.AccountName} · {alert.LimitName}: available again", $"{alert.AccountName} · {alert.LimitName}: 다시 사용 가능")
                : alert.PaceText is not null ? $"{alert.AccountName} · {alert.LimitName}: {alert.PaceText}"
                : alert.Level == UsageAlertLevel.LimitReached
                ? UiText.T($"{alert.AccountName} · {alert.LimitName}: used up", $"{alert.AccountName} · {alert.LimitName}: 모두 사용")
                : $"{alert.AccountName} · {alert.LimitName}: {UsageDisplay.Phrase(alert.ShownText)}", 60);
            var more = UiText.T($"+{ordered.Length - i} more in the popup", $"외 {ordered.Length - i}개는 팝업에서 확인");
            // Windows shows at most 255 characters; name as many limits as fit and count the rest.
            if (string.Join("\n", lines.Append(line).Append(more).Append(footer)).Length > MaxBody)
            {
                lines.Add(more);
                break;
            }
            lines.Add(line);
        }
        lines.Add(footer);
        return (ordered.All(alert => alert.Restored)
                ? UiText.T($"{ordered.Length} limits available again", $"한도 {ordered.Length}개 다시 사용 가능")
                : UiText.T($"{ordered.Length} limits need attention", $"한도 {ordered.Length}개 확인 필요"),
            Clip(string.Join("\n", lines), MaxBody), first.ProfileId);
    }

    // Windows notification limits: 63 characters of title, 255 of body.
    private const int MaxTitle = 63;
    private const int MaxBody = 255;

    private static string Clip(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    // Codex reports its five-hour and weekly windows under one limit ID, so the duration and kind
    // are part of the key; otherwise the two periods would overwrite each other's marks.
    private static string WindowKey(CodexQuotaWindow window) =>
        (window.LimitId ?? "") + ":"
        + (window.WindowDurationMinutes?.ToString(CultureInfo.InvariantCulture) ?? "") + ":" + window.Kind;

    private static string LimitName(CodexQuotaWindow window, UsageProviderId provider) =>
        CursorUsagePresentation.IsCursor(provider)
            ? CursorUsagePresentation.QuotaDisplayLabel(window.LimitId)
            : CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes);

    private static bool SamePeriod(DateTimeOffset? marked, DateTimeOffset? current) =>
        marked is null || current is null || (marked.Value - current.Value).Duration() <= FinancialAlerts.SamePeriodTolerance;

    private static string Format(DateTimeOffset? resetsAt, UsageAlertLevel level) =>
        (resetsAt is { } reset ? reset.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) : "-")
        + "|" + ((int)level).ToString(CultureInfo.InvariantCulture);

    private static (DateTimeOffset? Period, UsageAlertLevel Level) Parse(string value)
    {
        var parts = value.Split('|');
        if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var level)
            || level is < 0 or > (int)UsageAlertLevel.LimitReached)
            return (null, UsageAlertLevel.None);
        DateTimeOffset? period = long.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
        return (period, (UsageAlertLevel)level);
    }
}
