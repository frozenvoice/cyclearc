using System.Text;
using System.Text.Json.Nodes;
using CycleArc.Codex;
using CycleArc.Providers.Usage;

namespace CycleArc.Tests;

public sealed class CodexOfflineRetentionTests
{
    [Theory]
    [InlineData(AccountFailure.ResponseError)]
    [InlineData(AccountFailure.EndOfStream)]
    [InlineData(AccountFailure.Timeout)]
    public async Task VerifiedAccountRemainsVisibleWithLastGoodQuotaAndWarningUntilRecovery(AccountFailure failure)
    {
        await using var data = new AccountTestDirectory();
        var store = new CodexAccountStore(data.Root);
        var factory = new FailingAccountFactory();
        var manager = data.TrackManager(new CodexAccountManager(store, data.Home("existing"),
            profile => data.Service(profile, factory), () => AccountTestDirectory.Executable));
        await manager.RefreshManuallyAsync(default);
        var good = manager.Accounts.Single();
        var selected = manager.SelectedId;
        Assert.Equal(CodexQuotaStatus.Available, good.Snapshot.Status);

        factory.Failure = failure;
        await manager.RefreshManuallyAsync(default);
        var account = manager.Accounts.Single();
        var overview = UsageAccountOverview.Create(manager.Accounts, selected);
        Assert.Equal(account, Assert.Single(overview.Accounts));
        Assert.Equal(selected, overview.SelectedId);
        Assert.Equal(CodexQuotaStatus.Stale, account.Snapshot.Status);
        Assert.True(account.IsConnected);
        Assert.Equal(good.Email, account.Email);
        Assert.Equal(good.Snapshot.Windows, account.Snapshot.Windows);
        Assert.Equal(good.Snapshot.LastSuccessfulRefresh, account.Snapshot.LastSuccessfulRefresh);
        Assert.Empty(account.Snapshot.RedeemableCredits);
        var model = WidgetAccountModel.From(account, true);
        Assert.True(model.StatusPresentation!.IsWarning);
        Assert.Equal(good.Snapshot.LastSuccessfulRefresh, model.StatusPresentation.ObservationTime);
        Assert.True(model.Ring.IsAvailable);

        factory.Failure = AccountFailure.None;
        await manager.RefreshManuallyAsync(default);
        var recovered = manager.Accounts.Single();
        Assert.Equal(CodexQuotaStatus.Available, recovered.Snapshot.Status);
        Assert.False(WidgetAccountModel.From(recovered, true).StatusPresentation!.IsWarning);
        Assert.Equal(selected, UsageAccountOverview.Create(manager.Accounts, selected).SelectedId);
    }

    [Theory]
    [InlineData(AccountFailure.ResponseError)]
    [InlineData(AccountFailure.EndOfStream)]
    [InlineData(AccountFailure.Timeout)]
    public async Task ColdRestartRequiresIdentityVerificationBeforeShowingSavedQuota(AccountFailure failure)
    {
        using var data = new AccountTestDirectory();
        var profile = new CodexAccountProfile("default", data.Home("existing"), "Main");
        var factory = new FailingAccountFactory();
        var initial = data.Service(profile, factory);
        await initial.RefreshAsync(AccountTestDirectory.Executable, default);
        var restarted = data.Service(profile, factory);
        Assert.Empty(restarted.Snapshot.Windows);
        factory.Failure = failure;
        var result = await restarted.RefreshAsync(AccountTestDirectory.Executable, default);
        Assert.Empty(result.Snapshot.Windows);
        Assert.Null(restarted.ValidatedIdentityFingerprint);
        Assert.False(result.UsedCache);
        Assert.Empty(UsageAccountOverview.Create([new(profile, result.Snapshot)], profile.Id).Accounts);

        factory.Failure = AccountFailure.None;
        await restarted.RefreshAsync(AccountTestDirectory.Executable, default);
        Assert.Equal(CodexQuotaStatus.Available, restarted.Snapshot.Status);
        Assert.Equal(25, restarted.Snapshot.Windows.Single().UsedPercent);
    }

    [Theory]
    [InlineData(AccountFailure.ResponseError)]
    [InlineData(AccountFailure.EndOfStream)]
    [InlineData(AccountFailure.Timeout)]
    public async Task FailedProbeRetainsVerifiedIdentityForFollowingOfflineRefresh(AccountFailure failure)
    {
        using var data = new AccountTestDirectory();
        var profile = new CodexAccountProfile("default", data.Home("existing"), "Main");
        var factory = new FailingAccountFactory();
        var service = data.Service(profile, factory);
        await service.RefreshAsync(AccountTestDirectory.Executable, default);
        var good = service.Snapshot;
        var identity = service.ValidatedIdentityFingerprint;
        Assert.NotNull(identity);
        factory.Failure = failure;
        var probe = await service.ProbeAccountAsync(AccountTestDirectory.Executable, default);
        Assert.NotEqual(CodexQuotaStatus.Available, probe.Status);
        Assert.Equal(identity, service.ValidatedIdentityFingerprint);
        var result = await service.RefreshAsync(AccountTestDirectory.Executable, default);
        Assert.Equal(CodexQuotaStatus.Stale, result.Snapshot.Status);
        Assert.Equal(good.Windows, result.Snapshot.Windows);
        Assert.Equal(good.LastSuccessfulRefresh, result.Snapshot.LastSuccessfulRefresh);
    }

    [Theory]
    [InlineData(AccountFailure.MalformedIdentity)]
    [InlineData(AccountFailure.SignedOut)]
    [InlineData(AccountFailure.ForeignIdentity)]
    public async Task ActualInvalidOrChangedIdentityStillSuppressesPreviousQuota(AccountFailure failure)
    {
        using var data = new AccountTestDirectory();
        var profile = new CodexAccountProfile("default", data.Home("existing"), "Main");
        var factory = new FailingAccountFactory();
        var service = data.Service(profile, factory);
        await service.RefreshAsync(AccountTestDirectory.Executable, default);
        factory.Failure = failure;
        var result = await service.RefreshAsync(AccountTestDirectory.Executable, default);
        Assert.Empty(result.Snapshot.Windows);
        Assert.Empty(result.Snapshot.RedeemableCredits);
        Assert.Null(service.ValidatedIdentityFingerprint);
        Assert.False(result.UsedCache);
    }

    [Fact]
    public async Task OfflineFailureCannotReuseQuotaAfterPersistedBindingChanges()
    {
        using var data = new AccountTestDirectory();
        var profile = new CodexAccountProfile("default", data.Home("existing"), "Main");
        var factory = new FailingAccountFactory();
        var service = data.Service(profile, factory);
        await service.RefreshAsync(AccountTestDirectory.Executable, default);
        var path = new CodexAccountStore(data.Root).SnapshotPath(profile);
        new CodexIdentityBindingStore(path, profile.Id).Reset(
            new(CodexQuotaStatus.Available, "foreign@example.invalid", "pro"));
        factory.Failure = AccountFailure.ResponseError;
        var result = await service.RefreshAsync(AccountTestDirectory.Executable, default);
        Assert.Empty(result.Snapshot.Windows);
        Assert.Null(service.ValidatedIdentityFingerprint);
        Assert.False(result.UsedCache);
    }

    public enum AccountFailure { None, ResponseError, EndOfStream, Timeout, MalformedIdentity, SignedOut, ForeignIdentity }

    private sealed class FailingAccountFactory : ICodexProcessFactory
    {
        public AccountFailure Failure { get; set; }
        public ICodexProcess Start(CodexLaunchCommand command) => new FailingAccountProcess(Failure);
    }

    // Reuse the normal process fixture for initialize/quota. Only the account response is
    // substituted, so timeout/EOF are deterministic without waiting on a real transport.
    private sealed class FailingAccountProcess(AccountFailure failure) : ICodexProcess
    {
        private readonly ScriptedCodexProcess _inner = new(line =>
            JsonNode.Parse(line)?["method"]?.ToString() != "account/read" ? AccountTestProtocol.Standard(line)
                : failure switch
                {
                    AccountFailure.ResponseError => ["""{"id":2,"error":{"code":-32000,"message":"Synthetic upstream unavailable"}}"""],
                    AccountFailure.MalformedIdentity => ["""{"id":2,"result":{"requiresOpenaiAuth":true,"account":{"type":"chatgpt"}}}"""],
                    AccountFailure.SignedOut => ["""{"id":2,"result":{"requiresOpenaiAuth":true,"account":null}}"""],
                    AccountFailure.ForeignIdentity => [AccountTestProtocol.Account("foreign@example.invalid")],
                    AccountFailure.EndOfStream or AccountFailure.Timeout => [],
                    _ => AccountTestProtocol.Standard(line)
                }, TimeSpan.Zero);
        private bool _readingAccount;
        public async Task WriteLineAsync(string line, CancellationToken token)
        {
            _readingAccount = JsonNode.Parse(line)?["method"]?.ToString() == "account/read";
            await _inner.WriteLineAsync(line, token);
        }
        public Task<string?> ReadLineAsync(int maxBytes, CancellationToken token) =>
            _readingAccount && failure == AccountFailure.EndOfStream ? Task.FromResult<string?>(null)
                : _readingAccount && failure == AccountFailure.Timeout
                    ? Task.FromException<string?>(new OperationCanceledException())
                    : _inner.ReadLineAsync(maxBytes, token);
        public Task DrainStderrAsync(StringBuilder sink, int maxBytes, CancellationToken token) => _inner.DrainStderrAsync(sink, maxBytes, token);
        public bool HasExited => _inner.HasExited;
        public bool KillCalled => _inner.KillCalled;
        public int? ProcessId => _inner.ProcessId;
        public string FileName => _inner.FileName;
        public string Arguments => _inner.Arguments;
        public Task<bool> WaitForExitAsync(TimeSpan timeout, CancellationToken token) => _inner.WaitForExitAsync(timeout, token);
        public void KillTree() => _inner.KillTree();
        public ValueTask DisposeAsync() => _inner.DisposeAsync();
    }
}
