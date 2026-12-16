using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

public sealed class ClaudeSessionExpiryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ExpiredSessionKeepsLastValuesWithoutWarningInWidgetAndPresentation()
    {
        UiText.SetLanguage(UiLanguage.English);
        var snapshot = new CodexQuotaSnapshot(
            CodexQuotaStatus.Stale,
            null,
            Now.AddHours(-2),
            Now,
            null,
            null,
            null,
            [
                new("five_hour", 34, 300, Now.AddHours(3), CodexWindowKind.FiveHour),
                new("seven_day", 18, 10080, Now.AddDays(5), CodexWindowKind.Weekly)
            ],
            ClaudeDesktopSession.ExpiredFailure)
        {
            Provider = UsageProviderId.Claude,
            LastSuccessfulObservationWasServer = true
        };

        Assert.True(ClaudeUsagePresentation.IsSessionExpired(snapshot));
        Assert.False(ClaudeUsagePresentation.IsStale(snapshot));
        Assert.Equal("Open Claude Desktop to update", ClaudeUsagePresentation.FailureLabel(snapshot.TechnicalDetail));
        Assert.Equal("Open Claude Desktop to update", ClaudeUsagePresentation.SourceShortText(snapshot));

        var status = WidgetStatusPresentation.From(snapshot, Now);
        Assert.Equal(WidgetStatusSeverity.Pending, status.Severity);
        Assert.False(status.IsWarning);
        Assert.Equal("Open Claude Desktop to update", status.Summary);

        var profile = new CodexAccountProfile(Guid.NewGuid().ToString("N"), "", "Claude", false) { Provider = UsageProviderId.Claude };
        var view = new CodexAccountView(profile, snapshot) { IsConnected = true };
        var model = WidgetAccountModel.From(view, selected: false, UsagePeriodPreference.Auto, Now);
        Assert.False(model.IsStale);
        Assert.False(model.StatusPresentation?.IsWarning ?? false);
    }

    [Fact]
    public async Task RenewedSessionReChecksAutomaticallyOnceConfigStampChanges()
    {
        var root = Path.Combine(Path.GetTempPath(), "cyclearc-claude-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var accounts = new CodexAccountStore(root);
            var profile = accounts.NewClaude("Claude");
            accounts.Save(new CodexAccountConfiguration(2, profile.Id, [profile]));
            var binding = new ClaudeConnectionBinding(2, profile.Id, Path.Combine(root, "claude-cfg"),
                Path.Combine(root, "claude.exe"), false,
                ClaudeIdentity.StableFingerprint("claude@example.invalid", "org-1"),
                Now.AddHours(-1), false, false, Guid.NewGuid().ToString("N"));
            new ClaudeConnectionStore(accounts, profile.Id).Save(binding);
            var clock = new MutableClock(Now);
            var probe = new FakeSessionProbe { Stamp = "stamp-1", Next = new([], ClaudeDesktopSession.ExpiredFailure) };
            var live = new FakeLiveSource();
            var provider = new ClaudeUsageProvider(accounts, clock,
                liveFactory: _ => live,
                sessionProbeFactory: _ => probe);
            using var manager = new CodexAccountManager(accounts, root, [provider]);

            live.Next = new(new(Now, new(25, Now.AddHours(4)), new(12, Now.AddDays(6))), null, Now);
            await manager.RefreshManuallyAsync(default);
            Assert.Equal(1, live.RefreshCalls);

            // Desktop closed -> token expires -> non-warning waiting state.
            clock.UtcNow = Now.AddHours(2);
            live.Next = new(live.Next.Sample, ClaudeDesktopSession.ExpiredFailure, clock.UtcNow);
            await manager.RefreshManuallyAsync(default);
            Assert.Equal(2, live.RefreshCalls);
            Assert.Equal(ClaudeDesktopSession.ExpiredFailure, manager.Accounts.Single().Snapshot.TechnicalDetail);

            // Stamp unchanged -> probe reads no credential and sends no live request.
            await manager.RefreshRenewedClaudeSessionsAsync(default);
            await manager.RefreshRenewedClaudeSessionsAsync(default);
            Assert.Equal(1, probe.ReadCalls);
            Assert.Equal(2, live.RefreshCalls);

            // Mid-write / locked read leaves stamp unseen so next tick retries.
            probe.Stamp = "stamp-2";
            probe.Next = new([], "claude-live-unavailable");
            await manager.RefreshRenewedClaudeSessionsAsync(default);
            Assert.Equal(2, probe.ReadCalls);
            Assert.Equal(2, live.RefreshCalls);

            // Claude Desktop writes a usable token -> automatic re-check runs once.
            probe.Next = new([new ClaudeDesktopCredential("fresh-token", clock.UtcNow.AddHours(4))]);
            live.Next = new(new(clock.UtcNow, new(29, clock.UtcNow.AddHours(3)), new(13, clock.UtcNow.AddDays(6))), null, clock.UtcNow);
            await manager.RefreshRenewedClaudeSessionsAsync(default);
            Assert.Equal(3, probe.ReadCalls);
            Assert.Equal(3, live.RefreshCalls);
            Assert.Equal(CodexQuotaStatus.Available, manager.Accounts.Single().Snapshot.Status);
            Assert.Equal("claude-live", manager.Accounts.Single().Snapshot.TechnicalDetail);

            // Subsequent ticks do nothing once healthy.
            probe.Stamp = "stamp-3";
            await manager.RefreshRenewedClaudeSessionsAsync(default);
            Assert.Equal(3, probe.ReadCalls);
            Assert.Equal(3, live.RefreshCalls);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private sealed class MutableClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class FakeSessionProbe : IClaudeDesktopCredentialSource, IClaudeDesktopSessionStampSource
    {
        public string? Stamp { get; set; }
        public ClaudeDesktopCredentialRead Next { get; set; } = new([], ClaudeDesktopSession.ExpiredFailure);
        public int ReadCalls { get; private set; }
        public string? ChangeStamp() => Stamp;
        public ClaudeDesktopCredentialRead Read(DateTimeOffset now)
        {
            ReadCalls++;
            return Next;
        }
    }

    private sealed class FakeLiveSource : IClaudeLiveUsageSource
    {
        public ClaudeLiveUsageUpdate Next { get; set; } = new(null);
        public int RefreshCalls { get; private set; }
        public ClaudeLiveUsageUpdate ReadCached(ClaudeConnectionBinding? binding) => Next;
        public Task<ClaudeLiveUsageUpdate> RefreshAsync(ClaudeConnectionBinding? binding, CancellationToken token)
        {
            RefreshCalls++;
            return Task.FromResult(Next);
        }
    }
}
