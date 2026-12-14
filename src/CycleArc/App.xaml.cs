using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Updates;

namespace CycleArc;

public partial class App : Application
{
    public DesktopInstanceLease? InstanceLease { get; set; }
    private DesktopInstanceServer? _instanceServer;
    private AppSettings _settings = AppSettings.CreateDefaults();
    private SettingsStore _settingsStore = null!;
    private AppLog _log = null!;
    private TrayController _tray = null!;
    private readonly GlobalHotkey _hotkey = new();
    private CodexAccountManager _codex = null!;
    private CodexRefreshCoordinator _refresh = null!;
    private readonly CodexExecutableLocator _codexLocator = new(new WindowsCodexFileSystem());
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DispatcherTimer _codexTimer = new();
    private readonly DispatcherTimer _displayTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly DispatcherTimer _passiveTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(6) };
    private AppUpdateCoordinator? _updates;
    private UpdateWindow? _updateWindow;
    private Task _updateTask = Task.CompletedTask;
    private Task _updateWindowTask = Task.CompletedTask;
    private string? _notifiedVersion;
    private Task _passiveTask = Task.CompletedTask;
    private Task _creditUseTask = Task.CompletedTask;
    private FlyoutWindow? _flyout;
    private DateTimeOffset? _flyoutDeactivatedAt;
    private AboutWindow? _aboutWindow;
    private SettingsWindow? _settingsWindow;
    private bool _hiddenFlyoutSelectionBindQueued;
    private AccountsWindow? _accountsWindow;
    private Task _discoveryTask = Task.CompletedTask;
    private Task _claudeIdentityTask = Task.CompletedTask;
    private ClaudeConnectionService _claudeConnections = null!;
    private ClaudeConnectionWindow? _claudeWindow;
    private FloatingWidgetController? _widgetController;
    private DesktopEnvironmentMonitor? _environment;
    private CursorActivityMonitor? _cursorActivity;
    private CursorActivityIntegration _cursorIntegration = CursorActivityIntegration.Off;
    private (DateTime Written, long Length)? _cursorHooksStamp;
    private bool _cursorHooksChecked;
    private CursorHookStatus _cursorHookStatus = CursorHookStatus.NotInstalled;
    private CursorHookSynchronizer? _cursorHookSync;
    private bool _cursorActivityRequested;
    private DateTimeOffset? _cursorReceiptExpiresAt;
    private string _dataRoot = "";
    public bool IsExiting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if CYCLEARC_TEST_FAIL_STARTUP
        // Test-only build flavour: quit before this desktop can report readiness, so the
        // installed-app verification can prove that the real update supervisor detects a
        // failed start and restores the previous installation. Never compiled into a
        // shipped build; see scripts/Verify-InstalledUpdate.ps1.
        Environment.Exit(3);
#endif
        if (InstanceLease is null) { Shutdown(1); return; }
        _settingsStore = new SettingsStore();
        _settings = _settingsStore.Load();
        var firstUse = !_settings.FirstRunCompleted;
        UiText.SetLanguage(_settings.UiLanguage);
        DisplayFormatting.Use12HourClock = DisplayFormatting.CultureUses12HourClock(System.Globalization.CultureInfo.CurrentCulture);
        _log = new AppLog();
        if (_settingsStore.RecoveredFromBackup) _log.Warn("Settings restored from backup");
        DispatcherUnhandledException += (_, args) =>
        {
            _log.Error("unhandled UI exception", args.Exception);
            args.Handled = true;
        };
        // Retain existing preferences and history files, but never start retired collectors.
        _settings.TaskbarStatusEnabled = false; // Retired overlay: Windows owns notification icon placement.
        _settings.AutoSync = false;
        _settings.CompanionConnectOptIn = false;
        _settings.FirstRunCompleted = true;
        _settingsStore.Save(_settings);
        if (!InstalledApp.IsPortable) LegacyCompanionCleanup.Unregister(_log.Warn);
        StartupConsent.ApplyIfPermitted(new WindowsStartupService(), _settings);
        ApplyTheme(_settings.Theme);
        _tray = new TrayController();
        _tray.RebuildMenu(_settings.StartWithWindows);
        _tray.LeftClick += ToggleFlyout;
        _hotkey.Pressed += () => { if (!IsExiting && _refresh is not null) ToggleFlyout(); };
        ApplyHotkey();
        _tray.OpenRequested += ShowMain;
        _tray.ShowWidgetRequested += ShowWidget;
        _tray.SyncRequested += () => _ = RefreshCodexAsync();
        // Resets the widget only; the detail window keeps its own scale.
        _tray.ResetWidgetZoomRequested += () => _widgetController?.CurrentWindow?.SetZoom(FlyoutZoom.DefaultPercent);
        _tray.SettingsRequested += ShowSettings;
        _tray.OpenLogsRequested += OpenLogs;
        _updates = new AppUpdateCoordinator(new VelopackUpdateClient());
        _updates.Changed += OnUpdateChanged;
        _tray.UpdatesRequested += ShowUpdates;
        _tray.AboutRequested += ShowAbout;
        _tray.StartupToggled += enabled =>
        {
            if (InstalledApp.IsPortable) return;
            _settings.StartWithWindows = enabled;
            StartupConsent.ApplyIfPermitted(new WindowsStartupService(), _settings);
            _settingsStore.Save(_settings);
        };
        _tray.ExitRequested += ExitApp;
        _tray.CloseWidgetRequested += CloseWidget;
        _tray.ManageAccountsRequested += () => ShowAccounts();
        _tray.AccountSelected += id => _codex?.Select(id);
        _tray.AccountsProvider = () =>
        {
            if (_codex is null) return [];
            var overview = UsageAccountOverview.Create(DisplayAccounts(_codex.Accounts), _codex.SelectedId, _settings.UsagePeriod);
            return overview.Accounts.Select(account => new TrayAccountChoice(account.Profile.Id,
                account.DisplayName + " · " + account.Profile.Provider.Name(), account.Profile.Id == overview.SelectedId)).ToArray();
        };
        _tray.WidgetStateProvider = () => new TrayWidgetState(_settings.FloatingWidgetEnabled,
            _settings.WidgetClickThrough, _settings.WidgetAlwaysOnTop);
        _tray.WidgetClickThroughToggled += enabled => ChangeWidgetOption(() => _settings.WidgetClickThrough = enabled);
        _tray.WidgetTopmostToggled += enabled => ChangeWidgetOption(() => _settings.WidgetAlwaysOnTop = enabled);
        var accounts = new CodexAccountStore();
        _claudeConnections = new ClaudeConnectionService(accounts, callbackExecutable: InstalledApp.CallbackPath);
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0";
        try
        {
            _codex = new CodexAccountManager(accounts, CodexHomeDiscovery.DefaultHome,
                [new CodexUsageProvider(profile => new CodexQuotaService(_codexLocator, new CodexAppServerClient(),
                    new CodexSnapshotStore(accounts.SnapshotPath(profile)), version, _log.Info, profile: profile),
                    () => _settings.CodexExePath), new ClaudeUsageProvider(accounts, connections: _claudeConnections,
                        desktopFactory: profile => new ClaudeDesktopUsageCollector(accounts, profile.Id,
                            _claudeConnections.VerifyUsageIdentityAsync),
                        liveFactory: profile => new ClaudeLiveUsageCollector(accounts, profile.Id,
                            new ClaudeOAuthUsageClient(new ClaudeDesktopCredentialReader()))),
                    new CursorUsageProvider(accounts) ]);
        }
        catch
        {
            _log.Warn("Account registry could not be loaded; preserved for recovery");
            _hotkey.Dispose();
            _tray.Dispose();
            System.Windows.MessageBox.Show(UiText.T("The account list could not be loaded. Its files have been preserved. Restore codex-accounts.json from a valid backup and restart.",
                "계정 목록을 불러오지 못했습니다. 파일은 보존했습니다. 유효한 백업으로 codex-accounts.json을 복원한 뒤 다시 시작하세요."), UiText.ProductName);
            Shutdown();
            return;
        }
        if (accounts.RecoveredFromBackup) _log.Warn("Account registry restored from backup");
        _refresh = _codex.Refresh;
        // The manager forwards every refresh-state change as Changed too, so both events
        // share one pending projection instead of each scheduling its own.
        var snapshotUpdate = new CoalescedUpdate(run => Dispatcher.BeginInvoke(run), RefreshSnapshot);
        _codex.Changed += snapshotUpdate.Request;
        _refresh.StateChanged += () =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (!_refresh.IsRefreshing && !IsExiting) ApplyRefreshSchedule();
            });
            snapshotUpdate.Request();
        };
        ApplyRefreshSchedule();
        _codexTimer.Tick += async (_, _) => await RefreshCodexAsync(automatic: true);

        _displayTimer.Tick += (_, _) => RefreshSnapshot();
        _displayTimer.Start();
        _dataRoot = accounts.RootDirectory;
        _history = new Monitoring.UsageHistoryStore(_dataRoot);
        _cursorActivityRequested = _settings.CursorActivityEnabled;
        _cursorHookSync = new CursorHookSynchronizer(() => _settings.CursorActivityEnabled, ApplyCursorHooksAsync,
            _lifetime.Token);
        _cursorActivity = new CursorActivityMonitor(_dataRoot);
        _cursorActivity.Poll();
        UpdateCursorIntegration();
        // An earlier build's entries stop receiving events under some console code pages; replace
        // them while the option is on. Removed or edited entries are still never re-added.
        if (_cursorHookStatus == CursorHookStatus.Outdated) _ = _cursorHookSync?.Request();
        _passiveTimer.Tick += (_, _) =>
        {
            if (!IsExiting) _widgetController?.MaintainVisibility();
            if (!IsExiting && _passiveTask.IsCompleted) _passiveTask = ReadPassiveUsageAsync();
            // An expired Cursor session is re-checked once Cursor itself has renewed it. Until the
            // database stamp changes this reads no token and sends no request.
            if (!IsExiting && _cursorSessionTask.IsCompleted) _cursorSessionTask = CheckRenewedCursorSessionsAsync();
            // Local file stamps only. A receipt rebinds the display; it never starts a usage request.
            // A receipt that ages out of the ring rule rebinds once, also without a file change.
            if (!IsExiting && ((_cursorActivity?.Poll() == true) | UpdateCursorIntegration()
                    | _cursorReceiptExpiresAt <= DateTimeOffset.Now))
                RefreshSnapshot();
        };
        _passiveTimer.Start();
        RefreshSnapshot();
        ApplyWidget();
        _environment = new DesktopEnvironmentMonitor(Dispatcher, OnSystemThemeChanged, OnDisplayChanged,
            desktopRestored: OnDesktopRestored);
        if (!e.Args.Contains("--autorun", StringComparer.Ordinal)
            && (firstUse || InstalledApp.IsFirstRun || e.Args.Contains("--show", StringComparer.Ordinal))) ShowMain();
        _ = RefreshCodexAsync();
        _discoveryTask = DiscoverStartupAsync();
        var claudeProfiles = _codex.Accounts.Where(account => account.Profile.Provider == UsageProviderId.Claude)
            .Select(account => account.Profile.Id).ToArray();
        _claudeIdentityTask = Task.Run(async () =>
        {
            foreach (var id in claudeProfiles)
            {
                if (_lifetime.IsCancellationRequested) break;
                try
                {
                    if (new ClaudeConnectionStore(accounts, id).Read().Binding is { Disconnected: false })
                        await _claudeConnections.InspectAsync(id, _lifetime.Token);
                }
                catch (OperationCanceledException) { break; }
                catch { _log.Warn("Claude login metadata unavailable"); }
            }
        });
        if (e.Args.Contains("--accounts", StringComparer.Ordinal)) Dispatcher.BeginInvoke(() => ShowAccounts());
        // Readiness means settings/accounts/tray and the UI dispatcher are initialized.
        _instanceServer = new DesktopInstanceServer();
        _ = _instanceServer.StartAsync(
            onActivate: () => { Dispatcher.BeginInvoke(() => { if (!IsExiting) ShowMain(); }); return Task.CompletedTask; },
            onShutdown: () => { Dispatcher.BeginInvoke(ExitApp); return Task.CompletedTask; });
        _ = MigrateTrayAsync();
        if (InstalledApp.SupportsUpdates)
        {
            _updateTimer.Tick += (_, _) =>
            {
                if (!IsExiting && _updateTask.IsCompleted) _updateTask = CheckUpdatesAsync(TimeSpan.Zero);
            };
            _updateTimer.Start();
            _updateTask = CheckUpdatesAsync(TimeSpan.FromSeconds(20));
        }
#if CYCLEARC_TEST_E2E
        if (Environment.GetEnvironmentVariable("CYCLEARC_TEST_UPDATE_DRIVE") == "1")
        {
            // Consume the instruction before anything can inherit it. The recovery helper and the
            // desktop it restarts inherit this process's environment, so a drive that is not
            // one-shot would make a restored desktop immediately apply the same failing update
            // again instead of staying ready for the verification to inspect.
            Environment.SetEnvironmentVariable("CYCLEARC_TEST_UPDATE_DRIVE", null);
            StartTestUpdateDrive();
        }
#endif
    }

#if CYCLEARC_TEST_E2E
    // Test-only build flavour: press the same production buttons a person presses, so the
    // installed-app verification exercises the real coordinator, client and supervisor
    // instead of calling Update.exe directly. Never compiled into a shipped build.
    private void StartTestUpdateDrive() => _ = Task.Run(async () =>
    {
        try
        {
            await Dispatcher.InvokeAsync(ShowUpdates);
            if (!await WaitForTestUpdateStateAsync(AppUpdateState.Available, TimeSpan.FromMinutes(2)))
            {
                _log.Warn("test update drive: no release became available");
                return;
            }
            await Dispatcher.InvokeAsync(() => _updateWindow?.ClickAction());
            if (!await WaitForTestUpdateStateAsync(AppUpdateState.Ready, TimeSpan.FromMinutes(5)))
            {
                _log.Warn("test update drive: the download did not become ready");
                return;
            }
            await Dispatcher.InvokeAsync(() => _updateWindow?.ClickAction());
        }
        catch (Exception ex) { _log.Warn("test update drive stopped: " + ex.GetType().Name); }
    });

    private async Task<bool> WaitForTestUpdateStateAsync(AppUpdateState state, TimeSpan timeout)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < timeout)
        {
            if (IsExiting) return false;
            if (_updates?.State == state) return true;
            if (_updates?.State == AppUpdateState.Failed) return false;
            await Task.Delay(200);
        }
        return false;
    }
#endif

    private async Task CheckUpdatesAsync(TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay, _lifetime.Token);
            await Task.Run(ManagedUpdateSupervisor.CleanupCompleted, _lifetime.Token);
            if (!IsExiting && _updates is not null) await _updates.CheckAsync(_lifetime.Token);
        }
        catch (OperationCanceledException) { }
    }

    private void OnUpdateChanged()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(OnUpdateChanged); return; }
        if (IsExiting || _updates?.State != AppUpdateState.Available || _updates.Release is not { } release
            || _notifiedVersion == release.Version) return;
        _notifiedVersion = release.Version;
        if (_updateWindow is null)
            _tray.Balloon(UiText.T("CycleArc update available", "CycleArc 새 버전이 있습니다"),
                UiText.T($"Version {release.Version} is ready to download. Click to review.",
                    $"{release.Version} 버전을 다운로드할 수 있습니다. 클릭해서 확인하세요."));
    }

    private void ShowUpdates()
    {
        if (IsExiting || _updates is null) return;
        if (_updateWindow is not null) { _updateWindow.Activate(); return; }
        _updateWindow = new UpdateWindow(_updates, ExitApp, _lifetime.Token);
        _updateWindow.OperationStarted += operation => _updateWindowTask = operation;
        _updateWindow.Closed += (_, _) => _updateWindow = null;
        _updateWindow.Show();
        if (_updates.Release is null) _updateTask = _updates.CheckAsync(_lifetime.Token);
    }

    private async Task MigrateTrayAsync()
    {
        if (InstalledApp.IsPortable) return;
        var executable = InstalledApp.CallbackPath ?? DesktopBootstrap.ExecutablePath;
        if (!string.Equals(Environment.ProcessPath, executable, StringComparison.OrdinalIgnoreCase)) return;
        var oldPaths = DesktopBootstrap.ReadMigrationPaths()
            .Concat(InstalledApp.IsManaged ? [DesktopBootstrap.ExecutablePath] : Array.Empty<string>())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (oldPaths.Length == 0) return;
        for (var attempt = 0; attempt < 5 && !IsExiting; attempt++)
        {
            if (TrayInstallationMigration.Run(executable, oldPaths, _log.Warn)) return;
            try { await Task.Delay(1000, _lifetime.Token); }
            catch (OperationCanceledException) { return; }
        }
    }

    private void ApplyRefreshSchedule()
    {
        _codexTimer.Stop();
        _codexTimer.Interval = TimeSpan.FromMinutes(_settings.CodexRefreshIntervalMinutes);
        if (!IsExiting) _codexTimer.Start();
    }

    private async Task ReadPassiveUsageAsync()
    {
        try { await Task.Run(() => _codex.RefreshPassiveAsync(_lifetime.Token), _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch { _log.Warn("Passive usage inbox could not be read"); }
    }

    private Task _cursorSessionTask = Task.CompletedTask;

    private async Task CheckRenewedCursorSessionsAsync()
    {
        try { await Task.Run(() => _codex.RefreshRenewedCursorSessionsAsync(_lifetime.Token), _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch { _log.Warn("Cursor session renewal check failed"); }
    }

    private async Task RefreshCodexAsync(bool automatic = false)
    {
        if (IsExiting) return;
        var interval = _codexTimer.Interval;
        if (automatic && !_codex.ShouldRefresh(DateTimeOffset.Now, interval)) return;
        try { await Task.Run(() => automatic ? _codex.RefreshAutomaticallyAsync(interval, _lifetime.Token)
            : _codex.RefreshManuallyAsync(_lifetime.Token), _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log.Error("Codex refresh failed", ex); }
    }

    private void RefreshSnapshot() => RefreshSnapshotCore(bindHiddenFlyout: false);

    private void RefreshSnapshotCore(bool bindHiddenFlyout)
    {
        if (IsExiting || _codex is null || _refresh is null) return;
        var accounts = _codex.Accounts;
        var overview = UsageAccountOverview.Create(DisplayAccounts(accounts), _codex.SelectedId, _settings.UsagePeriod);
        var now = DateTimeOffset.Now;
        _cursorReceiptExpiresAt = overview.Accounts.Select(account => CursorRingPolicy.LinkExpiresAt(account.CursorActivity))
            .Where(expiry => expiry > now).Min();
        _tray.Update(overview, _settings.TrayIconStyle);
        NotifyAccountAlerts(accounts);
        QueueHistory(accounts);
        // A hidden popup is rebuilt just before it is shown, so quota changes do not rebuild it
        // in the background. It still drops a removed or identity-protected account at once.
        if (_flyout is { } flyout && (bindHiddenFlyout || flyout.IsVisible || flyout.RetainsWithdrawnAccount(overview.Accounts)))
            flyout.BindAccounts(overview.Accounts, overview.SelectedId, _refresh.IsRefreshing, overview.Preference);
        else if (_flyout is not null && overview.SelectedId != (_flyout.SelectedProfileId ?? ""))
            QueueHiddenFlyoutSelectionBind();
        _accountsWindow?.Bind(accounts, overview.SelectedId);
        _widgetController?.Update(_settings, overview, refreshing: _refresh.IsRefreshing);
    }

    // Recent Cursor activity is a display-only projection for the popup, tray and widget. Alerts,
    // account management, selection and caches keep working from the accounts themselves.
    private IReadOnlyList<CodexAccountView> DisplayAccounts(IReadOnlyList<CodexAccountView> accounts) =>
        CursorActivityAttribution.Attach(accounts, _cursorIntegration, _cursorActivity?.Current);

    private static string? CursorHookExecutable =>
        ClaudeConnectionPaths.Normalize(InstalledApp.CallbackPath ?? Environment.ProcessPath);

    /// <summary>Rechecks Cursor's hooks.json only when its stamp changed. Returns true when the integration state changed.</summary>
    private bool UpdateCursorIntegration(bool force = false)
    {
        var previous = _cursorIntegration;
        if (!_settings.CursorActivityEnabled || CursorHookExecutable is not { } executable)
        {
            _cursorIntegration = CursorActivityIntegration.Off;
            _cursorHookStatus = CursorHookStatus.NotInstalled;
            _cursorHooksChecked = false;
            return previous != _cursorIntegration;
        }
        (DateTime, long)? stamp = null;
        try
        {
            var info = new FileInfo(CursorHookInstaller.DefaultPath);
            if (info.Exists) stamp = (info.LastWriteTimeUtc, info.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        if (!force && _cursorHooksChecked && stamp == _cursorHooksStamp) return false;
        _cursorHooksStamp = stamp;
        _cursorHooksChecked = true;
        // Entries a person removed or edited are reported as disconnected, never silently re-added.
        _cursorHookStatus = CursorHookInstaller.ReadStatus(CursorHookInstaller.DefaultPath, executable);
        _cursorIntegration = _cursorHookStatus == CursorHookStatus.Installed
            ? CursorActivityIntegration.Connected : CursorActivityIntegration.Disconnected;
        return previous != _cursorIntegration;
    }

    // Changes only CycleArc's own entries in Cursor's hooks.json, off the UI thread. A failure
    // leaves Cursor's file as it was and never affects usage checks. Called only by _cursorHookSync,
    // which reruns it with the latest setting when the option changed meanwhile.
    private async Task ApplyCursorHooksAsync(bool enable, CancellationToken cancellation)
    {
        if (IsExiting) return;
        var executable = CursorHookExecutable;
        var status = executable is null ? CursorHookStatus.Unavailable
            : CursorHookInstaller.ReadStatus(CursorHookInstaller.DefaultPath, executable);
        if (enable ? status == CursorHookStatus.Installed : status == CursorHookStatus.NotInstalled)
        {
            if (UpdateCursorIntegration(force: true)) RefreshSnapshot();
            return;
        }
        var upgrade = enable && status == CursorHookStatus.Outdated;
        CursorHookFailure? failure = null;
        try
        {
            if (executable is null) throw new CursorHookException(CursorHookFailure.InvalidSettings);
            var path = CursorHookInstaller.DefaultPath;
            var root = _dataRoot;
            await Task.Run(() => enable
                ? CursorHookInstaller.InstallAsync(path, executable, root, cancellation)
                : CursorHookInstaller.RemoveAsync(path,
                    owned => string.Equals(owned, executable, StringComparison.OrdinalIgnoreCase), cancellation),
                cancellation);
        }
        catch (OperationCanceledException) { return; }
        catch (CursorHookException ex) { failure = ex.Failure; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = CursorHookFailure.SettingsChanged;
        }
        catch (InvalidOperationException) { failure = CursorHookFailure.InvalidSettings; }
        if (IsExiting) return;
        if (failure is { } reason)
        {
            // Only the failure category: never the file's content or path.
            _log.Warn($"Cursor hook {(upgrade ? "upgrade" : enable ? "connection" : "removal")} failed: {reason}");
            // A failed upgrade keeps the option and its earlier-format entries, shown as disconnected;
            // turning the option off still removes them.
            if (!upgrade)
            {
                // A connection that failed turns the option off, unless it was already turned off meanwhile.
                if (enable && _settings.CursorActivityEnabled)
                {
                    _settings.CursorActivityEnabled = false;
                    _cursorActivityRequested = false;
                    _settingsWindow?.SyncCursorActivity(false);
                    try { _settingsStore.Save(_settings); }
                    catch (Exception ex) { _log.Error("Settings could not be saved", ex); }
                }
                System.Windows.MessageBox.Show(CursorHookFailureText(enable, reason), UiText.ProductName);
            }
        }
        UpdateCursorIntegration(force: true);
        RefreshSnapshot();
    }

    private static string CursorHookFailureText(bool enable, CursorHookFailure failure)
    {
        var reason = failure switch
        {
            CursorHookFailure.CursorNotFound => UiText.T("Cursor's user folder (.cursor) was not found. Start Cursor once, then try again.",
                "Cursor 사용자 폴더(.cursor)를 찾지 못했습니다. Cursor를 한 번 실행한 뒤 다시 시도하세요."),
            CursorHookFailure.AlreadyLinked => UiText.T("Another CycleArc installation is already linked in Cursor's hooks.json.",
                "Cursor hooks.json에 다른 CycleArc 설치가 이미 연결되어 있습니다."),
            CursorHookFailure.SettingsChanged => UiText.T("hooks.json changed or was in use while CycleArc was updating it. Try again.",
                "CycleArc가 수정하는 동안 hooks.json이 바뀌었거나 사용 중이었습니다. 다시 시도하세요."),
            _ => UiText.T("Cursor's hooks.json could not be read safely (for example, it has no valid \"version\" or has repeated keys).",
                "Cursor hooks.json을 안전하게 읽지 못했습니다(예: 올바른 \"version\"이 없거나 중복 키가 있음).")
        };
        return (enable
            ? UiText.T("Cursor recent request was not connected. hooks.json was not changed.",
                "Cursor 최근 요청을 연결하지 못했습니다. hooks.json은 바뀌지 않았습니다.")
            : UiText.T("CycleArc's entries could not be removed from Cursor's hooks.json. It was not changed.",
                "Cursor hooks.json에서 CycleArc 항목을 제거하지 못했습니다. 파일은 바뀌지 않았습니다."))
            + Environment.NewLine + reason + Environment.NewLine
            + UiText.T("Remaining usage checks are not affected.", "잔여량 조회에는 영향이 없습니다.");
    }

    // A different selected account replaces the whole detail section, and laying that out
    // when the popup is next shown made reopening slower than before. One coalesced bind
    // runs once the visible windows have rendered, so the next show only rebinds in place.
    private void QueueHiddenFlyoutSelectionBind()
    {
        if (_hiddenFlyoutSelectionBindQueued) return;
        _hiddenFlyoutSelectionBindQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            _hiddenFlyoutSelectionBindQueued = false;
            if (IsExiting || _codex is null || _refresh is null || _flyout is not { IsVisible: false } flyout) return;
            var overview = UsageAccountOverview.Create(DisplayAccounts(_codex.Accounts), _codex.SelectedId, _settings.UsagePeriod);
            if (overview.SelectedId != (flyout.SelectedProfileId ?? ""))
                flyout.BindAccounts(overview.Accounts, overview.SelectedId, _refresh.IsRefreshing, overview.Preference);
        }));
    }

    // Near-limit and limit-reached notices. Marks are saved only when they change, so the frequent
    // passive refresh never rewrites settings for nothing.
    private (string Title, string Body, string ProfileId)? CollectUsageAlerts(IReadOnlyList<CodexAccountView> accounts)
    {
        if (!_settings.UsageAlertsEnabled) return null;
        var (alerts, marks) = UsageAlerts.Evaluate(accounts, _settings.UsageAlertMarks,
            new UsageAlertOptions(_settings.UsageAlertNearLimitPercent, _settings.UsageAlertRestoredEnabled));
        if (marks.Count != _settings.UsageAlertMarks.Count
            || marks.Any(pair => !_settings.UsageAlertMarks.TryGetValue(pair.Key, out var value) || value != pair.Value))
        {
            _settings.UsageAlertMarks = marks;
            try { _settingsStore.Save(_settings); }
            catch (Exception ex) { _log.Error("Usage alert marks could not be saved", ex); }
        }
        return alerts.Count == 0 || IsExiting ? null : UsageAlerts.Summary(alerts);
    }

    private void ToggleFlyout()
    {
        EnsureFlyout();
        switch (FlyoutWindowState.Toggle(_flyout!.IsVisible, _flyout.IsActive, _flyoutDeactivatedAt, DateTimeOffset.Now))
        {
            case FlyoutToggleAction.Hide:
                _flyout.Hide();
                return;
            case FlyoutToggleAction.BringToFront:
                // Open but covered by another window: show it rather than hide it unseen.
                _flyout.RefreshWorkArea();
                _flyout.Activate();
                return;
        }
        _flyout.ApplyWindowSettings(_settings);
        // The only bind before showing: the first frame has the current accounts and state.
        RefreshSnapshotCore(bindHiddenFlyout: true);
        _flyout.Show();
        PlaceFlyout(_flyout);
        _flyout.Activate();
        if (_codex.ShouldRefresh(DateTimeOffset.Now, _codexTimer.Interval))
            _ = RefreshCodexAsync(automatic: true);
    }

    private void EnsureFlyout()
    {
        if (_flyout is not null) return;
        _flyout = new FlyoutWindow();
        // Recorded only to tell a tray click on the popup in use from one on a covered popup;
        // losing activation never hides it.
        _flyout.Deactivated += (_, _) => _flyoutDeactivatedAt = DateTimeOffset.Now;
        _flyout.HistoryReader = (account, span) => _history!.Read(account, span, DateTimeOffset.UtcNow);
        _flyout.RedeemAccountCredit = async (profileId, creditId) =>
        {
            if (IsExiting) return CreditRedemptionOutcome.Unavailable;
            var useTask = Task.Run(() => _codex.ConsumeCreditAsync(profileId, creditId, _lifetime.Token));
            _creditUseTask = useTask;
            var outcome = await useTask;
            if (IsExiting) return outcome;
            await _refresh.WaitForIdleAsync();
            await RefreshCodexAsync();
            return outcome;
        };
        _flyout.SyncRequested += () => _ = RefreshCodexAsync();
        _flyout.AccountsRequested += () => ShowAccounts();
        _flyout.AccountSelected += id => _codex.Select(id);
        _flyout.UsagePeriodChanged += preference =>
        {
            if (IsExiting || _settings.UsagePeriod == preference) return;
            var previous = _settings.UsagePeriod;
            _settings.UsagePeriod = preference;
            try { _settingsStore.Save(_settings); }
            catch
            {
                _settings.UsagePeriod = previous;
                _flyout.ApplyUsagePeriod(previous);
                throw;
            }
            RefreshSnapshot();
        };
        _flyout.SettingsRequested += ShowSettings;
        _flyout.PinChanged += pinned => { _settings.FlyoutPinned = pinned; _settingsStore.Save(_settings); };
        _flyout.UsageCardExpansionChanged += (id, expanded) =>
        {
            if (expanded) _settings.UsageCardExpandedAccounts[id] = true;
            else _settings.UsageCardExpandedAccounts.Remove(id);
            _settingsStore.Save(_settings);
        };
        _flyout.ZoomChanged += percent => { _settings.FlyoutZoomPercent = percent; _settingsStore.Save(_settings); };
        _flyout.PositionChanged += (left, top) =>
        {
            _settings.FlyoutLeft = left;
            _settings.FlyoutTop = top;
            _settings.FlyoutHorizontalAnchor = _flyout.EdgeAnchors.Horizontal;
            _settings.FlyoutVerticalAnchor = _flyout.EdgeAnchors.Vertical;
            if (_flyout.PixelPosition is { } pixels)
            {
                _settings.FlyoutPixelLeft = pixels.X;
                _settings.FlyoutPixelTop = pixels.Y;
            }
            _settings.FlyoutPositionConfigured = true;
            _settingsStore.Save(_settings);
        };
    }

    private void ShowMain()
    {
        EnsureFlyout();
        if (_flyout!.IsVisible)
        {
            if (_flyout.WindowState == WindowState.Minimized) _flyout.WindowState = WindowState.Normal;
            _flyout.Activate();
            return;
        }
        ToggleFlyout();
    }

    // One About window: choosing About again brings the open one forward.
    private void ShowAbout()
    {
        if (_aboutWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        _aboutWindow = new AboutWindow(
            Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0",
            UiText.T("Codex · Claude · Cursor subscription usage", "Codex·Claude·Cursor 구독 사용량"),
            InstalledApp.IsManaged || InstalledApp.IsPortable ? null : DesktopBootstrap.InstallSelectedVersion, ShowUpdates);
        _aboutWindow.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow.Show();
    }

    private void ShowSettings()
    {
        // The tray menu stays usable while settings are open; it brings that window forward
        // rather than opening a second copy that would save over the first.
        if (_settingsWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var window = new SettingsWindow(_settings);
        _settingsWindow = window;
        window.Closed += (_, _) => { if (ReferenceEquals(_settingsWindow, window)) _settingsWindow = null; };
        window.AccountsRequested += () => ShowAccounts(window);
        if (_flyout?.IsVisible == true) window.Owner = _flyout;
        // A preview only fades the live widget's ground; Save, Apply or the next settings
        // application decides what is kept.
        window.WidgetOpacityPreviewed += opacity => _widgetController?.CurrentWindow?.PreviewBackgroundOpacity(opacity);
        // Save and Apply share this path; Apply keeps the window open afterwards.
        window.Saved += settings =>
        {
            if (IsExiting) return;
            if (window.ResetWidgetPositionOnSave)
            {
                var work = SystemParameters.WorkArea;
                settings.WidgetPixelLeft = null;
                settings.WidgetPixelTop = null;
                settings.WidgetHorizontalAnchor = HorizontalEdgeAnchor.None;
                settings.WidgetVerticalAnchor = VerticalEdgeAnchor.None;
                settings.WidgetLeft = work.Left + 40;
                settings.WidgetTop = work.Top + 40;
            }
            _settings = settings;
            _settingsStore.Save(settings);
            // Only a change of the option edits Cursor's file; saving other settings never re-adds
            // entries a person removed. The window edits _settings in place, so compare with the
            // last value handed to the synchronizer.
            if (settings.CursorActivityEnabled != _cursorActivityRequested && !IsExiting)
            {
                _cursorActivityRequested = settings.CursorActivityEnabled;
                _cursorHookSync?.Request();
            }
            else UpdateCursorIntegration(force: true);
            ApplyRefreshSchedule();
            // Disabling clears the live anchors before theme/layout callbacks can save them again.
            _flyout?.ApplyEdgeSnapSettings(settings);
            _widgetController?.CurrentWindow?.ApplyEdgeSnapSettings(settings);
            UiText.SetLanguage(settings.UiLanguage);
            ApplyTheme(settings.Theme);
            StartupConsent.ApplyIfPermitted(new WindowsStartupService(), settings);
            ApplyHotkey();
            _tray.RebuildMenu(settings.StartWithWindows);
            _flyout?.ApplyWindowSettings(settings);
            if (window.ResetWidgetPositionOnSave) ApplyWidgetWithReset();
            else ApplyWidget();
            RefreshSnapshot();
            _ = RefreshCodexAsync();
        };
        window.OpenLogsRequested += OpenLogs;
        window.ShowDialog();
    }

    private async Task DiscoverStartupAsync()
    {
        try
        {
            var result = await Task.Run(() => _codex.DiscoverAsync(CodexHomeDiscovery.Candidates(), true, _lifetime.Token));
            if (result.Failed > 0) _log.Warn("Existing Codex account discovery incomplete");
            if (result.Added > 0)
            {
                await _refresh.WaitForIdleAsync();
                await RefreshCodexAsync(automatic: true);
            }
        }
        catch (OperationCanceledException) { }
        catch { _log.Warn("Existing Codex account discovery failed"); }
    }

    private void ShowAccounts(Window? owner = null)
    {
        if (_accountsWindow is not null) { _accountsWindow.Activate(); return; }
        var window = new AccountsWindow();
        _accountsWindow = window;
        if (owner is not null) window.Owner = owner;
        else if (_flyout?.IsVisible == true) window.Owner = _flyout;
        window.LogFailure = _log.Warn;
        window.SelectAccount = id => _codex.Select(id);
        window.RenameAccount = (id, label) => _codex.Rename(id, label);
        window.MoveAccount = (id, direction) => _codex.Move(id, direction);
        window.RemoveAccount = id => _codex.Remove(id);
        window.AddClaudeAccount = label => _codex.ConfigureNewClaude(label, profile => window.ConfigureClaude?.Invoke(profile.Id));
        window.ConnectCursor = async (id, label, token) =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            return await Task.Run(() => _codex.ConnectCursorAsync(id, label, linked.Token), linked.Token);
        };
        window.DisconnectCursor = async (id, token) =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            await Task.Run(() => _codex.DisconnectCursorAsync(id, linked.Token), linked.Token);
        };
        window.ConfigureClaude = id =>
        {
            var profile = _codex.Accounts.FirstOrDefault(account => account.Profile.Id == id)?.Profile;
            if (profile?.Provider == UsageProviderId.Claude && Environment.ProcessPath is { } executable)
            {
                _claudeWindow = new ClaudeConnectionWindow(profile, executable, _claudeConnections, _lifetime.Token) { Owner = window };
                try { _claudeWindow.ShowDialog(); }
                finally { _claudeWindow = null; }
                _ = ReadPassiveUsageAsync();
            }
        };
        window.SignIn = async (id, label, token) =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            return await Task.Run(() => _codex.LoginAsync(id, label, async (uri, ct) =>
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    ct.ThrowIfCancellationRequested();
                    Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                    window.BrowserOpened();
                });
            }, linked.Token), linked.Token);
        };
        window.Discover = async (home, token) =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            var result = await Task.Run(() => _codex.DiscoverAsync(home is null ? CodexHomeDiscovery.Candidates() : [home], false, linked.Token), linked.Token);
            if (result.Added > 0)
            {
                await _refresh.WaitForIdleAsync().WaitAsync(linked.Token);
                await Task.Run(() => _codex.RefreshManuallyAsync(linked.Token), linked.Token);
            }
            return result;
        };
        window.Bind(_codex.Accounts, UsageAccountOverview.Create(_codex.Accounts, _codex.SelectedId, _settings.UsagePeriod).SelectedId);
        window.Closed += (_, _) => _accountsWindow = null;
        window.ShowDialog();
    }

    private void PlaceFlyout(FlyoutWindow flyout)
    {
        if (FlyoutWindowState.UseSavedPosition(_settings.FlyoutPositionConfigured))
        {
            flyout.RestorePosition(_settings.FlyoutLeft, _settings.FlyoutTop);
            return;
        }

        flyout.PlaceNearTaskbar();
    }

    private void OpenLogs()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = _log.DirectoryPath,
            UseShellExecute = true
        });
    }

    private void ShowWidget()
    {
        if (IsExiting) return;
        _settings.FloatingWidgetEnabled = true;
        _settings.DisplayMode = DisplayMode.TrayAndWidget;
        _settingsStore.Save(_settings);
        ApplyWidget();
    }

    // The shortcut is registered only while its setting is on; a combination another program
    // already owns is reported once instead of failing silently.
    private void ApplyHotkey()
    {
        try
        {
            if (_hotkey.Apply(_settings.GlobalHotkeyEnabled)) return;
            _log.Warn("Global shortcut could not be registered");
            _tray.Balloon(UiText.ProductName, UiText.T(
                $"{GlobalHotkey.DisplayText} is already used by another program, so it cannot open CycleArc.",
                $"{GlobalHotkey.DisplayText}을(를) 다른 프로그램이 사용 중이라 CycleArc를 열 수 없습니다."));
        }
        catch (Exception ex) { _log.Error("Global shortcut could not be applied", ex); }
    }

    // Tray widget options save and apply like the same switches in Settings.
    private void ChangeWidgetOption(Action change)
    {
        if (IsExiting) return;
        change();
        _settingsStore.Save(_settings);
        ApplyWidget();
    }

    private void CloseWidget()
    {
        _settings.FloatingWidgetEnabled = false;
        _settings.DisplayMode = DisplayMode.TrayOnly;
        _settingsStore.Save(_settings);
        ApplyWidget();
    }

    private void ApplyWidget() => ApplyWidgetCore(false);
    private void ApplyWidgetWithReset() => ApplyWidgetCore(true);

    private void ApplyWidgetCore(bool recreateWidget)
    {
        _widgetController ??= new FloatingWidgetController(widget =>
        {
            widget.Moved += (left, top) =>
            {
                if (IsExiting || !ReferenceEquals(_widgetController?.CurrentWindow, widget)) return;
                _settings.WidgetLeft = left;
                _settings.WidgetTop = top;
                _settings.WidgetHorizontalAnchor = widget.EdgeAnchors.Horizontal;
                _settings.WidgetVerticalAnchor = widget.EdgeAnchors.Vertical;
                if (widget.PixelPosition is { } pixels)
                {
                    _settings.WidgetPixelLeft = pixels.X;
                    _settings.WidgetPixelTop = pixels.Y;
                }
                _settingsStore.Save(_settings);
            };
            // Clicking a module reuses the shared selection, so tray and detail follow it.
            // It never triggers a login or an extra usage request.
            widget.AccountSelected += id => _codex.Select(id);
            widget.FlyoutRequested += ShowMain;
            widget.SettingsRequested += ShowSettings;
            widget.CloseRequested += CloseWidget;
            widget.RefreshRequested += () => _ = RefreshCodexAsync();
            // Its own setting. The flyout writes FlyoutZoomPercent from its own event, so
            // neither window's scale can overwrite the other's.
            widget.ZoomChanged += percent =>
            {
                _settings.WidgetZoomPercent = percent;
                _settingsStore.Save(_settings);
            };
            widget.ContextMenuRequested += () => _tray.ShowWidgetContextMenu();
        }, _log.Info);
        var overview = UsageAccountOverview.Create(DisplayAccounts(_codex.Accounts), _codex.SelectedId, _settings.UsagePeriod);
        if (recreateWidget)
            _widgetController.Recreate(_settings, overview);
        else
            _widgetController.Update(_settings, overview, applySettings: true, refreshing: _refresh?.IsRefreshing == true);
    }

    private static void ApplyTheme(AppTheme theme)
    {
        var dark = theme == AppTheme.Dark
            || (theme == AppTheme.System && IsSystemDark());
        TrayController.DarkMenus = dark;
        var app = Current;
        app.Resources["BgBrush"] = new SolidColorBrush(dark ? MediaColor(20, 20, 20) : MediaColor(245, 247, 250));
        app.Resources["CardBrush"] = new SolidColorBrush(dark ? MediaColor(30, 30, 30) : MediaColor(255, 255, 255));
        app.Resources["PanelBrush"] = new SolidColorBrush(dark ? MediaColor(36, 36, 36) : MediaColor(248, 249, 251));
        app.Resources["TextBrush"] = new SolidColorBrush(dark ? MediaColor(238, 238, 238) : MediaColor(23, 27, 34));
        app.Resources["MutedBrush"] = new SolidColorBrush(dark ? MediaColor(150, 150, 150) : MediaColor(90, 98, 114));
        app.Resources["StaleBrush"] = new SolidColorBrush(dark ? MediaColor(251, 191, 36) : MediaColor(146, 79, 0));
        // Accent, danger and OK also draw text and status marks, so each theme keeps them at
        // least 4.5:1 (text) or 3:1 (marks) against its cards and ground.
        app.Resources["AccentBrush"] = new SolidColorBrush(dark ? MediaColor(66, 133, 246) : MediaColor(37, 99, 235));
        app.Resources["DangerBrush"] = new SolidColorBrush(dark ? MediaColor(248, 113, 113) : MediaColor(185, 28, 28));
        app.Resources["OkBrush"] = new SolidColorBrush(dark ? MediaColor(52, 211, 153) : MediaColor(21, 128, 61));
        // Usage ring arcs only. Amber, orange and red keep distinct hues and stay visible on
        // each theme's cards; the light red is deeper than DangerBrush, which stays for text.
        app.Resources["RingCautionBrush"] = new SolidColorBrush(dark ? MediaColor(245, 158, 11) : MediaColor(217, 119, 6));
        app.Resources["RingNearLimitBrush"] = new SolidColorBrush(dark ? MediaColor(234, 88, 12) : MediaColor(194, 65, 12));
        app.Resources["RingExhaustedBrush"] = new SolidColorBrush(dark ? MediaColor(248, 113, 113) : MediaColor(220, 38, 38));
        app.Resources["LineBrush"] = new SolidColorBrush(dark ? MediaColor(51, 51, 51) : MediaColor(213, 218, 227));
        app.Resources["ControlBrush"] = new SolidColorBrush(dark ? MediaColor(42, 42, 42) : MediaColor(255, 255, 255));
        app.Resources["GhostBrush"] = new SolidColorBrush(dark ? MediaColor(42, 42, 42) : MediaColor(232, 236, 242));
        app.Resources["SelectionBrush"] = new SolidColorBrush(dark ? MediaColor(29, 78, 216) : MediaColor(191, 219, 254));
        app.Resources["DisabledBrush"] = new SolidColorBrush(dark ? MediaColor(112, 112, 112) : MediaColor(154, 163, 178));
        app.Resources["CheckBoxBackgroundBrush"] = new SolidColorBrush(dark ? MediaColor(42, 42, 42) : MediaColor(255, 255, 255));
        app.Resources["CheckBoxBorderBrush"] = new SolidColorBrush(dark ? MediaColor(150, 150, 150) : MediaColor(90, 98, 114));
        app.Resources["CheckBoxDisabledCheckedBrush"] = new SolidColorBrush(dark ? MediaColor(59, 82, 122) : MediaColor(147, 197, 253));
        app.Resources["ProviderBadgeBackgroundBrush"] = new SolidColorBrush(dark ? MediaColor(36, 53, 77) : MediaColor(229, 238, 255));
        app.Resources["ProviderBadgeBorderBrush"] = new SolidColorBrush(dark ? MediaColor(54, 84, 123) : MediaColor(172, 195, 228));
        app.Resources["ProviderBadgeTextBrush"] = new SolidColorBrush(dark ? MediaColor(217, 231, 255) : MediaColor(36, 74, 128));
        // Widget account surfaces lift the dark ground and shade the light one, one small step
        // each from rest to hover to selected; translucent so the widget opacity still applies.
        app.Resources["WidgetModuleHoverBrush"] = new SolidColorBrush(dark ? Color.FromArgb(11, 200, 200, 200) : Color.FromArgb(8, 15, 30, 60));
        app.Resources["WidgetModuleSelectedBrush"] = new SolidColorBrush(dark ? Color.FromArgb(20, 200, 200, 200) : Color.FromArgb(15, 15, 30, 60));
        app.Resources["WidgetModuleSelectedHoverBrush"] = new SolidColorBrush(dark ? Color.FromArgb(28, 200, 200, 200) : Color.FromArgb(21, 15, 30, 60));
    }

    private void OnSystemThemeChanged()
    {
        if (IsExiting) return;
        // Tray contrast follows Windows even when the app theme is fixed.
        _tray?.InvalidateTaskbarTheme();
        if (_settings.Theme == AppTheme.System) ApplyTheme(AppTheme.System);
        RefreshSnapshot();
    }

    private void OnDisplayChanged()
    {
        if (IsExiting) return;
        _widgetController?.RecoverAfterEnvironmentChange();
        _flyout?.RefreshWorkArea();
    }

    private void OnDesktopRestored()
    {
        if (!IsExiting) _widgetController?.RecoverAfterEnvironmentChange();
    }

    private static Color MediaColor(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return true;
        }
    }

    private async void ExitApp()
    {
        if (IsExiting) return;
        IsExiting = true;
        try
        {
            RunExitCleanup(() => _widgetController?.Dispose(), "Widget shutdown failed");
            RunExitCleanup(() => _environment?.Dispose(), "Environment monitor shutdown failed");
            RunExitCleanup(_codexTimer.Stop, "Codex timer shutdown failed");
            RunExitCleanup(_displayTimer.Stop, "Display timer shutdown failed");
            RunExitCleanup(_passiveTimer.Stop, "Passive timer shutdown failed");
            RunExitCleanup(_updateTimer.Stop, "Update timer shutdown failed");
            RunExitCleanup(_lifetime.Cancel, "Lifetime cancellation failed");
            RunExitCleanup(() => _accountsWindow?.CancelOperation(), "Account cancellation failed");
            RunExitCleanup(() => _claudeWindow?.CancelOperation(), "Claude cancellation failed");
            RunExitCleanup(() => _flyout?.Hide(), "Popup shutdown failed");
            // Let the existing bounded client stop and reap its app-server process.
            await Task.WhenAll(_refresh.WaitForIdleAsync(), _creditUseTask, _discoveryTask, _passiveTask, _claudeIdentityTask, _updateTask, _updateWindowTask, _historyTask,
                _cursorHookSync?.Completion ?? Task.CompletedTask,
                _claudeWindow?.ActiveOperation ?? Task.CompletedTask,
                _accountsWindow?.ActiveOperation ?? Task.CompletedTask).WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch (OperationCanceledException) { }
        catch (TimeoutException) { LogExitFailure("App shutdown wait timed out"); }
        catch (Exception ex) { LogExitFailure("App shutdown wait failed", ex); }
        finally
        {
            try
            {
                RunExitCleanup(() => _codex?.Dispose(), "Account service shutdown failed");
                RunExitCleanup(_hotkey.Dispose, "Hotkey release failed");
                RunExitCleanup(() => _tray?.Dispose(), "Tray shutdown failed");
            }
            finally { Shutdown(); }
        }
    }

    private void RunExitCleanup(Action cleanup, string failure)
    {
        try { cleanup(); }
        catch (Exception ex) { LogExitFailure(failure, ex); }
    }

    private void LogExitFailure(string message, Exception? error = null)
    {
        try { _log?.Error(message, error); }
        catch { /* A log write failure must not prevent process shutdown. */ }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        RunExitCleanup(() => _widgetController?.Dispose(), "Widget shutdown failed");
        RunExitCleanup(() => _environment?.Dispose(), "Environment monitor shutdown failed");
        RunExitCleanup(() => _codex?.Dispose(), "Account service shutdown failed");
        RunExitCleanup(() => _instanceServer?.DisposeAsync().AsTask().GetAwaiter().GetResult(), "Desktop IPC shutdown failed");
        RunExitCleanup(() => InstanceLease?.Dispose(), "Single-instance mutex release failed");
        InstanceLease = null;
        base.OnExit(e);
    }
}
