using System.Globalization;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Codex;

/// <summary>Text-only precision for usage surfaces. Never changes quota or ring geometry.</summary>
public static class UsagePercentFormatting
{
    public static string Widget(double? value)
    {
        if (!IsValid(value)) return "?";
        if (value == 0) return "0%";
        if (value is > 0 and < 1) return "<1%";
        if (value is > 99 and < 100) return ">99%";
        return Math.Round(value!.Value, MidpointRounding.AwayFromZero)
            .ToString(CultureInfo.InvariantCulture) + "%";
    }

    public static string Detail(double? value)
    {
        if (!IsValid(value)) return "?";
        if (value == 0) return "0%";
        if (value is > 0 and < 0.01) return "<0.01%";
        if (value is > 99.99 and < 100) return ">99.99%";
        return value!.Value.ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }

    // Codex App Server rounds used_percent to whole numbers, so 99.6% arrives as 100 while
    // ordinaryUsageAllowed is still true. Match the official Codex app's 1% floor while
    // ordinary usage is explicitly allowed without a limit-reached signal.
    public static bool HasCodexAllowedRemainder(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot) =>
        window.UsedPercent == 100 && snapshot?.Provider == UsageProviderId.Codex
        && snapshot.OrdinaryUsageAllowed == true
        && string.IsNullOrEmpty(snapshot.RateLimitReachedType);

    public static double? EffectiveUsedPercent(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot) =>
        HasCodexAllowedRemainder(window, snapshot) ? 99d : window.UsedPercent;

    public static double? EffectiveRemainingPercent(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot) =>
        HasCodexAllowedRemainder(window, snapshot) ? 1d : DisplayableRemaining(window);

    // The App Server rounds usage to whole percentages. Its reached reason identifies
    // a bucket, so it can confirm a particular period only in a single-window bucket.
    public static bool IsApproximateZero(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot) =>
        window.UsedPercent == 100 && snapshot?.Provider == UsageProviderId.Codex
        && !HasCodexAllowedRemainder(window, snapshot)
        && !(snapshot.RateLimitReachedType == "rate_limit_reached" && snapshot.OrdinaryUsageAllowed != true
            && snapshot.Windows.Count == 1 && ReferenceEquals(snapshot.Windows[0], window));

    private static string ApproximateZero => UiText.T("≈0%", "약 0%");
    private static string ApproximateFull => UiText.T("≈100%", "약 100%");

    // The same rounded 100% as above, counted from the other side.
    public static string WidgetUsed(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        IsApproximateZero(window, snapshot) ? ApproximateFull : Widget(EffectiveUsedPercent(window, snapshot));

    public static string DetailUsed(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        IsApproximateZero(window, snapshot) ? ApproximateFull : Detail(EffectiveUsedPercent(window, snapshot));

    public static string WidgetRemaining(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        IsApproximateZero(window, snapshot) ? ApproximateZero
            : WidgetRemaining(EffectiveUsedPercent(window, snapshot), EffectiveRemainingPercent(window, snapshot));

    public static string DetailRemaining(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        IsApproximateZero(window, snapshot) ? ApproximateZero : Detail(EffectiveRemainingPercent(window, snapshot));

    // The model's derived remainder is clamped. Do not let an invalid source usage
    // masquerade as a valid endpoint on these surfaces; leave the model untouched.
    private static double? DisplayableRemaining(CodexQuotaWindow window) =>
        IsValid(window.UsedPercent) ? window.RemainingPercent : null;

    public static string WidgetRemaining(double? usedPercent, double? remainingPercent)
    {
        // Boundary markers take priority. Only a known complementary pair from this
        // same limit can share rounding; never infer an absent or independent value.
        if (IsValid(usedPercent) && remainingPercent is >= 1 and <= 99
            && Math.Abs(usedPercent!.Value + remainingPercent.Value - 100) <= 1e-12)
        {
            return (100 - Math.Round(usedPercent.Value, MidpointRounding.AwayFromZero))
                .ToString(CultureInfo.InvariantCulture) + "%";
        }
        return Widget(remainingPercent);
    }

    public static bool IsValid(double? value) => value is >= 0 and <= 100 && double.IsFinite(value.Value);
}
