using System.Net;
using System.Text;
using System.Text.Json;
using CycleArc.Codex;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Tests;

/// <summary>
/// Cursor's access token now lasts about a day and only the running Cursor app renews it.
/// CycleArc never renews it: an expired token is reported as a session waiting for Cursor,
/// keeps the last values without a warning, and is re-checked as soon as Cursor stores a
/// usable token again.
/// </summary>
public sealed class CursorSessionExpiryTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private const string Email = "cursor@example.invalid";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cyclearc-cursor-session-" + Guid.NewGuid().ToString("N"));

    public CursorSessionExpiryTests() => UiText.SetLanguage(UiLanguage.English);

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [Fact]
    public void ExpiryIsReadFromTheTokenWithTheRequestMargin()
    {
        Assert.True(CursorSession.TryReadExpiry(Jwt(Now.AddHours(1)), out var expiry));
        Assert.Equal(Now.AddHours(1), expiry);
        Assert.True(CursorSession.IsUsable(Jwt(Now.AddMinutes(2)), Now));
        Assert.True(CursorSession.IsExpired(Jwt(Now.AddSeconds(30)), Now));
        Assert.True(CursorSession.IsExpired(Jwt(Now.AddDays(-1)), Now));
        Assert.False(CursorSession.TryReadExpiry("not-a-token", out _));
        Assert.False(CursorSession.IsExpired("not-a-token", Now));
        Assert.False(CursorSession.IsUsable("not-a-token", Now));
    }

    [Fact]
    public async Task AnExpiredTokenNeverReachesTheNetworkInEitherPath()
    {
        var calls = 0;
        using var http = new HttpClient(new Handler((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        using var client = new CursorUsageClient(new Probe { Token = Jwt(Now.AddHours(-2)) }, http, new MutableClock(Now));

        var identity = await client.ReadIdentityAsync(default);
        var usage = await client.FetchAsync(new CursorConnectionBinding(1, "p", "f", Now, "g"), default);

        Assert.Equal(CursorSession.ExpiredFailure, identity.Failure);
        Assert.Equal(CursorSession.ExpiredFailure, usage.Failure);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void AnExpiredSessionKeepsTheLastValuesWithoutAWarning()
    {
        var snapshot = Stale(CursorSession.ExpiredFailure);

        var status = WidgetStatusPresentation.From(snapshot, Now);
        var retry = WidgetStatusPresentation.From(snapshot.AsRefreshing(), Now.AddMinutes(1));

        Assert.False(status.IsWarning);
        Assert.Equal(WidgetStatusSeverity.Pending, status.Severity);
        Assert.Equal("Open Cursor to update", status.Summary);
        Assert.Equal(snapshot.LastSuccessfulRefresh, status.ObservationTime);
        Assert.Contains("Cursor session expired", status.DetailText);
        Assert.False(retry.IsWarning);
        Assert.Equal(status.Summary, retry.Summary);

        // A rejected token remains a real sign-in warning.
        var rejected = WidgetStatusPresentation.From(Stale("cursor-live-auth-required"), Now);
        Assert.True(rejected.IsWarning);
        Assert.Equal("Sign in required", rejected.Summary);
    }

    [Fact]
    public async Task TheExpiredStateSurvivesARestartAndIsRecheckedOnceCursorRenewsIt()
    {
        var accounts = new CodexAccountStore(_root);
        var initial = accounts.LoadOrMigrate(Path.Combine(_root, "codex-home"));
        var profile = accounts.NewCursor("Cursor fixture");
        accounts.Save(initial with { Version = 3, Profiles = initial.Profiles.Append(profile).ToArray() });
        var fingerprint = CursorIdentity.Fingerprint(Email, "cursor-account")!;
        new CursorConnectionStore(accounts, profile.Id)
            .Save(new CursorConnectionBinding(1, profile.Id, fingerprint, Now.AddDays(-1), Guid.NewGuid().ToString("N")));
        var clock = new MutableClock(Now);
        var sample = new CursorUsageSample(Now,
            [new CodexQuotaWindow("cursor-auto", 25, null, Now.AddDays(29), CodexWindowKind.Other)],
            Now, Now.AddDays(30), "pro", "individual");
        var client = new ScriptedClient { Next = new(sample, null, null, Email, fingerprint, Now) };
        var probe = new Probe { Token = Jwt(Now.AddHours(1)), Stamp = new DateTime(2030, 1, 1, 9, 0, 0, DateTimeKind.Utc) };
        CursorQuotaService Service() => new(accounts, profile, client,
            new CursorUsageCollector(accounts, profile.Id, client, clock), clock, sessionProbe: probe);

        var service = Service();
        await service.RefreshLiveAsync(default);
        Assert.Equal(CodexQuotaStatus.Available, service.Snapshot.Status);
        Assert.False(service.TakeRenewedSession());

        clock.UtcNow = Now.AddDays(1);
        probe.Token = Jwt(Now.AddHours(1));
        client.Next = new(null, CursorSession.ExpiredFailure, AttemptedAt: clock.UtcNow);
        await service.RefreshLiveAsync(default);
        Assert.Equal(CursorSession.ExpiredFailure, service.Snapshot.TechnicalDetail);
        Assert.Equal(CodexQuotaStatus.Stale, service.Snapshot.Status);

        // The cache keeps the session state, so a restart shows the same last values.
        var restarted = Service();
        Assert.Equal(CursorSession.ExpiredFailure, restarted.Snapshot.TechnicalDetail);
        Assert.Equal(Now, restarted.Snapshot.LastSuccessfulRefresh);

        // Until Cursor writes its database again nothing is read; a changed stamp with the old
        // token is read once and does not trigger a request.
        var reads = probe.Reads;
        Assert.False(restarted.TakeRenewedSession());
        Assert.False(restarted.TakeRenewedSession());
        Assert.Equal(reads + 1, probe.Reads);
        probe.Stamp = probe.Stamp!.Value.AddMinutes(1);
        Assert.False(restarted.TakeRenewedSession());

        // Cursor opened and stored a fresh token: exactly one re-check is due.
        probe.Stamp = probe.Stamp!.Value.AddMinutes(1);
        probe.Token = Jwt(clock.UtcNow.AddHours(24));
        Assert.True(restarted.TakeRenewedSession());
        Assert.False(restarted.TakeRenewedSession());

        client.Next = new(sample with { ObservedAt = clock.UtcNow }, null, null, Email, fingerprint, clock.UtcNow);
        await restarted.RefreshLiveAsync(default);
        Assert.Equal(CodexQuotaStatus.Available, restarted.Snapshot.Status);
        probe.Stamp = probe.Stamp!.Value.AddMinutes(1);
        Assert.False(restarted.TakeRenewedSession());
    }

    [Fact]
    public async Task ALockedDatabaseOrBusyRefreshDoesNotLoseTheRenewal()
    {
        var accounts = new CodexAccountStore(_root);
        var initial = accounts.LoadOrMigrate(Path.Combine(_root, "codex-home"));
        var profile = accounts.NewCursor("Cursor fixture");
        accounts.Save(initial with { Version = 3, Profiles = initial.Profiles.Append(profile).ToArray() });
        var fingerprint = CursorIdentity.Fingerprint(Email, "cursor-account")!;
        new CursorConnectionStore(accounts, profile.Id)
            .Save(new CursorConnectionBinding(1, profile.Id, fingerprint, Now.AddDays(-1), Guid.NewGuid().ToString("N")));
        var clock = new MutableClock(Now);
        var client = new ScriptedClient { Next = new(null, CursorSession.ExpiredFailure, AttemptedAt: Now) };
        var probe = new Probe { Stamp = new DateTime(2030, 1, 1, 9, 0, 0, DateTimeKind.Utc) };
        var service = new CursorQuotaService(accounts, profile, client,
            new CursorUsageCollector(accounts, profile.Id, client, clock), clock, sessionProbe: probe);
        await service.RefreshLiveAsync(default);
        Assert.Equal(CursorSession.ExpiredFailure, service.Snapshot.TechnicalDetail);

        // Cursor is mid-commit: the database yields no token. The same stamp is read again.
        probe.Stamp = probe.Stamp!.Value.AddMinutes(1);
        probe.Token = null;
        Assert.False(service.TakeRenewedSession());
        probe.Token = Jwt(Now.AddHours(24));
        Assert.True(service.TakeRenewedSession());

        // The re-check could not run: the same renewal becomes due again.
        Assert.False(service.TakeRenewedSession());
        service.RearmRenewedSession();
        Assert.True(service.TakeRenewedSession());
    }

    private static CodexQuotaSnapshot Stale(string detail) =>
        new(CodexQuotaStatus.Stale, "pro", Now.AddMinutes(-12), Now, null, null, null,
            [new CodexQuotaWindow("cursor-auto", 25, null, Now.AddDays(10), CodexWindowKind.Other)], detail)
        { Provider = UsageProviderId.Cursor };

    private static string Jwt(DateTimeOffset expiry)
    {
        static string B64(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return B64("{\"alg\":\"none\"}") + "."
            + B64(JsonSerializer.Serialize(new { sub = "auth0|cursor-account", exp = expiry.ToUnixTimeSeconds() })) + ".sig";
    }

    private sealed class Probe : ICursorAuthSource, ICursorAuthChangeStamp
    {
        public string? Token { get; set; }
        public DateTime? Stamp { get; set; }
        public int Reads { get; private set; }
        public CursorAuthRead Read() { Reads++; return new(Token); }
        public DateTime? ChangeStamp() => Stamp;
    }

    private sealed class ScriptedClient : ICursorUsageClient
    {
        public CursorUsageResponse Next { get; set; } = null!;
        public Task<CursorConnectionResult> ReadIdentityAsync(CancellationToken token) =>
            Task.FromResult(new CursorConnectionResult(true));
        public Task<CursorUsageResponse> FetchAsync(CursorConnectionBinding binding, CancellationToken token,
            bool includeSand = true) => Task.FromResult(Next);
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => send(request, token); }
}
