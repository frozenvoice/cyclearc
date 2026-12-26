using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Media;
using Microsoft.Win32;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc;

public partial class App
{
    // The tray icon, the shortcut and the shown account in either widget all end here.
    private void ToggleFlyout()
    {
        EnsureFlyout();
        var visible = _flyout!.IsVisible && _flyout.WindowState != WindowState.Minimized;
        switch (FlyoutWindowState.Toggle(visible, visible && WindowCover.IsCoveredByAnotherApp(_flyout),
            _flyout.IsActive, _flyoutDeactivatedAt, DateTimeOffset.Now))
        {
            case FlyoutToggleAction.Hide:
                _flyout.Hide();
                return;
            case FlyoutToggleAction.BringToFront:
                // Open but covered by another window: show it rather than hide it unseen.
                _flyout.RefreshWorkArea();
                break;
        }
        ShowMain();
    }

    private void OpenFlyout()
    {
        _flyout!.ApplyWindowSettings(_settings);
        // The only bind before showing: the first frame has the current accounts and state.
        RefreshSnapshotCore(bindHiddenFlyout: true);
        _flyout.Show();
        PlaceFlyout(_flyout);
        _flyout.Activate();
        if (_codex.ShouldRefresh(DateTimeOffset.Now, RefreshInterval))
            _ = RefreshCodexAsync(automatic: true);
    }

    private void EnsureFlyout()
    {
        if (_flyout is not null) return;
        _flyout = new FlyoutWindow();
        // Recorded only to tell a click made while using the popup from one on a covered popup;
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
        _flyout.AccountRecoveryRequested += id =>
        {
            if (IsExiting || !_codex.Accounts.Any(a => a.Profile.Id == id)) return;
            ShowAccounts();
            _accountsWindow?.ShowConnectionOptions(id);
        };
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
        OpenFlyout();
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
        // Account management opened from here stays above this window but outlives it: closing an
        // owner closes what it owns, even while a sign-in is running.
        window.Closing += (_, e) =>
        {
            if (!e.Cancel && !IsExiting && _accountsWindow is { } accounts && ReferenceEquals(accounts.Owner, window)) accounts.Owner = null;
        };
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
            if (window.RefreshIntervalChanged) ApplyRefreshSchedule();
            // Disabling clears the live anchors before theme/layout callbacks can save them again.
            _flyout?.ApplyEdgeSnapSettings(settings);
            _widgetController?.CurrentWindow?.ApplyEdgeSnapSettings(settings);
            UiText.SetLanguage(settings.UiLanguage);
            UsageDisplay.SetBasis(settings.UsageDisplayBasis);
            ApplyTheme(settings.Theme);
            StartupConsent.ApplyIfPermitted(new WindowsStartupService(), settings);
            ApplyHotkey();
            _tray.RebuildMenu(settings.StartWithWindows);
            _flyout?.ApplyWindowSettings(settings);
            if (window.ResetWidgetPositionOnSave) ApplyWidgetWithReset();
            else ApplyWidget();
            RefreshSnapshot();
            if (window.CodexPathChanged) _ = RefreshChangedPathAsync(window.RefreshIntervalChanged);
            else if (window.RefreshIntervalChanged) _ = RefreshCodexAsync(automatic: true);
        };
        window.OpenLogsRequested += OpenLogs;
        // Not a dialog: that would disable the widget and popup for as long as this window is open.
        window.Show();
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
        if (_accountsWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var window = new AccountsWindow();
        _accountsWindow = window;
        if (owner is not null) window.Owner = owner;
        else if (_flyout?.IsVisible == true) window.Owner = _flyout;
        else window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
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
        window.Show();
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
        _settingsWindow?.SyncOutsideChanges();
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
                $"Another app uses {GlobalHotkey.DisplayText}. Click to open shortcut settings.",
                $"다른 프로그램에서 {GlobalHotkey.DisplayText} 단축키를 사용 중입니다. 클릭하면 단축키 설정을 엽니다."),
                () =>
                {
                    if (IsExiting) return;
                    ShowSettings();
                    _settingsWindow?.ShowHotkeySetting();
                });
        }
        catch (Exception ex) { _log.Error("Global shortcut could not be applied", ex); }
    }

    // Tray widget options save and apply like the same switches in Settings.
    private void ChangeWidgetOption(Action change)
    {
        if (IsExiting) return;
        change();
        _settingsStore.Save(_settings);
        _settingsWindow?.SyncOutsideChanges();
        ApplyWidget();
    }

    private void CloseWidget()
    {
        _settings.FloatingWidgetEnabled = false;
        _settings.DisplayMode = DisplayMode.TrayOnly;
        _settingsStore.Save(_settings);
        _settingsWindow?.SyncOutsideChanges();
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
            widget.FlyoutToggleRequested += ToggleFlyout;
            widget.FlyoutFocusRequested += () => { if (_flyout?.IsVisible == true) _flyout.Activate(); };
            widget.FullWidgetRequested += () => ChangeWidgetOption(() => _settings.WidgetMini = false);
            widget.MiniWidgetRequested += () => ChangeWidgetOption(() => _settings.WidgetMini = true);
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
        app.Resources["SwitcherBrush"] = new SolidColorBrush(dark ? MediaColor(31, 31, 31) : MediaColor(232, 236, 242));
        app.Resources["SwitcherSelectedBrush"] = new SolidColorBrush(dark ? MediaColor(48, 48, 48) : MediaColor(255, 255, 255));
        app.Resources["SwitcherTrackBrush"] = new SolidColorBrush(dark ? MediaColor(82, 82, 82) : MediaColor(198, 205, 217));
        app.Resources["NearLimitTextBrush"] = new SolidColorBrush(dark ? MediaColor(251, 146, 60) : MediaColor(154, 52, 18));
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
        if (IsExiting) return;
        _widgetController?.RecoverAfterEnvironmentChange();
        _ = RefreshAfterReturnAsync();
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
}
