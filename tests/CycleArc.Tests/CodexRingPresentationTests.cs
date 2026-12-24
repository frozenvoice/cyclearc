using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

public class CodexRingPresentationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(99)]
    [InlineData(100)]
    public void KnownPercent_IsAvailableAndClamped(double percent)
    {
        var snapshot = Available(percent);
        var presentation = CodexRingPresentation.From(snapshot);
        Assert.True(presentation.IsAvailable);
        Assert.Equal(Math.Clamp(percent, 0, 100), presentation.UsedPercent);
        Assert.Equal(percent >= 100, presentation.IsDangerLevel);
        Assert.NotEqual("?", presentation.CenterValueText);
    }

    [Fact]
    public void Unavailable_DoesNotFabricateZero()
    {
        var snapshot = CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable);
        var presentation = CodexRingPresentation.From(snapshot);
        Assert.False(presentation.IsAvailable);
        Assert.Null(presentation.UsedPercent);
        Assert.Equal("?", presentation.CenterValueText);
        Assert.False(presentation.IsDangerLevel);
    }

    [Fact]
    public void CodexNotFound_DoesNotFabricateZero()
    {
        var snapshot = CodexQuotaSnapshot.Empty(CodexQuotaStatus.CodexNotFound);
        var presentation = CodexRingPresentation.From(snapshot);
        Assert.False(presentation.IsAvailable);
        Assert.Null(presentation.UsedPercent);
    }

    [Fact]
    public void Stale_PreservesLastKnownPercent()
    {
        var snapshot = Available(87).AsStale(DateTimeOffset.UtcNow, "timed-out");
        var presentation = CodexRingPresentation.From(snapshot);
        Assert.Equal(CodexQuotaStatus.Stale, snapshot.Status);
        Assert.True(presentation.IsAvailable);
        Assert.Equal(87, presentation.UsedPercent);
    }

    [Fact]
    public void RingCaption_OmitsProductNameInBothLanguages()
    {
        UiText.SetLanguage(UiLanguage.English);
        try
        {
            var presentation = CodexRingPresentation.From(Available(10));
            Assert.Equal("Weekly used", presentation.CenterSubLabel);
            UiText.SetLanguage(UiLanguage.Korean);
            var korean = CodexRingPresentation.From(Available(10));
            Assert.Equal("주간 사용", korean.CenterSubLabel);
        }
        finally
        {
            UiText.SetLanguage(UiLanguage.English);
        }
    }

    [Theory]
    [InlineData(CodexQuotaStatus.Available)]
    [InlineData(CodexQuotaStatus.Stale)]
    [InlineData(CodexQuotaStatus.Refreshing)]
    public void UnknownWeeklyLimit_DoesNotHideKnownFiveHourLimit(CodexQuotaStatus status)
    {
        var snapshot = Available(31) with
        {
            Status = status,
            Windows =
            [
                new("codex", null, 10080, null, CodexWindowKind.Weekly),
                new("codex", 42, 300, null, CodexWindowKind.FiveHour)
            ]
        };

        Assert.Equal(CodexWindowKind.FiveHour, snapshot.CompactWindow?.Kind);
        var presentation = CodexRingPresentation.From(snapshot);
        Assert.True(presentation.IsAvailable);
        Assert.Equal(42, presentation.UsedPercent);
        Assert.Equal("42%", presentation.CenterValueText);
        Assert.Contains("42%", CycleArcPresentation.CompactText(snapshot));
        Assert.Contains("58%", CycleArcPresentation.TrayTooltip(snapshot));
        Assert.Null(snapshot.Windows[0].UsedPercent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void WithoutAKnownPercentage_TheRingStaysUnknown(double? percent)
    {
        var snapshot = Available(31) with
        {
            Windows =
            [
                new("codex", percent, 300, null, CodexWindowKind.FiveHour),
                new("codex", null, 10080, null, CodexWindowKind.Weekly)
            ]
        };

        var presentation = CodexRingPresentation.From(snapshot);
        Assert.False(presentation.IsAvailable);
        Assert.Null(presentation.UsedPercent);
        Assert.Equal("?", presentation.CenterValueText);
    }

    [Fact]
    public void WeeklyLimitArrivesAndDisappears_CompactWindowFollowsAvailablePercentages()
    {
        var fiveHour = new CodexQuotaWindow("codex", 42, 300, null, CodexWindowKind.FiveHour);
        var weekly = new CodexQuotaWindow("codex", 31, 10080, null, CodexWindowKind.Weekly);
        var snapshot = Available(31) with { Windows = [fiveHour] };
        Assert.Same(fiveHour, snapshot.CompactWindow);

        snapshot = snapshot with { Windows = [fiveHour, weekly] };
        Assert.Same(fiveHour, snapshot.CompactWindow);
        Assert.Same(weekly, snapshot.DisplayWindow(UsagePeriodPreference.Weekly));
        Assert.Same(weekly, CodexRingPresentation.From(snapshot, UsagePeriodPreference.Weekly).Window);

        snapshot = snapshot with { Windows = [weekly with { UsedPercent = null }, fiveHour] };
        Assert.Same(fiveHour, snapshot.CompactWindow);

        snapshot = snapshot with { Windows = [weekly] };
        Assert.Same(weekly, snapshot.CompactWindow);
        Assert.DoesNotContain(snapshot.Windows, window => window.Kind == CodexWindowKind.FiveHour);
    }

    [Theory]
    [InlineData(14, 86, "86%")]
    [InlineData(76.91, 23.09, "23.09%")]
    [InlineData(99.6, 0.4, "0.4%")]
    [InlineData(100, 0, "≈0%")]
    public void RingFillsWithRemainingWhileBandStaysOnUnroundedUsage(double used, double remaining, string text)
    {
        var ring = CodexRingPresentation.FromDetail(Available(used));

        Assert.Equal(remaining, ring.RemainingPercent!.Value, 10);
        Assert.Equal(text, ring.RemainingValueText);
        Assert.Equal(UsageRingBands.From(used), ring.Band);
        Assert.Equal(used >= 100, ring.IsDangerLevel);
        Assert.Equal(UiText.T("Weekly left", "주간 남음"), ring.RemainingSubLabel);
    }

    [Fact]
    public void UnknownOrInvalidUsageNeverBecomesAFullRemainingRing()
    {
        var unknown = CodexRingPresentation.FromDetail(CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable));
        Assert.Null(unknown.RemainingPercent);
        Assert.Equal("?", unknown.RemainingValueText);
        Assert.False(RingGeometry.ComputeFillArc(unknown.RemainingPercent, 0, 0, 40).Visible);
        Assert.False(RingGeometry.ComputeFillArc(unknown.RemainingPercent, 0, 0, 40).IsFullCircle);

    }

    [Theory]
    [InlineData(-1)]
    [InlineData(140)]
    public void OutOfRangeUsageDrawsNoRemainingFillAndIsNotExhausted(double used)
    {
        // The clamped usage stays for the tray; the remaining ring agrees with its "?" text.
        var ring = CodexRingPresentation.FromDetail(Available(used));

        Assert.Null(ring.RemainingPercent);
        Assert.Equal("?", ring.RemainingValueText);
        Assert.False(ring.IsExhausted);
        var arc = RingGeometry.ComputeFillArc(ring.RemainingPercent, 0, 0, 40);
        Assert.False(arc.Visible);
        Assert.False(arc.IsFullCircle);
        Assert.Equal(Math.Clamp(used, 0, 100), ring.UsedPercent);
    }

    [Fact]
    public void RoundedCodexHundredRemainsApproximateWithoutAReachedSignal()
    {
        var ring = CodexRingPresentation.FromDetail(Available(100));
        Assert.Equal("≈0%", ring.RemainingValueText);
        Assert.False(ring.IsExhausted);
        Assert.Equal(UsageRingBand.Exhausted, ring.Band);
        Assert.True(ring.IsDangerLevel);
        Assert.False(CodexRingPresentation.FromDetail(Available(99.6)).IsExhausted);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(false, null, false)]
    [InlineData(true, "rate_limit_reached", false)]
    [InlineData(false, "workspace_owner_credits_depleted", false)]
    [InlineData(false, "workspace_member_credits_depleted", false)]
    [InlineData(false, "workspace_owner_usage_limit_reached", false)]
    [InlineData(false, "workspace_member_usage_limit_reached", false)]
    [InlineData(false, "unknown_reached_type", false)]
    [InlineData(false, "rate_limit_reached", true)]
    [InlineData(null, "rate_limit_reached", true)]
    public void OnlyAnUnambiguousQuotaReachedSignalConfirmsCodexExhaustion(
        bool? allowed, string? reachedType, bool exhausted)
    {
        var snapshot = Available(100) with
        {
            OrdinaryUsageAllowed = allowed,
            RateLimitReachedType = reachedType
        };
        var ring = CodexRingPresentation.FromDetail(snapshot);

        Assert.Equal(exhausted, ring.IsExhausted);
        Assert.Equal(exhausted ? "0%" : "≈0%", ring.RemainingValueText);
        Assert.Equal(0d, ring.RemainingPercent);
        Assert.Equal(100d, ring.UsedPercent);
    }

    [Theory]
    [InlineData(20d)]
    [InlineData(100d)]
    [InlineData(null)]
    public void BucketReachedSignalDoesNotConfirmOneOfSeveralWindows(double? otherUsed)
    {
        var weekly = Available(100).Windows[0];
        var snapshot = Available(100) with
        {
            OrdinaryUsageAllowed = false,
            RateLimitReachedType = "rate_limit_reached",
            Windows =
            [
                new("codex", otherUsed, 300, null, CodexWindowKind.FiveHour),
                weekly
            ]
        };
        var ring = CodexRingPresentation.FromDetail(snapshot, UsagePeriodPreference.Weekly);

        Assert.Same(weekly, ring.Window);
        Assert.Equal("≈0%", ring.RemainingValueText);
        Assert.False(ring.IsExhausted);
    }

    [Theory]
    [InlineData(CodexQuotaStatus.Available)]
    [InlineData(CodexQuotaStatus.Stale)]
    [InlineData(CodexQuotaStatus.Refreshing)]
    public void LastObservedCodexHundredKeepsItsPrecisionWhileStaleOrRefreshing(CodexQuotaStatus status)
    {
        var snapshot = Available(100) with { Status = status };
        var approximate = CodexRingPresentation.FromDetail(snapshot);
        var confirmed = CodexRingPresentation.FromDetail(snapshot with
        {
            OrdinaryUsageAllowed = false,
            RateLimitReachedType = "rate_limit_reached"
        });

        Assert.Equal("≈0%", approximate.RemainingValueText);
        Assert.False(approximate.IsExhausted);
        Assert.Equal("0%", confirmed.RemainingValueText);
        Assert.True(confirmed.IsExhausted);
    }

    [Fact]
    public void BucketSignalCannotEraseAKnownFractionalRemainder()
    {
        var ring = CodexRingPresentation.FromDetail(Available(99.6) with
        {
            OrdinaryUsageAllowed = false,
            RateLimitReachedType = "rate_limit_reached"
        });

        Assert.Equal("0.4%", ring.RemainingValueText);
        Assert.False(ring.IsExhausted);
        Assert.Equal(0.4d, ring.RemainingPercent!.Value, 10);
    }

    [Theory]
    [InlineData(UsageProviderId.Claude)]
    [InlineData(UsageProviderId.Cursor)]
    public void ExactProviderEndpointsStillShowExhaustion(UsageProviderId provider)
    {
        var ring = CodexRingPresentation.FromDetail(Available(100) with { Provider = provider });

        Assert.True(ring.IsExhausted);
        Assert.Equal("0%", ring.RemainingValueText);
        Assert.Equal(0d, ring.RemainingPercent);
    }

    [Fact]
    public void ApproximateCodexZeroIsLocalized()
    {
        UiText.SetLanguage(UiLanguage.Korean);
        try
        {
            Assert.Equal("약 0%", CodexRingPresentation.FromDetail(Available(100)).RemainingValueText);
        }
        finally
        {
            UiText.SetLanguage(UiLanguage.English);
        }
    }

    [Fact]
    public void RedactedCodexFixtureWithOrdinaryUsageAllowedShowsOnePercentLeftAcrossAllSurfaces()
    {
        // Redacted account/rateLimits/read payload where App Server rounds 99.x% to 100
        // while ordinaryUsageAllowed is still true (matching Codex Desktop's 1% floor).
        var accountJson = System.Text.Json.Nodes.JsonNode.Parse("""
            {"id":2,"result":{"loggedIn":true,"account":{"planType":"pro"}}}
            """);
        var limitsJson = System.Text.Json.Nodes.JsonNode.Parse("""
            {"id":3,"result":{"ordinaryUsageAllowed":true,"rateLimits":{"limitId":"codex","primary":{"usedPercent":100,"windowDurationMins":10080,"resetsAt":1798322333},"secondary":null,"credits":{"hasCredits":false,"unlimited":false,"balance":"0"},"planType":"pro","rateLimitReachedType":null},"rateLimitsByLimitId":{"codex":{"limitId":"codex","primary":{"usedPercent":100,"windowDurationMins":10080,"resetsAt":1798322333},"secondary":null,"credits":{"hasCredits":false,"unlimited":false,"balance":"0"},"planType":"pro","rateLimitReachedType":null}},"rateLimitResetCredits":{"availableCount":0,"credits":[]}}}
            """);

        var parsed = CodexRateLimitParser.Parse(accountJson, limitsJson);
        Assert.Equal(CodexQuotaStatus.Available, parsed.Status);
        Assert.True(parsed.OrdinaryUsageAllowed);
        Assert.Null(parsed.RateLimitReachedType);
        var window = Assert.Single(parsed.Windows);
        Assert.Equal(100d, window.UsedPercent); // Raw protocol value stays unmodified.
        Assert.Equal(CodexWindowKind.Weekly, window.Kind);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1798322333), window.ResetsAt);

        var now = DateTimeOffset.FromUnixTimeSeconds(1798152000);
        var snapshot = new CodexQuotaSnapshot(
            parsed.Status, parsed.PlanType, now, now, parsed.OrdinaryUsageAllowed,
            parsed.RateLimitReachedType, parsed.ResetCreditsAvailable, parsed.Windows, parsed.Detail)
        {
            Provider = UsageProviderId.Codex,
            UsageCredits = parsed.UsageCredits
        };
        var account = new CodexAccountView(
            new CodexAccountProfile("main", "", "Main") { Provider = UsageProviderId.Codex }, snapshot)
        { IsConnected = true };

        try
        {
            UsageDisplay.SetBasis(UsageDisplayBasis.Left);
            UiText.SetLanguage(UiLanguage.English);

            var ring = CodexRingPresentation.FromDetail(snapshot);
            Assert.False(ring.IsApproximateZero);
            Assert.False(ring.IsExhausted);
            Assert.False(ring.IsDangerLevel);
            Assert.Equal(1d, ring.RemainingPercent);
            Assert.Equal(99d, ring.UsedPercent);
            Assert.Equal(1d, ring.FillPercent);
            Assert.Equal(UsageRingBand.NearLimit, ring.Band);
            Assert.Equal(UsageRingBand.NearLimit, ring.ShownBand);
            Assert.Equal("1%", ring.RemainingValueText);
            Assert.Equal("1%", ring.ShownValueText);
            Assert.Equal("99%", ring.CenterValueText);

            var widget = WidgetAccountModel.From(account, selected: true, UsagePeriodPreference.Auto, now);
            Assert.Equal("1%", widget.RingShownValueText);
            Assert.Equal("99%", widget.RingValueText);
            var period = Assert.Single(widget.Periods);
            Assert.Equal("Left 1%", period.ShownText);
            Assert.Equal("Left 1%", period.ShownWidgetText);
            Assert.Equal("1%", period.ValueText);
            Assert.Equal(1d, period.RemainingPercent);
            Assert.Equal(UsageRingBand.NearLimit, period.Band);

            var mini = WidgetMiniModel.From(widget);
            Assert.Equal("1%", mini.ShownText);
            Assert.Equal(1d, mini.FillPercent);
            Assert.Equal(WidgetMiniDot.NearLimit, mini.Dot);
            Assert.False(mini.IsExhausted);
            Assert.Equal("Left 1%", Assert.Single(mini.Limits).ShownText);

            var rows = CodexDisplayFormatting.Rows(snapshot, now);
            Assert.Equal("99% / 1%", rows[0].Value);
            Assert.False(rows[0].EmphasizeDanger);
            Assert.Equal("Used 99% · Left 1%", CodexDisplayFormatting.QuotaSummaryText(window, snapshot));
            Assert.Contains("Weekly left 1%", CycleArcPresentation.TrayTooltip(snapshot, "Main"));
            Assert.Contains("99%", CycleArcPresentation.CompactText(snapshot));

            var (alerts, _) = UsageAlerts.Evaluate([account], null);
            var alert = Assert.Single(alerts);
            Assert.Equal(UsageAlertLevel.NearLimit, alert.Level);
            Assert.Contains("1% of Weekly left", alert.Body, StringComparison.Ordinal);

            // Korean localization matches Codex Desktop's 1% remaining wording.
            UiText.SetLanguage(UiLanguage.Korean);
            Assert.Equal("1%", CodexRingPresentation.FromDetail(snapshot).RemainingValueText);
            Assert.Equal("남음 1%", WidgetAccountModel.From(account, true, UsagePeriodPreference.Auto, now).Periods[0].ShownWidgetText);
            Assert.Contains("주간 남음 1%", CycleArcPresentation.TrayTooltip(snapshot, "메인"));
            Assert.Equal("사용 99% · 남음 1%", CodexDisplayFormatting.QuotaSummaryText(window, snapshot));

            // Used basis shows 99% with near-limit color.
            UiText.SetLanguage(UiLanguage.English);
            UsageDisplay.SetBasis(UsageDisplayBasis.Used);
            var usedRing = CodexRingPresentation.FromDetail(snapshot);
            Assert.Equal("99%", usedRing.ShownValueText);
            Assert.Equal(99d, usedRing.FillPercent);
            Assert.Equal(UsageRingBand.NearLimit, usedRing.ShownBand);
            Assert.Equal("99%", WidgetAccountModel.From(account, true, UsagePeriodPreference.Auto, now).RingShownValueText);

            // Stale refresh keeps 1%, while a failed refresh with no prior cache stays unknown (never 0% or 1%).
            UsageDisplay.SetBasis(UsageDisplayBasis.Left);
            var staleRing = CodexRingPresentation.FromDetail(snapshot.AsStale(now.AddMinutes(5), "timed-out"));
            Assert.Equal("1%", staleRing.RemainingValueText);
            Assert.Equal(1d, staleRing.RemainingPercent);

            var failedEmpty = CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable, "timed-out") with
            {
                OrdinaryUsageAllowed = true
            };
            var unknownRing = CodexRingPresentation.FromDetail(failedEmpty);
            Assert.False(unknownRing.IsAvailable);
            Assert.Null(unknownRing.RemainingPercent);
            Assert.Equal("?", unknownRing.RemainingValueText);
        }
        finally
        {
            UsageDisplay.SetBasis(UsageDisplayBasis.Left);
            UiText.SetLanguage(UiLanguage.English);
        }
    }

    [Fact]
    public void OrdinaryUsageAllowedAppliesOnlyToCodexHundredWithoutReachedSignal()
    {
        var now = DateTimeOffset.UtcNow;
        var fiveHour = new CodexQuotaWindow("codex", 40, 300, now.AddHours(2), CodexWindowKind.FiveHour);
        var weekly = new CodexQuotaWindow("codex", 100, 10080, now.AddDays(2), CodexWindowKind.Weekly);
        var multi = Available(100) with
        {
            OrdinaryUsageAllowed = true,
            RateLimitReachedType = null,
            Windows = [fiveHour, weekly]
        };

        var otherRow = Assert.Single(FlyoutLimitPresentation.Others(multi, fiveHour, now));
        Assert.Equal("1%", otherRow.ShownText);
        Assert.Equal(1d, otherRow.FillPercent);
        Assert.False(otherRow.IsExhausted);
        Assert.Equal(UsageRingBands.ArcBrushKey(UsageRingBand.NearLimit), otherRow.BarBrushKey);

        // Claude and Cursor never get the Codex rounding floor even if OrdinaryUsageAllowed were set.
        foreach (var provider in new[] { UsageProviderId.Claude, UsageProviderId.Cursor })
        {
            var exact = Available(100) with { Provider = provider, OrdinaryUsageAllowed = true };
            var ring = CodexRingPresentation.FromDetail(exact);
            Assert.True(ring.IsExhausted);
            Assert.Equal("0%", ring.RemainingValueText);
            Assert.Equal(0d, ring.RemainingPercent);
        }
    }

    private static CodexQuotaSnapshot Available(double percent) => new(
        CodexQuotaStatus.Available,
        null,
        DateTimeOffset.UtcNow,
        DateTimeOffset.UtcNow,
        null,
        null,
        null,
        [new CodexQuotaWindow(null, percent, CodexWindowClassifier.WeeklyMinutes, null, CodexWindowKind.Weekly)],
        null);
}
