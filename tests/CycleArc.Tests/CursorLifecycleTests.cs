using CycleArc.Codex;
using CycleArc.Providers.Cursor;
using CycleArc.Services;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CycleArc.Tests;

public sealed class CursorLifecycleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2030-01-01T10:00:00Z");

    [Fact]
    public async Task OptionalAmountFailureKeepsOriginalAmountTimeAcrossRestartWhileQuotaAdvances()
    {
        using var data = new Data();
        var demand = new CodexQuotaWindow("cursor-on-demand", null, null, Now.AddDays(29), CodexWindowKind.Other)
            { UsedAmount = 4.50m, LimitAmount = 20m, RemainingAmount = 15.50m, Unit = "USD", IsEnabled = true, AmountObservedAt = Now };
        data.Client.Next = data.Client.Next with { Sample = data.Sample with { Windows = data.Sample.Windows.Append(demand).ToArray() } };
        await data.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = data.Client.Next with
        {
            Sample = data.Sample with { ObservedAt = data.Clock.UtcNow,
                Windows = data.Sample.Windows.Append(new CodexQuotaWindow("cursor-on-demand", null, null, null, CodexWindowKind.Other)
                    { AmountFailure = "cursor-on-demand-unavailable" }).ToArray() },
            AttemptedAt = data.Clock.UtcNow
        };
        var result = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(result.Failure);
        Assert.Equal(data.Clock.UtcNow, result.Sample!.ObservedAt);
        var restarted = data.Collector().ReadCached(data.Binding).Sample!;
        var kept = restarted.Windows.Single(window => window.LimitId == "cursor-on-demand");
        Assert.Equal(4.50m, kept.UsedAmount);
        Assert.Equal(Now, kept.AmountObservedAt);
        Assert.Equal("cursor-on-demand-unavailable", kept.AmountFailure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingOrMalformedSpendKeepsMoneyWithoutRevivingOldPercentage(bool missing)
    {
        using var data = new Data();
        var demand = new CodexQuotaWindow("cursor-on-demand", 90, null, Now.AddDays(29), CodexWindowKind.Other)
            { UsedAmount = 4.50m, Unit = "USD", IsEnabled = true, AmountObservedAt = Now };
        data.Client.Next = data.Client.Next with { Sample = data.Sample with { Windows = data.Sample.Windows.Append(demand).ToArray() } };
        var service = new CursorQuotaService(data.Accounts, data.Profile, data.Client, data.Collector(), data.Clock);
        await service.RefreshLiveAsync(default);
        var account = new CodexAccountView(data.Profile, service.Snapshot, null);
        var (_, marks) = UsageAlerts.Evaluate([account], null);
        data.Clock.UtcNow = Now.AddMinutes(5);
        var fresh = data.Sample.Windows.Select(window => window with { UsedPercent = null }).ToArray();
        data.Client.Next = data.Client.Next with
        {
            Sample = data.Sample with { ObservedAt = data.Clock.UtcNow, Windows = missing ? fresh
                : fresh.Append(new CodexQuotaWindow("cursor-on-demand", null, null, null, CodexWindowKind.Other)
                    { AmountFailure = "cursor-on-demand-unavailable" }).ToArray() }, AttemptedAt = data.Clock.UtcNow
        };
        await service.RefreshLiveAsync(default);
        var kept = service.Snapshot.Windows.Single(window => window.LimitId == "cursor-on-demand");
        Assert.Equal(4.50m, kept.UsedAmount);
        Assert.Equal(Now, kept.AmountObservedAt);
        Assert.Null(kept.UsedPercent);
        Assert.NotEqual("cursor-on-demand", service.Snapshot.DisplayWindow()?.LimitId);
        Assert.Empty(UsageAlerts.Evaluate([account with { Snapshot = service.Snapshot }], null).Alerts);
        var (alerts, retainedMarks) = UsageAlerts.Evaluate([account with { Snapshot = service.Snapshot }], marks);
        Assert.Empty(alerts);
        Assert.Equal(marks.OrderBy(pair => pair.Key), retainedMarks.OrderBy(pair => pair.Key));
        Assert.Equal(Now, data.Collector().ReadCached(data.Binding).Sample!.Windows.Single(window => window.LimitId == "cursor-on-demand").AmountObservedAt);
    }

    [Fact]
    public async Task RestartRetainsTheLastGoodQuotaAndStaleReceipt()
    {
        using var data = new Data();
        var first = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(first.Failure);

        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(null, "cursor-live-request-failed", Email: data.Email,
            IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow);
        var stale = await data.Collector().RefreshAsync(data.Binding, default);

        Assert.Equal("cursor-live-request-failed", stale.Failure);
        Assert.Equal(Now, stale.Sample!.ObservedAt);
        Assert.Equal(Now.AddMinutes(5), stale.AttemptedAt);
        var restarted = data.Collector().ReadCached(data.Binding);
        Assert.Equal(stale.Failure, restarted.Failure);
        Assert.Equal(stale.Sample.ObservedAt, restarted.Sample!.ObservedAt);
        Assert.Equal(stale.Sample.Windows.ToArray(), restarted.Sample.Windows.ToArray());
        Assert.Equal(stale.Sample.BillingCycleEnd, restarted.Sample.BillingCycleEnd);
        Assert.Equal(stale.Sample.MembershipType, restarted.Sample.MembershipType);
        Assert.Equal(stale.AttemptedAt, restarted.AttemptedAt);
    }

    [Fact]
    public async Task IdentityMismatchHidesLastGoodQuotaAndCannotResurfaceFromBackup()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            "cursor-live-identity-mismatch", Email: "other@example.invalid",
            IdentityFingerprint: CursorIdentity.Fingerprint("other@example.invalid", "other")!,
            AttemptedAt: data.Clock.UtcNow);

        var mismatch = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(mismatch.Sample);
        Assert.Equal("cursor-live-identity-mismatch", mismatch.Failure);
        Assert.DoesNotContain("@", File.ReadAllText(data.CachePath));

        // A corrupt primary must not make the pre-mismatch backup visible on restart.
        File.WriteAllText(data.CachePath, "not-json");
        var restarted = data.Collector().ReadCached(data.Binding);
        Assert.Null(restarted.Sample);
        Assert.Equal("cursor-live-identity-mismatch", restarted.Failure);
    }

    [Fact]
    public async Task IdentityMismatchKeepsAutomaticIntervalAcrossCacheRefreshAndRestart()
    {
        using var data = new Data();
        var service = new CursorQuotaService(data.Accounts, data.Profile, data.Client, data.Collector(), data.Clock);
        await service.RefreshLiveAsync(default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(null, "cursor-live-identity-mismatch", AttemptedAt: data.Clock.UtcNow);
        await service.RefreshLiveAsync(default);
        var attempted = data.Clock.UtcNow;
        Assert.Empty(service.Snapshot.Windows);
        Assert.Null(service.Snapshot.LastSuccessfulRefresh);
        Assert.Equal(attempted, service.Snapshot.LastAttemptedRefresh);

        // Popup opens reconcile the cache and consult this same automatic-refresh gate.
        for (var minute = 1; minute < 5; minute++)
        {
            data.Clock.UtcNow = attempted.AddMinutes(minute);
            await service.RefreshAsync(default);
            if (service.ShouldRefresh(data.Clock.UtcNow, TimeSpan.FromMinutes(5)))
                await service.RefreshLiveAsync(default);
        }
        Assert.Equal(2, data.Client.Calls);

        // A damaged primary still recovers the mismatch receipt from its marker.
        File.WriteAllText(data.CachePath, "not-json");
        var restarted = new CursorQuotaService(data.Accounts, data.Profile, data.Client, data.Collector(), data.Clock);
        Assert.Equal(attempted, restarted.Snapshot.LastAttemptedRefresh);
        Assert.Empty(restarted.Snapshot.Windows);
        Assert.False(restarted.ShouldRefresh(attempted.AddMinutes(4), TimeSpan.FromMinutes(5)));
        Assert.True(restarted.ShouldRefresh(attempted.AddMinutes(5), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public async Task MismatchMarkerKeepsNewAttemptWhenPrimaryStillContainsOlderSample()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);
        var beforeMismatch = File.ReadAllText(data.CachePath);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(null, "cursor-live-identity-mismatch", AttemptedAt: data.Clock.UtcNow);
        await data.Collector().RefreshAsync(data.Binding, default);

        // Simulate interruption after the marker commit but before cache replacement.
        File.WriteAllText(data.CachePath, beforeMismatch);
        var restarted = new CursorQuotaService(data.Accounts, data.Profile, data.Client, data.Collector(), data.Clock);
        Assert.Empty(restarted.Snapshot.Windows);
        Assert.Equal(Now.AddMinutes(5), restarted.Snapshot.LastAttemptedRefresh);
        Assert.False(restarted.ShouldRefresh(Now.AddMinutes(6), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public async Task IdentityMismatchCannotBeReplacedByANewerCache()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);

        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow }, null,
            Email: data.Email, IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow);
        await data.Collector().RefreshAsync(data.Binding, default);

        data.Clock.UtcNow = Now.AddMinutes(6);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            "cursor-live-identity-mismatch", Email: "other@example.invalid",
            IdentityFingerprint: CursorIdentity.Fingerprint("other@example.invalid", "other")!,
            // Deliberately older than the cache already on disk.
            AttemptedAt: Now.AddMinutes(1));
        var mismatch = await data.Collector().RefreshAsync(data.Binding, default);

        Assert.Null(mismatch.Sample);
        Assert.Equal("cursor-live-identity-mismatch", mismatch.Failure);
        Assert.Null(data.Collector().ReadCached(data.Binding).Sample);
    }

    [Fact]
    public async Task MismatchFailureAndUnverifiedSampleAreNeverExposed()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);

        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            "cursor-live-identity-mismatch", Email: data.Email,
            IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow);
        var explicitMismatch = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(explicitMismatch.Sample);

        // A response carrying a quota without an exact matching fingerprint is equally
        // untrusted, even if its failure field is otherwise empty.
        data.Clock.UtcNow = Now.AddMinutes(6);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow }, null,
            Email: data.Email, IdentityFingerprint: null, AttemptedAt: data.Clock.UtcNow);
        var unverified = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(unverified.Sample);
        Assert.Equal("cursor-live-identity-mismatch", unverified.Failure);
    }

    [Fact]
    public async Task MismatchFailureSurvivesCacheWriteFailure()
    {
        using var data = new Data();
        Directory.CreateDirectory(data.CachePath);
        data.Clock.UtcNow = Now.AddMinutes(1);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            "cursor-live-identity-mismatch", Email: "other@example.invalid",
            IdentityFingerprint: CursorIdentity.Fingerprint("other@example.invalid", "other")!,
            AttemptedAt: data.Clock.UtcNow);

        var result = await data.Collector().RefreshAsync(data.Binding, default);

        Assert.Null(result.Sample);
        Assert.Equal("cursor-live-identity-mismatch", result.Failure);
    }

    [Fact]
    public async Task ExternalBindingChangeClearsCollectorStateAndEphemeralEmail()
    {
        using var data = new Data();
        var collector = data.Collector();
        var good = await collector.RefreshAsync(data.Binding, default);
        Assert.Equal(data.Email, good.Email);

        var rebound = data.Binding with { Generation = Guid.NewGuid().ToString("N") };
        data.Connections.Save(rebound);
        var changed = collector.ReadCached(data.Binding);

        Assert.Null(changed.Sample);
        Assert.Equal("cursor-live-identity-mismatch", changed.Failure);
        Assert.Null(changed.Email);
        Assert.Null(collector.ReadCached(data.Binding).Sample);
    }

    [Fact]
    public async Task LiveRefreshRacingWithDisconnectNeverResurrectsLiveQuota()
    {
        using var data = new Data();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<CursorUsageResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var collector = new CursorUsageCollector(data.Accounts, data.Profile.Id,
            new BlockingCursorClient(data.Client, started, release), data.Clock);
        var service = new CursorQuotaService(data.Accounts, data.Profile, data.Client, collector, data.Clock);

        var refreshTask = service.RefreshLiveAsync(default);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await service.DisconnectAsync(default);
        release.SetResult(new(data.Sample, null, Email: data.Email,
            IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow));
        var result = await refreshTask;

        Assert.False(service.IsConnected);
        Assert.Equal(CodexQuotaStatus.SignedOut, service.Snapshot.Status);
        Assert.Equal("cursor-disconnected", service.Snapshot.TechnicalDetail);
        Assert.Empty(service.Snapshot.Windows);
        Assert.Equal(CodexQuotaStatus.SignedOut, result.Snapshot.Status);
    }

    [Fact]
    public async Task RetryAfterAboveOneDayClampsWithinCacheReloadBounds()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);

        var attempted = Now.AddMinutes(5);
        data.Clock.UtcNow = attempted.AddSeconds(10);
        data.Client.Next = new(null, "cursor-live-rate-limited",
            RetryAfter: attempted.AddHours(30), AttemptedAt: attempted);
        await data.Collector().RefreshAsync(data.Binding, default);

        var reloaded = data.Collector().ReadCached(data.Binding);
        Assert.NotNull(reloaded.Sample);
        Assert.Equal("cursor-live-rate-limited", reloaded.Failure);
        Assert.Equal(attempted.AddHours(24), reloaded.RetryAfter);
    }

    private sealed class BlockingCursorClient(
        ICursorUsageClient inner,
        TaskCompletionSource started,
        TaskCompletionSource<CursorUsageResponse> release) : ICursorUsageClient
    {
        public Task<CursorConnectionResult> ReadIdentityAsync(CancellationToken token) => inner.ReadIdentityAsync(token);
        public Task<CursorUsageResponse> FetchAsync(CursorConnectionBinding binding, CancellationToken token, bool includeSand = true)
        {
            started.TrySetResult();
            return release.Task;
        }
    }

    [Fact]
    public async Task CancellationLeavesCacheAndReceiptUnchanged()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);
        var before = File.ReadAllText(data.CachePath);
        using var cancellation = new CancellationTokenSource();
        data.Client.BeforeFetch = (_, _) =>
        {
            cancellation.Cancel();
            return Task.CompletedTask;
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            data.Collector().RefreshAsync(data.Binding, cancellation.Token));

        Assert.Equal(before, File.ReadAllText(data.CachePath));
        var restarted = data.Collector().ReadCached(data.Binding);
        Assert.Equal(Now, restarted.Sample!.ObservedAt);
        Assert.Null(restarted.Failure);
    }

    [Fact]
    public async Task DisconnectDuringRequestCannotCommitOrResurfaceQuota()
    {
        using var data = new Data();
        data.Client.BeforeFetch = (_, _) =>
        {
            data.Connections.Save(data.Binding with { Disconnected = true });
            return Task.CompletedTask;
        };

        var result = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(result.Sample);
        Assert.False(File.Exists(data.CachePath));
        Assert.Null(data.Collector().ReadCached(data.Binding).Sample);
    }

    [Fact]
    public async Task RetryAfterSurvivesRestartAndDoesNotIssueEarlyRequest()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(null, "cursor-live-rate-limited", Now.AddMinutes(15),
            data.Email, data.Fingerprint, data.Clock.UtcNow);
        var limited = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Equal("cursor-live-rate-limited", limited.Failure);

        var restarted = data.Collector();
        data.Clock.UtcNow = Now.AddMinutes(10);
        var skipped = await restarted.RefreshAsync(data.Binding, default);
        Assert.Equal("cursor-live-rate-limited", skipped.Failure);
        Assert.Equal(2, data.Client.Calls);
        Assert.Equal(Now, skipped.Sample!.ObservedAt);

        data.Clock.UtcNow = Now.AddMinutes(15);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow }, null,
            Email: data.Email, IdentityFingerprint: data.Fingerprint,
            AttemptedAt: data.Clock.UtcNow);
        var recovered = await restarted.RefreshAsync(data.Binding, default);
        Assert.Null(recovered.Failure);
        Assert.Equal(3, data.Client.Calls);
    }

    [Fact]
    public async Task SandRateLimitOnlySkipsSandAndKeepsMonthlyFreshAcrossRestart()
    {
        using var data = new Data();
        data.Client.Next = new(data.Sample, Email: data.Email, IdentityFingerprint: data.Fingerprint,
            AttemptedAt: Now, SandFailure: "cursor-sand-unavailable", SandRetryAfter: Now.AddMinutes(15));

        var partial = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(partial.Failure);
        Assert.Null(partial.RetryAfter);
        Assert.Equal("cursor-sand-unavailable", partial.SandFailure);
        Assert.Equal(data.Sample, partial.Sample);

        data.Clock.UtcNow = Now.AddMinutes(10);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            Email: data.Email, IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow);
        var service = new CursorQuotaService(data.Accounts, data.Profile, data.Client, data.Collector(), data.Clock);
        var monthly = await service.RefreshLiveAsync(default);
        Assert.Null(monthly.FailureCategory);
        Assert.Equal(CodexQuotaStatus.Available, monthly.Snapshot.Status);
        Assert.Equal(data.Clock.UtcNow, monthly.Snapshot.LastSuccessfulRefresh);
        Assert.Equal("cursor-sand-unavailable", monthly.Snapshot.TechnicalDetail);
        Assert.Equal(new[] { true, false }, data.Client.IncludeSand);
        var cached = data.Collector().ReadCached(data.Binding);
        Assert.Equal(Now.AddMinutes(15), cached.SandRetryAfter);
        Assert.Null(cached.RetryAfter);

        data.Clock.UtcNow = Now.AddMinutes(15);
        data.Client.Next = data.Client.Next with
        {
            Sample = data.Sample with { ObservedAt = data.Clock.UtcNow }, AttemptedAt = data.Clock.UtcNow
        };
        var recovered = await service.RefreshLiveAsync(default);
        Assert.Null(recovered.Snapshot.TechnicalDetail);
        Assert.Equal(new[] { true, false, true }, data.Client.IncludeSand);
        Assert.Null(data.Collector().ReadCached(data.Binding).SandRetryAfter);
    }

    [Fact]
    public async Task SandFailureDoesNotGiveAnOlderSandQuotaTheNewMonthlyTimestamp()
    {
        using var data = new Data();
        data.Client.Next = data.Client.Next with
        {
            Sample = data.Sample with
            {
                Windows = [.. data.Sample.Windows,
                    new("cursor-sand", 40, null, Now.AddHours(6), CodexWindowKind.Other)]
            }
        };
        await data.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow,
            SandFailure: "cursor-sand-unavailable");
        var response = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(response.Failure);
        Assert.Equal(data.Clock.UtcNow, response.Sample!.ObservedAt);
        Assert.DoesNotContain(response.Sample.Windows, window => window.LimitId == "cursor-sand");
        Assert.DoesNotContain(data.Collector().ReadCached(data.Binding).Sample!.Windows,
            window => window.LimitId == "cursor-sand");

        data.Clock.UtcNow = Now.AddMinutes(10);
        data.Client.Next = new(null, "cursor-live-identity-mismatch", AttemptedAt: data.Clock.UtcNow);
        var mismatch = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(mismatch.Sample);
        Assert.Null(mismatch.SandFailure);
        Assert.Null(mismatch.SandRetryAfter);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(172800, 86400)]
    public async Task SandRetryIsBoundedAndRestoredIndependently(int requestedSeconds, int expectedSeconds)
    {
        using var data = new Data();
        data.Client.Next = data.Client.Next with
        {
            SandFailure = "cursor-sand-unavailable", SandRetryAfter = Now.AddSeconds(requestedSeconds)
        };
        await data.Collector().RefreshAsync(data.Binding, default);
        var restored = data.Collector().ReadCached(data.Binding);
        Assert.Null(restored.Failure);
        Assert.Null(restored.RetryAfter);
        Assert.Equal(Now.AddSeconds(expectedSeconds), restored.SandRetryAfter);
    }

    [Fact]
    public async Task LegacySandBackoffMigratesWithoutBlockingMonthlyRequests()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);
        var legacy = JsonNode.Parse(File.ReadAllText(data.CachePath))!.AsObject();
        legacy["version"] = 1;
        legacy["failure"] = "cursor-sand-unavailable";
        legacy["retryAfter"] = Now.AddMinutes(15);
        legacy.Remove("sandFailure");
        legacy.Remove("sandRetryAfter");
        File.WriteAllText(data.CachePath, legacy.ToJsonString());

        var collector = data.Collector();
        var migrated = collector.ReadCached(data.Binding);
        Assert.Null(migrated.Failure);
        Assert.Equal(Now, migrated.Sample!.ObservedAt);
        Assert.Equal(Now, migrated.AttemptedAt);
        Assert.Equal(Now.AddMinutes(15), migrated.SandRetryAfter);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = data.Client.Next with
        {
            Sample = data.Sample with { ObservedAt = data.Clock.UtcNow }, AttemptedAt = data.Clock.UtcNow
        };
        var refreshed = await collector.RefreshAsync(data.Binding, default);
        Assert.Equal(data.Clock.UtcNow, refreshed.Sample!.ObservedAt);
        Assert.Equal(new[] { true, false }, data.Client.IncludeSand);
        Assert.Equal(2, JsonNode.Parse(File.ReadAllText(data.CachePath))!["version"]!.GetValue<int>());
    }

    [Fact]
    public async Task PrimaryFailureDuringSandBackoffKeepsLastGoodReceiptAndItsOwnRetry()
    {
        using var data = new Data();
        data.Client.Next = data.Client.Next with
        {
            SandFailure = "cursor-sand-unavailable", SandRetryAfter = Now.AddMinutes(15)
        };
        await data.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        data.Client.Next = new(null, "cursor-live-rate-limited", Now.AddMinutes(7), AttemptedAt: data.Clock.UtcNow);
        var collector = data.Collector();
        var failed = await collector.RefreshAsync(data.Binding, default);
        Assert.Equal("cursor-live-rate-limited", failed.Failure);
        Assert.Equal(Now, failed.Sample!.ObservedAt);
        Assert.Equal(Now.AddMinutes(7), failed.RetryAfter);
        Assert.Equal(Now.AddMinutes(15), failed.SandRetryAfter);

        data.Clock.UtcNow = Now.AddMinutes(6);
        await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Equal(2, data.Client.Calls);
        data.Clock.UtcNow = Now.AddMinutes(7);
        data.Client.Next = new(data.Sample with { ObservedAt = data.Clock.UtcNow },
            IdentityFingerprint: data.Fingerprint, AttemptedAt: data.Clock.UtcNow);
        var recovered = await data.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(recovered.Failure);
        Assert.Equal(data.Clock.UtcNow, recovered.Sample!.ObservedAt);
        Assert.Equal(new[] { true, false, false }, data.Client.IncludeSand);
    }

    [Fact]
    public async Task ProviderLiveRefreshHasStableSingleFlightBusyOwner()
    {
        using var data = new Data();
        var collector = data.Collector();
        var service = new CursorQuotaService(data.Accounts, data.Profile, data.Client, collector, data.Clock);
        data.Client.Block = true;
        var first = service.RefreshLiveAsync(default);
        await data.Client.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var busy = await service.RefreshLiveAsync(default);
        Assert.Equal("cursor-live-busy", busy.FailureCategory);
        Assert.True(service.IsRefreshing);

        data.Client.Release.SetResult();
        var completed = await first;
        Assert.Null(completed.FailureCategory);
        Assert.False(service.IsRefreshing);
    }

    [Fact]
    public async Task ProviderLoadsBindingScopedCacheOnConstructionWithoutDiskReadsFromSnapshot()
    {
        using var data = new Data();
        await data.Collector().RefreshAsync(data.Binding, default);
        var service = new CursorQuotaService(data.Accounts, data.Profile, data.Client,
            data.Collector(), data.Clock);

        Assert.Equal(Now, service.Snapshot.LastSuccessfulRefresh);
        Assert.Equal(data.Sample.Windows, service.Snapshot.Windows);
    }

    private const string CycleStart = "2029-12-15T00:00:00Z";
    private const string CycleEnd = "2030-01-15T00:00:00Z";
    private const string NextCycleEnd = "2030-02-15T00:00:00Z";
    private const string PaidUsage = """
        {"plan":{"used":1200,"limit":2000,"remaining":800,"autoPercentUsed":25,"apiPercentUsed":40},"onDemand":{"enabled":true,"used":450,"limit":2000,"remaining":1550}}
        """;
    private const string MalformedAmounts = """
        {"plan":{"used":"bad","autoPercentUsed":3,"apiPercentUsed":4},"onDemand":{"enabled":true,"used":"bad"}}
        """;

    // Boundaries are compared as instants, and one matching boundary identifies the cycle.
    [Theory]
    [InlineData(CycleStart, CycleEnd)]
    [InlineData("2029-12-15T09:00:00+09:00", "2030-01-15T09:00:00+09:00")]
    [InlineData(null, CycleEnd)]
    [InlineData(CycleStart, null)]
    public async Task SameCycleKeepsAmountsWithTheirOriginalTimeAcrossRestart(string? start, string? end)
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
        await protocol.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddDays(1);
        protocol.Summary = Summary(start, end, MalformedAmounts);
        var refreshed = await protocol.Collector().RefreshAsync(data.Binding, default);

        Assert.Null(refreshed.Failure);
        var sample = protocol.Collector().ReadCached(data.Binding).Sample!;
        Assert.Equal(data.Clock.UtcNow, sample.ObservedAt);
        Assert.Equal(3, sample.Windows.Single(window => window.LimitId == "cursor-auto").UsedPercent);
        Assert.Equal(12m, sample.PlanAmounts!.UsedAmount);
        Assert.Equal(Now, sample.PlanAmounts.ObservedAt);
        Assert.Equal("cursor-plan-amounts-unavailable", sample.PlanAmountsFailure);
        var demand = sample.Windows.Single(window => window.LimitId == "cursor-on-demand");
        Assert.Equal(4.50m, demand.UsedAmount);
        Assert.Equal(Now, demand.AmountObservedAt);
    }

    // A new cycle, no cycle evidence, disagreeing boundaries, or a cycle that has already ended.
    [Theory]
    [InlineData(CycleEnd, NextCycleEnd, 15)]
    [InlineData(null, NextCycleEnd, 15)]
    [InlineData(CycleEnd, null, 15)]
    [InlineData(null, null, 1)]
    [InlineData(CycleStart, NextCycleEnd, 1)]
    [InlineData(CycleStart, CycleEnd, 15)]
    [InlineData(CycleStart, null, 15)]
    public async Task AmountsAreNotCarriedWithoutProofOfTheSameOpenCycle(string? start, string? end, int days)
    {
        foreach (var usage in new[] { MalformedAmounts, """{"onDemand":null,"plan":null,"overall":{"used":100}}""" })
        {
            using var data = new Data();
            using var protocol = new Protocol(data);
            protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
            await protocol.Collector().RefreshAsync(data.Binding, default);
            data.Clock.UtcNow = Now.AddDays(days);
            protocol.Summary = Summary(start, end, usage);
            var refreshed = await protocol.Collector().RefreshAsync(data.Binding, default);

            Assert.Null(refreshed.Failure);
            var sample = protocol.Collector().ReadCached(data.Binding).Sample!;
            Assert.Null(sample.PlanAmounts);
            Assert.DoesNotContain(sample.Windows, window => window.LimitId == "cursor-on-demand"
                && (window.UsedAmount is not null || window.AmountObservedAt is not null));
        }
    }

    [Fact]
    public async Task APreviouslyDisabledOrUnlimitedLaneDoesNotMaskANewPercentage()
    {
        foreach (var oldState in new[] { "\"enabled\":false", "\"isUnlimited\":true",
            "\"enabled\":false,\"used\":123", "\"isUnlimited\":true,\"limit\":1000" })
        {
            using var data = new Data();
            using var protocol = new Protocol(data);
            protocol.Summary = Summary(CycleStart, CycleEnd,
                "{\"plan\":{\"autoPercentUsed\":2," + oldState + "},\"onDemand\":{" + oldState + "}}");
            await protocol.Collector().RefreshAsync(data.Binding, default);
            data.Clock.UtcNow = Now.AddMinutes(5);
            protocol.Summary = Summary(CycleStart, CycleEnd, """
                {"plan":{"enabled":true,"isUnlimited":false,"autoPercentUsed":3},
                 "onDemand":{"enabled":true,"isUnlimited":false,"percentUsed":51}}
                """);
            await protocol.Collector().RefreshAsync(data.Binding, default);
            var sample = protocol.Collector().ReadCached(data.Binding).Sample!;
            var demand = sample.Windows.Single(w => w.LimitId == "cursor-on-demand");
            Assert.True(demand.IsEnabled);
            Assert.False(demand.IsUnlimited);
            Assert.Equal(51, demand.UsedPercent);
            Assert.Contains("%", CursorUsagePresentation.ShownText(demand));
            Assert.Null(demand.UsedAmount);
            Assert.Null(demand.LimitAmount);
            Assert.True(sample.PlanAmounts!.IsEnabled);
            Assert.False(sample.PlanAmounts.IsUnlimited);
            Assert.Null(sample.PlanAmounts.UsedAmount);
            Assert.Null(sample.PlanAmounts.LimitAmount);
        }
    }

    [Fact]
    public async Task RepeatedMissingEndDatesCannotExtendLastGoodAmountsPastTheirKnownEnd()
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
        await protocol.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddDays(1);
        protocol.Summary = Summary(CycleStart, null, MalformedAmounts);
        await protocol.Collector().RefreshAsync(data.Binding, default);
        var kept = protocol.Collector().ReadCached(data.Binding).Sample!;
        Assert.Equal(DateTimeOffset.Parse(CycleEnd), kept.BillingCycleEnd);
        Assert.Equal(Now, kept.PlanAmounts!.ObservedAt);
        Assert.Equal(Now, kept.Windows.Single(w => w.LimitId == "cursor-on-demand").AmountObservedAt);
        data.Clock.UtcNow = DateTimeOffset.Parse(CycleEnd);
        await protocol.Collector().RefreshAsync(data.Binding, default);
        var expired = protocol.Collector().ReadCached(data.Binding).Sample!;
        Assert.Null(expired.PlanAmounts);
        Assert.Null(expired.Windows.Single(w => w.LimitId == "cursor-on-demand").UsedAmount);
        Assert.Equal(3, expired.Windows.Single(w => w.LimitId == "cursor-auto").UsedPercent);
    }

    [Fact]
    public async Task MissingCountersKeepOnlyOpenCycleMoneyAndTheNewReportedPercentage()
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
        var service = protocol.Service();
        await service.RefreshLiveAsync(default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        protocol.Summary = Summary(CycleStart, CycleEnd,
            """{"plan":{"apiPercentUsed":4},"onDemand":{"percentUsed":51}}""");
        await service.RefreshLiveAsync(default);
        var kept = service.Snapshot.Windows.Single(w => w.LimitId == "cursor-on-demand");
        Assert.Equal(51, kept.UsedPercent);
        Assert.Equal(4.50m, kept.UsedAmount);
        Assert.Equal(Now, kept.AmountObservedAt);
        Assert.Equal("cursor-on-demand-not-provided", kept.AmountFailure);
        Assert.Contains("%", CursorUsagePresentation.ShownText(kept));
        Assert.DoesNotContain("$15.5", CycleArcPresentation.TrayTooltip(service.Snapshot));
        Assert.Contains("$15.50", UsageCreditPresentation.Create(service.Snapshot, data.Clock.UtcNow).Tooltip);
        Assert.Equal(Now, service.Snapshot.CursorPlanAmounts!.ObservedAt);
        Assert.Equal("cursor-plan-amounts-not-provided", service.Snapshot.CursorPlanAmountsFailure);

        data.Clock.UtcNow = DateTimeOffset.Parse(CycleEnd).AddMinutes(5);
        protocol.Summary = Summary(CycleEnd, NextCycleEnd, """{"plan":{"autoPercentUsed":5,"apiPercentUsed":10}}""");
        await service.RefreshLiveAsync(default);
        var fresh = service.Snapshot;
        Assert.DoesNotContain(fresh.Windows, w => w.LimitId == "cursor-on-demand");
        Assert.Null(fresh.CursorPlanAmounts?.UsedAmount);
        Assert.DoesNotContain("$4.50", UsageCreditPresentation.Create(fresh, data.Clock.UtcNow).Tooltip);
        var auto = fresh.Windows.Single(w => w.LimitId == "cursor-auto");
        Assert.Equal(DateTimeOffset.Parse(NextCycleEnd), auto.ResetsAt);
        var account = new CodexAccountView(data.Profile, fresh) { IsConnected = true };
        var overview = CycleArc.Providers.Usage.UsageAccountOverview.Create([account], data.Profile.Id);
        Assert.Equal(data.Profile.Id, overview.SelectedId);
        Assert.Contains(CursorUsagePresentation.QuotaDisplayLabel("cursor-auto") + " " + CursorUsagePresentation.ShownText(auto),
            overview.Tooltip);
        protocol.Status = HttpStatusCode.InternalServerError;
        data.Clock.UtcNow = data.Clock.UtcNow.AddMinutes(5);
        await service.RefreshLiveAsync(default);
        var failed = service.Snapshot;
        Assert.Equal(CodexQuotaStatus.Stale, failed.Status);
        Assert.Equal(fresh.LastSuccessfulRefresh, failed.LastSuccessfulRefresh);
        Assert.Null(failed.CursorPlanAmounts?.UsedAmount);
        var tooltip = UsageCreditPresentation.Create(failed, data.Clock.UtcNow).Tooltip;
        Assert.DoesNotContain("$0.00", tooltip);
        Assert.DoesNotContain("$4.50", tooltip);
    }

    [Fact]
    public async Task OlderCacheWithCrossCycleAmountsCannotShowThemAsCurrentOnRestartOrFailedRefresh()
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
        await protocol.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = DateTimeOffset.Parse(CycleEnd).AddMinutes(5);
        var cache = JsonNode.Parse(File.ReadAllText(data.CachePath))!;
        var sample = cache["lastGood"]!;
        sample["observedAt"] = data.Clock.UtcNow.ToString("O");
        cache["lastAttempted"] = data.Clock.UtcNow.ToString("O");
        sample["billingCycleStart"] = CycleEnd;
        sample["billingCycleEnd"] = NextCycleEnd;
        sample["planAmountsFailure"] = "cursor-plan-amounts-not-provided";
        foreach (var window in sample["windows"]!.AsArray())
        {
            if (window!["limitId"]!.GetValue<string>() == "cursor-on-demand")
                window["amountFailure"] = "cursor-on-demand-not-provided";
            else window["resetsAt"] = NextCycleEnd;
        }
        File.WriteAllText(data.CachePath, cache.ToJsonString());

        var service = protocol.Service();
        Check(service.Snapshot);
        protocol.Status = HttpStatusCode.ServiceUnavailable;
        await service.RefreshLiveAsync(default);
        Check(service.Snapshot);
        Assert.Equal(CodexQuotaStatus.Stale, service.Snapshot.Status);

        void Check(CodexQuotaSnapshot current)
        {
            Assert.Equal(25, current.Windows.Single(w => w.LimitId == "cursor-auto").UsedPercent);
            Assert.Null(current.CursorPlanAmounts);
            Assert.DoesNotContain(current.Windows, w => w.LimitId == "cursor-on-demand" && w.UsedAmount is not null);
            var details = UsageCreditPresentation.Create(current, data.Clock.UtcNow);
            Assert.DoesNotContain("$4.50", details.Tooltip);
            Assert.DoesNotContain("$0.00", details.Tooltip);
        }
    }

    [Fact]
    public async Task AmountsAreNotCarriedWhenNeitherSampleReportsACycle()
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(null, null, PaidUsage);
        var first = await protocol.Collector().RefreshAsync(data.Binding, default);
        Assert.Equal(12m, first.Sample!.PlanAmounts!.UsedAmount);
        data.Clock.UtcNow = Now.AddMinutes(5);
        protocol.Summary = Summary(null, null, MalformedAmounts);
        var second = await protocol.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(second.Sample!.PlanAmounts);
        Assert.Null(second.Sample.Windows.Single(window => window.LimitId == "cursor-on-demand").UsedAmount);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}", "cursor-live-request-failed")]
    [InlineData(HttpStatusCode.OK, """{"individualUsage":{"plan":{"autoPercentUsed":-1,"apiPercentUsed":130,"totalPercentUsed":33}}}""", "cursor-live-unavailable")]
    [InlineData(HttpStatusCode.OK, "{malformed", "cursor-live-unavailable")]
    public async Task FailedRefreshKeepsTheWholeLastGoodSampleAndTimeInTheTray(HttpStatusCode status, string body, string failure)
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
        var service = protocol.Service();
        await service.RefreshLiveAsync(default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        (protocol.Status, protocol.Summary) = (status, body);
        await service.RefreshLiveAsync(default);

        Assert.Equal(CodexQuotaStatus.Stale, service.Snapshot.Status);
        Assert.Equal(failure, service.Snapshot.TechnicalDetail);
        Assert.Equal(Now, service.Snapshot.LastSuccessfulRefresh);
        Assert.Equal(data.Clock.UtcNow, service.Snapshot.LastAttemptedRefresh);
        var auto = service.Snapshot.Windows.Single(window => window.LimitId == "cursor-auto");
        Assert.Equal(25, auto.UsedPercent);
        Assert.Equal(12m, service.Snapshot.CursorPlanAmounts!.UsedAmount);
        var tray = CycleArcPresentation.TrayTooltip(service.Snapshot);
        Assert.Contains(CycleArcPresentation.StatusLabel(service.Snapshot), tray);
        Assert.Contains(CursorUsagePresentation.UpdatedText(service.Snapshot), tray);
        Assert.Contains(CursorUsagePresentation.QuotaDisplayLabel("cursor-auto") + " "
            + CursorUsagePresentation.ShownText(auto), tray);
    }

    [Fact]
    public async Task TrayShowsAMalformedSplitAsUnknownBesideItsValidPeer()
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd,
            """{"plan":{"autoPercentUsed":25,"apiPercentUsed":140,"totalPercentUsed":33}}""");
        var service = protocol.Service();
        await service.RefreshLiveAsync(default);

        Assert.Equal(CodexQuotaStatus.Available, service.Snapshot.Status);
        var tray = CycleArcPresentation.TrayTooltip(service.Snapshot);
        Assert.Contains(CursorUsagePresentation.QuotaDisplayLabel("cursor-auto") + " "
            + CursorUsagePresentation.ShownText(service.Snapshot.Windows[0]), tray);
        Assert.Contains(CursorUsagePresentation.QuotaDisplayLabel("cursor-api") + " ?", tray);
        Assert.DoesNotContain(CursorUsagePresentation.QuotaDisplayLabel("cursor-plan"), tray);
        Assert.True(tray.Length <= NotifyIconText.MaximumLength);
    }

    [Fact]
    public async Task AnotherIdentityNeverInheritsAmountsFromTheSameCycle()
    {
        using var data = new Data();
        using var protocol = new Protocol(data);
        protocol.Summary = Summary(CycleStart, CycleEnd, PaidUsage);
        await protocol.Collector().RefreshAsync(data.Binding, default);
        data.Clock.UtcNow = Now.AddMinutes(5);
        protocol.Subject = "other-account";
        var mismatch = await protocol.Collector().RefreshAsync(data.Binding, default);
        Assert.Equal("cursor-live-identity-mismatch", mismatch.Failure);
        Assert.Null(mismatch.Sample);

        data.Clock.UtcNow = Now.AddMinutes(10);
        protocol.Subject = "cursor-account";
        protocol.Summary = Summary(CycleStart, CycleEnd, MalformedAmounts);
        var recovered = await protocol.Collector().RefreshAsync(data.Binding, default);
        Assert.Null(recovered.Failure);
        Assert.Null(recovered.Sample!.PlanAmounts);
        Assert.Null(recovered.Sample.Windows.Single(window => window.LimitId == "cursor-on-demand").UsedAmount);
    }

    private static string Summary(string? start, string? end, string individual) => new JsonObject
    {
        ["billingCycleStart"] = start, ["billingCycleEnd"] = end, ["membershipType"] = "pro", ["limitType"] = "user",
        ["individualUsage"] = JsonNode.Parse(individual), ["teamUsage"] = new JsonObject()
    }.ToJsonString();

    /// <summary>The production client over synthetic responses; nothing leaves the process.</summary>
    private sealed class Protocol : HttpMessageHandler, ICursorAuthSource
    {
        private readonly Data _data;
        private readonly HttpClient _http;
        private readonly CursorUsageClient _client;

        public Protocol(Data data)
        {
            _data = data;
            _http = new(this, disposeHandler: false);
            _client = new(this, _http, data.Clock);
        }

        public string Subject { get; set; } = "cursor-account";
        public string Summary { get; set; } = "{}";
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public CursorUsageCollector Collector() => new(_data.Accounts, _data.Profile.Id, _client, _data.Clock);
        public CursorQuotaService Service() => new(_data.Accounts, _data.Profile, _client, Collector(), _data.Clock);

        public CursorAuthRead Read()
        {
            static string Encode(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return new(Encode("{\"alg\":\"none\"}") + "." + Encode(JsonSerializer.Serialize(new
                { sub = Subject, exp = Now.AddDays(90).ToUnixTimeSeconds() })) + ".sig");
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var (status, body) = request.RequestUri!.AbsolutePath switch
            {
                "/api/auth/me" => (HttpStatusCode.OK, JsonSerializer.Serialize(new { sub = Subject })),
                "/api/usage-summary" => (Status, Summary),
                _ => (HttpStatusCode.OK, "{\"includedLimitZero\":true}")
            };
            return Task.FromResult(new HttpResponseMessage(status)
                { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _client.Dispose(); _http.Dispose(); }
            base.Dispose(disposing);
        }
    }

    private sealed class Data : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "cyclearc-cursor-" + Guid.NewGuid().ToString("N"));
        public MutableClock Clock { get; } = new(Now);
        public CodexAccountStore Accounts { get; }
        public CodexAccountProfile Profile { get; }
        public CursorConnectionStore Connections { get; }
        public CursorConnectionBinding Binding { get; }
        public string Email { get; } = "cursor@example.invalid";
        public string Fingerprint { get; }
        public CursorUsageSample Sample { get; }
        public FakeClient Client { get; }
        public string CachePath => Path.Combine(Root, "accounts", Profile.Id, "cursor-usage.json");

        public Data()
        {
            Accounts = new(Root);
            var initial = Accounts.LoadOrMigrate(Path.Combine(Root, "codex-home"));
            Profile = Accounts.NewCursor("Cursor fixture");
            Accounts.Save(initial with { Version = 3, Profiles = initial.Profiles.Append(Profile).ToArray() });
            Fingerprint = CursorIdentity.Fingerprint(Email, "cursor-account")!;
            Binding = new(1, Profile.Id, Fingerprint, Now.AddDays(-1), Guid.NewGuid().ToString("N"));
            Connections = new(Accounts, Profile.Id);
            Connections.Save(Binding);
            Sample = new(Now,
            [
                new CodexQuotaWindow("cursor-auto", 25, null, Now.AddDays(29), CodexWindowKind.Other)
                {
                    UsedAmount = 25m, LimitAmount = 100m, RemainingAmount = 75m, Unit = "USD",
                    IsEnabled = true
                },
                new CodexQuotaWindow("cursor-api", null, null, Now.AddDays(29), CodexWindowKind.Other)
                {
                    UsedAmount = 0m, LimitAmount = null, RemainingAmount = null, Unit = "USD",
                    IsEnabled = true
                }
            ], Now, Now.AddDays(30), "pro", "individual");
            Client = new(this);
        }

        public CursorUsageCollector Collector() => new(Accounts, Profile.Id, Client, Clock);
        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, true); }
    }

    private sealed class FakeClient(Data data) : ICursorUsageClient
    {
        public CursorUsageResponse Next { get; set; }
            = new(data.Sample, null, null, data.Email, data.Fingerprint, Now);
        public int Calls { get; private set; }
        public List<bool> IncludeSand { get; } = [];
        public bool Block { get; set; }
        public Func<CursorConnectionBinding, CancellationToken, Task>? BeforeFetch { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<CursorConnectionResult> ReadIdentityAsync(CancellationToken token) =>
            Task.FromResult(new CursorConnectionResult(true, IdentityFingerprint: data.Fingerprint,
                Email: data.Email, Binding: data.Binding));

        public async Task<CursorUsageResponse> FetchAsync(CursorConnectionBinding binding, CancellationToken token,
            bool includeSand = true)
        {
            Calls++;
            IncludeSand.Add(includeSand);
            Started.TrySetResult();
            if (BeforeFetch is not null) await BeforeFetch(binding, token);
            if (Block)
                await Release.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();
            return Next;
        }
    }
}
