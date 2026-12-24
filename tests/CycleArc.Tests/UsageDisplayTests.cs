using CycleArc.Codex;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

/// <summary>30% used and 70% left can never be mistaken for one another, so every surface is asked for both.</summary>
public sealed class UsageDisplayTests : IDisposable
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2030-01-01T10:00:00Z");

    public UsageDisplayTests() => UiText.SetLanguage(UiLanguage.English);

    public void Dispose()
    {
        UsageDisplay.SetBasis(UsageDisplayBasis.Left);
        UiText.SetLanguage(UiLanguage.English);
    }

    private static CodexAccountView Account(string id, double five, double week = 12, UsageProviderId provider = UsageProviderId.Claude) =>
        new(new CodexAccountProfile(id, "", id) { Provider = provider },
            new CodexQuotaSnapshot(CodexQuotaStatus.Available, null, Now, Now, null, null, null,
            [
                new("five", five, 300, Now.AddHours(2), CodexWindowKind.FiveHour),
                new("week", week, 10080, Now.AddDays(4), CodexWindowKind.Weekly)
            ], provider == UsageProviderId.Claude ? ClaudeUsagePresentation.LiveDetail : null)
            { Provider = provider, LastSuccessfulObservationWasServer = true }) { IsConnected = true };

    private static CodexAccountView Cursor(params CodexQuotaWindow[] windows) =>
        new(new CodexAccountProfile("cursor", "", "cursor") { Provider = UsageProviderId.Cursor },
            new CodexQuotaSnapshot(CodexQuotaStatus.Available, "pro", Now, Now, null, null, null, windows, null)
            { Provider = UsageProviderId.Cursor }) { IsConnected = true };

    [Theory]
    [InlineData(UsageDisplayBasis.Left, "Left", "70%", 70)]
    [InlineData(UsageDisplayBasis.Used, "Used", "30%", 30)]
    public void EverySurfaceCountsTheSameWay(UsageDisplayBasis basis, string caption, string value, double fill)
    {
        UsageDisplay.SetBasis(basis);
        var account = Account("a", 30);
        var labeled = caption + " " + value;

        var ring = CodexRingPresentation.FromDetail(account.Snapshot, UsagePeriodPreference.FiveHour);
        Assert.Equal((value, fill), (ring.ShownValueText, ring.FillPercent!.Value));
        Assert.EndsWith(caption, ring.ShownSubLabel, StringComparison.OrdinalIgnoreCase);

        var widget = WidgetAccountModel.From(account, true, UsagePeriodPreference.FiveHour, Now);
        Assert.Equal(value, widget.RingShownValueText);
        Assert.Equal((labeled, value), (widget.Periods[0].ShownText, widget.Periods[0].ValueText));

        var mini = WidgetMiniModel.From(widget);
        Assert.Equal((value, fill), (mini.ShownText, mini.FillPercent!.Value));
        Assert.Equal(labeled, mini.Limits[0].ShownText);
        Assert.Contains(labeled, mini.AccessibleName, StringComparison.Ordinal);

        var week = Assert.Single(account.Snapshot.Windows, window => window.Kind == CodexWindowKind.Weekly);
        var row = Assert.Single(FlyoutLimitPresentation.Others(account.Snapshot, week, Now));
        Assert.Equal((value, fill), (row.ShownText, row.FillPercent!.Value));

        var tooltip = UsageAccountOverview.Create([Account("b", 60), account], "b", UsagePeriodPreference.FiveHour).Tooltip;
        Assert.Contains(basis == UsageDisplayBasis.Used ? "5-hour used 60%" : "5-hour left 40%", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("a " + value, tooltip, StringComparison.Ordinal);

        var recommendation = AccountRecommendation.For(UsageAccountOverview.Create([Account("b", 90), account], "b", UsagePeriodPreference.FiveHour));
        Assert.Contains($"({value} {caption.ToLowerInvariant()})", recommendation!.Text, StringComparison.Ordinal);

        var alert = new UsageAlert("a", "Work", "Claude", "5 hours", UsageAlertLevel.NearLimit, 30);
        Assert.Contains($"{value} of 5 hours {caption.ToLowerInvariant()}", alert.Body, StringComparison.Ordinal);
        Assert.Contains($"{value} {caption.ToLowerInvariant()}", UsageAlerts.Summary([alert, alert]).Body, StringComparison.Ordinal);
        Assert.Contains(value, (alert with { Restored = true }).Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(UsageDisplayBasis.Left, "Left 70%")]
    [InlineData(UsageDisplayBasis.Used, "Used 30%")]
    public void CursorPercentagesFollowTheBasis_AndABalanceIsAlwaysWhatIsLeft(UsageDisplayBasis basis, string expected)
    {
        UsageDisplay.SetBasis(basis);
        var percent = new CodexQuotaWindow("cursor-auto", 30, null, Now.AddDays(3), CodexWindowKind.Other);
        var money = new CodexQuotaWindow("cursor-on-demand", 30, null, null, CodexWindowKind.Other) { RemainingAmount = 7, Unit = "USD" };
        Assert.Equal(expected, CursorUsagePresentationSummary(percent));
        Assert.Equal("Left $7", CursorUsagePresentationSummary(money));
        Assert.Contains(expected, WidgetAccountModel.From(Cursor(percent), true, now: Now).Periods[0].Tooltip!, StringComparison.Ordinal);

        static string CursorUsagePresentationSummary(CodexQuotaWindow window) =>
            CycleArc.Providers.Cursor.CursorUsagePresentation.ShownDetailSummary(window);
    }

    [Fact]
    public void ThePaceMarkAndSentenceTurnWithTheRing()
    {
        var snapshot = Account("a", 30).Snapshot;
        var left = UsagePacePresentation.From(snapshot, snapshot.Windows[0], Now)!;
        UsageDisplay.SetBasis(UsageDisplayBasis.Used);
        var used = UsagePacePresentation.From(snapshot, snapshot.Windows[0], Now)!;
        // Three of five hours gone at 30%: even would be 40 left or 60 used; at reset 50 either way.
        Assert.Equal("Even-pace mark: 40% left by now", left.MarkerText);
        Assert.Equal("Even-pace mark: 60% used by now", used.MarkerText);
        Assert.EndsWith("50% left at reset", left.Text, StringComparison.Ordinal);
        Assert.EndsWith("50% used at reset", used.Text, StringComparison.Ordinal);
        Assert.Equal((left.Tone, left.EvenRemainingPercent), (used.Tone, used.EvenRemainingPercent));
    }

    [Fact]
    public void OnlyWhatIsShownChanges_NeverUrgency()
    {
        foreach (var used in new[] { 0, 69.9, 70, 85, 99.6, 100 })
        {
            var account = Account("a", used);
            UsageDisplay.SetBasis(UsageDisplayBasis.Left);
            var left = WidgetMiniModel.From(WidgetAccountModel.From(account, false, UsagePeriodPreference.FiveHour, Now));
            UsageDisplay.SetBasis(UsageDisplayBasis.Used);
            var other = WidgetMiniModel.From(WidgetAccountModel.From(account, false, UsagePeriodPreference.FiveHour, Now));
            Assert.Equal((left.Dot, left.RingBand, left.WorstBand, left.IsExhausted), (other.Dot, other.RingBand, other.WorstBand, other.IsExhausted));
            Assert.Equal(100, left.FillPercent!.Value + other.FillPercent!.Value, 9);
            Assert.False(other.IsMoreUrgentThan(left));
            // A nearly full ring is loud enough; a nearly empty one needs its track colored.
            Assert.False(other.TintsTrack);
        }
    }

    [Fact]
    public void ARoundedCodexFullLimitStaysApproximateAndNearTheLimit()
    {
        UsageDisplay.SetBasis(UsageDisplayBasis.Used);
        var ring = CodexRingPresentation.From(Account("a", 100, provider: UsageProviderId.Codex).Snapshot, UsagePeriodPreference.FiveHour);
        Assert.Equal("≈100%", ring.ShownValueText);
        Assert.Equal(100, ring.FillPercent);
        Assert.Equal(UsageRingBand.NearLimit, ring.ShownBand);
        Assert.False(ring.IsExhausted);
    }

    [Theory]
    [InlineData(0.4, "<1%")]
    [InlineData(99.6, ">99%")]
    [InlineData(100.0, "100%")]
    [InlineData(150.0, "?")]
    [InlineData(null, "?")]
    public void UsedTextKeepsTheBoundaryMarkers(double? used, string expected)
    {
        UsageDisplay.SetBasis(UsageDisplayBasis.Used);
        Assert.Equal(expected, UsageDisplay.Widget(new("five", used, 300, null, CodexWindowKind.FiveHour)));
    }
}
