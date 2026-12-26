using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc.Codex;

public sealed record CodexDiscoveryResult(int Added, int Failed, int SignedOut);

/// <summary>Owns an extensible collection of isolated services and one shared refresh.</summary>
public sealed class CodexAccountManager : IDisposable
{
    private readonly object _gate = new();
    private readonly CodexAccountStore _store;
    private readonly Func<CodexAccountProfile, IUsageAccountService> _createService;
    private readonly Dictionary<string, IUsageAccountService> _services = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Action<CodexQuotaSnapshot>> _serviceHandlers = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _processSlots = new(2, 2);
    private readonly SemaphoreSlim _loginGate = new(1, 1);
    private readonly SemaphoreSlim _discoveryGate = new(1, 1);
    private readonly SemaphoreSlim _passiveGate = new(1, 1);
    private CodexAccountConfiguration _configuration;
    private string? _loginProfile;
    private readonly HashSet<string> _identityConflicts = new(StringComparer.Ordinal);
    private readonly HashSet<string> _identityConflictMarkersPending = new(StringComparer.Ordinal);
    private readonly HashSet<string> _identityConflictMarkerWrites = new(StringComparer.Ordinal);
    private readonly HashSet<string> _refreshingProfiles = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pendingPathChecks = new(StringComparer.Ordinal);
    private readonly HashSet<string> _draftProfiles = new(StringComparer.Ordinal);

    public CodexAccountManager(CodexAccountStore store, string defaultHome,
        Func<CodexAccountProfile, CodexQuotaService> createService, Func<string?> configuredPath)
        : this(store, defaultHome, [new CodexUsageProvider(createService, configuredPath)]) { }

    public CodexAccountManager(CodexAccountStore store, string defaultHome, IEnumerable<IUsageProvider> providers)
    {
        _store = store;
        _configuration = store.LoadOrMigrate(defaultHome);
        var registered = providers.ToDictionary(provider => provider.Id);
        _createService = profile => registered.TryGetValue(profile.Provider, out var provider)
            ? provider.Create(profile) : throw new InvalidDataException("Account provider is unavailable.");
        try
        {
            foreach (var profile in _configuration.Profiles)
            {
                AddService(profile);
                if (profile.Provider == UsageProviderId.Codex && !profile.IsManaged && store.HasIdentityConflict(profile))
                    _identityConflicts.Add(profile.Id);
            }
        }
        catch
        {
            foreach (var service in _services.Values) ReleaseService(service);
            throw;
        }
        RefreshIdentityConflicts(); // Preserve legacy duplicate conflicts before asynchronous identity migration.
        Refresh = new CodexRefreshCoordinator(token => RefreshAllAsync(token));
        Refresh.StateChanged += () => Changed?.Invoke();
    }

    public event Action? Changed;
    public CodexRefreshCoordinator Refresh { get; }
    public string SelectedId { get { lock (_gate) return _configuration.SelectedId; } }
    public bool IsSigningIn { get { lock (_gate) return _loginProfile is not null; } }
    public IReadOnlyList<CodexAccountView> Accounts
    {
        get
        {
            lock (_gate)
            {
                var identities = _configuration.Profiles
                    .Where(profile => profile.Provider == UsageProviderId.Codex)
                    .Select(profile => (profile, service: _services[profile.Id]))
                    .Select(item => (item.profile, fingerprint: IdentityOf(item.service)))
                    .Where(item => item.fingerprint is not null)
                    .ToArray();
                var repeated = identities.Where(item => _services[item.profile.Id].Snapshot.Status
                        is not (CodexQuotaStatus.SignedOut or CodexQuotaStatus.CodexNotFound))
                    .GroupBy(item => item.fingerprint!, StringComparer.Ordinal)
                    .Where(group => group.Count() > 1)
                    .Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
                return _configuration.Profiles.Select(profile =>
                {
                    var service = _services[profile.Id];
                    var fingerprint = IdentityOf(service);
                    var identityConflict = _identityConflicts.Contains(profile.Id);
                    var snapshot = identityConflict
                        ? CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable, "codex-identity-conflict")
                        : service.Snapshot;
                    var email = identityConflict ? null : service.Email;
                    var hasMatchingIdentity = profile.Provider == UsageProviderId.Codex
                        && fingerprint is not null && repeated.Contains(fingerprint) && !identityConflict;
                    var connected = !identityConflict && service.IsConnected;
                    return new CodexAccountView(profile, snapshot, email, _loginProfile == profile.Id, hasMatchingIdentity)
                    {
                        IsConnected = connected,
                        IsRefreshing = _refreshingProfiles.Contains(profile.Id)
                    };
                }).ToArray();
            }
        }
    }
    public CodexAccountView? Selected => Accounts.FirstOrDefault(a => a.Profile.Id == SelectedId);
    public CodexQuotaSnapshot Snapshot => Selected?.Snapshot ?? CodexQuotaSnapshot.Empty(CodexQuotaStatus.SignedOut);

    public void Select(string id)
    {
        lock (_gate)
        {
            if (!_services.ContainsKey(id) || id == _configuration.SelectedId) return;
            Save(_configuration with { SelectedId = id });
        }
        Changed?.Invoke();
    }

    public void Rename(string id, string label)
    {
        lock (_gate) Save(_configuration with { Profiles = _configuration.Profiles.Select(p =>
            p.Id == id ? p with { Label = CodexAccountStore.CleanLabel(label) } : p).ToArray() });
        Changed?.Invoke();
    }

    public CodexAccountProfile AddClaude(string label)
    {
        CodexAccountProfile profile;
        lock (_gate)
        {
            profile = _store.NewClaude(label);
            var service = _createService(profile);
            try
            {
                // Version 2 makes older Codex-only builds refuse this registry, rather than
                // treating a Claude profile as a Codex login on downgrade.
                Save(_configuration with { Version = Math.Max(2, _configuration.Version), Profiles = _configuration.Profiles.Append(profile).ToArray(),
                    SelectedId = _configuration.Profiles.Count == 0 ? profile.Id : _configuration.SelectedId });
                AddService(profile, service);
            }
            catch { ReleaseService(service); throw; }
        }
        Changed?.Invoke();
        return profile;
    }

    public CodexAccountProfile AddCursor(string label) => AddCursor(label, asDraft: false);

    private CodexAccountProfile AddCursor(string label, bool asDraft)
    {
        CodexAccountProfile profile;
        lock (_gate)
        {
            profile = _store.NewCursor(label);
            var service = _createService(profile);
            try
            {
                Save(_configuration with { Version = 3, Profiles = _configuration.Profiles.Append(profile).ToArray(),
                    SelectedId = _configuration.Profiles.Count == 0 ? profile.Id : _configuration.SelectedId });
                AddService(profile, service);
                if (asDraft) _draftProfiles.Add(profile.Id);
            }
            catch { ReleaseService(service); throw; }
        }
        Changed?.Invoke();
        return profile;
    }

    public async Task<CursorConnectionResult> ConnectCursorAsync(string? id, string label, CancellationToken token)
    {
        await _loginGate.WaitAsync(token).ConfigureAwait(false);
        CodexAccountProfile? draft = null;
        string? duplicateDraftId = null;
        try
        {
            if (id is null) { draft = AddCursor(label, asDraft: true); id = draft.Id; }
            ICursorAccountOperations? operations;
            lock (_gate)
            {
                operations = _services.GetValueOrDefault(id) as ICursorAccountOperations;
                if (operations is null) return new(false, "cursor-profile-unavailable");
                _loginProfile = id;
            }
            Changed?.Invoke();
            var result = await operations.ConnectCurrentAsync(token).ConfigureAwait(false);
            if (!result.Success) return result;

            // Repeated connection of the same verified Cursor identity reuses its
            // existing profile, nickname and position.
            string? existingId = null;
            ICursorAccountOperations? existing = null;
            if (draft is not null && result.IdentityFingerprint is not null)
            {
                lock (_gate)
                {
                    foreach (var profile in _configuration.Profiles.Where(p => p.Provider == UsageProviderId.Cursor && p.Id != id))
                    {
                        if (_services[profile.Id] is ICursorAccountOperations candidate
                            && candidate.BoundIdentityFingerprint == result.IdentityFingerprint)
                        { existingId = profile.Id; existing = candidate; break; }
                    }
                    if (existingId is not null) _loginProfile = existingId;
                }
            }
            if (existing is not null)
            {
                duplicateDraftId = draft!.Id;
                result = await existing.ConnectCurrentAsync(token).ConfigureAwait(false);
                if (result.Success) Select(existingId!);
            }
            else Select(id);
            if (result.Success)
            {
                IUsageAccountService? connected;
                lock (_gate)
                {
                    var connectedId = existingId ?? id;
                    connected = _services.GetValueOrDefault(connectedId);
                }
                if (connected is not null)
                {
                    var refresh = await RefreshActiveAsync(connected, token).ConfigureAwait(false);
                    result = result with
                    {
                        UsageFailure = refresh.FailureCategory
                            ?? (refresh.Snapshot.TechnicalDetail == "cursor-sand-unavailable"
                                ? "cursor-sand-unavailable" : null)
                    };
                }
            }
            return result;
        }
        finally
        {
            lock (_gate) _loginProfile = null;
            try
            {
                if (duplicateDraftId is not null) Remove(duplicateDraftId);
                else if (draft is not null
                    && new CursorConnectionStore(_store, draft.Id).Read() is { Binding: null, Unavailable: false })
                    Remove(draft.Id);
            }
            finally
            {
                if (draft is not null)
                    lock (_gate) _draftProfiles.Remove(draft.Id);
                _loginGate.Release();
                Changed?.Invoke();
            }
        }
    }

    public async Task DisconnectCursorAsync(string id, CancellationToken token)
    {
        ICursorAccountOperations? operations;
        lock (_gate) operations = _services.GetValueOrDefault(id) as ICursorAccountOperations;
        if (operations is null) return;
        await operations.DisconnectAsync(token).ConfigureAwait(false);
        Changed?.Invoke();
    }

    // The modal flow finishes authentication before returning. Only its own new,
    // never-connected draft may be discarded; existing profiles and data stay intact.
    public void ConfigureNewClaude(string label, Action<CodexAccountProfile> configure)
    {
        var profile = AddClaude(label);
        try { configure(profile); }
        finally
        {
            var connection = new ClaudeConnectionStore(_store, profile.Id).Read();
            var usage = new ClaudeStatusLineStore(_store.ClaudeStatusLinePath(profile.Id), profile.Id).Read();
            if (connection is { Binding: null, Unavailable: false } && usage is { State: null, Unavailable: false })
                Remove(profile.Id, discardClaudeDraft: true);
        }
    }

    public bool Move(string id, int direction)
    {
        if (direction is not (-1 or 1)) return false;
        lock (_gate)
        {
            var profiles = _configuration.Profiles.ToArray();
            var index = Array.FindIndex(profiles, profile => profile.Id == id);
            var destination = index + direction;
            if (index < 0 || destination < 0 || destination >= profiles.Length) return false;
            (profiles[index], profiles[destination]) = (profiles[destination], profiles[index]);
            // Ordering is presentation only; selected identity, services, homes and caches stay bound to their IDs.
            Save(_configuration with { Profiles = profiles });
        }
        Changed?.Invoke();
        return true;
    }

    // Forget only local references. Never delete/log out shared Codex credentials or histories.
    public bool Remove(string id) => Remove(id, discardClaudeDraft: false);

    private bool Remove(string id, bool discardClaudeDraft)
    {
        IUsageAccountService removed;
        lock (_gate)
        {
            if (id == _loginProfile || !_services.TryGetValue(id, out var service)) return false;
            var profile = _configuration.Profiles.First(p => p.Id == id);
            // A passive read of an empty Claude inbox can finish after forgetting the
            // draft. It performs no login, settings write or quota collection.
            if (_refreshingProfiles.Contains(id)
                || (service.IsRefreshing && !(discardClaudeDraft && profile.Provider == UsageProviderId.Claude))) return false;
            var profiles = _configuration.Profiles.Where(p => p.Id != id).ToArray();
            Save(_configuration with { Profiles = profiles,
                SelectedId = _configuration.SelectedId == id ? profiles.FirstOrDefault()?.Id ?? "" : _configuration.SelectedId,
                IgnoredHomes = profile.Provider == UsageProviderId.Codex
                    ? _configuration.IgnoredHomes.Append(profile.HomePath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                    : _configuration.IgnoredHomes });
            if (_serviceHandlers.Remove(id, out var handler)) service.Changed -= handler;
            _identityConflicts.Remove(id);
            _identityConflictMarkersPending.Remove(id);
            _pendingPathChecks.Remove(id);
            _services.Remove(id);
            removed = service;
        }
        ReleaseService(removed);
        Changed?.Invoke();
        return true;
    }

    public bool ShouldRefresh(DateTimeOffset now, TimeSpan interval)
    {
        lock (_gate) return _services.Any(pair => pair.Key != _loginProfile && !_draftProfiles.Contains(pair.Key)
            && (_pendingPathChecks.Contains(pair.Key) || pair.Value.ShouldRefresh(now, interval)));
    }

    // The current tick handles accounts already due, including ones in server backoff.
    // Arm the next tick for the earliest *future* deadline, even during a Codex-only check.
    public TimeSpan NextRefreshDelay(DateTimeOffset now, TimeSpan interval)
    {
        var next = interval;
        lock (_gate)
        {
            foreach (var (id, service) in _services)
            {
                if (id == _loginProfile || _draftProfiles.Contains(id)) continue;
                if (service.TimeUntilRefresh(now, interval) is { } delay && delay > TimeSpan.Zero && delay < next)
                    next = delay;
            }
        }
        // DispatcherTimer truncates to milliseconds. Do not spin just before a deadline.
        return next < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : next;
    }

    // Passive sources need no remote probe. Poll their projected inbox independently of
    // the Codex interval, without starting Codex or touching shared manual-refresh state.
    public async Task RefreshPassiveAsync(CancellationToken token)
    {
        if (!await _passiveGate.WaitAsync(0, token).ConfigureAwait(false)) return;
        try
        {
            IUsageAccountService[] services;
            lock (_gate) services = _services.Values.Where(service => service.ReceivesPassiveUpdates).ToArray();
            foreach (var service in services)
                await service.RefreshAsync(token).ConfigureAwait(false);
        }
        finally { _passiveGate.Release(); }
    }

    /// <summary>
    /// Re-checks a Cursor account as soon as the Cursor app has renewed the session that expired
    /// while it was closed, instead of waiting for the next interval or a manual refresh.
    /// </summary>
    public async Task RefreshRenewedCursorSessionsAsync(CancellationToken token)
    {
        if (!await _cursorSessionGate.WaitAsync(0, token).ConfigureAwait(false)) return;
        try
        {
            CursorQuotaService[] services;
            lock (_gate)
                services = _services.Where(pair => pair.Key != _loginProfile && !_draftProfiles.Contains(pair.Key))
                    .Select(pair => pair.Value).OfType<CursorQuotaService>().ToArray();
            foreach (var service in services)
            {
                if (!service.TakeRenewedSession()) continue;
                var result = await service.RefreshLiveAsync(token).ConfigureAwait(false);
                if (result.FailureCategory is "cursor-live-busy" or "cursor-service-released") service.RearmRenewedSession();
            }
        }
        finally { _cursorSessionGate.Release(); }
    }
    private readonly SemaphoreSlim _cursorSessionGate = new(1, 1);

    /// <summary>
    /// Re-checks a Claude account as soon as Claude Desktop has renewed the session that expired
    /// while it was closed, instead of waiting for the next interval or a manual refresh.
    /// </summary>
    public async Task RefreshRenewedClaudeSessionsAsync(CancellationToken token)
    {
        if (!await _claudeSessionGate.WaitAsync(0, token).ConfigureAwait(false)) return;
        try
        {
            ClaudeQuotaService[] services;
            lock (_gate)
                services = _services.Where(pair => pair.Key != _loginProfile && !_draftProfiles.Contains(pair.Key))
                    .Select(pair => pair.Value).OfType<ClaudeQuotaService>().ToArray();
            foreach (var service in services)
            {
                if (!service.TakeRenewedSession()) continue;
                try
                {
                    await service.RefreshLiveAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    service.RearmRenewedSession();
                    throw;
                }
            }
        }
        finally { _claudeSessionGate.Release(); }
    }
    private readonly SemaphoreSlim _claudeSessionGate = new(1, 1);

    public Task<CodexRefreshResult> RefreshAutomaticallyAsync(TimeSpan interval, CancellationToken token,
        Func<bool>? paused = null) =>
        Refresh.RefreshAsync(token, ct => RefreshAllAsync(ct, interval, paused: paused));

    public Task RefreshDueAfterIdleAsync(TimeSpan interval, CancellationToken token, Func<bool>? paused = null) =>
        RefreshScheduledAsync(interval, token, paused);

    private async Task RefreshScheduledAsync(TimeSpan? interval, CancellationToken token, Func<bool>? paused)
    {
        // A batch that was in flight when Windows locked may have skipped queued profiles.
        // Its owner handles its result. Re-evaluate deadlines even if that batch failed.
        await Refresh.WaitForIdleAsync().WaitAsync(token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        token.ThrowIfCancellationRequested();
        if (paused?.Invoke() == true) return;
        if (interval is { } age)
        {
            if (ShouldRefresh(DateTimeOffset.Now, age))
                await RefreshAutomaticallyAsync(age, token, paused).ConfigureAwait(false);
        }
        else
            await Refresh.RefreshAsync(token, ct => RefreshAllAsync(ct, pendingPathsOnly: true, paused: paused)).ConfigureAwait(false);
    }

    public Task<CodexRefreshResult> RefreshManuallyAsync(CancellationToken token, Func<bool>? paused = null) =>
        paused is null ? Refresh.RefreshAsync(token) : Refresh.RefreshAsync(token, ct => RefreshAllAsync(ct, paused: paused));

    // A changed executable invalidates only the Codex lookup. An accompanying interval change
    // checks other providers only if due under the new schedule, respecting their cooldowns.
    public Task RefreshAfterPathChangeAsync(TimeSpan? changedInterval, CancellationToken token, Func<bool>? paused = null)
    {
        token.ThrowIfCancellationRequested();
        // Keep the invalidation across a lock, even if an old-path check is still running.
        lock (_gate)
            foreach (var profile in _configuration.Profiles)
                if (profile.Provider == UsageProviderId.Codex) _pendingPathChecks.Add(profile.Id);
        return RefreshScheduledAsync(changedInterval, token, paused);
    }

    private async Task<CodexRefreshResult> RefreshAllAsync(CancellationToken token, TimeSpan? interval = null,
        bool pendingPathsOnly = false, Func<bool>? paused = null)
    {
        CodexAccountProfile[] profiles;
        lock (_gate) profiles = _configuration.Profiles.ToArray();
        await Task.WhenAll(profiles.Select(async profile =>
        {
            bool Eligible(IUsageAccountService service) => _pendingPathChecks.Contains(profile.Id)
                || !pendingPathsOnly && (interval is null || service.ShouldRefresh(DateTimeOffset.Now, interval.Value));
            var tracked = false;
            var acquired = false;
            try
            {
                IUsageAccountService? service;
                token.ThrowIfCancellationRequested();
                lock (_gate)
                {
                    if (profile.Id == _loginProfile || _draftProfiles.Contains(profile.Id)
                        || !_services.TryGetValue(profile.Id, out service)) return;
                    if (!Eligible(service)) return;
                    tracked = _refreshingProfiles.Add(profile.Id);
                }
                Changed?.Invoke();
                // Queue participation is visible immediately for every eligible account.
                // The limit still bounds actual provider requests to two at a time.
                await _processSlots.WaitAsync(token).ConfigureAwait(false);
                acquired = true;
                lock (_gate)
                {
                    if (profile.Id == _loginProfile || _draftProfiles.Contains(profile.Id)
                        || !_services.TryGetValue(profile.Id, out var current)
                        || !ReferenceEquals(current, service)) return;
                    if (!Eligible(service)) return;
                }
                // Windows may have been locked while this account waited for a slot.
                if (paused?.Invoke() == true) return;
                lock (_gate) _pendingPathChecks.Remove(profile.Id);
                await RefreshActiveAsync(service, token).ConfigureAwait(false);
            }
            finally
            {
                if (tracked)
                    lock (_gate) _refreshingProfiles.Remove(profile.Id);
                if (acquired) _processSlots.Release();
                if (tracked) Changed?.Invoke();
            }
        })).ConfigureAwait(false);
        return new(Snapshot, Snapshot.Status != CodexQuotaStatus.Available, null);
    }

    private static Task<CodexRefreshResult> RefreshActiveAsync(IUsageAccountService service, CancellationToken token) =>
        service is ILiveUsageAccountService live
            ? live.RefreshLiveAsync(token)
            : service.RefreshAsync(token);

    public async Task<CodexDiscoveryResult> DiscoverAsync(IEnumerable<string> homes, bool automatic, CancellationToken token)
    {
        await _discoveryGate.WaitAsync(token).ConfigureAwait(false);
        var added = 0;
        var failed = 0;
        var signedOut = 0;
        try
        {
            foreach (var home in CodexHomeDiscovery.Candidates(homes, Directory.Exists))
            {
                token.ThrowIfCancellationRequested();
                lock (_gate)
                    if (_configuration.Profiles.Any(p => p.Provider == UsageProviderId.Codex && string.Equals(p.HomePath, home, StringComparison.OrdinalIgnoreCase))
                        || (automatic && _configuration.IgnoredHomes.Contains(home, StringComparer.OrdinalIgnoreCase))) continue;
                var profile = new CodexAccountProfile(Guid.NewGuid().ToString("N"), home, "");
                var service = _createService(profile);
                if (service is not ICodexAccountOperations operations) { failed++; continue; }
                await _processSlots.WaitAsync(token).ConfigureAwait(false);
                CodexAccountIdentity identity;
                try { identity = await operations.ProbeAccountAsync(token).ConfigureAwait(false); }
                finally { _processSlots.Release(); }
                if (identity.Status != CodexQuotaStatus.Available)
                {
                    if (identity.Status == CodexQuotaStatus.SignedOut) signedOut++; else failed++;
                    continue;
                }
                lock (_gate)
                {
                    if (_configuration.Profiles.Any(p => p.Provider == UsageProviderId.Codex && string.Equals(p.HomePath, home, StringComparison.OrdinalIgnoreCase))) continue;
                    Save(_configuration with { Profiles = _configuration.Profiles.Append(profile).ToArray(),
                        SelectedId = _configuration.Profiles.Count == 0 ? profile.Id : _configuration.SelectedId,
                        IgnoredHomes = _configuration.IgnoredHomes.Where(p => !string.Equals(p, home, StringComparison.OrdinalIgnoreCase)).ToArray() });
                    AddService(profile, service);
                    added++;
                }
                RefreshIdentityConflicts();
                Changed?.Invoke();
            }
            return new(added, failed, signedOut);
        }
        finally { _discoveryGate.Release(); }
    }

    public async Task<CodexLoginResult> LoginAsync(string? profileId, string label,
        Func<Uri, CancellationToken, Task> openBrowser, CancellationToken token)
    {
        if (!await _loginGate.WaitAsync(0, token).ConfigureAwait(false)) return new(CodexQuotaStatus.Unavailable);
        try
        {
            if (profileId is not null && IsImportedCodex(profileId))
                return await RecoverImportedAsync(profileId, openBrowser, token).ConfigureAwait(false);

            IUsageAccountService service;
            ICodexAccountOperations operations;
            token.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (profileId is null)
                {
                    var profile = _store.NewManaged(label);
                    // Persist the reference before Codex logs in, so interrupted login is recoverable.
                    Save(_configuration with { Profiles = _configuration.Profiles.Append(profile).ToArray(),
                        SelectedId = _configuration.Profiles.Count == 0 ? profile.Id : _configuration.SelectedId });
                    service = AddService(profile);
                    profileId = profile.Id;
                }
                else if (!_services.TryGetValue(profileId, out service!)) return new(CodexQuotaStatus.Unavailable);
                if (service is not ICodexAccountOperations codexOperations) return new(CodexQuotaStatus.Unavailable);
                operations = codexOperations;
                _loginProfile = profileId;
            }
            Changed?.Invoke();
            var result = await operations.LoginAsync(openBrowser, token).ConfigureAwait(false);
            if (result.Status == CodexQuotaStatus.Available)
            {
                await _processSlots.WaitAsync(token).ConfigureAwait(false);
                try { await service.RefreshAsync(token).ConfigureAwait(false); }
                finally { _processSlots.Release(); }
                lock (_gate)
                {
                    if (service.Snapshot.Status == CodexQuotaStatus.Available
                        && (!_services.TryGetValue(_configuration.SelectedId, out var selected)
                            || !CodexRingPresentation.From(selected.Snapshot).IsAvailable))
                        Save(_configuration with { SelectedId = profileId });
                }
            }
            return result;
        }
        finally
        {
            lock (_gate) _loginProfile = null;
            _loginGate.Release();
            Changed?.Invoke();
        }
    }

    private async Task<CodexLoginResult> RecoverImportedAsync(string profileId,
        Func<Uri, CancellationToken, Task> openBrowser, CancellationToken token)
    {
        CodexAccountProfile original;
        IUsageAccountService originalService;
        lock (_gate)
        {
            if (_loginProfile is not null || !_services.TryGetValue(profileId, out originalService!)
                || originalService.IsRefreshing || _refreshingProfiles.Contains(profileId))
                return new(CodexQuotaStatus.Unavailable, Detail: "codex-reconnect-busy");
            original = _configuration.Profiles.FirstOrDefault(profile => profile.Id == profileId
                && profile.Provider == UsageProviderId.Codex && !profile.IsManaged)
                ?? throw new InvalidOperationException("Imported Codex profile is unavailable.");
            _loginProfile = profileId;
        }
        Changed?.Invoke();

        try
        {
            var candidate = _store.NewManaged(original.Label);
            var candidateService = _createService(candidate);
            if (candidateService is not ICodexAccountOperations candidateOperations)
                return new(CodexQuotaStatus.Unavailable, Detail: "codex-reconnect-unavailable");

            var login = await candidateOperations.LoginAsync(openBrowser, token).ConfigureAwait(false);
            if (login.Status != CodexQuotaStatus.Available) return login;
            if (login.Identity is not { Status: CodexQuotaStatus.Available, StableAccountFingerprint: not null })
                return new(CodexQuotaStatus.Unavailable, login.Identity, "codex-reconnect-identity-failed");

            await _processSlots.WaitAsync(token).ConfigureAwait(false);
            CodexRefreshResult refresh;
            try { refresh = await candidateService.RefreshAsync(token).ConfigureAwait(false); }
            finally { _processSlots.Release(); }
            var snapshot = refresh.Snapshot;
            var candidateFingerprint = candidateService.IdentityFingerprint ?? snapshot.IdentityFingerprint;
            if (snapshot.Status != CodexQuotaStatus.Available || !CodexRingPresentation.From(snapshot).IsAvailable
                || candidateFingerprint is null || candidateFingerprint != login.Identity.StableAccountFingerprint)
            {
                var status = snapshot.Status == CodexQuotaStatus.Available ? CodexQuotaStatus.Unavailable : snapshot.Status;
                return new(status, login.Identity, "codex-reconnect-quota-failed");
            }

            token.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (!_services.ContainsKey(profileId)) return new(CodexQuotaStatus.Unavailable, Detail: "codex-reconnect-unavailable");
                var current = _configuration;
                var currentProfiles = current.Profiles.ToArray();
                var currentIndex = Array.FindIndex(currentProfiles, profile => profile.Id == profileId);
                if (currentIndex < 0) return new(CodexQuotaStatus.Unavailable, Detail: "codex-reconnect-unavailable");
                var duplicate = currentProfiles
                    .Where(profile => profile.Provider == UsageProviderId.Codex && profile.Id != profileId)
                    .Any(profile => _services.TryGetValue(profile.Id, out var service)
                        && (IdentityOf(service) == candidateFingerprint
                            || IdentityOf(service) == login.Identity.Fingerprint));
                if (duplicate) return new(CodexQuotaStatus.Unavailable, login.Identity, "codex-identity-conflict");

                var currentProfile = currentProfiles[currentIndex];
                var replacement = candidate with { Label = currentProfile.Label };
                currentProfiles[currentIndex] = replacement;
                var ignoredHomes = current.IgnoredHomes.Append(currentProfile.HomePath)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var selected = string.Equals(current.SelectedId, profileId, StringComparison.Ordinal)
                    ? replacement.Id : current.SelectedId;
                token.ThrowIfCancellationRequested();
                Save(current with { Profiles = currentProfiles, SelectedId = selected, IgnoredHomes = ignoredHomes });
                if (_serviceHandlers.Remove(profileId, out var handler)) originalService.Changed -= handler;
                _services.Remove(profileId);
                _identityConflicts.Remove(profileId);
                _identityConflictMarkersPending.Remove(profileId);
                AddService(replacement, candidateService);
            }
            ReleaseService(originalService);
            RefreshIdentityConflicts();
            Changed?.Invoke();
            return new(CodexQuotaStatus.Available, login.Identity);
        }
        catch (OperationCanceledException) { return new(CodexQuotaStatus.Cancelled); }
        catch (Exception) { return new(CodexQuotaStatus.Unavailable, Detail: "codex-reconnect-unavailable"); }
    }
    public Task<CreditRedemptionOutcome> ConsumeCreditAsync(string profileId, string creditId, CancellationToken token)
    {
        ICodexAccountOperations? operations = null;
        lock (_gate)
        {
            var projected = Accounts.FirstOrDefault(account => account.Profile.Id == profileId);
            if (projected is null || projected.Profile.Provider != UsageProviderId.Codex
                || !projected.IsConnected || projected.Snapshot.Status != CodexQuotaStatus.Available
                || !CodexRingPresentation.From(projected.Snapshot).IsAvailable
                || profileId == _loginProfile || !_services.TryGetValue(profileId, out var service)
                || service is not ICodexAccountOperations candidateOperations)
                return Task.FromResult(CreditRedemptionOutcome.Unavailable);
            operations = candidateOperations;
        }
        return operations!.ConsumeCreditAsync(creditId, token);
    }
    /// <summary>
    /// Releases every account service at shutdown. Services stay registered so a late
    /// projection still reads their last snapshot; an in-flight request finishes before its
    /// resources are released.
    /// </summary>
    public void Dispose()
    {
        IUsageAccountService[] services;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var (id, handler) in _serviceHandlers) _services[id].Changed -= handler;
            _serviceHandlers.Clear();
            services = _services.Values.ToArray();
        }
        foreach (var service in services) ReleaseService(service);
    }
    private bool _disposed;

    private static void ReleaseService(IUsageAccountService service)
    {
        // Removal and shutdown must not fail because one service could not release a resource.
        try { (service as IDisposable)?.Dispose(); }
        catch { }
    }

    private IUsageAccountService AddService(CodexAccountProfile profile, IUsageAccountService? service = null)
    {
        service ??= _createService(profile);
        _services.Add(profile.Id, service);
        var captured = service;
        Action<CodexQuotaSnapshot> handler = snapshot =>
        {
            lock (_gate)
                if (!_services.TryGetValue(profile.Id, out var current) || !ReferenceEquals(current, captured)) return;
            RefreshIdentityConflicts();
            lock (_gate)
            {
                if (!_services.TryGetValue(profile.Id, out var current) || !ReferenceEquals(current, captured)) return;
            }
            Changed?.Invoke();
        };
        _serviceHandlers.Add(profile.Id, handler);
        service.Changed += handler;
        return service;
    }

    // Conflict markers are durable recovery state, so calculate and persist them
    // only from lifecycle/background paths. Accounts must remain a pure projection
    // that cannot wait on or mutate the filesystem while the UI thread is rendering.
    private void RefreshIdentityConflicts()
    {
        CodexAccountProfile[] pending;
        lock (_gate)
        {
            var identities = _configuration.Profiles
                .Where(profile => profile.Provider == UsageProviderId.Codex)
                .Select(profile => (profile, service: _services[profile.Id]))
                .Select(item => (item.profile, fingerprint: IdentityOf(item.service)))
                .Where(item => item.fingerprint is not null)
                .ToArray();
            var managed = identities.Where(item => item.profile.IsManaged)
                .Select(item => item.fingerprint!)
                .ToHashSet(StringComparer.Ordinal);
            foreach (var item in identities.Where(item => !item.profile.IsManaged && managed.Contains(item.fingerprint!)))
            {
                if (_identityConflicts.Add(item.profile.Id)) _identityConflictMarkersPending.Add(item.profile.Id);
            }

            pending = identities
                .Where(item => _identityConflictMarkersPending.Contains(item.profile.Id)
                    && _identityConflictMarkerWrites.Add(item.profile.Id))
                .Select(item => item.profile)
                .ToArray();
        }

        foreach (var profile in pending)
        {
            var persisted = false;
            try { persisted = _store.RememberIdentityConflict(profile); }
            finally
            {
                lock (_gate)
                {
                    _identityConflictMarkerWrites.Remove(profile.Id);
                    if (persisted && _identityConflicts.Contains(profile.Id))
                        _identityConflictMarkersPending.Remove(profile.Id);
                }
            }
        }
    }

    private static string? IdentityOf(IUsageAccountService service) =>
        service.IdentityFingerprint ?? service.Snapshot.IdentityFingerprint;

    private bool IsImportedCodex(string profileId)
    {
        lock (_gate) return _configuration.Profiles.Any(profile => profile.Id == profileId
            && profile.Provider == UsageProviderId.Codex && !profile.IsManaged);
    }



    private void Save(CodexAccountConfiguration configuration)
    {
        _store.Save(configuration);
        _configuration = configuration;
    }
}
