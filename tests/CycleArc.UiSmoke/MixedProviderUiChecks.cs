using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using System.Threading;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

internal static class MixedProviderUiChecks
{
    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var count = 0;
        foreach (var language in Enum.GetValues<UiLanguage>())
        foreach (var theme in Enum.GetValues<AppTheme>())
        {
            UiText.SetLanguage(language);
            applyTheme.Invoke(null, [theme]);
            var accounts = Fixtures();
            CheckConnectionErrors(accounts[1].Profile, language, theme, directory);
            var flyout = new FlyoutWindow();
            flyout.ShowDetails(true);
            var widget = new FloatingWidget();
            var manager = new AccountsWindow();
            var connection = new FakeConnection(accounts[1].Profile.Id);
            var guide = new ClaudeConnectionWindow(accounts[1].Profile, @"C:\Synthetic CycleArc\CycleArc.exe", connection);
            try
            {
                foreach (var selected in accounts)
                {
                    foreach (var zoom in new[] { 80, 100, 150 })
                    {
                        flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = zoom });
                        flyout.BindAccounts(accounts, selected.Profile.Id, false);
                        AccountUiChecks.Render(flyout, 440 * zoom / 100d, null,
                            directory is not null && selected == accounts[2] && zoom == 100
                                ? Path.Combine(directory, $"mixed-{language}-{theme}.png") : null);
                        CheckFlyoutBadges(flyout, accounts, selected);
                        Check(((FrameworkElement)flyout.FindName("ResetCreditsLink")).Visibility ==
                            (selected.Profile.Provider is UsageProviderId.Codex or UsageProviderId.Claude ? Visibility.Visible : Visibility.Collapsed),
                            "Reset inventory card crossed providers.");
                        Check(((Button)flyout.FindName("ClaudeUsagePageButton")).Visibility ==
                            (selected.Profile.Provider == UsageProviderId.Claude ? Visibility.Visible : Visibility.Collapsed),
                            "Read-only Claude usage page action crossed providers.");
                        Check(flyout.FindName("ClaudeResetUsageButton") is null,
                            "The reset card repeats the usage page action that the Claude card already has.");
                        if (selected.Profile.Provider != UsageProviderId.Codex)
                            Check(!AccountUiChecks.Descendants<Button>((ItemsControl)flyout.FindName("CreditExpiryRows"))
                                .Any(button => button.Content?.ToString() == UiText.T("Use reset", "리셋권 사용")),
                                "Codex redemption action crossed providers.");
                        Check(((TextBlock)flyout.FindName("CodexRingValueText")).Text ==
                            CodexRingPresentation.From(selected.Snapshot).RemainingValueText, "Selected provider values differ from its snapshot.");
                        var isClaude = selected.Profile.Provider == UsageProviderId.Claude;
                        Check(((FrameworkElement)flyout.FindName("ClaudeUsageHeader")).Visibility ==
                            (isClaude ? Visibility.Visible : Visibility.Collapsed), "Shared subscription context crossed providers.");
                        var usagePage = (Button)flyout.FindName("ClaudeUsagePageButton");
                        Check(usagePage.Visibility == (isClaude ? Visibility.Visible : Visibility.Collapsed), "Usage page action crossed providers.");
                        if (isClaude)
                        {
                            Check(((TextBlock)flyout.FindName("ClaudeUsageTitle")).Text == ClaudeUsagePresentation.Title
                                && ((TextBlock)flyout.FindName("ClaudeUsageScope")).Text == ClaudeUsagePresentation.SharedScope,
                                "Claude quota is not identified as a shared subscription.");
                            Check(((TextBlock)flyout.FindName("CodexStatusText")).Visibility == Visibility.Visible,
                                "Recent Claude values hide their receipt limitation.");
                            CheckStaleText((TextBlock)flyout.FindName("CodexStatusText"), selected.Snapshot);
                            var ringColor = ((SolidColorBrush)((System.Windows.Shapes.Path)flyout.FindName("CodexRingArcPath")).Stroke).Color;
                            var expectedRing = (SolidColorBrush)Application.Current.FindResource(
                                UsageRingBands.ArcBrushKey(CodexRingPresentation.From(selected.Snapshot).Band));
                            Check(ringColor == expectedRing.Color, "Claude ring does not reflect its usage band.");
                            string? opened = null;
                            var refreshed = false;
                            void Refreshed() => refreshed = true;
                            typeof(FlyoutWindow).GetProperty("OpenExternalForTest", BindingFlags.Instance | BindingFlags.NonPublic)!
                                .SetValue(flyout, (Action<string>)(url => opened = url));
                            flyout.SyncRequested += Refreshed;
                            usagePage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            flyout.SyncRequested -= Refreshed;
                            Check(opened == "https://claude.ai/settings/usage" && !refreshed,
                                "Usage page action must only open the official page, without refreshing the sample.");
                            Check(((TextBlock)flyout.FindName("CodexRingValueText")).Text == CodexRingPresentation.From(selected.Snapshot).RemainingValueText,
                                "Opening the usage page altered the displayed quota.");
                        }
                        var overview = (ItemsControl)flyout.FindName("AccountOverview");
                        foreach (var button in overview.Items.Cast<Button>())
                        {
                            var account = accounts.Single(a => a.Profile.Id == (string)button.Tag);
                            if (account.Profile.Provider == UsageProviderId.Claude)
                            {
                                Check(!AccountUiChecks.Descendants<TextBlock>(AccountUiChecks.AccountCard(button)).Any(text => text.Text.Contains("Codex", StringComparison.Ordinal)),
                                    "Claude account rows contain a Codex label.");
                                var texts = AccountUiChecks.Descendants<TextBlock>(AccountUiChecks.AccountCard(button)).ToArray();
                                CheckStaleText(texts.Single(text => text.Text == CycleArcPresentation.StatusLabel(account.Snapshot)), account.Snapshot);
                                Check(texts.Any(text => text.Text == ClaudeUsagePresentation.ReceiptLabel(account.Snapshot) + " "
                                        + CodexDisplayFormatting.ResetStamp(account.Snapshot.LastSuccessfulRefresh)
                                        && text.ToolTip as string == ClaudeUsagePresentation.LastReceivedText(account.Snapshot)),
                                    "Claude account card hides the last receipt time or its full date.");
                            }
                        }
                        count++;
                    }
                    WidgetFixture.BindOne(widget, selected);
                    WidgetFixture.RenderWidget(widget, directory is not null && selected == accounts[2]
                        ? Path.Combine(directory, $"claude-widget-{language}-{theme}.png") : null);
                    CheckBadges(widget, [selected.Profile.Provider]);
                    var module = WidgetFixture.Module(widget);
                    Check(module.NameText.Text == selected.DisplayName, "Widget lost the selected alias.");
                    if (selected.Profile.Provider == UsageProviderId.Claude)
                    {
                        Check(module.ToolTip!.ToString()!.Contains(ClaudeUsagePresentation.Title)
                            && module.ToolTip!.ToString()!.Contains(ClaudeUsagePresentation.SharedScope), "Claude widget hides the shared subscription scope.");
                        Check(module.StatusText.Visibility == Visibility.Visible,
                            "Claude widget hides receipt status.");
                        CheckWidgetStatus(module, selected.Snapshot,
                            warning: selected.Snapshot.Status == CodexQuotaStatus.Stale,
                            expectedSummary: selected.Snapshot.Status == CodexQuotaStatus.Stale
                                ? UiText.T("Data unreadable", "데이터 확인 불가") : UiText.T("Received", "수신됨"));
                        // The compact widget keeps the exact receipt stamp in the module tooltip.
                        Check(module.ToolTip!.ToString()!.Contains(ClaudeUsagePresentation.LastReceivedText(selected.Snapshot)),
                            "Claude widget hides the last receipt date/time.");
                    }
                    if (selected.Snapshot.Status == CodexQuotaStatus.Stale)
                        Check(module.StatusText.Visibility == Visibility.Visible
                            && module.Model!.IsStale
                            && ((SolidColorBrush)module.RingValueText.Foreground).Color
                                == ((SolidColorBrush)Application.Current.FindResource("TextBrush")).Color,
                            "Claude widget quota text is colored by its stale warning.");
                    count++;
                }
                // An unchanged older receipt remains neutral; only a concrete failure raises attention.
                flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = 100 });
                var idle = accounts[1];
                Check(idle.Snapshot.Status == CodexQuotaStatus.Available
                    && DateTimeOffset.Now - idle.Snapshot.LastSuccessfulRefresh > TimeSpan.FromMinutes(5),
                    "Idle Claude fixture did not pass through the provider's receipt policy.");
                flyout.BindAccounts([accounts[0], idle], idle.Profile.Id, false);
                AccountUiChecks.Render(flyout, 440, null, directory is null ? null
                    : Path.Combine(directory, $"claude-idle-{language}-{theme}.png"));
                Check(FlyoutHeaderChecks.Status(flyout) == UiText.T("Received", "수신값 포함"),
                    "Idle Claude receipt unnecessarily raises attention.");
                CheckStaleText((TextBlock)flyout.FindName("CodexStatusText"), idle.Snapshot);
                var idleCard = ((ItemsControl)flyout.FindName("AccountOverview")).Items.Cast<Button>().Last();
                CheckStaleText(AccountUiChecks.Descendants<TextBlock>(AccountUiChecks.AccountCard(idleCard)).Single(text =>
                    text.Text == CycleArcPresentation.StatusLabel(idle.Snapshot)), idle.Snapshot);
                WidgetFixture.BindOne(widget, idle);
                WidgetFixture.RenderWidget(widget, directory is null ? null
                    : Path.Combine(directory, $"claude-idle-widget-{language}-{theme}.png"));
                CheckWidgetStatus(WidgetFixture.Module(widget), idle.Snapshot, warning: false,
                    expectedSummary: UiText.T("Received", "수신됨"));
                Check(!WidgetFixture.Module(widget).Model!.IsStale
                    && WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.LastReceivedText(idle.Snapshot)),
                    "Idle Claude values look stale or hide their original receipt.");
                count += 2;
                // Desktop supplies real percentages without reset timestamps. Exercise the
                // production view, source guidance and window rows in each language/theme.
                var desktop = idle with { Snapshot = idle.Snapshot with
                {
                    TechnicalDetail = "claude-desktop-history",
                    Windows = [new("five_hour", 15, 300, null, CodexWindowKind.FiveHour),
                        new("seven_day", 7, 10080, null, CodexWindowKind.Weekly)]
                } };
                flyout.BindAccounts([accounts[0], desktop], desktop.Profile.Id, false);
                AccountUiChecks.Render(flyout, 440, null, directory is null ? null
                    : Path.Combine(directory, $"claude-desktop-{language}-{theme}.png"));
                var desktopNotice = (TextBlock)flyout.FindName("CodexStatusText");
                Check(desktopNotice.Text.Contains("Desktop", StringComparison.Ordinal), "Desktop receipt hides its source.");
                var desktopRows = flyout.DetailRows
                    .Select(border => (Grid)border.Child).ToArray();
                // Desktop history never reports resets: its notice says so once instead of a
                // "Not available" reset row per limit, and no reset time is invented.
                Check(desktopRows.Length == 3, "Desktop quota and receipt rows were omitted, or empty reset rows returned.");
                string ValueAt(int index) => ((TextBlock)((StackPanel)desktopRows[index].Children[1]).Children[0]).Text;
                Check(ValueAt(0) == "15% / 85%" && ValueAt(1) == "7% / 93%",
                    "Desktop quota values were omitted or changed.");
                Check(!flyout.DetailRows.Any(border => ((TextBlock)((Grid)border.Child).Children[0]).Text == UiText.Reset)
                    && desktopNotice.Text.Contains(UiText.T("no reset times", "리셋 시각이 없습니다"), StringComparison.Ordinal),
                    "Desktop reset times were invented or their absence is not explained.");
                Check(((TextBlock)flyout.FindName("CodexRingValueText")).Text == CodexRingPresentation.From(desktop.Snapshot).RemainingValueText,
                    "Desktop quota without a reset time has no ring value.");
                WidgetFixture.BindOne(widget, desktop);
                WidgetFixture.RenderWidget(widget, null);
                Check(WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.LastReceivedText(desktop.Snapshot)),
                    "Desktop widget hides the source observation time.");
                count += 2;

                // A live server receipt is current for the refresh that fetched it.
                // Keep its wording distinct from a legacy Code/Desktop receipt.
                var live = idle with { Snapshot = idle.Snapshot with
                {
                    Status = CodexQuotaStatus.Available,
                    TechnicalDetail = ClaudeUsagePresentation.LiveDetail,
                    LastSuccessfulRefresh = DateTimeOffset.Now,
                    LastAttemptedRefresh = DateTimeOffset.Now,
                    Windows = [new("five_hour", 46, 300, DateTimeOffset.Now.AddHours(3), CodexWindowKind.FiveHour),
                        new("seven_day", 11, 10080, DateTimeOffset.Now.AddDays(4), CodexWindowKind.Weekly)]
                } };
                flyout.BindAccounts([accounts[0], live], live.Profile.Id, false);
                AccountUiChecks.Render(flyout, 440, null, directory is null ? null
                    : Path.Combine(directory, $"claude-live-{language}-{theme}.png"));
                var liveNotice = (TextBlock)flyout.FindName("CodexStatusText");
                Check(FlyoutHeaderChecks.Status(flyout) == UiText.T("All updated", "전체 최신"),
                    "A live Claude server check is summarized as a received sample in the popup header.");
                Check(liveNotice.Text.Contains(
                        UiText.T("Updated from the Claude server", "Claude 서버에서"), StringComparison.Ordinal),
                    "Live Claude receipt does not identify the server fetch.");
                // A healthy server check folds its sentence; the scope line keeps it as a tooltip
                // and the "Last checked" row below keeps the time.
                var liveScope = (TextBlock)flyout.FindName("ClaudeUsageScope");
                Check(liveNotice.Visibility == Visibility.Collapsed
                    && liveScope.Visibility == Visibility.Visible
                    && liveScope.ToolTip is System.Windows.Controls.ToolTip { Content: string scopeTip } && scopeTip == liveNotice.Text,
                    "Healthy live Claude detail still repeats its update sentence or lost it entirely.");
                Check(flyout.DetailRows
                    .Select(border => (Grid)border.Child)
                    .Select(grid => ((TextBlock)grid.Children[0]).Text)
                    .Contains(ClaudeUsagePresentation.LastCheckedLabel),
                    "Live Claude receipt is still labeled as last received.");
                Check(CycleArcPresentation.StatusLabel(live.Snapshot) == UiText.T("Updated", "업데이트됨"),
                    "Live Claude receipt was labeled as a passive sample.");
                manager.Bind([accounts[0], live], live.Profile.Id);
                AccountUiChecks.Render(manager, 700, 800, null);
                Check(AccountUiChecks.Descendants<TextBlock>((FrameworkElement)manager.Content)
                    .Any(text => text.Text == UiText.T("Via Claude server refresh", "Claude 서버 새로고침")),
                    "Live Claude account source is not shown in account management.");
                WidgetFixture.BindOne(widget, live);
                WidgetFixture.RenderWidget(widget, null);
                Check(WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.LastReceivedText(live.Snapshot)),
                    "Live Claude widget hides the fetched timestamp.");
                count += 4;

                var elapsed = idle with { Snapshot = ClaudeQuotaService.ApplyFreshness(idle.Snapshot with
                {
                    Windows = idle.Snapshot.Windows.Select((window, index) => index == 0
                        ? window with { ResetsAt = DateTimeOffset.Now.AddSeconds(-1) } : window).ToArray()
                }, DateTimeOffset.Now) };
                flyout.BindAccounts([accounts[0], elapsed], elapsed.Profile.Id, false);
                AccountUiChecks.Render(flyout, 440, null, directory is null ? null
                    : Path.Combine(directory, $"claude-reset-elapsed-{language}-{theme}.png"));
                var resetNotice = (TextBlock)flyout.FindName("CodexStatusText");
                CheckStaleText(resetNotice, elapsed.Snapshot);
                Check(elapsed.Snapshot.Status == CodexQuotaStatus.Available
                    && !resetNotice.Text.Contains(UiText.T("Stale data", "오래된 데이터"))
                    && FlyoutHeaderChecks.Status(flyout) == UiText.T("Received", "수신값 포함"),
                    "Elapsed reset unnecessarily raises attention for the last received Claude sample.");
                var elapsedCard = ((ItemsControl)flyout.FindName("AccountOverview")).Items.Cast<Button>().Last();
                CheckStaleText(AccountUiChecks.Descendants<TextBlock>(AccountUiChecks.AccountCard(elapsedCard)).Single(text =>
                    text.Text == CycleArcPresentation.StatusLabel(elapsed.Snapshot)), elapsed.Snapshot);
                Check(((TextBlock)flyout.FindName("CodexRingValueText")).Text == CodexRingPresentation.From(idle.Snapshot).RemainingValueText,
                    "Elapsed reset changed the last received percentage.");
                WidgetFixture.BindOne(widget, elapsed);
                WidgetFixture.RenderWidget(widget, directory is null ? null
                    : Path.Combine(directory, $"claude-reset-elapsed-widget-{language}-{theme}.png"));
                CheckWidgetStatus(WidgetFixture.Module(widget), elapsed.Snapshot, warning: false,
                    expectedSummary: UiText.T("Received", "수신됨"));
                // A reset time that has passed waits for the server instead of restarting locally.
                Check(WidgetFixture.Module(widget).Periods.All(line =>
                        line.ResetText.Text != UiText.ResetNotProvided && !line.ResetText.Text.Contains('-'))
                    && !WidgetFixture.Module(widget).Model!.IsStale
                    && WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.LastReceivedText(idle.Snapshot)),
                    "Elapsed reset adds a warning or renews the original receipt.");
                count += 2;

                // A real input failure still warns, and a later valid sample clears that warning.
                var failed = elapsed with { Snapshot = elapsed.Snapshot with
                    { Status = CodexQuotaStatus.Stale, TechnicalDetail = "claude-statusline-malformed" } };
                flyout.BindAccounts([accounts[0], failed], failed.Profile.Id, false);
                AccountUiChecks.Render(flyout, 440, null, null);
                CheckStaleText((TextBlock)flyout.FindName("CodexStatusText"), failed.Snapshot);
                Check(FlyoutHeaderChecks.Status(flyout) == UiText.T("1 need attention", "1개 확인 필요"),
                    "A real Claude input failure no longer raises attention.");
                WidgetFixture.BindOne(widget, failed);
                WidgetFixture.RenderWidget(widget, null);
                CheckWidgetStatus(WidgetFixture.Module(widget), failed.Snapshot, warning: true,
                    expectedSummary: UiText.T("Data unreadable", "데이터 확인 불가"));
                count += 2;

                var renewed = accounts[1] with { Snapshot = accounts[1].Snapshot with { LastSuccessfulRefresh = DateTimeOffset.Now } };
                flyout.Bind(renewed.Snapshot);
                AccountUiChecks.Render(flyout, 440, null, null);
                CheckStaleText((TextBlock)flyout.FindName("CodexStatusText"), renewed.Snapshot);
                WidgetFixture.BindOne(widget, renewed);
                WidgetFixture.RenderWidget(widget, null);
                CheckWidgetStatus(WidgetFixture.Module(widget), renewed.Snapshot, warning: false,
                    expectedSummary: UiText.T("Received", "수신됨"));
                Check(WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.LastReceivedText(renewed.Snapshot)),
                    "New sample did not update the receipt timestamp.");
                count += 2;
                foreach (var status in new[] { CodexQuotaStatus.Unavailable, CodexQuotaStatus.ProtocolMismatch })
                {
                    flyout.Bind(accounts[1].Snapshot with { Status = status, Windows = [], LastSuccessfulRefresh = null });
                    AccountUiChecks.Render(flyout, 440, null, null);
                    var notice = (TextBlock)flyout.FindName("CodexStatusText");
                    Check(notice.Visibility == Visibility.Visible && notice.Text.Contains("Claude", StringComparison.Ordinal)
                        && !notice.Text.Contains("Codex", StringComparison.Ordinal), "Missing Claude data has wrong connection guidance.");
                    Check(flyout.DetailRows.Count == 0, "Missing usage was shown as zero.");
                    count++;
                }
                manager.Bind(accounts, accounts[1].Profile.Id);
                foreach (var size in new[] { new Size(700, 800), new Size(470, 400) })
                {
                    AccountUiChecks.Render(manager, size.Width, size.Height, null);
                    CheckBadges(manager, accounts.Select(a => a.Profile.Provider).ToArray());
                    var buttons = AccountUiChecks.Descendants<Button>((FrameworkElement)manager.Content).ToArray();
                    Check(buttons.Count(button => button.Tag as string == "ConfigureClaude") == 2, "Claude connection action is missing.");
                    count++;
                }
                string? configured = null;
                var additions = 0;
                manager.AddClaudeAccount = label =>
                {
                    additions++;
                    Check(label == "New synthetic", "Claude nickname was lost before setup.");
                    ((Button)manager.FindName("AddClaudeButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    manager.ConfigureClaude?.Invoke(accounts[1].Profile.Id);
                };
                manager.ConfigureClaude = id => configured = id;
                ((TextBox)manager.FindName("ClaudeAccountLabel")).Text = "New synthetic";
                ((Button)manager.FindName("AddClaudeButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(configured == accounts[1].Profile.Id && additions == 1, "Claude add did not open exactly one matching connection flow.");
                guide.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                Check(((Button)guide.FindName("ConnectExistingButton")).IsEnabled, "Existing signed-in account cannot be connected.");
                ((Button)guide.FindName("ConnectExistingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                Check(!connection.LastLogin && connection.Calls == 1, "Existing-login action unexpectedly started interactive login.");
                Check(((Button)guide.FindName("OpenClaudeButton")).Visibility == Visibility.Visible, "Successful connection has no Claude launch action.");
                Check(((Button)guide.FindName("OpenClaudeButton")).Content.ToString()!.Contains(UiText.T("terminal", "터미널")),
                    "Claude launch action does not identify the terminal.");
                var receiptHint = ((TextBlock)guide.FindName("FreshnessHint")).Text;
                Check(receiptHint.Contains(UiText.T("Manual and automatic refresh", "수동·자동 새로고침")) && receiptHint.Contains("Claude Desktop")
                    && receiptHint.Contains(UiText.T("same account", "같은 계정")),
                    "Connection guide omits server refresh through the same Desktop account.");

                // A real StopFailure must surface a recovery action on the bound profile.
                connection.FailureKind = ClaudeFailureKind.AuthRequired;
                guide.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                var reauthenticate = (Button)guide.FindName("ReauthenticateButton");
                Check(reauthenticate.Visibility == Visibility.Visible && reauthenticate.IsEnabled,
                    "Claude authentication failure did not offer same-account reauthentication.");
                var failureText = ((TextBlock)guide.FindName("ConnectionState")).Text;
                Check(failureText == ClaudeUsagePresentation.FailureLabel("claude-auth-required")
                    && ((TextBlock)guide.FindName("OperationStatus")).Text.Contains(UiText.T("last valid", "마지막 정상값"), StringComparison.OrdinalIgnoreCase),
                    "Claude authentication failure did not explain recovery while preserving the last receipt.");
                var connectCallsBeforeReauth = connection.Calls;
                reauthenticate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                Check(connection.ReauthenticateCalls == 1 && connection.Calls == connectCallsBeforeReauth && !connection.LastLogin,
                    "Same-account reauthentication started a new account login flow.");
                Check(reauthenticate.Visibility == Visibility.Collapsed
                    && ((TextBlock)guide.FindName("ConnectionState")).Text == UiText.T("Connected", "연결됨"),
                    "Successful same-account reauthentication did not clear the connection failure.");
                // A reauthentication attempt is single-flight and cancellation leaves the
                // concrete authentication failure available for recovery.
                connection.FailureKind = ClaudeFailureKind.AuthRequired;
                guide.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                connection.DelayReauthenticate = true;
                var connectCallsBeforeCancelledReauth = connection.Calls;
                reauthenticate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var cancelledReauth = guide.ActiveOperation;
                reauthenticate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(ReferenceEquals(cancelledReauth, guide.ActiveOperation), "Duplicate Claude reauthentication replaced the busy operation.");
                Check(((ProgressBar)guide.FindName("OperationProgress")).Visibility == Visibility.Visible
                    && !reauthenticate.IsEnabled, "Claude reauthentication lacks visible single-flight feedback.");
                guide.CancelOperation();
                AccountUiChecks.PumpUntil(cancelledReauth);
                Check(((ProgressBar)guide.FindName("OperationProgress")).Visibility == Visibility.Collapsed
                    && reauthenticate.Visibility == Visibility.Visible
                    && connection.Calls == connectCallsBeforeCancelledReauth
                    && connection.FailureKind == ClaudeFailureKind.AuthRequired,
                    "Cancelled Claude reauthentication lost the recovery action or started a new account connection.");
                connection.DelayReauthenticate = false;
                Check(((TextBlock)guide.FindName("AccountIdentity")).Text.Contains("person@example.invalid"), "Verified identity is missing.");
                string? guideOpened = null;
                typeof(ClaudeConnectionWindow).GetProperty("OpenExternalForTest", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(guide, (Action<string>)(url => guideOpened = url));
                ((Button)guide.FindName("UsagePageButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(guideOpened == "https://claude.ai/settings/usage" && connection.Calls == 1,
                    "Opening current usage unexpectedly invoked Claude authentication or a model session.");
                Check(((TextBlock)guide.FindName("UsagePageHint")).Text == ClaudeUsagePresentation.UsagePageHint,
                    "Usage page lacks browser-account guidance.");
                foreach (var size in new[] { new Size(610, 580), new Size(470, 400) })
                {
                    AccountUiChecks.Render(guide, size.Width, size.Height, directory is not null && size.Width == 610
                        ? Path.Combine(directory, $"claude-setup-{language}-{theme}.png") : null);
                    CheckBadges(guide, [UsageProviderId.Claude]);
                    Check(!((Expander)guide.FindName("AdvancedDetails")).IsExpanded, "Technical connection details dominate the default UI.");
                    Check(!AccountUiChecks.Descendants<TextBox>((FrameworkElement)guide.Content).Any(), "The main connection flow still requires copying JSON.");
                    count++;
                }
                connection.DelayLogin = true;
                ((Button)guide.FindName("LoginButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var active = guide.ActiveOperation;
                ((Button)guide.FindName("LoginButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(ReferenceEquals(active, guide.ActiveOperation), "Duplicate Claude login replaced the busy operation.");
                Check(((ProgressBar)guide.FindName("OperationProgress")).Visibility == Visibility.Visible
                    && !((Button)guide.FindName("ConnectExistingButton")).IsEnabled, "Claude login lacks visible single-flight feedback.");
                guide.CancelOperation();
                AccountUiChecks.PumpUntil(active);
                Check(((ProgressBar)guide.FindName("OperationProgress")).Visibility == Visibility.Collapsed, "Cancel left Claude connection busy.");
                connection.DelayLogin = false;
                connection.RedirectId = "33333333333333333333333333333333";
                ((Button)guide.FindName("ConnectExistingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                Check(connection.LastInspectedId == connection.RedirectId, "Reused connection inspected the discarded draft.");
                ((Button)guide.FindName("DisconnectButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                AccountUiChecks.PumpUntil(guide.ActiveOperation);
                Check(connection.LastDisconnectedId == connection.RedirectId, "Disconnect targeted the discarded draft.");
                CheckPendingAccounts(flyout, manager, accounts, directory, language, theme);
                count += CheckFailureAccounts(flyout, widget, accounts[0], accounts[1], directory, language, theme);
                count += 5;
            }
            finally { flyout.Close(); widget.Close(); manager.Close(); guide.Close(); }
        }
        Console.WriteLine($"PASS: {count} mixed Codex/Claude WPF renders; account/selection/widget badges, aliases, stale state, provider-scoped credits and compact connection guide in both languages/all themes.");
    }


    private static int CheckFailureAccounts(FlyoutWindow flyout, FloatingWidget widget, CodexAccountView other, CodexAccountView fixture,
        string? directory, UiLanguage language, AppTheme theme)
    {
        var label = ClaudeUsagePresentation.FailureLabel("claude-auth-required")!;
        foreach (var cached in new[] { false, true })
        {
            var snapshot = fixture.Snapshot with
            {
                Status = cached ? CodexQuotaStatus.Stale : CodexQuotaStatus.Unavailable,
                TechnicalDetail = "claude-auth-required",
                Windows = cached ? fixture.Snapshot.Windows : [],
                LastSuccessfulRefresh = cached ? fixture.Snapshot.LastSuccessfulRefresh : null
            };
            var account = fixture with { Snapshot = snapshot, IsConnected = true };
            flyout.BindAccounts([other, account], account.Profile.Id, false);
            var path = directory is null ? null : Path.Combine(directory, $"claude-auth-{(cached ? "cached" : "empty")}-{language}-{theme}.png");
            AccountUiChecks.Render(flyout, 440, null, path);
            Check(((ItemsControl)flyout.FindName("AccountOverview")).Items.Count == 2 && flyout.SelectedProfileId == account.Profile.Id,
                "A bound authentication failure disappeared from the account list.");
            Check(!account.IsAwaitingUsage && FlyoutHeaderChecks.Status(flyout) == UiText.T("1 need attention", "1개 확인 필요"),
                "Authentication failure was reported as benign awaiting usage.");
            Check(((TextBlock)flyout.FindName("CodexStatusText")).Text.StartsWith(label, StringComparison.Ordinal),
                "Selected details did not name the authentication failure.");
            Check(snapshot.HasUsablePercentages == cached, "Unknown failed usage was converted into zero.");
            WidgetFixture.BindOne(widget, account);
            WidgetFixture.RenderWidget(widget, null);
            var module = WidgetFixture.Module(widget);
            Check(WidgetFixture.Status(widget) == UiText.T("Sign in required", "로그인 필요")
                && module.StatusText.Visibility == Visibility.Visible
                && module.StatusWarningIcon.Visibility == Visibility.Visible
                && module.Model!.StatusPresentation is { IsWarning: true },
                "Widget authentication warning lost its concise sign-in action.");
            Check(WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.StatusText(snapshot), StringComparison.Ordinal),
                "Widget authentication tooltip lost the full account recovery guidance.");
            Check(module.Model!.StatusPresentation!.ObservationTime == snapshot.LastSuccessfulRefresh
                && module.StatusAgeText.Visibility == (cached ? Visibility.Visible : Visibility.Collapsed),
                "Widget authentication failure changed the valid receipt time or invented one.");
            if (cached)
                Check(WidgetFixture.Tooltip(widget).Contains(ClaudeUsagePresentation.LastReceivedText(fixture.Snapshot)),
                    "Authentication failure changed the displayed last receipt.");
        }
        return 4;
    }
    private static void CheckPendingAccounts(FlyoutWindow flyout, AccountsWindow manager, CodexAccountView[] fixtures,
        string? directory, UiLanguage language, AppTheme theme)
    {
        flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = 100 });
        var first = fixtures[0];
        var second = first with { Profile = first.Profile with { Id = "33333333333333333333333333333333", Label = "Work" } };
        var pending = fixtures[1] with { Snapshot = CodexQuotaSnapshot.Empty(CodexQuotaStatus.Unavailable) with { Provider = UsageProviderId.Claude } };
        CodexAccountView[] all = [first, pending, second];
        flyout.BindAccounts(all, second.Profile.Id, false);
        AccountUiChecks.Render(flyout, 440, null, directory is null ? null : Path.Combine(directory, $"connected-only-{language}-{theme}.png"));
        var rows = (ItemsControl)flyout.FindName("AccountOverview");
        Check(rows.Items.Count == 2 && rows.Items.Cast<Button>().All(button => (string)button.Tag != pending.Profile.Id), "Pending Claude profile is visible in the main account overview.");
        Check(System.Windows.Automation.AutomationProperties.GetName(rows) == UiText.T("Accounts · 2", "계정 · 2"), "Pending profile inflated the displayed account count.");
        Check(FlyoutHeaderChecks.Status(flyout) == UiText.T("All updated", "전체 최신"), "Pending profile incorrectly requires attention.");
        Check(flyout.SelectedProfileId == second.Profile.Id, "Filtering changed a valid account selection.");
        manager.Bind(all, second.Profile.Id);
        var managed = (ItemsControl)manager.FindName("AccountRows");
        Check(managed.Items.Count == 3, "Pending profile was lost from account management.");
        Check(!AccountUiChecks.RowSummary((StackPanel)managed.Items[1]).IsEnabled, "A profile without usage can be selected from management.");

        flyout.BindAccounts(all, pending.Profile.Id, false);
        AccountUiChecks.Render(flyout, 440, null, null);
        Check(flyout.SelectedProfileId == first.Profile.Id, "Hidden selected profile did not fall back to a usable account.");

        flyout.BindAccounts([pending], pending.Profile.Id, false);
        AccountUiChecks.Render(flyout, 440, null, directory is null ? null : Path.Combine(directory, $"no-connected-accounts-{language}-{theme}.png"));
        Check(flyout.SelectedProfileId is null && rows.Items.Count == 0, "Empty overview retained a pending selection.");
        Check(((FrameworkElement)flyout.FindName("CodexCard")).Visibility == Visibility.Collapsed
            && ((Border)flyout.FindName("ResetCreditsCard")).Visibility == Visibility.Collapsed, "Empty overview displays an unconnected provider or quota card.");

        var connected = pending with { IsConnected = true, Email = "person@example.invalid",
            Snapshot = pending.Snapshot with { TechnicalDetail = "claude-connected-waiting" } };
        flyout.BindAccounts([first, connected, second], connected.Profile.Id, false);
        AccountUiChecks.Render(flyout, 440, null, directory is null ? null : Path.Combine(directory, $"connected-waiting-{language}-{theme}.png"));
        Check(rows.Items.Count == 3 && flyout.SelectedProfileId == connected.Profile.Id, "Connected Claude without usage is hidden.");
        Check(FlyoutHeaderChecks.Status(flyout) == UiText.T("1 awaiting usage", "1개 수신 대기"), "A connected account awaiting usage was labeled as an error.");
        Check(((TextBlock)flyout.FindName("ClaudeUsageScope")).Text == ClaudeUsagePresentation.SharedScope
            && ((Button)flyout.FindName("ClaudeUsagePageButton")).Visibility == Visibility.Visible,
            "Waiting profile lacks shared quota meaning or access to current usage.");
        Check(flyout.DetailRows.Count == 0, "Waiting connection invented quota numbers.");
        var waitingText = ((TextBlock)flyout.FindName("CodexStatusText")).Text;
        Check(waitingText.Contains("Claude Desktop") && waitingText.Contains(UiText.T("refresh", "새로고침")),
            "Awaiting usage omits Desktop sign-in and refresh guidance.");

        manager.Bind([first, connected, second], connected.Profile.Id);
        Check(AccountUiChecks.RowSummary((StackPanel)managed.Items[1]).IsEnabled, "Connected waiting account cannot be selected.");

        flyout.BindAccounts([first, fixtures[1], second], pending.Profile.Id, false);
        AccountUiChecks.Render(flyout, 440, null, null);
        Check(rows.Items.Count == 3 && flyout.SelectedProfileId == pending.Profile.Id
            && ((FrameworkElement)flyout.FindName("CodexCard")).Visibility == Visibility.Visible, "First valid usage did not restore the account and detail card.");
        Check(FlyoutHeaderChecks.Status(flyout) == UiText.T("Received", "수신값 포함"),
            "A recently received Claude sample was presented as a current account query.");
    }

    private static void CheckConnectionErrors(CodexAccountProfile profile, UiLanguage language, AppTheme theme, string? directory)
    {
        var connection = new FakeConnection(profile.Id) { ConnectFailure = ClaudeSetupFailure.CommandTooLong };
        var window = new ClaudeConnectionWindow(profile, @"C:\Synthetic CycleArc\CycleArc.exe", connection);
        try
        {
            window.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            AccountUiChecks.PumpUntil(window.ActiveOperation);
            var connect = (Button)window.FindName("ConnectExistingButton");
            var disconnect = (Button)window.FindName("DisconnectButton");
            var status = (TextBlock)window.FindName("OperationStatus");
            connect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            AccountUiChecks.PumpUntil(window.ActiveOperation);
            Check(status.Text == UiText.ClaudeStatusLineCommandTooLong, "Overlong statusLine has no specific recovery guidance.");
            RenderWarning("command-too-long");

            connection.ConnectFailure = null;
            connect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            AccountUiChecks.PumpUntil(window.ActiveOperation);
            connection.FailDisconnectSave = true;
            disconnect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            AccountUiChecks.PumpUntil(window.ActiveOperation);
            Check(disconnect.Visibility == Visibility.Visible && status.Text != UiText.ClaudeDisconnected
                && status.Text != UiText.ClaudeDisconnectCleanupIncomplete,
                "Failed binding save was presented as a successful disconnect.");

            connection.FailDisconnectSave = false;
            connection.FailDisconnectCleanup = true;
            var inspected = connection.Inspections;
            disconnect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            AccountUiChecks.PumpUntil(window.ActiveOperation);
            Check(status.Text == UiText.ClaudeDisconnectCleanupIncomplete
                && disconnect.Visibility == Visibility.Collapsed
                && ((Button)window.FindName("OpenClaudeButton")).Visibility == Visibility.Collapsed,
                "Cleanup failure did not retain the disconnected view and warning.");
            Check(connection.Inspections == inspected, "Cleanup warning started another authentication inspection.");
            RenderWarning("disconnect-cleanup");

            void RenderWarning(string name)
            {
                foreach (var size in new[] { new Size(610, 580), new Size(470, 400) })
                {
                    AccountUiChecks.Render(window, size.Width, size.Height, directory is null ? null
                        : Path.Combine(directory, $"{name}-{language}-{theme}-{size.Width}.png"));
                    var content = (FrameworkElement)window.Content;
                    var bottom = status.TranslatePoint(new Point(0, status.ActualHeight), content).Y;
                    Check(status.ActualWidth > 0 && status.ActualHeight >= status.DesiredSize.Height - 1
                        && bottom <= content.ActualHeight + 1, "Connection warning is clipped at compact size.");
                    Check(((ProgressBar)window.FindName("OperationProgress")).Visibility == Visibility.Collapsed,
                        "Finished connection failure left progress visible.");
                }
            }
        }
        finally { window.Close(); }
    }

    private sealed class FakeConnection(string profileId) : IClaudeConnectionActions
    {
        private readonly ClaudeAuthentication _auth = new(ClaudeAuthStatus.SignedIn, "person@example.invalid", "Pro", new string('A', 64));
        private ClaudeConnectionBinding? _binding;
        public int Inspections { get; private set; }
        public ClaudeSetupFailure? ConnectFailure { get; set; }
        public bool FailDisconnectSave { get; set; }
        public bool FailDisconnectCleanup { get; set; }
        public bool LastLogin { get; private set; }
        public int Calls { get; private set; }
        public bool DelayLogin { get; set; }
        public bool DelayReauthenticate { get; set; }
        public string? RedirectId { get; set; }
        public string? LastInspectedId { get; private set; }
        public string? LastDisconnectedId { get; private set; }
        public int ReauthenticateCalls { get; private set; }
        public ClaudeFailureKind FailureKind { get; set; }
        public Task<ClaudeConnectionOverview> InspectAsync(string id, CancellationToken token)
        {
            Inspections++; LastInspectedId = id;
            return Task.FromResult(new ClaudeConnectionOverview(_binding, _auth, _binding is not null, @"C:\Synthetic Claude", FailureKind));
        }
        public async Task<ClaudeConnectionResult> ConnectAsync(string id, string executable, bool login, string? directory, CancellationToken token)
        {
            Calls++; LastLogin = login;
            if (ConnectFailure is { } failure) return new(false, _auth, Failure: failure);
            if (DelayLogin) await Task.Delay(Timeout.Infinite, token);
            _binding = new(1, RedirectId ?? profileId, @"C:\Synthetic Claude", @"C:\Synthetic Claude\claude.cmd", false, _auth.Fingerprint!, DateTimeOffset.UtcNow);
            return new(true, _auth, _binding);
        }
        public async Task<ClaudeConnectionResult> ReauthenticateAsync(string id, string executable, CancellationToken token)
        {
            ReauthenticateCalls++;
            if (DelayReauthenticate) await Task.Delay(Timeout.Infinite, token);
            FailureKind = ClaudeFailureKind.None;
            return new ClaudeConnectionResult(true, _auth, _binding);
        }
        public Task DisconnectAsync(string id, CancellationToken token)
        {
            LastDisconnectedId = id;
            if (FailDisconnectSave) throw new IOException("Synthetic binding save failure.");
            if (FailDisconnectCleanup)
            {
                _binding = _binding! with { Disconnected = true };
                throw new ClaudeDisconnectCleanupException(new IOException("Synthetic cleanup failure."));
            }
            _binding = null;
            return Task.CompletedTask;
        }
        public void OpenClaude(string id, string workingDirectory) => throw new InvalidOperationException("Offline tests cannot open a live session.");
    }

    private static CodexAccountView[] Fixtures()
    {
        var now = DateTimeOffset.Now;
        var codex = new CodexAccountView(new CodexAccountProfile("default", @"C:\synthetic\codex", "Work · Codex"),
            new(CodexQuotaStatus.Available, "pro", now, now, null, null, 2,
                [new("codex", 32, 10080, now.AddDays(6), CodexWindowKind.Weekly)], null), "work@example.invalid");
        CodexAccountView Claude(string id, string name, CodexQuotaStatus status, double percentage) =>
            new(new CodexAccountProfile(id, "", name) { Provider = UsageProviderId.Claude },
                ClaudeQuotaService.ApplyFreshness(new CodexQuotaSnapshot(status, null, now.AddMinutes(-12), now, null, null, null,
                    [new("five_hour", percentage, 300, now.AddHours(3), CodexWindowKind.FiveHour),
                     new("seven_day", 47.2, 10080, now.AddDays(4), CodexWindowKind.Weekly)],
                    status == CodexQuotaStatus.Stale ? "claude-statusline-malformed" : null)
                    { Provider = UsageProviderId.Claude }, now));
        return [codex, Claude("11111111111111111111111111111111", UiText.T("Personal · Claude", "개인 계정 · Claude"), CodexQuotaStatus.Available, 23.5),
            Claude("22222222222222222222222222222222", UiText.T("Research · Claude", "연구용 계정 · Claude"), CodexQuotaStatus.Stale, 78.2)];
    }

    // Popup badges are matched to their owner, not to their order on screen: the selected
    // detail's badge to the selected account, and each list row's badge to that row's account.
    private static void CheckFlyoutBadges(FlyoutWindow flyout, IReadOnlyList<CodexAccountView> accounts,
        CodexAccountView selected)
    {
        var detail = (UsageProviderBadge)flyout.FindName("SelectedProviderBadge");
        CheckBadge(detail, selected.Profile.Provider, "Selected detail badge is bound to another account.");
        var rows = ((ItemsControl)flyout.FindName("AccountOverview")).Items.Cast<Button>().ToArray();
        Check(rows.Length == accounts.Count, "Mixed provider account rows are missing.");
        foreach (var row in rows)
        {
            var account = accounts.Single(candidate => candidate.Profile.Id == (string)row.Tag);
            CheckBadge(AccountUiChecks.Descendants<UsageProviderBadge>(AccountUiChecks.AccountCard(row)).Single(), account.Profile.Provider,
                "Account row badge is bound to another account.");
        }
        Check(AccountUiChecks.Descendants<UsageProviderBadge>((FrameworkElement)flyout.Content).Count() == 1,
            "Mixed provider badge count is incorrect.");
    }

    private static void CheckBadge(UsageProviderBadge badge, UsageProviderId expected, string message)
    {
        var label = (TextBlock)badge.Child;
        Check(badge.Provider == expected && label.Text == expected.Name(), message);
        Check(label.ActualWidth >= label.DesiredSize.Width - 1, "Provider badge text is clipped.");
        var parent = (FrameworkElement)VisualTreeHelper.GetParent(badge);
        var left = badge.TranslatePoint(new Point(), parent).X;
        Check(left >= -1 && left + badge.ActualWidth <= parent.ActualWidth + 1, "Provider badge overflows its account row.");
    }

    private static void CheckBadges(Window window, UsageProviderId[] expected)
    {
        var badges = AccountUiChecks.Descendants<UsageProviderBadge>((FrameworkElement)window.Content).ToArray();
        Check(badges.Length == expected.Length, "Mixed provider badge count is incorrect.");
        for (var i = 0; i < badges.Length; i++)
        {
            var badge = badges[i];
            var label = (TextBlock)badge.Child;
            Check(badge.Provider == expected[i] && label.Text == expected[i].Name(), "Provider badge is bound to another account.");
            Check(label.ActualWidth >= label.DesiredSize.Width - 1, "Provider badge text is clipped.");
            var parent = (FrameworkElement)VisualTreeHelper.GetParent(badge);
            var left = badge.TranslatePoint(new Point(), parent).X;
            Check(left >= -1 && left + badge.ActualWidth <= parent.ActualWidth + 1, "Provider badge overflows its account row.");
        }
    }

    private static void CheckWidgetStatus(WidgetAccountModuleView module, CodexQuotaSnapshot snapshot,
        bool warning, string expectedSummary)
    {
        var text = module.StatusText;
        var expectedBrush = (SolidColorBrush)Application.Current.FindResource(warning ? "StaleBrush" : "MutedBrush");
        var foreground = ((SolidColorBrush)text.Foreground).Color;
        Check(text.Visibility == Visibility.Visible && text.Text == expectedSummary,
            "Claude widget lost its concise receipt or concrete failure summary.");
        Check(foreground == expectedBrush.Color
            && text.FontWeight == (warning ? FontWeights.SemiBold : FontWeights.Normal)
            && module.StatusWarningIcon.Visibility == (warning ? Visibility.Visible : Visibility.Collapsed),
            "Claude widget warning emphasis is missing or remains after a valid sample.");
        Check(module.Model!.StatusPresentation is { } presentation
            && presentation.IsWarning == warning
            && presentation.ObservationTime == snapshot.LastSuccessfulRefresh,
            "Claude widget changed the original valid observation time or its semantic state.");
        Check(module.StatusAgeText.Visibility == Visibility.Visible
            && module.StatusAgeText.Text.StartsWith(ClaudeUsagePresentation.ReceiptLabel(snapshot) + " ", StringComparison.Ordinal)
            && !module.StatusAgeText.Text.Contains(Environment.NewLine, StringComparison.Ordinal)
            && module.StatusDetailText.Text.Contains(ClaudeUsagePresentation.LastReceivedText(snapshot), StringComparison.Ordinal),
            "Claude widget lost its original receipt label, age or exact receipt timestamp.");
        if (!warning) return;
        static double Luminance(Color color)
        {
            static double Linear(byte value) { var channel = value / 255d; return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4); }
            return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
        }
        foreach (var background in new[] { "CardBrush", "PanelBrush", "GhostBrush", "ControlBrush" })
        {
            var a = Luminance(foreground);
            var b = Luminance(((SolidColorBrush)Application.Current.FindResource(background)).Color);
            Check((Math.Max(a, b) + .05) / (Math.Min(a, b) + .05) >= 4.5,
                "Widget observation warning contrast is insufficient in the active theme.");
        }
    }

    private static void CheckStaleText(TextBlock text, CodexQuotaSnapshot snapshot)
    {
        var stale = snapshot.Status == CodexQuotaStatus.Stale;
        var foreground = ((SolidColorBrush)text.Foreground).Color;
        var expected = ((SolidColorBrush)Application.Current.FindResource(stale ? "StaleBrush" : "MutedBrush")).Color;
        Check(foreground == expected && text.FontWeight == (stale ? FontWeights.SemiBold : FontWeights.Normal),
            "Claude stale emphasis is missing or remains after a new sample.");
        if (!stale) return;
        Check(text.Text.Contains(UiText.T("Stale data", "오래된 데이터")), "Stale Claude state depends only on color.");
        static double Luminance(Color color)
        {
            static double Linear(byte value) { var channel = value / 255d; return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4); }
            return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
        }
        foreach (var background in new[] { "CardBrush", "PanelBrush", "GhostBrush", "ControlBrush" })
        {
            var a = Luminance(foreground);
            var b = Luminance(((SolidColorBrush)Application.Current.FindResource(background)).Color);
            Check((Math.Max(a, b) + .05) / (Math.Min(a, b) + .05) >= 4.5, "Stale warning contrast is insufficient in the active theme.");
        }
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
