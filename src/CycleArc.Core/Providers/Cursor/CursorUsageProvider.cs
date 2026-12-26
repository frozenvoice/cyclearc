using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.Providers.Cursor;

/// <summary>Creates isolated Cursor account services backed by the current Windows login.</summary>
public sealed class CursorUsageProvider : IUsageProvider
{
    private readonly CodexAccountStore _accounts;
    private readonly IClock _clock;
    private readonly Func<CodexAccountProfile, ICursorUsageClient>? _clientFactory;
    private readonly Func<CodexAccountProfile, ICursorAuthSource>? _authFactory;
    private readonly Func<CodexAccountProfile, ICursorUsageSource>? _sourceFactory;
    private readonly Func<ICursorAuthSource, ICursorUsageClient> _ownedClientFactory;

    public CursorUsageProvider(CodexAccountStore accounts, IClock? clock = null,
        Func<CodexAccountProfile, ICursorUsageClient>? clientFactory = null,
        Func<CodexAccountProfile, ICursorAuthSource>? authFactory = null,
        Func<CodexAccountProfile, ICursorUsageSource>? sourceFactory = null)
        : this(accounts, clock, clientFactory, authFactory, sourceFactory, ownedClientFactory: null) { }

    internal CursorUsageProvider(CodexAccountStore accounts, IClock? clock,
        Func<CodexAccountProfile, ICursorUsageClient>? clientFactory,
        Func<CodexAccountProfile, ICursorAuthSource>? authFactory,
        Func<CodexAccountProfile, ICursorUsageSource>? sourceFactory,
        Func<ICursorAuthSource, ICursorUsageClient>? ownedClientFactory)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _clock = clock ?? SystemClock.Instance;
        _clientFactory = clientFactory;
        _authFactory = authFactory;
        _sourceFactory = sourceFactory;
        _ownedClientFactory = ownedClientFactory ?? (auth => new CursorUsageClient(auth, clock: _clock));
    }

    public UsageProviderId Id => UsageProviderId.Cursor;

    public IUsageAccountService Create(CodexAccountProfile profile)
    {
        if (profile.Provider != Id) throw new ArgumentException("Wrong usage provider.", nameof(profile));
        var auth = _authFactory?.Invoke(profile) ?? new CursorAuthStateDatabaseReader();
        // A factory-supplied client may be shared with other services or owned by the
        // caller, so only a client created here is released with its service.
        var owned = _clientFactory is null ? _ownedClientFactory(auth) : null;
        try
        {
            var client = owned ?? _clientFactory!(profile);
            var source = _sourceFactory?.Invoke(profile)
                ?? new CursorUsageCollector(_accounts, profile.Id, client, _clock);
            return new CursorQuotaService(_accounts, profile, client, source, _clock, owned as IDisposable, auth);
        }
        catch
        {
            (owned as IDisposable)?.Dispose();
            throw;
        }
    }
}

public sealed class CursorQuotaService : IUsageAccountService, ILiveUsageAccountService, ICursorAccountOperations, IDisposable
{
    private readonly object _lifetime = new();
    private readonly IDisposable? _ownedResources;
    private int _operations;
    private bool _released;
    private bool _disposed;
    private readonly CodexAccountStore _accounts;
    private readonly CodexAccountProfile _profile;
    private readonly ICursorUsageClient _client;
    private readonly ICursorUsageSource _source;
    private readonly IClock _clock;
    private readonly SemaphoreSlim _connectionGate = new(1, 1);
    private readonly SemaphoreSlim _liveGate = new(1, 1);
    private CursorConnectionBinding? _binding;
    private string? _email;
    private CodexQuotaSnapshot _snapshot;
    private CodexQuotaSnapshot? _lastPublished;
    private string? _lastPublishedEmail;

    public CursorQuotaService(CodexAccountStore accounts, CodexAccountProfile profile,
        ICursorUsageClient client, ICursorUsageSource source, IClock? clock = null,
        IDisposable? ownedResources = null, ICursorAuthSource? sessionProbe = null)
    {
        _sessionProbe = sessionProbe;
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        if (profile.Provider != UsageProviderId.Cursor)
            throw new ArgumentException("Wrong usage provider.", nameof(profile));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _clock = clock ?? SystemClock.Instance;
        _binding = ReadBinding();
        var binding = ActiveBinding();
        _snapshot = Project(_source.ReadCached(binding), binding);
        _ownedResources = ownedResources;
    }

    /// <summary>
    /// Releases resources this service owns once no live request or connection check is
    /// using them. Later client operations return a failure without touching the client.
    /// </summary>
    public void Dispose()
    {
        lock (_lifetime)
        {
            if (_released) return;
            _released = true;
            if (_operations > 0) return;
            _disposed = true;
        }
        _ownedResources?.Dispose();
    }

    private bool TryBeginClientOperation()
    {
        lock (_lifetime)
        {
            if (_released) return false;
            _operations++;
            return true;
        }
    }

    private void EndClientOperation()
    {
        lock (_lifetime)
        {
            if (--_operations > 0 || !_released || _disposed) return;
            _disposed = true;
        }
        _ownedResources?.Dispose();
    }

    // Snapshot is intentionally a cheap, event-free read. Account-manager projection can
    // access it while holding its own lock; binding and cache reconciliation happens only in
    // an explicit refresh or connection operation.
    public CodexQuotaSnapshot Snapshot => _snapshot;

    public string? Email => IsConnected ? _email : null;
    public string? IdentityFingerprint => BoundIdentityFingerprint;
    public string? BoundIdentityFingerprint => _binding?.IdentityFingerprint;
    public bool IsConnected => _binding is { Disconnected: false };
    public bool IsRefreshing { get; private set; }
    public bool ReceivesPassiveUpdates => false;

    private readonly ICursorAuthSource? _sessionProbe;
    private readonly object _sessionGate = new();
    private DateTime? _probedStamp;

    /// <summary>
    /// True once each time Cursor has stored a usable token after this account's session
    /// expired. Only a changed database stamp leads to reading the token, and only its expiry
    /// is checked; nothing is written or renewed.
    /// </summary>
    public bool TakeRenewedSession()
    {
        if (_sessionProbe is not ICursorAuthChangeStamp stamps || !IsConnected || IsRefreshing
            || Snapshot.TechnicalDetail != CursorSession.ExpiredFailure) return false;
        lock (_sessionGate)
        {
            var stamp = stamps.ChangeStamp();
            if (stamp is null || stamp == _probedStamp) return false;
            // A database that is mid-commit or locked yields no token: leave the stamp unseen so
            // the next pass reads it again instead of losing Cursor's renewal.
            if (_sessionProbe.Read().AccessToken is not { } token) return false;
            _probedStamp = stamp;
            return CursorSession.IsUsable(token, _clock.UtcNow);
        }
    }

    /// <summary>Makes the last renewal due again when its re-check could not run.</summary>
    public void RearmRenewedSession()
    {
        lock (_sessionGate) _probedStamp = null;
    }
    public bool ShouldRefresh(DateTimeOffset now, TimeSpan interval) => TimeUntilRefresh(now, interval) == TimeSpan.Zero;
    public TimeSpan? TimeUntilRefresh(DateTimeOffset now, TimeSpan interval) => IsConnected
        ? UsageProviders.RefreshDelay(Snapshot.LastAttemptedRefresh, now, interval) : null;
    public event Action<CodexQuotaSnapshot>? Changed;

    /// <summary>Reads the binding-scoped cache only. Explicit live refresh uses RefreshLiveAsync.</summary>
    public Task<CodexRefreshResult> RefreshAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var store = new CursorConnectionStore(_accounts, _profile.Id);
        CodexQuotaSnapshot snapshot;
        CursorUsageResponse response;
        lock (store.SyncRoot)
        {
            var binding = store.Read().Binding;
            if (binding != _binding) _email = null;
            _binding = binding;
            var activeBinding = ActiveBinding();
            response = _source.ReadCached(activeBinding);
            snapshot = Project(response, activeBinding);
            _snapshot = snapshot;
        }
        PublishIfChanged(snapshot);
        return Task.FromResult(new CodexRefreshResult(snapshot,
            UsedCache: response.Sample is not null, response.Failure));
    }

    public async Task<CodexRefreshResult> RefreshLiveAsync(CancellationToken token)
    {
        if (!TryBeginClientOperation())
        {
            var current = Snapshot;
            return new(current, current.HasUsablePercentages, "cursor-service-released");
        }
        try { return await RefreshLiveCoreAsync(token).ConfigureAwait(false); }
        finally { EndClientOperation(); }
    }

    private async Task<CodexRefreshResult> RefreshLiveCoreAsync(CancellationToken token)
    {
        if (!await _liveGate.WaitAsync(0, token).ConfigureAwait(false))
        {
            var current = Snapshot;
            return new(current, current.HasUsablePercentages, "cursor-live-busy");
        }

        IsRefreshing = true;
        try
        {
            var store = new CursorConnectionStore(_accounts, _profile.Id);
            CursorConnectionBinding? binding;
            CodexQuotaSnapshot? disconnectedSnapshot = null;
            lock (store.SyncRoot)
            {
                binding = store.Read().Binding;
                if (binding != _binding) _email = null;
                _binding = binding;
                if (binding is not { Disconnected: false })
                {
                    disconnectedSnapshot = Empty("cursor-disconnected") with { Status = CodexQuotaStatus.SignedOut };
                    _snapshot = disconnectedSnapshot;
                }
            }
            if (disconnectedSnapshot is not null)
            {
                PublishIfChanged(disconnectedSnapshot);
                return new(disconnectedSnapshot, false, "cursor-disconnected");
            }

            var response = await _source.RefreshAsync(binding!, token).ConfigureAwait(false);
            CodexQuotaSnapshot snapshot;
            bool usedCache;
            string? failure;
            lock (store.SyncRoot)
            {
                var current = store.Read().Binding;
                if (current != binding)
                {
                    _binding = current;
                    _email = null;
                    snapshot = current is { Disconnected: true }
                        ? Empty("cursor-disconnected") with { Status = CodexQuotaStatus.SignedOut }
                        : Empty("cursor-live-identity-mismatch") with { LastAttemptedRefresh = response.AttemptedAt };
                    _snapshot = snapshot;
                    usedCache = false;
                    failure = snapshot.TechnicalDetail;
                }
                else
                {
                    if (response.Email is not null) _email = response.Email;
                    snapshot = Project(response, binding);
                    _snapshot = snapshot;
                    usedCache = response.Sample is null;
                    failure = response.Failure;
                }
            }
            PublishIfChanged(snapshot);
            return new(snapshot, usedCache, failure);
        }
        finally
        {
            IsRefreshing = false;
            _liveGate.Release();
        }
    }

    public async Task<CursorConnectionResult> ConnectCurrentAsync(CancellationToken token)
    {
        if (!TryBeginClientOperation()) return new(false, "cursor-profile-unavailable");
        try { return await ConnectCurrentCoreAsync(token).ConfigureAwait(false); }
        finally { EndClientOperation(); }
    }

    private async Task<CursorConnectionResult> ConnectCurrentCoreAsync(CancellationToken token)
    {
        await _connectionGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var store = new CursorConnectionStore(_accounts, _profile.Id);
            var read = store.Read();
            if (read.Unavailable) return new(false, "cursor-connection-unavailable");
            var identity = await _client.ReadIdentityAsync(token).ConfigureAwait(false);
            if (!identity.Success || identity.IdentityFingerprint is null)
                return identity with { Failure = identity.Failure ?? "cursor-live-auth-required" };

            var previous = read.Binding;
            if (previous is { }
                && !string.Equals(previous.IdentityFingerprint, identity.IdentityFingerprint,
                    StringComparison.Ordinal))
            {
                // An established binding can never be replaced by a different current login
                // implicitly. Reauthentication/disconnect is an explicit user action.
                // Do not surface the newly observed account's email or fingerprint when it
                // does not match the profile's existing binding.
                return new(false, "cursor-live-identity-mismatch", Binding: previous);
            }

            var same = previous is { Disconnected: false }
                && string.Equals(previous.IdentityFingerprint, identity.IdentityFingerprint, StringComparison.Ordinal);
            var binding = same
                ? previous!
                : new CursorConnectionBinding(1, _profile.Id, identity.IdentityFingerprint,
                    _clock.UtcNow, Guid.NewGuid().ToString("N"));
            CodexQuotaSnapshot snapshot;
            lock (store.SyncRoot)
            {
                store.Save(binding);
                _binding = binding;
                _email = identity.Email;
                var cached = _source.ReadCached(binding);
                snapshot = Project(cached, binding);
                _snapshot = snapshot;
            }
            PublishIfChanged(snapshot);
            return new(true, null, identity.IdentityFingerprint, identity.Email, binding);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        { return new(false, "cursor-connection-unavailable"); }
        finally { _connectionGate.Release(); }
    }

    public async Task DisconnectAsync(CancellationToken token)
    {
        await _connectionGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var store = new CursorConnectionStore(_accounts, _profile.Id);
            CodexQuotaSnapshot? snapshot = null;
            lock (store.SyncRoot)
            {
                var binding = store.Read().Binding;
                if (binding is null or { Disconnected: true }) return;
                token.ThrowIfCancellationRequested();
                store.Save(binding with { Disconnected = true });
                _binding = binding with { Disconnected = true };
                _email = null;
                snapshot = Empty("cursor-disconnected") with { Status = CodexQuotaStatus.SignedOut };
                _snapshot = snapshot;
            }
            PublishIfChanged(snapshot);
        }
        finally { _connectionGate.Release(); }
    }

    private CursorConnectionBinding? ReadBinding() =>
        new CursorConnectionStore(_accounts, _profile.Id).Read().Binding;

    private CursorConnectionBinding? ActiveBinding() => _binding is { Disconnected: false } ? _binding : null;

    private CodexQuotaSnapshot Project(CursorUsageResponse response, CursorConnectionBinding? binding)
    {
        if (binding is null)
            return Empty(_binding?.Disconnected == true ? "cursor-disconnected" : "cursor-not-connected") with
            { Status = _binding?.Disconnected == true ? CodexQuotaStatus.SignedOut : CodexQuotaStatus.Unavailable };
        if (response.Failure == "cursor-live-identity-mismatch")
            return Empty(response.Failure) with { LastAttemptedRefresh = response.AttemptedAt };
        var sample = response.Sample;
        if (sample is null)
            return Empty(response.Failure ?? "cursor-connected-waiting") with
            { LastAttemptedRefresh = response.AttemptedAt };
        return new(response.Failure is null ? CodexQuotaStatus.Available : CodexQuotaStatus.Stale,
            sample.MembershipType, sample.ObservedAt, response.AttemptedAt ?? sample.ObservedAt, null, null,
            null, sample.Windows, response.Failure ?? response.SandFailure, null)
        { Provider = UsageProviderId.Cursor, IdentityFingerprint = binding.IdentityFingerprint,
            CursorBillingCycleEnd = sample.BillingCycleEnd,
            CursorPlanAmounts = sample.PlanAmounts, CursorPlanAmountsFailure = response.Failure ?? sample.PlanAmountsFailure };
    }

    private static CodexQuotaSnapshot Empty(string? detail) =>
        CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable, detail) with { Provider = UsageProviderId.Cursor };

    private void PublishIfChanged(CodexQuotaSnapshot snapshot)
    {
        if (snapshot == _lastPublished && Email == _lastPublishedEmail) return;
        _lastPublished = snapshot;
        _lastPublishedEmail = Email;
        Changed?.Invoke(snapshot);
    }
}
