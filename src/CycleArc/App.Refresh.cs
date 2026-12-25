using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc;

public partial class App
{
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
    private Task _claudeSessionTask = Task.CompletedTask;

    private async Task CheckRenewedCursorSessionsAsync()
    {
        try { await Task.Run(() => _codex.RefreshRenewedCursorSessionsAsync(_lifetime.Token), _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch { _log.Warn("Cursor session renewal check failed"); }
    }

    private async Task CheckRenewedClaudeSessionsAsync()
    {
        try { await Task.Run(() => _codex.RefreshRenewedClaudeSessionsAsync(_lifetime.Token), _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch { _log.Warn("Claude session renewal check failed"); }
    }

    private async Task RefreshCodexAsync(bool automatic = false)
    {
        if (IsExiting) return;
        var interval = _codexTimer.Interval;
        // Nobody sees a locked screen, so scheduled checks wait for the return.
        if (automatic && (WindowsSession.IsLocked() || !_codex.ShouldRefresh(DateTimeOffset.Now, interval))) return;
        try { await Task.Run(() => automatic ? _codex.RefreshAutomaticallyAsync(interval, _lifetime.Token)
            : _codex.RefreshManuallyAsync(_lifetime.Token), _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log.Error("Codex refresh failed", ex); }
    }

    // After unlocking or waking: a moment for Windows to finish the switch and reconnect, then the
    // check that was held back, if one is due. A resume that is still locked is skipped again.
    private async Task RefreshAfterReturnAsync()
    {
        try { await Task.Delay(TimeSpan.FromSeconds(3), _lifetime.Token); }
        catch (OperationCanceledException) { return; }
        await RefreshCodexAsync(automatic: true);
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
            new UsageAlertOptions(_settings.UsageAlertNearLimitPercent, _settings.UsageAlertRestoredEnabled,
                _settings.UsageAlertPaceEnabled));
        if (marks.Count != _settings.UsageAlertMarks.Count
            || marks.Any(pair => !_settings.UsageAlertMarks.TryGetValue(pair.Key, out var value) || value != pair.Value))
        {
            _settings.UsageAlertMarks = marks;
            try { _settingsStore.Save(_settings); }
            catch (Exception ex) { _log.Error("Usage alert marks could not be saved", ex); }
        }
        return alerts.Count == 0 || IsExiting ? null : UsageAlerts.Summary(alerts);
    }
}
