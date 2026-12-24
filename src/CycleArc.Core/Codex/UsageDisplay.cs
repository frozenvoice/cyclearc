using CycleArc.Models;
using CycleArc.Services;

namespace CycleArc.Codex;

/// <summary>
/// The one place that decides whether usage is counted as what is left or what is used. The
/// number, its caption and the fill always come from here together, so no surface can show one
/// basis beside the other. Colors, alert levels and the choice of account never depend on it.
/// </summary>
public static class UsageDisplay
{
    public static UsageDisplayBasis Basis { get; private set; } = UsageDisplayBasis.Left;

    public static bool ShowsUsed => Basis == UsageDisplayBasis.Used;

    public static void SetBasis(UsageDisplayBasis basis) =>
        Basis = basis == UsageDisplayBasis.Used ? UsageDisplayBasis.Used : UsageDisplayBasis.Left;

    /// <summary>The short caption under a number: "Left" or "Used".</summary>
    public static string Caption => ShowsUsed ? UiText.CodexLegendUsed : UiText.CodexLegendRemaining;

    /// <summary>"Left 70%" or "Used 30%", for a value already in the chosen basis.</summary>
    public static string Labeled(string value) =>
        ShowsUsed ? UiText.T($"Used {value}", $"사용 {value}") : UiText.WidgetLeft(value);

    /// <summary>"70% left" or "30% used", for a value already in the chosen basis.</summary>
    public static string Phrase(string value) =>
        ShowsUsed ? UiText.T($"{value} used", $"{value} 사용") : UiText.T($"{value} left", $"{value} 남음");

    /// <summary>The share a ring or bar fills, from the validated remainder; unknown stays unknown.</summary>
    public static double? Fill(double? remainingPercent) => ShowsUsed ? 100 - remainingPercent : remainingPercent;

    public static double Fill(double remainingPercent) => ShowsUsed ? 100 - remainingPercent : remainingPercent;

    /// <summary>Whole-percent text of one limit, for the widgets.</summary>
    public static string Widget(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        ShowsUsed ? UsagePercentFormatting.WidgetUsed(window, snapshot) : UsagePercentFormatting.WidgetRemaining(window, snapshot);

    /// <summary>Text of one limit with up to two decimals, for the popup and cards.</summary>
    public static string Detail(CodexQuotaWindow window, CodexQuotaSnapshot? snapshot = null) =>
        ShowsUsed ? UsagePercentFormatting.DetailUsed(window, snapshot) : UsagePercentFormatting.DetailRemaining(window, snapshot);
}
