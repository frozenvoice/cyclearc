using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

internal static class CursorUiChecks
{
    public static void Run(string? directory = null)
    {
        CursorDesktopLauncherChecks.Run();
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingMethodException("App.ApplyTheme");
        var now = DateTimeOffset.Now;
        var snapshot = Snapshot(now);
        foreach (var language in Enum.GetValues<UiLanguage>())
        foreach (var theme in Enum.GetValues<AppTheme>())
        {
            UiText.SetLanguage(language);
            applyTheme.Invoke(null, [theme]);
            CheckRows(snapshot, now);
            CheckTooltip(snapshot, now);
            CheckReconnect(snapshot, language, theme, directory);

            var flyout = new FlyoutWindow { ShowActivated = false };
            flyout.ShowDetails(true);
            var widget = new FloatingWidget { ShowActivated = false };
            try
            {
                // Bound as the app binds it, so the preview carries the account name row.
                var popupAccount = new CodexAccountView(new CodexAccountProfile("cursor-ui", "", UiText.T("Cursor account", "Cursor 계정"))
                    { Provider = UsageProviderId.Cursor }, snapshot, "cursor@example.invalid") { IsConnected = true };
                flyout.BindAccounts([popupAccount], popupAccount.Profile.Id, false);
                Check(((TextBlock)flyout.FindName("SelectedAccountText")).Text == popupAccount.DisplayName,
                    "Cursor popup omits the account name.");
                var flyoutContent = (FrameworkElement)flyout.Content;
                flyoutContent.Measure(new Size(440, 1000));
                flyoutContent.Arrange(new Rect(0, 0, 440, 1000));
                flyoutContent.UpdateLayout();
                Check(((FrameworkElement)flyout.FindName("ResetCreditsCard")).Visibility == Visibility.Collapsed
                    && ((FrameworkElement)flyout.FindName("ResetCreditsLink")).Visibility == Visibility.Collapsed
                    && !((Button)flyout.FindName("PeriodMenuButton")).IsEnabled,
                    "Cursor exposes Codex reset credits.");
                Check(((RadioButton)flyout.FindName("AutoPeriodButton")).Visibility == Visibility.Collapsed
                    && ((RadioButton)flyout.FindName("FiveHourPeriodButton")).Visibility == Visibility.Collapsed
                    && ((RadioButton)flyout.FindName("WeeklyPeriodButton")).Visibility == Visibility.Collapsed,
                    "Cursor exposes the Codex 5-hour/weekly selector.");
                Check(Descendants<TextBlock>(flyoutContent).Any(text => text.Text == UiText.LastChecked),
                    "Cursor popup omits its check timestamp.");

                var profile = new CodexAccountProfile("cursor-ui", "", UiText.T("Cursor account", "Cursor 계정"))
                {
                    Provider = UsageProviderId.Cursor
                };
                var account = new CodexAccountView(profile, snapshot, "cursor@example.invalid") { IsConnected = true };
                WidgetFixture.BindOne(widget, account);
                var module = WidgetFixture.Module(widget);
                var visibleWindows = snapshot.Windows.Where(IsWidgetAllowance).ToArray();
                Check(module.Periods.Count == visibleWindows.Length && module.Periods.Count <= 3,
                    "Cursor widget did not keep the three compact named allowances.");
                foreach (var (window, index) in visibleWindows.Select((window, index) => (window, index)))
                {
                    var label = CursorUsagePresentation.QuotaLabel(window.LimitId);
                    var line = module.Periods[index];
                    var modelLine = module.Model!.Periods[index];
                    Check(line.PeriodText.Text == label,
                        "Cursor widget changed a named allowance: " + label);
                    Check(modelLine.CadenceLabel == CursorUsagePresentation.QuotaPeriodLabel(window.LimitId),
                        "Cursor widget omits the allowance cadence: " + label);
                    var startsGroup = index == 0
                        || !string.Equals(modelLine.CadenceLabel, module.Model.Periods[index - 1].CadenceLabel,
                            StringComparison.Ordinal)
                        || modelLine.ResetsAt != module.Model.Periods[index - 1].ResetsAt;
                    var expectedCadence = modelLine.CadenceLabel;
                    Check(line.CadenceText.Visibility == (startsGroup ? Visibility.Visible : Visibility.Collapsed)
                        && (!startsGroup || line.CadenceText.Text == expectedCadence),
                        "Cursor widget does not render the cadence group label: " + label);
                    Check(line.RemainingText.Text == modelLine.ValueText,
                        "Cursor widget changed the compact remaining value: " + label);
                    Check(line.ResetText.Text == modelLine.ResetText
                        && line.ResetText.Visibility == (startsGroup ? Visibility.Visible : Visibility.Collapsed)
                        && ReferenceEquals(line.ResetText.Parent, line.CadenceText.Parent),
                        "Cursor widget did not show one countdown in its cadence heading: " + label);
                    Check(modelLine.ResetTooltip == CodexDeadlineFormatting.ResetStampTooltip(window.ResetsAt),
                        "Cursor widget lost the exact reset tooltip: " + label);
                    Check((line.ToolTip as string ?? "").Contains(modelLine.ResetTooltip ?? UiText.ResetNotProvided,
                            StringComparison.Ordinal),
                        "Cursor widget allowance tooltip lost the exact reset time: " + label);
                }
                var widgetTooltip = module.ToolTip!.ToString()!;
                foreach (var window in snapshot.Windows)
                    Check(widgetTooltip.Contains(CursorUsagePresentation.QuotaLabel(window.LimitId), StringComparison.Ordinal),
                        "Cursor widget tooltip omits a full named allowance: " + window.LimitId);
                Check(widgetTooltip.Contains(CursorUsagePresentation.UpdatedText(snapshot), StringComparison.Ordinal),
                    "Cursor widget tooltip omits the update timestamp.");
                Check(module.StatusText.Text.Contains(UiText.Updated, StringComparison.Ordinal),
                    "Cursor widget omits its compact updated status.");
                Check((module.StatusText.ToolTip as string ?? "").Contains(CursorUsagePresentation.UpdatedText(snapshot), StringComparison.Ordinal),
                    "Cursor widget status tooltip omits the exact update timestamp.");
                var tray = CycleArcPresentation.TrayTooltip(snapshot);
                Check(tray.Contains(CursorUsagePresentation.UpdatedText(snapshot), StringComparison.Ordinal),
                    "Cursor tray tooltip omits the update timestamp.");

                if (directory is not null)
                {
                    Save(flyout, Path.Combine(directory, $"cursor-popup-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"), 440, null);
                    Save(widget, Path.Combine(directory, $"cursor-widget-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                        widget.LastLayout?.Width ?? 380, null);
                    var accounts = new AccountsWindow();
                    try
                    {
                        accounts.Bind([account], profile.Id);
                        if (accounts.FindName("ConnectionOptions") is Expander options)
                            options.IsExpanded = true;
                        Save(accounts, Path.Combine(directory, $"cursor-accounts-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"), accounts.Width, null,
                            () => ((ScrollViewer)accounts.FindName("AccountsScroll")).ScrollToBottom());
                    }
                    finally { accounts.Close(); }
                }
            }
            finally
            {
                flyout.Close();
                widget.CloseWithoutActivation();
            }

            CheckPartialSand(snapshot, now, language, theme, directory);
            CheckNamedAllowanceLayout(snapshot, language, theme, directory);
            CheckLargeMonetaryWidget(snapshot, language, theme, directory);
            CheckWidgetPercentRounding(snapshot, language, theme, directory);
            CheckRecentActivity(snapshot, now, language, theme, directory);
            CheckRecentModelSwitch(snapshot, language, theme, directory);
        }
        if (directory is not null)
            Console.WriteLine($"PASS: Cursor popup, widget and account controls EN/KO + Dark/Light; previews: {directory}");
    }

    private static void CheckReconnect(CodexQuotaSnapshot snapshot, UiLanguage language, AppTheme theme, string? directory)
    {
        var opened = 0;
        var canOpen = true;
        var window = new AccountsWindow
        {
            OpenCursorDesktop = () => { opened++; return canOpen; },
            CursorReconnectRetryDelay = TimeSpan.Zero
        };
        try
        {
            var profile = new CodexAccountProfile("cursor-reconnect", "", "Cursor test") { Provider = UsageProviderId.Cursor };
            var stale = snapshot with { TechnicalDetail = "cursor-live-auth-required", Status = CodexQuotaStatus.Stale };
            window.Bind([new CodexAccountView(profile, stale, null) { IsConnected = true }], profile.Id);
            var content = (FrameworkElement)window.Content;
            Arrange(content, 620, 650);
            var reconnect = Descendants<Button>(content).Single(button => Equals(button.Tag, "ReconnectCursor"));
            var status = (TextBlock)window.FindName("OperationStatus");
            var auth = new CursorConnectionResult(false, "cursor-live-auth-required");
            var connected = new CursorConnectionResult(true);
            void ClickWith(params CursorConnectionResult[] replies)
            {
                var remaining = new Queue<CursorConnectionResult>(replies);
                opened = 0;
                window.ConnectCursor = (id, _, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    Check(id == profile.Id, "Reconnect changed the target Cursor profile.");
                    return Task.FromResult(remaining.Dequeue());
                };
                reconnect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                AccountUiChecks.PumpUntil(window.ActiveOperation);
                Check(remaining.Count == 0, "Cursor reconnect did not try the expected number of times.");
            }

            ClickWith(connected);
            Check(opened == 0, "Healthy reconnect launched Cursor.");
            ClickWith(auth, auth, connected);
            Check(opened == 1 && status.Text.Contains(UiText.T("Usage updated", "사용량을 갱신")),
                "Reconnect did not recover when Cursor restored its login.");
            ClickWith(connected with { UsageFailure = "cursor-live-auth-required" }, connected);
            Check(opened == 1 && status.Text.Contains(UiText.T("Usage updated", "사용량을 갱신")),
                "Reconnect ignored the quota check's auth failure.");
            ClickWith(auth, new CursorConnectionResult(false, "cursor-live-identity-mismatch"));
            Check(opened == 1 && status.Text == CursorUsagePresentation.FailureText("cursor-live-identity-mismatch"),
                "Reconnect retried after a different Cursor account signed in.");
            ClickWith(connected with { UsageFailure = "cursor-live-rate-limited" });
            Check(opened == 0 && status.Text == CursorUsagePresentation.FailureText("cursor-live-rate-limited"),
                "A rate limit was treated as an auth failure.");
            ClickWith(auth, auth, auth, auth);
            Check(opened == 1 && status.Text.Contains(UiText.T("sign in", "로그인한 뒤")),
                "Reconnect did not finish with sign-in guidance.");
            if (directory is not null)
                Save(window, Path.Combine(directory, $"cursor-reconnect-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                    620, 650, () => ((ScrollViewer)window.FindName("AccountsScroll")).ScrollToBottom());
            canOpen = false;
            ClickWith(auth);
            Check(opened == 1 && status.Text.Contains(UiText.T("couldn’t open Cursor", "Cursor를 열 수 없습니다")),
                "Reconnect provided no recovery when Cursor could not open.");

            var pending = new TaskCompletionSource<CursorConnectionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            window.ConnectCursor = (_, _, _) => pending.Task;
            opened = 0;
            reconnect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.CancelOperation();
            pending.SetResult(auth);
            AccountUiChecks.PumpUntil(window.ActiveOperation);
            Check(opened == 0 && status.Text == UiText.T("Cancelled.", "취소했습니다."),
                "A cancelled reconnect launched Cursor.");
        }
        finally { window.Close(); }
    }

    private static void CheckPartialSand(CodexQuotaSnapshot source, DateTimeOffset now,
        UiLanguage language, AppTheme theme, string? directory)
    {
        // Sand/Grok is optional. Keep the reported monthly buckets and their real
        // timestamp when that independent request fails, without inventing a zero row.
        var snapshot = source with
        {
            Windows = source.Windows.Where(window => window.LimitId != "cursor-sand").ToArray(),
            TechnicalDetail = "cursor-sand-unavailable"
        };
        var flyout = new FlyoutWindow { ShowActivated = false };
        flyout.ShowDetails(true);
        var widget = new FloatingWidget { ShowActivated = false };
        try
        {
            flyout.Bind(snapshot);
            var flyoutContent = (FrameworkElement)flyout.Content;
            flyoutContent.Measure(new Size(440, 1000));
            flyoutContent.Arrange(new Rect(0, 0, 440, 1000));
            flyoutContent.UpdateLayout();

            var updated = UiText.T("Updated", "업데이트됨");
            var grokUnavailable = UiText.T("Grok Bot usage unavailable", "Grok Bot 사용량 확인 불가");
            var stale = UiText.T("Stale data", "오래된 데이터");
            Check(snapshot.Status == CodexQuotaStatus.Available,
                "Cursor partial Sand sample was not available.");
            var checkedRow = flyout.DetailRows.Select(border => (Grid)border.Child)
                .Single(row => row.Children.OfType<TextBlock>().Any(text => text.Text == UiText.LastChecked));
            var checkedValue = checkedRow.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().First().Text;
            Check(FlyoutHeaderChecks.Status(flyout) == updated
                && checkedValue.StartsWith(CodexDisplayFormatting.ResetStamp(snapshot.LastSuccessfulRefresh, now), StringComparison.Ordinal),
                "Cursor partial popup lost its accessible Updated status or exact Last checked timestamp row.");
            Check(((TextBlock)flyout.FindName("CodexStatusText")).Text == grokUnavailable,
                "Cursor partial popup did not keep the optional Grok warning in detail.");
            Check(FlyoutHeaderChecks.Status(flyout) == updated,
                "Cursor partial popup promoted the optional Grok warning to global status.");
            Check(!Descendants<TextBlock>(flyoutContent).Any(text => text.Text.Contains(stale, StringComparison.Ordinal)),
                "Cursor partial popup marked the monthly sample stale.");
            Check(!Descendants<TextBlock>(flyoutContent).Any(text => text.Text.Contains("Grok", StringComparison.Ordinal)
                && text != (TextBlock)flyout.FindName("CodexStatusText")),
                "Cursor partial popup invented a Grok quota row outside its detail warning.");
            Check(!Descendants<TextBlock>(flyoutContent).Any(text => text.Text.Contains("$0", StringComparison.Ordinal)),
                "Cursor partial popup invented a zero Grok allowance.");

            var profile = new CodexAccountProfile("cursor-ui-partial", "",
                UiText.T("Cursor account", "Cursor 계정"))
            {
                Provider = UsageProviderId.Cursor
            };
            var account = new CodexAccountView(profile, snapshot, "cursor@example.invalid") { IsConnected = true };
            WidgetFixture.BindOne(widget, account);
            var module = WidgetFixture.Module(widget);
            var updatedStamp = CursorUsagePresentation.UpdatedText(snapshot);
            var visibleWindows = snapshot.Windows.Where(IsWidgetAllowance).ToArray();
            Check(module.Periods.Count == visibleWindows.Length,
                "Cursor partial widget merged or invented a Sand allowance.");
            Check(module.StatusText.Text.Contains(UiText.Updated, StringComparison.Ordinal),
                "Cursor partial widget lost the monthly update timestamp.");
            Check(!module.StatusText.Text.Contains(stale, StringComparison.Ordinal)
                && !module.StatusText.Text.Contains("Grok", StringComparison.Ordinal),
                "Cursor partial widget exposed an optional Grok failure as stale/global status.");
            var partialTooltip = module.ToolTip as string ?? "";
            Check(partialTooltip.Contains(CursorUsagePresentation.QuotaLabel("cursor-auto"), StringComparison.Ordinal),
                "Cursor partial widget lost the monthly allowance label.");
            Check(partialTooltip.Contains(updatedStamp, StringComparison.Ordinal),
                "Cursor partial widget lost the exact update timestamp in its tooltip.");
            Check(module.Periods.All(period => period.PeriodText.Text != "Grok Bot")
                && !partialTooltip.Contains(CursorUsagePresentation.QuotaDisplayLabel("cursor-sand"), StringComparison.Ordinal),
                "Cursor partial widget invented a Grok allowance row.");
            Check(partialTooltip.Contains(grokUnavailable, StringComparison.Ordinal),
                "Cursor partial widget tooltip lost the optional Grok failure detail.");
            var tray = CycleArcPresentation.TrayTooltip(snapshot);
            Check(tray.Contains(updatedStamp, StringComparison.Ordinal)
                && tray.Contains(UiText.T("Updated", "업데이트"), StringComparison.Ordinal),
                "Cursor partial tray lost the monthly update status.");
            Check(!tray.Contains("Grok", StringComparison.Ordinal) && !tray.Contains(stale, StringComparison.Ordinal),
                "Cursor partial tray exposed an optional Grok failure as global status.");

            if (directory is not null)
            {
                Save(flyout, Path.Combine(directory,
                    $"cursor-partial-popup-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"), 440, null);
                Save(widget, Path.Combine(directory,
                    $"cursor-partial-widget-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                    widget.LastLayout?.Width ?? 380, null);
            }
        }
        finally
        {
            flyout.Close();
            widget.CloseWithoutActivation();
        }
    }

    private static void CheckNamedAllowanceLayout(CodexQuotaSnapshot source,
        UiLanguage language, AppTheme theme, string? directory)
    {
        // Reorder only the existing production-shaped fixture so the large ring is
        // inspected with each named allowance as its selection.
        foreach (var (name, snapshot, selectedId) in new[]
        {
            ("cursor", source, "cursor-auto"),
            ("other", MoveFirst(source, "cursor-api"), "cursor-api"),
            ("grok", MoveFirst(source, "cursor-sand"), "cursor-sand")
        })
        {
            var ring = CodexRingPresentation.From(snapshot);
            var selectedLabel = CursorUsagePresentation.QuotaLabel(selectedId);
            var selectedDisplay = CursorUsagePresentation.QuotaDisplayLabel(selectedId);
            Check(ring.CenterSubLabel == selectedLabel + Environment.NewLine
                + UiText.T(
                    $"{CursorUsagePresentation.QuotaPeriodLabel(selectedId)} used",
                    $"{CursorUsagePresentation.QuotaPeriodLabel(selectedId)} 사용"),
                "Cursor large ring lost the selected allowance cadence: " + selectedDisplay);

            foreach (var zoom in new[] { 80, 100, 150 })
            {
                var flyout = new FlyoutWindow { ShowActivated = false };
                flyout.ShowDetails(true);
                var widget = new FloatingWidget { ShowActivated = false };
                try
                {
                    flyout.Bind(snapshot);
                    flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = zoom });
                    var flyoutContent = (FrameworkElement)flyout.Content;
                    Check(AccountUiChecks.CheckFoldedLines(flyout, 440 * zoom / 100d, $"{name} {zoom}%")
                        == snapshot.Windows.Count(window => window.LimitId != "cursor-on-demand") - 1,
                        $"Cursor {name} folded popup lost an allowance at {zoom}%.");
                    Arrange(flyoutContent, 440, 1000);
                    var periodText = (TextBlock)flyout.FindName("RingPeriodText");
                    Check(periodText.Text == selectedLabel && periodText.TextWrapping == TextWrapping.Wrap && periodText.ActualWidth > 0,
                        $"Cursor {name} popup does not name the ring's allowance beside it at {zoom}%.");
                    Check(((TextBlock)flyout.FindName("CodexRingSubLabel")).Text == UiText.CodexLegendRemaining,
                        $"Cursor {name} popup ring does not say its value is what is left at {zoom}%.");
                    Check(Descendants<TextBlock>(flyoutContent).Any(text => text.Text == selectedDisplay),
                        $"Cursor {name} popup lost the combined allowance label at {zoom}%.");
                    var popupLabel = Descendants<TextBlock>(flyoutContent)
                        .FirstOrDefault(text => text.Text == selectedDisplay);
                    Check(popupLabel is not null && popupLabel.TextWrapping == TextWrapping.Wrap,
                        $"Cursor {name} popup allowance label cannot reflow at {zoom}%.");
                    if (popupLabel is not null)
                    {
                        var popupRow = Ancestor<Grid>(popupLabel);
                        var popupValue = popupRow?.Children.OfType<StackPanel>().FirstOrDefault();
                        Check(popupRow is not null && popupValue is not null,
                            $"Cursor {name} popup allowance row lost its value column at {zoom}%.");
                        if (popupRow is not null && popupValue is not null)
                            CheckNoOverlap(popupLabel, popupValue, popupRow,
                                $"Cursor {name} popup allowance overlaps its value at {zoom}%.");
                    }

                    var profile = new CodexAccountProfile("cursor-ui-named-" + name, "",
                        UiText.T("Cursor account", "Cursor 계정"))
                    {
                        Provider = UsageProviderId.Cursor
                    };
                    // The widget keeps its canonical Cursor priority order. Make the earlier
                    // candidates unknown in this widget-only source so the same production
                    // selection reaches Other Models and Grok Bot without changing the popup
                    // fixture above (which still checks the complete source snapshot).
                    var widgetSnapshot = WidgetSelectionSnapshot(snapshot, selectedId);
                    var account = new CodexAccountView(profile, widgetSnapshot, "cursor@example.invalid")
                    {
                        IsConnected = true
                    };
                    widget.SetZoom(zoom, notify: false);
                    WidgetFixture.BindOne(widget, account);
                    WidgetFixture.RenderWidget(widget, null);
                    var module = WidgetFixture.Module(widget);
                    var ringTarget = module.RingTargetText;
                    var widgetModel = module.Model ?? throw new InvalidOperationException(
                        $"Cursor {name} widget has no model at {zoom}%.");
                    var compactTarget = CompactRingTarget(selectedLabel);
                    Check(widgetModel.RingTargetLabel == selectedLabel
                        && ringTarget.Text == compactTarget
                        && ringTarget.TextWrapping == TextWrapping.NoWrap
                        && Math.Abs(ringTarget.FontSize - 10.5) < 0.01,
                        $"Cursor {name} widget ring target is missing or not compact at {zoom}%.");
                    var widgetRingHost = (FrameworkElement)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(module.RingValueText));
                    var ringCentre = VisualTreeHelper.GetParent(module.RingValueText);
                    Check(ReferenceEquals(ringCentre, VisualTreeHelper.GetParent(ringTarget))
                        && ringCentre is Panel centrePanel
                        && centrePanel.Children.IndexOf(ringTarget) < centrePanel.Children.IndexOf(module.RingValueText),
                        $"Cursor {name} widget ring target is not above the percentage at {zoom}%.");
                    var content = (FrameworkElement)widget.Content;
                    var targetBounds = Bounds(ringTarget, content);
                    var ringBounds = Bounds(widgetRingHost, content);
                    Check(targetBounds.Left >= ringBounds.Left - 1
                        && targetBounds.Right <= ringBounds.Right + 1
                        && targetBounds.Top >= ringBounds.Top - 1
                        && targetBounds.Bottom <= ringBounds.Bottom + 1,
                        $"Cursor {name} widget ring target is clipped at {zoom}%.");
                    Check(ringTarget.ToolTip is string targetTooltip
                        && targetTooltip.Contains(widgetModel.Ring.RemainingSubLabel, StringComparison.Ordinal),
                        $"Cursor {name} widget ring target tooltip lost the full name at {zoom}%.");
                    Check((module.ToolTip as string ?? "").Contains(selectedLabel, StringComparison.Ordinal),
                        $"Cursor {name} widget module tooltip lost the full name at {zoom}%.");
                    var widgetIndex = module.Periods
                        .Select((period, index) => (period, index))
                        .Where(item => item.period.PeriodText.Text == selectedLabel)
                        .Select(item => item.index)
                        .DefaultIfEmpty(-1)
                        .First();
                    var widgetLabel = widgetIndex >= 0 && widgetIndex < module.Periods.Count
                        ? module.Periods[widgetIndex] : null;
                    Check(widgetLabel is not null && widgetLabel.PeriodText.Text == selectedLabel,
                        $"Cursor {name} widget allowance label is missing at {zoom}%.");
                    if (widgetLabel is not null)
                    {
                        var modelLine = module.Model!.Periods[widgetIndex];
                        Check(modelLine.CadenceLabel == CursorUsagePresentation.QuotaPeriodLabel(selectedId),
                            $"Cursor {name} widget allowance cadence is missing at {zoom}%.");
                        var widgetRow = Ancestor<Grid>(widgetLabel.PeriodText);
                        Check(widgetRow is not null,
                            $"Cursor {name} widget allowance lost its measured row at {zoom}%.");
                        var widgetValue = widgetRow?.Children.OfType<TextBlock>()
                            .FirstOrDefault(text => ReferenceEquals(text, widgetLabel.RemainingText));
                        Check(widgetValue is not null,
                            $"Cursor {name} widget allowance lost its value column at {zoom}%.");
                        if (widgetRow is not null && widgetValue is not null)
                            CheckNoOverlap(widgetLabel.PeriodText, widgetValue, widgetRow,
                                $"Cursor {name} widget allowance overlaps its value at {zoom}%.");
                        Check(widgetLabel.PeriodText.Text == selectedLabel
                            && widgetLabel.PeriodText.ActualWidth + 1 >= widgetLabel.PeriodText.DesiredSize.Width
                            && widgetLabel.RemainingText.ActualWidth + widgetLabel.RemainingText.Margin.Left + 1 >= widgetLabel.RemainingText.DesiredSize.Width,
                            $"Cursor {name} widget full allowance name or value is clipped at {zoom}%.");
                    }

                    if (directory is not null && zoom == 100)
                    {
                        Save(flyout, Path.Combine(directory,
                            $"cursor-named-{name}-popup-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"), 440, null);
                        Save(widget, Path.Combine(directory,
                            $"cursor-named-{name}-widget-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                            widget.LastLayout?.Width ?? 380, null);
                    }
                }
                finally
                {
                    flyout.Close();
                    widget.CloseWithoutActivation();
                }
            }

            var accountWindow = new AccountsWindow();
            try
            {
                var profile = new CodexAccountProfile("cursor-ui-card-" + name, "",
                    UiText.T("Cursor account", "Cursor 계정"))
                {
                    Provider = UsageProviderId.Cursor
                };
                var account = new CodexAccountView(profile, snapshot, "cursor@example.invalid")
                {
                    IsConnected = true
                };
                accountWindow.Bind([account], profile.Id);
                var accountContent = (FrameworkElement)accountWindow.Content;
                                // The one-line summary names every reported limit and wraps between them, so a
                // long allowance name is never cut, even in the narrowest window.
                foreach (var width in new[] { accountWindow.Width, accountWindow.MinWidth })
                {
                    Arrange(accountContent, width, 800);
                    var line = Descendants<TextBlock>(accountContent).Single(text => Equals(text.Tag, "AccountQuotaLine"));
                    var said = string.Concat(line.Inlines.OfType<System.Windows.Documents.Run>().Select(run => run.Text)).Replace('\u00a0', ' ').Replace('\u2011', '-');
                    Check(said.Contains(selectedDisplay, StringComparison.Ordinal) && line.TextWrapping == TextWrapping.Wrap
                        && said.Split(", ").Length >= snapshot.Windows.Count && line.ActualWidth <= width,
                        $"Cursor {name} account row drops or cuts a limit at {width}: {said}");
                }
                Arrange(accountContent, accountWindow.Width, 800);
                if (directory is not null)
                    Save(accountWindow, Path.Combine(directory,
                        $"cursor-named-{name}-account-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"), accountWindow.Width, null);
            }
            finally { accountWindow.Close(); }
        }
    }

    private static CodexQuotaSnapshot MoveFirst(CodexQuotaSnapshot source, string limitId)
    {
        var selected = source.Windows.Single(window => window.LimitId == limitId);
        return source with
        {
            Windows = source.Windows.Where(window => !ReferenceEquals(window, selected))
                .Prepend(selected).ToArray()
        };
    }

    private static CodexQuotaSnapshot WidgetSelectionSnapshot(CodexQuotaSnapshot source, string selectedId) =>
        source with
        {
            Windows = source.Windows.Select(window => selectedId switch
            {
                "cursor-api" when window.LimitId == "cursor-auto" => window with { UsedPercent = null },
                "cursor-sand" when window.LimitId is "cursor-auto" or "cursor-api"
                    => window with { UsedPercent = null },
                _ => window
            }).ToArray()
        };

    // A hook receipt adds one popup row and one widget tooltip line. A recent request whose model
    // has a documented pool moves the ring to that pool only; it never changes the limit rows,
    // the selection, the freshness status or the widget's size, and says only what it proves.
    private static void CheckRecentActivity(CodexQuotaSnapshot snapshot, DateTimeOffset now,
        UiLanguage language, AppTheme theme, string? directory)
    {
        var profile = new CodexAccountProfile("cursor-recent", "", UiText.T("Cursor account", "Cursor 계정"))
        {
            Provider = UsageProviderId.Cursor
        };
        var plain = new CodexAccountView(profile, snapshot, "cursor@example.invalid") { IsConnected = true };
        var request = new CursorRecentActivity(CursorActivityKind.Request, "claude-4.5-sonnet", null, "high", null,
            now.AddMinutes(-4));
        var states = new (string Name, CursorActivityView View, string Value)[]
        {
            ("request", new(CursorActivityIntegration.Connected, true, request), "claude-4.5-sonnet"),
            ("none", new(CursorActivityIntegration.Connected, true, null), UiText.T("None yet", "아직 없음")),
            ("unverified", new(CursorActivityIntegration.Connected, false, null), UiText.T("Account not verified yet", "계정 확인 전")),
            ("disconnected", new(CursorActivityIntegration.Disconnected, true, request), UiText.T("Disconnected", "연동 끊김"))
        };
        var flyout = new FlyoutWindow { ShowActivated = false };
        flyout.ShowDetails(true);
        var widget = new FloatingWidget { ShowActivated = false };
        try
        {
            flyout.BindAccounts([plain], profile.Id, false);
            var baseRows = RowTexts(flyout);
            var baseStatus = FlyoutHeaderChecks.Status(flyout);
            var baseRing = ((TextBlock)flyout.FindName("CodexRingValueText"))?.Text;
            WidgetFixture.BindOne(widget, plain);
            WidgetFixture.RenderWidget(widget, null);
            var baseSize = ((FrameworkElement)widget.Content).DesiredSize;
            var baseRingText = WidgetFixture.RingValue(widget);
            var otherModels = snapshot.Windows.Single(window => window.LimitId == "cursor-api");
            var linkedPopupRing = CodexRingPresentation.FromDetail(snapshot, UsagePeriodPreference.Auto, otherModels).RemainingValueText;
            var linkedWidgetRing = UsagePercentFormatting.WidgetRemaining(otherModels);
            Check(linkedPopupRing != baseRing || linkedWidgetRing != baseRingText,
                "Cursor recent activity fixture cannot tell the Other Models ring from the representative one.");
            Check(!baseRows.Any(row => row.Label.Contains(UiText.T("this PC", "이 PC"), StringComparison.Ordinal)),
                "Cursor popup shows recent activity while the integration is off.");

            foreach (var (name, view, value) in states)
            {
                var account = plain with { CursorActivity = view };
                flyout.BindAccounts([account], profile.Id, false);
                var rows = RowTexts(flyout);
                Check(rows.Count == baseRows.Count + 1 && rows.Take(baseRows.Count).SequenceEqual(baseRows),
                    $"Cursor recent activity ({name}) changed the limit rows instead of adding one row.");
                var recent = rows[^1];
                Check(recent.Label == UiText.T("Last request · this PC", "최근 요청 · 이 PC") && recent.Value == value,
                    $"Cursor recent activity ({name}) row says '{recent.Label}: {recent.Value}'.");
                Check(FlyoutHeaderChecks.Status(flyout) == baseStatus,
                    $"Cursor recent activity ({name}) changed the usage freshness status.");
                // Only the verified Claude request links the ring, and only to Other Models.
                var linked = name == "request";
                Check(((TextBlock)flyout.FindName("CodexRingValueText"))?.Text == (linked ? linkedPopupRing : baseRing),
                    $"Cursor recent activity ({name}) showed the wrong popup ring.");
                Check(!linked || (((TextBlock)flyout.FindName("RingPeriodText"))?.Text ?? "").StartsWith("Other Models", StringComparison.Ordinal),
                    $"Cursor recent activity ({name}) popup ring does not name Other Models.");
                Check(flyout.SelectedProfileId == profile.Id, $"Cursor recent activity ({name}) changed the selection.");

                WidgetFixture.BindOne(widget, account);
                WidgetFixture.RenderWidget(widget, directory is null || name != "request" ? null
                    : Path.Combine(directory, $"cursor-recent-widget-{language}-{theme}.png".ToLowerInvariant()));
                var size = ((FrameworkElement)widget.Content).DesiredSize;
                Check(Math.Abs(size.Width - baseSize.Width) < 0.5 && Math.Abs(size.Height - baseSize.Height) < 0.5,
                    $"Cursor recent activity ({name}) resized the widget.");
                Check(WidgetFixture.RingValue(widget) == (linked ? linkedWidgetRing : baseRingText)
                    && WidgetFixture.Module(widget).RingTargetText.Text == (linked ? "Other" : "Cursor"),
                    $"Cursor recent activity ({name}) showed the wrong widget ring.");
                Check(WidgetFixture.Tooltip(widget).Contains(UiText.T("Last request · this PC", "최근 요청 · 이 PC"), StringComparison.Ordinal),
                    $"Cursor widget tooltip ({name}) omits the recent request line.");
            }

            var shown = plain with { CursorActivity = states[0].View };
            flyout.BindAccounts([shown], profile.Id, false);
            var flyoutContent = (FrameworkElement)flyout.Content;
            flyoutContent.Measure(new Size(440, 1000));
            flyoutContent.Arrange(new Rect(0, 0, 440, 1000));
            flyoutContent.UpdateLayout();
            var row = flyout.DetailRows[^1];
            // DesiredSize includes the margin (the label keeps 12 px before its value); ActualWidth does not.
            var clipped = Descendants<TextBlock>(row).FirstOrDefault(text =>
                text.ActualWidth + text.Margin.Left + text.Margin.Right + 1 < text.DesiredSize.Width);
            Check(row.ActualWidth > 0 && clipped is null,
                $"Cursor recent request row is clipped: '{clipped?.Text}' {clipped?.ActualWidth:0.##} < {clipped?.DesiredSize.Width:0.##}.");
            var detail = string.Join(" ", Descendants<TextBlock>(row).Select(text => text.Text));
            var shownLink = CursorRingPolicy.Resolve(snapshot, states[0].View, DateTimeOffset.Now);
            Check(shownLink.State == CursorRingLinkState.Linked
                && detail.Contains(CursorActivityPresentation.LinkText(shownLink), StringComparison.Ordinal)
                && !detail.Contains("claude-4.5-sonnet " + linkedPopupRing, StringComparison.Ordinal),
                "Cursor recent request row does not name the Other Models pool it linked.");
            if (directory is not null)
                AccountUiChecks.Render(flyout, 440, null,
                    Path.Combine(directory, $"cursor-recent-popup-{language}-{theme}.png".ToLowerInvariant()));
        }
        finally
        {
            flyout.Close();
            widget.CloseWithoutActivation();
        }
    }

    // Claude -> Grok -> Claude moves the popup and widget rings between Other Models and Cursor
    // Models at every widget zoom and in compact mode, without resizing or changing the values.
    private static void CheckRecentModelSwitch(CodexQuotaSnapshot snapshot, UiLanguage language, AppTheme theme,
        string? directory)
    {
        var profile = new CodexAccountProfile("cursor-model-switch", "", UiText.T("Cursor account", "Cursor 계정"))
        {
            Provider = UsageProviderId.Cursor
        };
        var plain = new CodexAccountView(profile, snapshot, "cursor@example.invalid") { IsConnected = true };
        CodexAccountView With(string modelId) => plain with
        {
            CursorActivity = new(CursorActivityIntegration.Connected, true,
                new CursorRecentActivity(CursorActivityKind.Request, modelId, modelId, null, null, DateTimeOffset.Now.AddMinutes(-1)))
        };
        var steps = new[] { ("claude-opus-5-5", "cursor-api"), ("grok-4.7", "cursor-auto"), ("claude-sonnet-5-5", "cursor-api") };
        var flyout = new FlyoutWindow { ShowActivated = false };
        flyout.ShowDetails(true);
        try
        {
            foreach (var (model, limit) in steps)
            {
                flyout.BindAccounts([With(model)], profile.Id, false);
                var window = snapshot.Windows.Single(candidate => candidate.LimitId == limit);
                Check(((TextBlock)flyout.FindName("CodexRingValueText")).Text
                        == CodexRingPresentation.FromDetail(snapshot, UsagePeriodPreference.Auto, window).RemainingValueText
                    && ((TextBlock)flyout.FindName("RingPeriodText")).Text.StartsWith(
                        CursorUsagePresentation.QuotaLabel(limit), StringComparison.Ordinal),
                    $"Cursor popup ring did not follow {model} to {limit}.");
            }
        }
        finally { flyout.Close(); }

        foreach (var compact in new[] { false, true })
        foreach (var zoom in new[] { 80, 100, 150 })
        {
            var widget = new FloatingWidget { ShowActivated = false };
            try
            {
                widget.Apply(new AppSettings { WidgetCompact = compact, WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40 });
                widget.SetZoom(zoom, notify: false);
                WidgetFixture.BindOne(widget, plain);
                WidgetFixture.RenderWidget(widget, null);
                var baseSize = ((FrameworkElement)widget.Content).DesiredSize;
                var basePeriods = WidgetFixture.Module(widget).Periods.Select(line => line.RemainingText.Text).ToArray();
                foreach (var (model, limit) in steps)
                {
                    WidgetFixture.BindOne(widget, With(model));
                    WidgetFixture.RenderWidget(widget, directory is null || zoom != 100 || model != steps[0].Item1 ? null
                        : Path.Combine(directory, $"cursor-model-ring-widget-{(compact ? "compact-" : "")}{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"));
                    var module = WidgetFixture.Module(widget);
                    var window = snapshot.Windows.Single(candidate => candidate.LimitId == limit);
                    var size = ((FrameworkElement)widget.Content).DesiredSize;
                    Check(module.Model!.Ring.Window?.LimitId == limit
                        && module.RingValueText.Text == UsagePercentFormatting.WidgetRemaining(window)
                        && module.RingTargetText.Text == CompactRingTarget(CursorUsagePresentation.QuotaLabel(limit)),
                        $"Cursor widget ring did not follow {model} to {limit} at {zoom}% (compact {compact}).");
                    Check(Math.Abs(size.Width - baseSize.Width) < 0.5 && Math.Abs(size.Height - baseSize.Height) < 0.5,
                        $"Cursor widget resized when the ring followed {model} at {zoom}% (compact {compact}).");
                    Check(module.Periods.Select(line => line.RemainingText.Text).SequenceEqual(basePeriods)
                        && module.Model.Periods.Count(line => line.IsRepresentative) == 1
                        && module.Model.Periods.Single(line => line.IsRepresentative).PeriodLabel
                            == CursorUsagePresentation.QuotaLabel(limit),
                        $"Cursor widget changed its limit rows or highlight for {model} at {zoom}% (compact {compact}).");
                }
            }
            finally { widget.CloseWithoutActivation(); }
        }
    }

    private static IReadOnlyList<(string Label, string Value)> RowTexts(FlyoutWindow flyout) =>
        flyout.DetailRows.Select(border => (Grid)border.Child).Select(grid =>
        {
            var label = grid.Children.OfType<TextBlock>().First().Text;
            var value = grid.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().First().Text;
            return (label, value);
        }).ToArray();

    private static void CheckWidgetPercentRounding(CodexQuotaSnapshot source,
        UiLanguage language, AppTheme theme, string? directory)
    {
        var widget = new FloatingWidget { ShowActivated = false };
        var flyout = new FlyoutWindow { ShowActivated = false };
        flyout.ShowDetails(true);
        try
        {
            foreach (var used in new[] { 76.91, 99.6 })
            {
                var snapshot = source with
                {
                    Windows = source.Windows.Select(window => window.LimitId switch
                    {
                        "cursor-auto" => window with { UsedPercent = used },
                        "cursor-api" => window with { UsedPercent = 2.9 },
                        _ => window
                    }).ToArray()
                };
                WidgetFixture.BindOne(widget, WidgetFixture.Synthetic("cursor-rounding",
                    UiText.T("Cursor account", "Cursor 계정"), snapshot));
                WidgetFixture.RenderWidget(widget, null);
                var module = WidgetFixture.Module(widget);
                // The ring shows what is left, with the widget's complementary rounding.
                Check(module.RingValueText.Text == (used == 76.91 ? "23%" : "<1%")
                    && module.Model!.RingValueText == (used == 76.91 ? "77%" : ">99%"),
                    "Cursor widget ring did not round only its visible percent.");
                Check(module.Periods.Select(line => line.RemainingText.Text)
                    .SequenceEqual(used == 76.91 ? new[] { "23%", "97%", "87%" } : new[] { "<1%", "97%", "87%" }),
                    "Cursor widget remaining percentages did not apply the boundary and complement rules.");

                var ringHost = (Grid)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(module.RingValueText));
                var exactUsed = CodexDisplayFormatting.PercentText(used, UsageProviderId.Cursor);
                var exactLeft = CodexDisplayFormatting.PercentText(100 - used, UsageProviderId.Cursor);
                Check((ringHost.ToolTip as string ?? "").Contains(exactUsed, StringComparison.Ordinal)
                    && (module.Periods[0].ToolTip as string ?? "").Contains(exactLeft, StringComparison.Ordinal)
                    && (module.ToolTip as string ?? "").Contains(exactLeft, StringComparison.Ordinal),
                    "Cursor widget tooltip lost the original decimal precision.");
                var arc = ringHost.Children.OfType<System.Windows.Shapes.Path>().Single();
                var segment = (ArcSegment)((PathGeometry)arc.Data).Figures[0].Segments[0];
                var expectedArc = RingGeometry.ComputeFillArc(100 - used, 32, 32, 29);
                Check(arc.Visibility == Visibility.Visible
                    && Math.Abs(segment.Point.X - expectedArc.End.X) < 0.0001
                    && Math.Abs(segment.Point.Y - expectedArc.End.Y) < 0.0001
                    && ReferenceEquals(arc.Stroke, module.FindResource(
                        UsageRingBands.ArcBrushKey(UsageRingBands.From(used))))
                    && ringHost.Children.OfType<System.Windows.Shapes.Ellipse>().Last().Visibility == Visibility.Collapsed,
                    "Rounding changed the Cursor widget arc, full-circle state or warning color.");

                flyout.Bind(snapshot);
                Arrange((FrameworkElement)flyout.Content, 440, 1000);
                Check(((TextBlock)flyout.FindName("CodexRingValueText")).Text == exactLeft
                    && Descendants<TextBlock>((FrameworkElement)flyout.Content)
                        .Any(text => text.Text.Contains(exactLeft, StringComparison.Ordinal)),
                    "Cursor detail popup lost its decimal used/remaining percentages.");
                if (directory is not null && used == 76.91)
                {
                    Save(widget, Path.Combine(directory, $"cursor-rounded-widget-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                        widget.LastLayout!.Width, null);
                    Save(flyout, Path.Combine(directory, $"cursor-rounded-popup-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                        440, null);
                }
            }
        }
        finally { widget.CloseWithoutActivation(); flyout.Close(); }
    }

    private static string CompactRingTarget(string targetLabel) => targetLabel switch
    {
        "Cursor Models" => "Cursor",
        "Other Models" => "Other",
        "Grok Bot" => "Grok Bot",
        _ => targetLabel
    };

    private static void CheckLargeMonetaryWidget(CodexQuotaSnapshot source,
        UiLanguage language, AppTheme theme, string? directory)
    {
        var snapshot = source with
        {
            Windows = source.Windows.Select(window => window.LimitId == "cursor-auto"
                ? window with
                {
                    UsedPercent = 10,
                    RemainingAmount = 123456.78m,
                    LimitAmount = 150000m,
                    Unit = "USD"
                } : window).ToArray()
        };
        var profile = new CodexAccountProfile("cursor-ui-large-money", "", UiText.T("Cursor account", "Cursor 계정"))
        {
            Provider = UsageProviderId.Cursor
        };
        var account = new CodexAccountView(profile, snapshot, "cursor@example.invalid") { IsConnected = true };
        var widget = new FloatingWidget { ShowActivated = false };
        try
        {
            widget.BindAccounts([account], profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, source.LastSuccessfulRefresh);
            WidgetFixture.RenderWidget(widget, null);
            var module = WidgetFixture.Module(widget);
            var auto = module.Periods.Single(period => period.PeriodText.Text == "Cursor Models");
            Check(auto.RemainingText.Text == "$123456.78",
                "Cursor widget lost a large monetary remaining value.");
            Check(auto.PeriodText.ActualWidth + 1 >= auto.PeriodText.DesiredSize.Width
                && auto.RemainingText.ActualWidth + auto.RemainingText.Margin.Left + 1 >= auto.RemainingText.DesiredSize.Width,
                "Cursor widget clipped a full monetary allowance name or value.");
            var row = Ancestor<Grid>(auto.PeriodText);
            Check(row is not null, "Cursor monetary allowance lost its measured row.");
            if (row is not null)
            {
                CheckNoOverlap(auto.PeriodText, auto.RemainingText, row,
                    "Cursor monetary allowance overlaps its value.");
            }
            Check((module.ToolTip as string ?? "").Contains("$123456.78", StringComparison.Ordinal),
                "Cursor widget monetary tooltip lost the exact remaining value.");
            if (directory is not null)
                Save(widget, Path.Combine(directory,
                    $"cursor-large-money-widget-{LanguageSuffix(language)}-{ThemeSuffix(theme)}.png"),
                    widget.LastLayout?.Width ?? 380, null);
        }
        finally { widget.CloseWithoutActivation(); }
    }

    private static void CheckRows(CodexQuotaSnapshot snapshot, DateTimeOffset now)
    {
        var rows = CodexDisplayFormatting.Rows(snapshot, now, includeResetCredits: true);
        foreach (var window in snapshot.Windows)
        {
            var label = CursorUsagePresentation.QuotaDisplayLabel(window.LimitId);
            Check(rows.Any(row => row.Label == label
                && row.Value.Contains(CursorUsagePresentation.RemainingText(window), StringComparison.Ordinal)),
                "Cursor popup row lost a named remaining value: " + label);
        }
        var disabled = snapshot.Windows.Single(window => window.LimitId == "cursor-on-demand");
        Check(rows.Any(row => row.Label == CursorUsagePresentation.QuotaDisplayLabel(disabled.LimitId)
            && row.Value.Contains(UiText.T("Off", "꺼짐"), StringComparison.Ordinal)),
            "Cursor disabled allowance was shown as an unknown or zero value.");
        var unknown = new CodexQuotaWindow("cursor-team-pool", null, null, null, CodexWindowKind.Other);
        var budget = new CodexQuotaWindow("cursor-on-demand", null, null, now.AddDays(2), CodexWindowKind.Other)
            { UsedAmount = 4.5m, LimitAmount = 20m, RemainingAmount = 15.5m, Unit = "USD", IsEnabled = true };
        var budgetRows = CodexDisplayFormatting.Rows(snapshot with { Windows = [unknown, budget] }, now);
        Check(budgetRows.Any(row => row.Label == CursorUsagePresentation.QuotaDisplayLabel(unknown.LimitId)
            && row.Value.Contains("?", StringComparison.Ordinal)),
            "Cursor unknown allowance was hidden or shown as zero.");
        Check(budgetRows.Any(row => row.Value.Contains("$15.5", StringComparison.Ordinal)),
            "Cursor separate spending budget lost its remaining amount.");
        // The check time row has the same name for every provider.
        Check(rows.Any(row => row.Label == UiText.LastChecked),
            "Cursor popup has no Last checked row.");
    }

    private static void CheckTooltip(CodexQuotaSnapshot snapshot, DateTimeOffset now)
    {
        var tooltip = CycleArcPresentation.Tooltip(snapshot);
        foreach (var window in snapshot.Windows)
            Check(tooltip.Contains(CursorUsagePresentation.QuotaDisplayLabel(window.LimitId), StringComparison.Ordinal),
                "Cursor tooltip lost a named allowance.");
        Check(tooltip.Contains(CursorUsagePresentation.UpdatedText(snapshot), StringComparison.Ordinal),
            "Cursor tooltip lost its update timestamp.");
    }

    private static CodexQuotaSnapshot Snapshot(DateTimeOffset now)
    {
        // Percentage Auto/API buckets, disabled on-demand with no cap and a separate
        // Grok allowance. Monetary and unknown cases are checked separately above.
        CodexQuotaWindow[] windows =
        [
            new("cursor-auto", 76.9, null, now.AddHours(12), CodexWindowKind.Other),
            new("cursor-api", 0, null, now.AddHours(12), CodexWindowKind.Other),
            new("cursor-on-demand", null, null, null, CodexWindowKind.Other) { IsEnabled = false },
            new("cursor-sand", 12.5, null, now.AddHours(6), CodexWindowKind.Other)
        ];
        return new CodexQuotaSnapshot(CodexQuotaStatus.Available, "pro", now, now,
            null, null, null, windows, CursorUsagePresentation.LiveDetail)
        {
            Provider = UsageProviderId.Cursor
        };
    }

    private static bool IsWidgetAllowance(CodexQuotaWindow window) =>
        window.IsEnabled != false
        && window.LimitId is "cursor-auto" or "cursor-api" or "cursor-sand";

    private static string LanguageSuffix(UiLanguage language) => language == UiLanguage.Korean ? "ko" : "en";
    private static string ThemeSuffix(AppTheme theme) => theme.ToString().ToLowerInvariant();

    private static void Save(Window window, string path, double width, double? height, Action? afterLayout = null)
    {
        var content = (FrameworkElement)window.Content;
        content.UpdateLayout();
        content.Measure(new Size(width, height ?? double.PositiveInfinity));
        var size = new Size(width, height ?? content.DesiredSize.Height);
        content.Arrange(new Rect(new Point(), size));
        content.UpdateLayout();
        afterLayout?.Invoke();
        content.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * 2),
            (int)Math.Ceiling(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Arrange(FrameworkElement content, double width, double height)
    {
        content.UpdateLayout();
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(new Point(), new Size(width, height)));
        content.UpdateLayout();
    }

    private static T? Ancestor<T>(DependencyObject child) where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(child); current is not null;
             current = VisualTreeHelper.GetParent(current))
        {
            if (current is T match) return match;
        }
        return null;
    }

    private static void CheckNoOverlap(TextBlock label, FrameworkElement value,
        FrameworkElement row, string message)
    {
        Check(label.ActualWidth > 0 && value.ActualWidth > 0,
            message + " (zero-sized column)");
        var labelEnd = label.TranslatePoint(
            new Point(label.ActualWidth + label.Margin.Right, label.ActualHeight + label.Margin.Bottom), row);
        var valueStart = value.TranslatePoint(new Point(0, 0), row);
        Check(labelEnd.X <= valueStart.X + 1 || labelEnd.Y <= valueStart.Y + 1,
            message + $" (label ends {labelEnd}, value starts {valueStart})");
        Check(valueStart.X >= -1 && valueStart.X + value.ActualWidth <= row.ActualWidth + 1,
            message + " (value extends outside its row)");
        Check(label.ActualHeight <= row.ActualHeight + 1,
            message + $" (label height {label.ActualHeight:0.##} > row {row.ActualHeight:0.##})");
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Rect Bounds(FrameworkElement element, FrameworkElement ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));
}
