using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

internal static class UsagePeriodUiChecks
{
    public static void Run(App app, string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var count = 0;
        foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
        foreach (var theme in Enum.GetValues<AppTheme>())
        {
            UiText.SetLanguage(language);
            applyTheme.Invoke(null, [theme]);
            // Only these providers expose five-hour/weekly period controls. Cursor's
            // named allowances and hidden period controls are covered by CursorUiChecks.
            foreach (var provider in new[] { UsageProviderId.Codex, UsageProviderId.Claude })
            {
                var snapshot = Sample(provider);
                var account = new CodexAccountView(new CodexAccountProfile("period-fixture",
                    @"C:/CycleArc-Samples/period", UiText.T("Period sample", "기간 예시"), true)
                    { Provider = provider }, snapshot, "period@example.invalid") { IsConnected = true };
                var flyout = new FlyoutWindow();
                var widget = new FloatingWidget();
                var changes = new List<UsagePeriodPreference>();
                flyout.UsagePeriodChanged += changes.Add;
                try
                {
                    foreach (var preference in Enum.GetValues<UsagePeriodPreference>())
                    {
                        var overview = UsageAccountOverview.Create([account], account.Profile.Id, preference);
                        flyout.BindAccounts(overview.Accounts, overview.SelectedId, false, overview.Preference);
                        WidgetFixture.BindOne(widget, overview.Selected, overview.Preference);
                        CheckProjection(flyout, widget, overview, preference == UsagePeriodPreference.Weekly ? 74 : 12);
                        foreach (var zoom in new[] { 80, 100, 150 })
                        {
                            flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = zoom });
                            var preview = directory is not null && zoom == 100 && theme != AppTheme.System
                                && provider == UsageProviderId.Claude
                                ? Path.Combine(directory, $"period-{preference}-{language}-{theme}.png") : null;
                            AccountUiChecks.Render(flyout, 440 * zoom / 100d, null, preview);
                            CheckChoiceLayout(flyout);
                            count++;
                        }
                    }
                    if (changes.Count != 0) throw new InvalidOperationException("Binding a period fired a user change.");
                    Check(!Text(flyout, "UsagePeriodHint").Contains(UiText.T("Detail, tray", "상세·트레이"), StringComparison.Ordinal),
                        "Repeated period help remained in the quota card.");
                    CheckFoldedSections(flyout);
                    CheckAccountSelector(flyout, account);

                    // Native selection automation also covers the checked-state path used by arrow keys.
                    Select(flyout, "FiveHourPeriodButton");
                    Check(flyout.UsagePeriod == UsagePeriodPreference.FiveHour && changes.Count == 1,
                        "Accessible period selection did not emit exactly one change.");
                    ((IInvokeProvider)new ButtonAutomationPeer((Button)flyout.FindName("CyclePeriodButton"))
                        .GetPattern(PatternInterface.Invoke)!).Invoke();
                    flyout.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
                    Check(flyout.UsagePeriod == UsagePeriodPreference.Weekly && changes.Count == 2
                        && Text(flyout, "CodexRingValueText") == "26%", "Ring did not switch to the weekly remainder.");
                    Select(flyout, "WeeklyPeriodButton");
                    Check(changes.Count == 2, "Selecting the same period emitted an extra change.");

                    // Rebinding another account retains the global preference while resolving its own values.
                    var weeklyOnly = account with { Profile = account.Profile with { Id = "weekly-only" },
                        Snapshot = snapshot with { Windows = [snapshot.Windows[1]] } };
                    flyout.BindAccounts([weeklyOnly], "weekly-only", false, UsagePeriodPreference.FiveHour);
                    Check(Text(flyout, "CodexRingValueText") == "26%"
                        && ((TextBlock)flyout.FindName("UsagePeriodFallback")).Visibility == Visibility.Visible
                        && !((Button)flyout.FindName("CyclePeriodButton")).IsEnabled,
                        "Missing requested window did not explain its fallback.");
                    AccountUiChecks.Render(flyout, 440, null, null);
                    CheckChoiceLayout(flyout);
                    foreach (var status in new[] { CodexQuotaStatus.Stale, CodexQuotaStatus.Refreshing })
                    {
                        var overview = UsageAccountOverview.Create([account with { Snapshot = snapshot with { Status = status } }],
                            account.Profile.Id, UsagePeriodPreference.Weekly);
                        flyout.BindAccounts(overview.Accounts, overview.SelectedId, status == CodexQuotaStatus.Refreshing, overview.Preference);
                        WidgetFixture.BindOne(widget, overview.Selected, overview.Preference);
                        CheckProjection(flyout, widget, overview, 74);
                    }
                    var unknown = snapshot with { Windows = snapshot.Windows.Select(w => w with { UsedPercent = (double?)null }).ToArray() };
                    flyout.Bind(unknown, preference: UsagePeriodPreference.FiveHour);
                    WidgetFixture.BindSnapshot(widget, unknown, UsagePeriodPreference.FiveHour);
                    Check(Text(flyout, "CodexRingValueText") == "?" && WidgetFixture.RingValue(widget) == "?"
                        && WidgetFixture.Module(widget).Periods.All(line => line.RemainingText.Text.Contains('?'))
                        && !((Button)flyout.FindName("CyclePeriodButton")).IsEnabled, "Unknown usage was fabricated.");
                    Check(snapshot.LastSuccessfulRefresh == account.Snapshot.LastSuccessfulRefresh
                        && snapshot.Windows[0].UsedPercent == 12 && snapshot.Windows[1].UsedPercent == 74,
                        "Display selection changed the sample.");
                }
                finally { flyout.Close(); widget.Close(); }
            }
        }
        CheckAppPersistence(app);
        Console.WriteLine($"PASS: {count} usage-period WPF renders; shared detail/widget/tray projection, accessible selection, ring switch, account fallback, unknown/stale/refreshing states and App settings persistence.");
    }

    private static void CheckProjection(FlyoutWindow flyout, FloatingWidget widget, UsageAccountOverview overview, int expected)
    {
        // `expected` is the used percentage; the popup and widget rings show what is left of it.
        var caption = expected == 12 ? UiText.T("5-hour used", "5시간 사용") : UiText.T("Weekly used", "주간 사용");
        var leftCaption = expected == 12 ? UiText.T("5-hour left", "5시간 남음") : UiText.T("Weekly left", "주간 남음");
        Check(Text(flyout, "CodexRingValueText") == $"{100 - expected}%" && Text(flyout, "CodexRingSubLabel") == UiText.CodexLegendRemaining
            && Text(flyout, "RingPeriodText") == (expected == 74 ? UiText.T("Weekly", "주간") : UiText.T("5-hour", "5시간")),
            "Detail uses the wrong period.");
        var module = WidgetFixture.Module(widget);
        Check(module.RingValueText.Text.StartsWith($"{100 - expected}%", StringComparison.Ordinal)
            && module.Model!.Ring.CenterSubLabel == caption
            && module.Model.Ring.RemainingSubLabel == leftCaption, "Widget uses the wrong period.");
        // Choosing the ring's period must never hide the other period the account still has.
        Check(module.Periods.Count == overview.Snapshot.Windows.Count && module.Model!.Periods[0].IsRepresentative,
            "Widget hid a period the account still reports.");
        Check(overview.Tooltip.Contains($"{leftCaption} {100 - expected}%", StringComparison.Ordinal)
            && overview.Tooltip.Length <= 127, "Tray tooltip lost the selected period or exceeded its native limit.");
        var selectedOnly = overview.Snapshot with
        {
            Windows = overview.Snapshot.Windows.Where(w => w.UsedPercent == expected).ToArray()
        };
        foreach (var style in Enum.GetValues<TrayIconStyle>())
        foreach (var light in new[] { false, true })
        {
            using var icon = TrayIconRenderer.Render(overview.Snapshot, style, 24, lightTaskbar: light, preference: overview.Preference);
            using var reference = TrayIconRenderer.Render(selectedOnly, style, 24, lightTaskbar: light);
            using var actualBitmap = icon.ToBitmap();
            using var expectedBitmap = reference.ToBitmap();
            for (var y = 0; y < 24; y++)
            for (var x = 0; x < 24; x++)
                Check(actualBitmap.GetPixel(x, y) == expectedBitmap.GetPixel(x, y), "Tray icon rendered a different period.");
        }
    }

    // Details and trends start folded and answer their links; nothing is lost while they are closed.
    private static void CheckFoldedSections(FlyoutWindow flyout)
    {
        foreach (var (link, section) in new[] { ("DetailsLink", "DetailsPanel"), ("HistoryLink", "HistoryHost") })
        {
            var button = (Button)flyout.FindName(link);
            var panel = (FrameworkElement)flyout.FindName(section);
            var closed = AutomationProperties.GetName(button);
            Check(panel.Visibility == Visibility.Collapsed && button.Focusable
                && closed.EndsWith(UiText.T("Expand", "펼치기"), StringComparison.Ordinal), section + " did not start folded.");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(panel.Visibility == Visibility.Visible
                && AutomationProperties.GetName(button).EndsWith(UiText.T("Collapse", "접기"), StringComparison.Ordinal),
                link + " did not open its section.");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(panel.Visibility == Visibility.Collapsed && AutomationProperties.GetName(button) == closed,
                link + " did not close its section.");
        }
    }

    private static void CheckAccountSelector(FlyoutWindow flyout, CodexAccountView first)
    {
        var second = first with { Profile = first.Profile with { Id = "other-period-fixture", Label = "Synthetic other" },
            Snapshot = first.Snapshot with { Status = CodexQuotaStatus.Stale, TechnicalDetail = "timeout" } };
        var selections = new List<string>();
        void Selected(string id) => selections.Add(id);
        flyout.AccountSelected += Selected;
        try
        {
            flyout.BindAccounts([first, second], first.Profile.Id, false);
            var rows = (ItemsControl)flyout.FindName("AccountOverview");
            var switcher = (FrameworkElement)flyout.FindName("AccountSwitcher");
            var other = rows.Items.Cast<Button>().Single(row => (string)row.Tag == second.Profile.Id);
            Check(switcher.Visibility == Visibility.Visible && rows.Items.Count == 2 && other.Focusable
                && System.Windows.Input.KeyboardNavigation.GetIsTabStop(other)
                && AutomationProperties.GetName(other).Length > 0 && selections.Count == 0,
                "Account switcher is inaccessible or binding changed the selected account.");
            ((IInvokeProvider)new ButtonAutomationPeer(other).GetPattern(PatternInterface.Invoke)!).Invoke();
            flyout.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
            Check(selections.SequenceEqual([second.Profile.Id]), "Switcher did not emit one display-account selection.");
            flyout.BindAccounts([first, second], second.Profile.Id, false);
            Check(AutomationProperties.GetName(other).EndsWith(UiText.T("Selected", "선택됨"), StringComparison.Ordinal)
                && selections.Count == 1, "Account rebind fired a duplicate selection or lost the selected state.");
            flyout.BindAccounts([first], first.Profile.Id, false);
            Check(switcher.Visibility == Visibility.Collapsed && selections.Count == 1,
                "Single-account binding left a redundant switcher or emitted selection.");
        }
        finally { flyout.AccountSelected -= Selected; }
    }

    private static void CheckChoiceLayout(FlyoutWindow flyout)
    {
        // The menu is a popup, so its content is laid out here without opening a native window.
        var menu = (FrameworkElement)((System.Windows.Controls.Primitives.Popup)flyout.FindName("PeriodPopup")).Child;
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
        var lastBottom = 0d;
        foreach (var name in new[] { "AutoPeriodButton", "FiveHourPeriodButton", "WeeklyPeriodButton" })
        {
            var choice = (RadioButton)flyout.FindName(name);
            var top = choice.TranslatePoint(new Point(), menu).Y;
            var corner = choice.TranslatePoint(new Point(choice.ActualWidth, choice.ActualHeight), menu);
            Check(top >= lastBottom - 1 && corner.X <= menu.ActualWidth + 1
                && choice.ActualHeight >= 30 && choice.Focusable, "Period choices overlap or are inaccessible.");
            lastBottom = corner.Y;
        }
        var opener = (Button)flyout.FindName("PeriodMenuButton");
        Check(opener.IsEnabled && opener.Focusable && opener.ActualHeight >= 28
            && AutomationProperties.GetName(opener).StartsWith(UiText.T("Display period", "표시 기간"), StringComparison.Ordinal),
            "The period menu cannot be reached.");
    }

    private static void CheckAppPersistence(App app)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var settingsField = typeof(App).GetField("_settings", flags)!;
        var storeField = typeof(App).GetField("_settingsStore", flags)!;
        var flyoutField = typeof(App).GetField("_flyout", flags)!;
        var previous = new[] { settingsField.GetValue(app), storeField.GetValue(app), flyoutField.GetValue(app) };
        var root = Path.Combine(Path.GetTempPath(), "CycleArc-period-ui-" + Guid.NewGuid().ToString("N"));
        var store = new SettingsStore(Path.Combine(root, "settings.json"));
        FlyoutWindow? flyout = null;
        try
        {
            settingsField.SetValue(app, new AppSettings());
            storeField.SetValue(app, store);
            flyoutField.SetValue(app, null);
            typeof(App).GetMethod("EnsureFlyout", flags)!.Invoke(app, null);
            flyout = (FlyoutWindow)flyoutField.GetValue(app)!;
            flyout.Bind(Sample(UsageProviderId.Claude));
            Select(flyout, "WeeklyPeriodButton");
            var restored = new SettingsStore(Path.Combine(root, "settings.json")).Load();
            Check(restored.UsagePeriod == UsagePeriodPreference.Weekly, "The App event did not persist the period.");
            var settingsWindow = new SettingsWindow(restored);
            try
            {
                ((Button)settingsWindow.FindName("SaveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(restored.UsagePeriod == UsagePeriodPreference.Weekly, "Unrelated settings save lost the period.");
            }
            finally { settingsWindow.Close(); }
            var reopened = new FlyoutWindow();
            try
            {
                reopened.Bind(Sample(UsageProviderId.Claude), preference: restored.UsagePeriod);
                Check(Text(reopened, "CodexRingValueText") == "26%", "Reload did not retain the saved period.");
            }
            finally { reopened.Close(); }

            // A failed atomic save must not leave the detail ahead of the tray/widget.
            var blockedDirectory = Path.Combine(root, "file-instead-of-directory");
            File.WriteAllText(blockedDirectory, "isolated fixture");
            storeField.SetValue(app, new SettingsStore(Path.Combine(blockedDirectory, "settings.json")));
            var saveFailed = false;
            try { Select(flyout, "FiveHourPeriodButton"); }
            catch (IOException) { saveFailed = true; }
            Check(saveFailed && ((AppSettings)settingsField.GetValue(app)!).UsagePeriod == UsagePeriodPreference.Weekly
                && flyout.UsagePeriod == UsagePeriodPreference.Weekly
                && Text(flyout, "CodexRingValueText") == "26%"
                && store.Load().UsagePeriod == UsagePeriodPreference.Weekly,
                "Failed period save did not restore the previous display and saved setting.");
        }
        finally
        {
            flyout?.Close();
            settingsField.SetValue(app, previous[0]);
            storeField.SetValue(app, previous[1]);
            flyoutField.SetValue(app, previous[2]);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void Select(FlyoutWindow flyout, string name) =>
        ((ISelectionItemProvider)new RadioButtonAutomationPeer((RadioButton)flyout.FindName(name))
            .GetPattern(PatternInterface.SelectionItem)!).Select();

    private static string Text(Window window, string name) => ((TextBlock)window.FindName(name)).Text;
    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }

    private static CodexQuotaSnapshot Sample(UsageProviderId provider)
    {
        var received = DateTimeOffset.Now.AddMinutes(-12);
        return new(CodexQuotaStatus.Available, null, received, received, null, null, null,
            [new("five_hour", 12, 300, received.AddHours(2), CodexWindowKind.FiveHour),
             new("seven_day", 74, 10080, received.AddDays(3), CodexWindowKind.Weekly)], null)
        { Provider = provider };
    }
}
