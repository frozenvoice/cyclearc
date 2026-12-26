using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Monitoring;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>
/// Compact widget modules, comparable account suggestions and the trends CSV export, in the
/// production windows with synthetic accounts.
/// </summary>
internal static class AccountFeatureUiChecks
{
    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previous = UiText.Language;
        var now = DateTimeOffset.UtcNow;
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                applyTheme.Invoke(null, [theme]);
                var accounts = new[] { Codex("busy", "Busy · Codex 업무", 92, now), Codex("free", "Free · Codex 개인", 15, now), Codex("mid", "Mid", 60, now) };
                var stem = directory is null ? null : Path.Combine(directory,
                    $"compact-widget-{(language == UiLanguage.Korean ? "ko" : "en")}-{theme.ToString().ToLowerInvariant()}");
                CheckCompactWidget(accounts, stem);
                CheckRecommendation(accounts, now, directory, theme);
                CheckRecovery(accounts);
            }
            CheckCsvExport(now);
        }
        finally { UiText.SetLanguage(previous); }
        Console.WriteLine("PASS: compact widget, comparable account recommendations, profile recovery and trends CSV in EN/KO Dark/Light.");
    }

    private static CodexAccountView Codex(string id, string label, double used, DateTimeOffset now)
    {
        var sample = UsageCreditUiChecks.Sample(UsageProviderId.Codex, "normal");
        return sample with
        {
            Profile = sample.Profile with { Id = id, Label = label },
            Snapshot = sample.Snapshot with
            {
                LastSuccessfulRefresh = now, LastAttemptedRefresh = now,
                Windows = [new("weekly", used, 10080, now.AddDays(3), CodexWindowKind.Weekly) { IsEnabled = true }]
            },
            IsConnected = true
        };
    }

    private static void CheckCompactWidget(CodexAccountView[] accounts, string? stem)
    {
        var widget = new FloatingWidget();
        try
        {
            widget.Apply(new AppSettings { WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40 });
            widget.BindAccounts(accounts, "busy", workAreas: WidgetFixture.Desktop);
            WidgetFixture.RenderWidget(widget, null);
            var normalWidth = widget.LastLayout!.Width;
            widget.Apply(new AppSettings { WidgetCompact = true, WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40 });
            widget.BindAccounts(accounts, "busy", workAreas: WidgetFixture.Desktop);
            WidgetFixture.RenderWidget(widget, stem is null ? null : stem + ".png");
            Check(widget.Modules.All(module => module.IsCompact && Math.Abs(module.Width - WidgetGridLayout.CompactModuleWidth) < 0.01),
                "Compact did not reach every module.");
            Check(widget.LastLayout!.Width < normalWidth, "Compact modules did not make the widget narrower.");
            foreach (var module in widget.Modules)
            {
                Check(module.RingValueText.ActualWidth > 0 && module.NameText.ActualWidth > 0, "A compact module lost its name or ring.");
                Check(module.RingTargetText.Visibility == Visibility.Visible && module.RingTargetText.Text.Length > 0,
                    "A compact module does not name its ring's period.");
                Check(module.Badge.Visibility == Visibility.Collapsed && module.FinancialSummary.Visibility == Visibility.Collapsed,
                    "A compact module still shows the badge or summary.");
                Check(module.NameText.ActualWidth <= module.ActualWidth, "A compact module's name escapes it.");
            }
            widget.Apply(new AppSettings { WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40 });
            widget.BindAccounts(accounts, "busy", workAreas: WidgetFixture.Desktop);
            WidgetFixture.RenderWidget(widget, null);
            Check(widget.Modules.All(module => !module.IsCompact) && Math.Abs(widget.LastLayout!.Width - normalWidth) < 1,
                "Turning compact off did not restore the normal modules.");
        }
        finally { widget.Close(); }
    }

    private static void CheckRecommendation(CodexAccountView[] accounts, DateTimeOffset now, string? directory, AppTheme theme)
    {
        var flyout = new FlyoutWindow();
        try
        {
            var selected = new List<string>();
            flyout.AccountSelected += selected.Add;
            flyout.BindAccounts(accounts, "busy", false);
            AccountUiChecks.Render(flyout, 440, null, null);
            var button = (Button)flyout.FindName("RecommendationButton");
            Check(button.Visibility == Visibility.Visible && ((string)button.Content).Contains("Free", StringComparison.Ordinal),
                "The popup does not suggest the Codex account with the most room.");
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(selected.SequenceEqual(["free"]), "Choosing the suggestion did not select that account.");
            flyout.BindAccounts(accounts, "free", false);
            Check(button.Visibility == Visibility.Collapsed, "The popup suggests switching away from the best account.");
            var blocked = accounts[1] with { Snapshot = accounts[1].Snapshot with
                { OrdinaryUsageAllowed = false, RateLimitReachedType = "rate_limit_reached" } };
            flyout.BindAccounts([accounts[0], blocked], "busy", false);
            Check(button.Visibility == Visibility.Collapsed, "An explicitly blocked account was recommended.");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(selected.Count == 1, "A hidden recommendation kept its old target.");
            flyout.BindAccounts([accounts[0], blocked, accounts[2]], "busy", false);
            Check(button.Visibility == Visibility.Visible && ((string)button.Content).Contains("Mid")
                && ((string)button.Content).Contains(CodexDisplayFormatting.DurationLabel(10080)),
                "A blocked account hid the next eligible peer, or the suggestion omitted its period.");

            // The five-hour number is still meaningful when the weekly limit stops the account.
            var first = accounts[0] with { Profile = accounts[0].Profile with { Label = UiText.T("Account A", "계정 A") },
                Snapshot = accounts[0].Snapshot with { UsageCredits = null,
                    Windows = [new("codex", 70, 300, now.AddHours(2), CodexWindowKind.FiveHour)] } };
            var second = blocked with { Profile = blocked.Profile with { Label = UiText.T("Account B", "계정 B") },
                Snapshot = blocked.Snapshot with { UsageCredits = null,
                    Windows = [new("codex", 10, 300, now.AddHours(2), CodexWindowKind.FiveHour),
                        new("codex", 100, 10080, now.AddDays(3), CodexWindowKind.Weekly)] } };
            flyout.BindAccounts([first, second], second.Profile.Id, false);
            AccountUiChecks.Render(flyout, 440, null, null);
            var restriction = (TextBlock)flyout.FindName("CodexStatusText");
            Check(restriction.Visibility == Visibility.Visible && restriction.Text.Contains(UiText.T("Ordinary usage limited", "일반 사용 제한"))
                && flyout.Pace is null, "The selected account appeared usable despite a confirmed stop.");
            if (directory is not null)
                DocumentationScreenshots.Save(flyout, Path.Combine(directory, $"account-restricted-{UiText.Language}-{theme}.png"), 440, null);
            flyout.BindAccounts([first, second], first.Profile.Id, false);
            Check(restriction.Visibility == Visibility.Collapsed && button.Visibility == Visibility.Collapsed,
                "Rebinding leaked the restriction or suggested a blocked account.");
        }
        finally { flyout.Close(); }
    }

    private static void CheckRecovery(CodexAccountView[] accounts)
    {
        var flyout = new FlyoutWindow();
        var manage = new AccountsWindow();
        try
        {
            var calls = new List<string>();
            flyout.AccountRecoveryRequested += id => { calls.Add(id); manage.ShowConnectionOptions(id); };
            manage.SelectAccount = _ => throw new InvalidOperationException("Recovery must not switch accounts.");
            var button = (Button)flyout.FindName("AccountRecoveryButton");
            foreach (var (provider, failure, tag) in new[]
            {
                (UsageProviderId.Claude, "claude-auth-required", "ConfigureClaude"),
                (UsageProviderId.Claude, "claude-live-auth-required", "ConfigureClaude"),
                (UsageProviderId.Cursor, "cursor-live-auth-required", "ReconnectCursor"),
                (UsageProviderId.Codex, "codex-identity-mismatch", "ReconnectCodex")
            })
            {
                var broken = accounts[1] with
                {
                    Profile = accounts[1].Profile with { Provider = provider },
                    Snapshot = CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable, failure) with { Provider = provider }
                };
                var all = new[] { accounts[0], broken, accounts[2] };
                manage.Bind(all, "busy");
                manage.ShowConnectionOptions("busy");
                flyout.BindAccounts(all, "free", false);
                AccountUiChecks.Render(flyout, 440, null, null);
                Check(button.Visibility == Visibility.Visible && button.ActualHeight >= 30
                    && button.Content.ToString() == UiText.T("Open account settings", "계정 관리 열기"),
                    $"{failure}: no accessible profile recovery action.");
                calls.Clear();
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                AccountUiChecks.Render(manage, 520, null, null);
                var rows = ((ItemsControl)manage.FindName("AccountRows")).Items.Cast<StackPanel>().ToArray();
                Check(calls.SequenceEqual(["free"]) && rows[1].Children[1].Visibility == Visibility.Visible
                    && rows[0].Children[1].Visibility == Visibility.Collapsed
                    && AccountUiChecks.Descendants<Button>(rows[1]).Any(b => Equals(b.Tag, tag)),
                    $"{failure}: connection options opened for the wrong profile.");
            }
            var waiting = accounts[1] with
            {
                Profile = accounts[1].Profile with { Provider = UsageProviderId.Claude },
                Snapshot = CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable, "claude-connected-waiting")
                    with { Provider = UsageProviderId.Claude }
            };
            flyout.BindAccounts([waiting], "free", false);
            Check(button.Visibility == Visibility.Collapsed, "Waiting for usage is not a login error.");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(calls.Count == 1, "An obsolete recovery action kept its old target.");
        }
        finally { manage.Close(); flyout.Close(); }
    }

    private static void CheckCsvExport(DateTimeOffset now)
    {
        var flyout = new FlyoutWindow();
        var file = Path.Combine(Path.GetTempPath(), "cyclearc-export-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            var account = Codex("busy", "Busy", 50, now);
            flyout.HistoryReader = (_, _) => new(
                [new(now.AddHours(-1), "w", "Weekly", UsageHistoryMetric.UsagePercent, 40, "%", UsageHistorySource.CodexAppServer, null, UsageHistoryDiscontinuity.None),
                 new(now, "w", "Weekly", UsageHistoryMetric.UsagePercent, 50, "%", UsageHistorySource.CodexAppServer, null, UsageHistoryDiscontinuity.None)],
                [], now.AddHours(-1));
            flyout.BindAccounts([account], "busy", false);
            AccountUiChecks.Render(flyout, 440, null, null);
            var panel = (UsageHistoryPanel)((StackPanel)flyout.FindName("HistoryHost")).Children[0];
            panel.ChooseExportPathForTest = () => file;
            panel.IsExpanded = true;
            for (var i = 0; i < 20 && !AccountUiChecks.Descendants<Button>(panel).Any(b => b.IsVisible); i++)
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
                    new Action(() => frame.Continue = false));
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                AccountUiChecks.Render(flyout, 440, null, null);
                Thread.Sleep(5);
            }
            var export = AccountUiChecks.Descendants<Button>(panel).Single(b => (string)b.Content == UiText.T("Export CSV…", "CSV로 내보내기…"));
            Check(export.Visibility == Visibility.Visible, "Export is hidden although measurements are shown.");
            export.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var text = File.ReadAllText(file);
            Check(text.StartsWith(UsageHistoryCsv.Header, StringComparison.Ordinal) && text.Contains(",50,%,", StringComparison.Ordinal)
                && !text.Contains("busy", StringComparison.Ordinal), "The CSV is missing measurements or includes the account identity.");
        }
        finally
        {
            flyout.Close();
            if (File.Exists(file)) File.Delete(file);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
