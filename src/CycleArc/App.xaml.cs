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
        UsageDisplay.SetBasis(_settings.UsageDisplayBasis);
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
            _settingsWindow?.SyncOutsideChanges();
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
            _settings.WidgetClickThrough, _settings.WidgetAlwaysOnTop, _settings.WidgetMini);
        _tray.WidgetMiniToggled += enabled => ChangeWidgetOption(() => _settings.WidgetMini = enabled);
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
            // An expired Cursor or Claude Desktop session is re-checked once that app itself has
            // renewed it. Until the local file stamp changes this reads no token and sends no request.
            // A locked screen holds these back too; the first tick after unlocking runs them.
            var locked = WindowsSession.IsLocked();
            if (!IsExiting && !locked && _cursorSessionTask.IsCompleted) _cursorSessionTask = CheckRenewedCursorSessionsAsync();
            if (!IsExiting && !locked && _claudeSessionTask.IsCompleted) _claudeSessionTask = CheckRenewedClaudeSessionsAsync();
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
            await Task.WhenAll(_refresh.WaitForIdleAsync(), _creditUseTask, _discoveryTask, _passiveTask, _cursorSessionTask, _claudeSessionTask, _claudeIdentityTask, _updateTask, _updateWindowTask, _historyTask,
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
