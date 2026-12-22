using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

public class FlyoutLimitPresentationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2030-01-01T10:00:00Z");

    public FlyoutLimitPresentationTests() => UiText.SetLanguage(UiLanguage.English);

    private static CodexQuotaWindow FiveHour(double? used) => new("five_hour", used, 300, Now.AddHours(2), CodexWindowKind.FiveHour);
    private static CodexQuotaWindow Weekly(double? used) => new("seven_day", used, 10080, Now.AddDays(4), CodexWindowKind.Weekly);

    private static CodexQuotaSnapshot Snapshot(UsageProviderId provider, params CodexQuotaWindow[] windows) =>
        new(CodexQuotaStatus.Available, null, Now, Now, null, null, null, windows,
            provider == UsageProviderId.Claude ? ClaudeUsagePresentation.LiveDetail : null) { Provider = provider };

    [Fact]
    public void OthersNamesEveryLimitExceptTheRings()
    {
        var ring = FiveHour(30);
        var row = Assert.Single(FlyoutLimitPresentation.Others(Snapshot(UsageProviderId.Codex, ring, Weekly(20)), ring, Now));

        Assert.Equal("Weekly", row.Label);
        Assert.Equal("80%", row.RemainingText);
        Assert.Equal(80, row.RemainingPercent);
        Assert.False(row.IsExhausted);
    }

    [Fact]
    public void UnknownUsageHasNoBarAndNoInventedValue()
    {
        var ring = FiveHour(30);
        var row = Assert.Single(FlyoutLimitPresentation.Others(Snapshot(UsageProviderId.Codex, ring, Weekly(null)), ring, Now));

        Assert.Equal("?", row.RemainingText);
        Assert.Null(row.RemainingPercent);
        Assert.False(row.IsExhausted);
    }

    [Fact]
    public void ExhaustedLimitSaysSo()
    {
        var ring = FiveHour(30);
        var row = Assert.Single(FlyoutLimitPresentation.Others(Snapshot(UsageProviderId.Claude, ring, Weekly(100)), ring, Now));

        Assert.True(row.IsExhausted);
        Assert.Equal(0, row.RemainingPercent);
    }

    [Fact]
    public void RoundedCodexZeroIsNotCalledExhausted()
    {
        var ring = FiveHour(30);
        var row = Assert.Single(FlyoutLimitPresentation.Others(Snapshot(UsageProviderId.Codex, ring, Weekly(100)), ring, Now));

        Assert.Equal("≈0%", row.RemainingText);
        Assert.False(row.IsExhausted);
        Assert.Equal(UsageRingBands.ArcBrushKey(UsageRingBand.NearLimit), row.BarBrushKey);
    }

    [Theory]
    [InlineData(UsageProviderId.Codex)]
    [InlineData(UsageProviderId.Claude)]
    [InlineData(UsageProviderId.Cursor)]
    public void TheRingsOwnLimitIsNeverListedAgain(UsageProviderId provider)
    {
        // The popup passes a filtered copy of the snapshot; its windows must stay the ring's instances.
        var cursor = provider == UsageProviderId.Cursor;
        var snapshot = Snapshot(provider, cursor
            ? [new("cursor-auto", 25, null, Now.AddDays(9), CodexWindowKind.Other), new("cursor-api", 5, null, Now.AddDays(9), CodexWindowKind.Other),
                new("cursor-on-demand", null, null, null, CodexWindowKind.Other)]
            : [FiveHour(30), Weekly(20)]);
        var ring = CodexRingPresentation.FromDetail(snapshot).Window;
        var detail = snapshot with { Windows = snapshot.Windows.Where(window => window.LimitId != "cursor-on-demand").ToArray() };

        var row = Assert.Single(FlyoutLimitPresentation.Others(detail, ring, Now));
        Assert.NotEqual(FlyoutLimitPresentation.Ring(snapshot, ring, Now).Period, row.Label);
    }

    [Fact]
    public void ModelLimitsStayUntilTheirResetPasses()
    {
        var ring = FiveHour(30);
        var snapshot = Snapshot(UsageProviderId.Claude, ring) with
        {
            ClaudeModelLimits = [new("Fable", 2, Now.AddDays(2), 50), new("Old", 40, Now.AddMinutes(-1), null)]
        };
        var row = Assert.Single(FlyoutLimitPresentation.Others(snapshot, ring, Now));

        Assert.Contains("Fable", row.Label, StringComparison.Ordinal);
        Assert.Equal("98%", row.RemainingText);
        Assert.Equal(UiText.ModelWeeklyShare(50), row.Note);
    }

    [Fact]
    public void OnDemandSpendingIsNotAQuotaLine()
    {
        var ring = new CodexQuotaWindow("cursor-auto", 25, null, Now.AddDays(9), CodexWindowKind.Other);
        var spending = new CodexQuotaWindow("cursor-on-demand", null, null, Now.AddDays(9), CodexWindowKind.Other);

        Assert.Empty(FlyoutLimitPresentation.Others(Snapshot(UsageProviderId.Cursor, ring, spending), ring, Now));
    }

    [Fact]
    public void RingCaptionStatesPeriodAndReset()
    {
        var ring = FiveHour(30);
        var caption = FlyoutLimitPresentation.Ring(Snapshot(UsageProviderId.Codex, ring), ring, Now);

        Assert.Equal("5-hour", caption.Period);
        Assert.StartsWith("Resets ", caption.ResetText, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(caption.CountdownText));
    }

    [Fact]
    public void MissingResetAndMissingWindowInventNothing()
    {
        var ring = FiveHour(30) with { ResetsAt = null };
        var caption = FlyoutLimitPresentation.Ring(Snapshot(UsageProviderId.Codex, ring), ring, Now);
        Assert.Equal(UiText.ResetNotProvided, caption.ResetText);
        Assert.Null(caption.CountdownText);

        var none = FlyoutLimitPresentation.Ring(Snapshot(UsageProviderId.Codex), null, Now);
        Assert.Equal("", none.ResetText);
        Assert.Null(none.CountdownText);
    }
}
