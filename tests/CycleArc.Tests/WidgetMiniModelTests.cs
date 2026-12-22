using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

public class WidgetMiniModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 12, 0, 0, TimeSpan.Zero);

    public WidgetMiniModelTests() => UiText.SetLanguage(UiLanguage.English);

    private static WidgetMiniModel Mini(double? five, double? week, UsageProviderId provider = UsageProviderId.Claude,
        CodexQuotaStatus status = CodexQuotaStatus.Available, bool selected = false, string? detail = null)
    {
        var snapshot = new CodexQuotaSnapshot(status, "pro", Now.AddMinutes(-2), Now.AddMinutes(-2), null, null, null,
        [
            new("five", five, CodexWindowClassifier.FiveHourMinutes, Now.AddMinutes(135), CodexWindowKind.FiveHour),
            new("week", week, CodexWindowClassifier.WeeklyMinutes, Now.AddDays(6).AddHours(5), CodexWindowKind.Weekly)
        ], detail) { Provider = provider };
        var account = new CodexAccountView(new CodexAccountProfile("a", "", "Work") { Provider = provider }, snapshot);
        return WidgetMiniModel.From(WidgetAccountModel.From(account, selected, UsagePeriodPreference.FiveHour, Now));
    }

    [Theory]
    [InlineData(10, 20, WidgetMiniDot.Normal, 7)]
    [InlineData(10, 70, WidgetMiniDot.Caution, 8)]
    [InlineData(85, 10, WidgetMiniDot.NearLimit, 10)]
    [InlineData(10, 99.6, WidgetMiniDot.NearLimit, 10)]
    [InlineData(10, 100, WidgetMiniDot.Exhausted, 10)]
    public void DotFollowsTheMostUrgentLimit(double five, double week, WidgetMiniDot dot, double size)
    {
        var model = Mini(five, week);
        Assert.Equal(dot, model.Dot);
        Assert.Equal(size, model.DotDiameter);
        Assert.Equal(dot == WidgetMiniDot.Exhausted, model.IsHollow);
    }

    [Fact]
    public void ALimitTheRingDoesNotShowIsMarkedOnlyWhenItIsWorse()
    {
        Assert.True(Mini(24, 88).HasWorseLimit);
        Assert.False(Mini(88, 24).HasWorseLimit);
        Assert.False(Mini(24, 30).HasWorseLimit);
    }

    [Fact]
    public void ApproximateZeroIsNearTheLimitAndNeverExhausted()
    {
        var approximate = Mini(100, 10, UsageProviderId.Codex);
        Assert.Equal("≈0%", approximate.RemainingText);
        Assert.Equal(WidgetMiniDot.NearLimit, approximate.Dot);
        Assert.False(approximate.IsExhausted);
        var almost = Mini(99.6, 10);
        Assert.Equal("<1%", almost.RemainingText);
        Assert.False(almost.IsExhausted);
        Assert.True(Mini(100, 10).IsExhausted);
    }

    [Fact]
    public void UnknownUsageIsAQuestionMarkAndAHollowDot()
    {
        var model = Mini(null, null);
        Assert.Equal("?", model.RemainingText);
        Assert.Null(model.RemainingPercent);
        Assert.Equal(WidgetMiniDot.Unverified, model.Dot);
        Assert.False(model.IsExhausted);
    }

    [Fact]
    public void AFailedRefreshKeepsTheLastNumbersAndIsMarked()
    {
        var model = Mini(41, 20, status: CodexQuotaStatus.Stale);
        Assert.Equal("59%", model.RemainingText);
        Assert.True(model.IsWarning);
        Assert.Equal(WidgetMiniDot.Unverified, model.Dot);
        Assert.Equal("MutedBrush", model.DotBrushKey);
    }

    [Fact]
    public void AnUnverifiedIdentityNeverShowsThePreviousNumbers()
    {
        var model = Mini(41, 20, detail: "claude-identity-mismatch");
        Assert.Equal("?", model.RemainingText);
        Assert.DoesNotContain("59%", model.AccessibleName, StringComparison.Ordinal);
        Assert.Equal(CodexDeadlineFormatting.NoShortReset, model.ResetText);
    }

    [Fact]
    public void ExpansionFollowsTheSharedSelection_AndTheAccessibleNameListsEveryLimit()
    {
        var model = Mini(41, 88, selected: true);
        Assert.True(model.IsExpanded);
        Assert.Equal("2h", model.ResetText);
        Assert.Contains("Left 59%", model.AccessibleName, StringComparison.Ordinal);
        Assert.Contains("Left 12%", model.AccessibleName, StringComparison.Ordinal);
        Assert.Contains("Near limit", model.AccessibleName, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePreviewListsTheLimitThatColorsTheDot_AndAFailedCheckHasNoUrgency()
    {
        var model = Mini(41, 88);
        Assert.Equal(["Left 59%", "Left 12%"], model.Limits.Select(limit => limit.RemainingText));
        Assert.Equal(model.DotBrushKey, model.Limits[1].BrushKey);
        Assert.NotEqual(model.DotBrushKey, model.Limits[0].BrushKey);
        Assert.All(Mini(41, 88, status: CodexQuotaStatus.Stale).Limits, limit => Assert.Equal("MutedBrush", limit.BrushKey));
        Assert.DoesNotContain(Mini(41, 20, detail: "claude-identity-mismatch").Limits, limit => limit.RemainingText.Contains("59%"));
    }

    [Fact]
    public void OnlyACollapsedAccountThatGotWorseIsNews()
    {
        var normal = Mini(10, 10);
        var near = Mini(90, 10);
        Assert.True(near.WorsenedFrom(normal));
        Assert.False(near.WorsenedFrom(null));
        Assert.False(near.WorsenedFrom(near));
        Assert.False(normal.WorsenedFrom(near));
        Assert.False(near.WorsenedFrom(normal with { ProfileId = "other" }));
        Assert.False((near with { IsExpanded = true }).WorsenedFrom(normal));
        Assert.False(near.WorsenedFrom(Mini(10, 10, status: CodexQuotaStatus.Stale)));
        Assert.False(Mini(90, 10, status: CodexQuotaStatus.Stale).WorsenedFrom(normal));
    }

    [Fact]
    public void TheFullWidgetAlsoReportsTheSelectedAccountGettingWorse()
    {
        var normal = Mini(10, 10, selected: true);
        var near = Mini(90, 10, selected: true);
        Assert.True(near.IsMoreUrgentThan(normal));
        Assert.True(Mini(10, 90, selected: true).IsMoreUrgentThan(normal));
        Assert.False(near.IsMoreUrgentThan(null));
        Assert.False(near.IsMoreUrgentThan(near));
        Assert.False(normal.IsMoreUrgentThan(near));
        Assert.False(near.IsMoreUrgentThan(normal with { ProfileId = "other" }));
        Assert.False(near.IsMoreUrgentThan(Mini(10, 10, status: CodexQuotaStatus.Stale)));
        Assert.False(Mini(90, 10, status: CodexQuotaStatus.Stale).IsMoreUrgentThan(normal));
    }

    [Theory]
    [InlineData(null, "–", "–")]
    [InlineData(-1d, "due", "대기")]
    [InlineData(0.5, "<1m", "<1분")]
    [InlineData(59.9, "59m", "59분")]
    [InlineData(135d, "2h", "2시간")]
    [InlineData(1439d, "23h", "23시간")]
    [InlineData(1440d * 6 + 300, "6d", "6일")]
    public void ShortResetKeepsOneUnit(double? minutes, string english, string korean)
    {
        var deadline = minutes is { } value ? Now.AddMinutes(value) : (DateTimeOffset?)null;
        Assert.Equal(english, CodexDeadlineFormatting.ShortReset(deadline, Now));
        UiText.SetLanguage(UiLanguage.Korean);
        try { Assert.Equal(korean, CodexDeadlineFormatting.ShortReset(deadline, Now)); }
        finally { UiText.SetLanguage(UiLanguage.English); }
    }

    [Fact]
    public void WidthDependsOnTheAccountCountOnly()
    {
        Assert.Equal(142, WidgetMiniLayout.Width(1));
        Assert.Equal(190, WidgetMiniLayout.Width(3));
        Assert.Equal(358, WidgetMiniLayout.Width(10));
    }

    [Theory]
    [InlineData(1000, 1.0, WidgetTraySide.Left, WidgetTraySide.Left)]
    [InlineData(149, 1.0, WidgetTraySide.Left, WidgetTraySide.Left)]
    [InlineData(148, 1.0, WidgetTraySide.Left, WidgetTraySide.Right)]
    [InlineData(200, 1.5, WidgetTraySide.Left, WidgetTraySide.Right)]
    [InlineData(1000, 1.0, WidgetTraySide.Right, WidgetTraySide.Right)]
    [InlineData(1700, 1.0, WidgetTraySide.Right, WidgetTraySide.Left)]
    public void TrayPrefersItsSideUntilItNoLongerFits(double left, double scale, WidgetTraySide preferred, WidgetTraySide expected) =>
        Assert.Equal(expected, WidgetMiniLayout.TraySide(left, 190 * scale, scale, new ScreenRect(0, 0, 1920, 1040), preferred));

    // Above the full widget; below at the top of its monitor; above again when neither side has room.
    [Theory]
    [InlineData(300, 1, 0, WidgetTraySide.Above)]
    [InlineData(4, 1, 0, WidgetTraySide.Below)]
    [InlineData(4, 1.5, 0, WidgetTraySide.Below)]
    [InlineData(-1036, 1, -1040, WidgetTraySide.Below)]
    [InlineData(-700, 1, -1040, WidgetTraySide.Above)]
    public void FullTrayStaysOnTheWidgetsMonitor(double top, double scale, double monitor, WidgetTraySide expected) =>
        Assert.Equal(expected, WidgetMiniLayout.FullTraySide(top, 96 * scale, scale, new ScreenRect(0, (int)monitor, 1920, 1040)));

    [Fact]
    public void FullTrayPrefersAboveWhenTheWidgetFillsTheMonitor() =>
        Assert.Equal(WidgetTraySide.Above, WidgetMiniLayout.FullTraySide(8, 1024, 1, new ScreenRect(0, 0, 1920, 1040)));

    [Fact]
    public void TrayUsesTheMonitorThePillIsOn()
    {
        var second = new ScreenRect(1920, 0, 1280, 984);
        Assert.Equal(WidgetTraySide.Right, WidgetMiniLayout.TraySide(1930, 190, 1, second));
        var narrow = new ScreenRect(0, 0, 300, 600);
        Assert.Equal(WidgetTraySide.Right, WidgetMiniLayout.TraySide(10, 190, 1, narrow));
        Assert.Equal(WidgetTraySide.Left, WidgetMiniLayout.TraySide(100, 190, 1, narrow));
    }

    [Fact]
    public void MiniIsOffForExistingSettingsAndSurvivesASave()
    {
        Assert.False(SettingsMigration.FromJson("{ \"WidgetCompact\": true }").WidgetMini);
        var loaded = SettingsMigration.FromJson("{ \"WidgetMini\": true, \"WidgetCompact\": true }");
        Assert.True(loaded.WidgetMini && loaded.WidgetCompact);
    }

    [Theory]
    [InlineData(false, false, FlyoutToggleAction.Show)]
    [InlineData(true, false, FlyoutToggleAction.Hide)]
    [InlineData(true, true, FlyoutToggleAction.BringToFront)]
    public void TheExpandedAccountTogglesThePopup(bool visible, bool covered, FlyoutToggleAction expected) =>
        Assert.Equal(expected, FlyoutWindowState.ToggleFromWidget(visible, covered));
}
