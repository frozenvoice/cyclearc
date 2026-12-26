using CycleArc.Codex;
using CycleArc.Monitoring;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

public sealed class AccountAlertNoticeTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2030-01-01T00:00:00Z");

    private static CodexAccountView Demand(double percent, decimal? spent)
    {
        var snapshot = new CodexQuotaSnapshot(CodexQuotaStatus.Available, null, Now, Now, null, null, null,
            [new("cursor-on-demand", percent, null, Now.AddDays(20), CodexWindowKind.Other)
                { UsedAmount = spent, Unit = "USD", LimitAmount = 100, AmountObservedAt = Now }], null)
            { Provider = UsageProviderId.Cursor, IdentityFingerprint = new string('A', 64) };
        return new(new CodexAccountProfile("a", "", "Test") { Provider = UsageProviderId.Cursor }, snapshot)
            { IsConnected = true };
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void LockBeforeOrDuringEvaluationDoesNotSpendEitherMark(int lockAt)
    {
        var settings = new AppSettings { FinancialAlerts = new() { CursorSpendEnabled = true } };
        var calls = 0;
        var notices = new List<string>();
        bool Deliver(Func<bool> paused, double used, DateTimeOffset at) =>
            AccountAlertNotice.Deliver([Demand(used, (decimal)used)], settings, at, paused, (title, _, _) => notices.Add(title));
        Assert.False(Deliver(() => ++calls >= lockAt, 86, Now));
        Assert.Empty(settings.FinancialAlertMarks);
        Assert.Empty(settings.UsageAlertMarks);
        Assert.Empty(notices);
        Assert.True(Deliver(() => false, 100, Now.AddMinutes(1)));
        Assert.Contains(UiText.T("spending cap reached", "지출 상한 도달"), Assert.Single(notices));
        Assert.Single(settings.FinancialAlertMarks);
        Assert.Single(settings.UsageAlertMarks);
        Assert.False(Deliver(() => false, 100, Now.AddMinutes(2)));
        Assert.Single(notices);
        Assert.True(Deliver(() => false, 1, Now.AddMinutes(3)));
        Assert.Contains(UiText.T("available again", "다시 사용 가능"), notices.Last());
    }

    [Fact]
    public void UnlockRechecksAgePeriodAndAccountRatherThanDeliveringAnOldAlert()
    {
        var settings = new AppSettings { FinancialAlerts = new() { CursorSpendEnabled = true } };
        var original = Demand(100, 100);
        var expired = original with { Snapshot = original.Snapshot with
            { Windows = [original.Snapshot.Windows[0] with { ResetsAt = Now.AddMinutes(1) }] } };
        var notices = new List<string>();
        void Check(CodexAccountView[] accounts, bool locked, int minutes) =>
            AccountAlertNotice.Deliver(accounts, settings, Now.AddMinutes(minutes), () => locked,
                (title, _, _) => notices.Add(title));
        Check([original], true, 0);
        Check([], false, 1);
        Check([expired], false, 2);
        Check([original with { IsRefreshing = true }], false, 3);
        Check([original], false, 16);
        Assert.Empty(notices);
        Assert.Empty(settings.UsageAlertMarks);
        Assert.Empty(settings.FinancialAlertMarks);
    }

    [Fact]
    public void SpendingAndUsageKeepDifferentThresholdsAndUnknownAmountsAreNeverSpent()
    {
        var settings = new AppSettings { FinancialAlerts = new() { CursorSpendEnabled = true, CursorSpendThresholdPercent = 95 } };
        var notices = new List<string>();
        void Check(double percent, decimal? spent) =>
            AccountAlertNotice.Deliver([Demand(percent, spent)], settings, Now, () => false, (title, _, _) => notices.Add(title));
        Check(86, null);
        Assert.Contains(UiText.T("limit nearly used", "한도 임박"), Assert.Single(notices));
        Assert.Empty(settings.FinancialAlertMarks);
        Check(95, 95);
        Assert.Contains(UiText.T("spending cap approaching", "지출 상한 임박"), notices.Last());
        Check(100, 100);
        Assert.Contains(UiText.T("spending cap reached", "지출 상한 도달"), notices.Last());
        Assert.Equal(3, notices.Count);
    }

    [Fact]
    public void SimultaneousPoliciesKeepBothAccountsAndOneStableClickTarget()
    {
        var notice = AccountAlertNotice.Combine(("Account A usage", "90% used", "a"),
            ("Account B credits", "2 credits left", "b"))!.Value;
        Assert.Contains("Account A usage: 90% used", notice.Body);
        Assert.Contains("Account B credits: 2 credits left", notice.Body);
        Assert.Equal("a", notice.ProfileId);
        Assert.Null(AccountAlertNotice.Combine(null, null));
        Assert.Equal(("Credits", "Low", "b"), AccountAlertNotice.Combine(null, ("Credits", "Low", "b")));
    }

    [Fact]
    public void LongNamesAndBodiesKeepBothPoliciesInsideTheWindowsBalloonLimit()
    {
        var notice = AccountAlertNotice.Combine(("Account A usage " + new string('A', 100), "90% used " + new string('a', 255), "a"),
            ("Account B credits " + new string('B', 100), "2 credits left " + new string('b', 255), "b"))!.Value;
        Assert.True(notice.Body.Length <= 255);
        Assert.True(notice.Title.Length <= 63);
        Assert.Contains("Account A usage", notice.Body);
        Assert.Contains("90% used", notice.Body);
        Assert.Contains("Account B credits", notice.Body);
        Assert.Contains("2 credits left", notice.Body);
        Assert.Equal("a", notice.ProfileId);
    }
}
