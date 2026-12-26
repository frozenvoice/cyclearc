using CycleArc.Codex;
using CycleArc.Monitoring;
using System.IO;

namespace CycleArc;

public partial class App
{
    private UsageHistoryStore? _history;
    private Task _historyTask = Task.CompletedTask;
    private DateTimeOffset _lastHistoryQueued;
    private void QueueHistory(IReadOnlyList<CodexAccountView> accounts)
    {
        var now = DateTimeOffset.UtcNow;
        if (_history is null || !_historyTask.IsCompleted || now - _lastHistoryQueued < TimeSpan.FromMinutes(1)) return;
        _lastHistoryQueued = now;
        // Immutable projected measurements only; no account home, label, email or credentials are serialized.
        _historyTask = Task.Run(() =>
        {
            try { _history.Record(accounts, now); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { _log.Warn("Usage history storage unavailable"); }
        });
    }

    private void NotifyAccountAlerts(IReadOnlyList<CodexAccountView> accounts)
    {
        if (!AccountAlertNotice.Deliver(accounts, _settings, DateTimeOffset.UtcNow,
            () => IsExiting || WindowsSession.IsLocked(),
            (title, body, profileId) => _tray.Balloon(title, body, () =>
            {
                if (IsExiting) return;
                _codex.Select(profileId);
                ShowMain();
            }))) return;
        try { _settingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { _log.Warn("Account alert marks could not be saved"); }
    }
}
