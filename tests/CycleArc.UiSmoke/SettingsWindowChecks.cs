using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>
/// The settings window at the size it actually opens at.
///
/// Each tab scrolls when it has to, so long content is never unreachable. What must not happen
/// is the first tab arriving already scrolled: the window opens on General, and a person who
/// does not notice a scrollbar there simply does not see the rest of it. The documentation
/// preview is rendered at the same declared size, so a General tab that overflows also produces
/// a screenshot cut through the middle of a line.
/// </summary>
internal static class SettingsWindowChecks
{
    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previousLanguage = UiText.Language;
        var checks = 0;
        var worst = 0d;
        var firstTab = new List<(string Where, double Overflow, double Width, double Height)>();
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                applyTheme.Invoke(null, [theme]);
                var window = new SettingsWindow(new AppSettings
                {
                    UiLanguage = language,
                    Theme = theme,
                    FloatingWidgetEnabled = true
                });
                try
                {
                    // The size the window declares is the size it opens at, and the size the
                    // documentation exporter renders it at. Read it rather than repeating it.
                    var width = window.Width;
                    var height = window.Height;
                    var content = (FrameworkElement)window.Content;
                    var tabs = (TabControl)window.FindName("SettingsTabs");
                    var snap = (CheckBox)window.FindName("EdgeSnapBox");
                    Check(snap.IsChecked == true && snap.IsEnabled, "Edge snapping must default on independently of widget visibility.");
                    Check(AutomationProperties.GetName(snap) == UiText.T("Snap windows to screen edges", "화면 가장자리에 자동 정렬"),
                        "Edge snapping needs the localized accessible name.");
                    checks += 2;

                    var assembly = typeof(SettingsWindow).Assembly;
                    var buildVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                        ?? assembly.GetName().Version?.ToString() ?? "?";
                    var versionText = (TextBlock)window.FindName("VersionText");
                    Check(versionText.Text == "v" + buildVersion.Split('+')[0]
                        && Equals(versionText.ToolTip, buildVersion)
                        && AutomationProperties.GetName(versionText) == UiText.T("Current version", "현재 실행 버전") + " " + buildVersion,
                        "The settings version must match the running assembly and expose its full build version.");
                    checks++;

                    foreach (var name in new[] { "GeneralTab", "WidgetTab", "AlertsTab", "ConnectionTab" })
                    {
                        var tab = (TabItem)window.FindName(name);
                        var scroller = ArrangeTab(content, tabs, tab, new Size(width, height));
                        var overflow = scroller.ScrollableHeight;
                        worst = Math.Max(worst, overflow);
                        var where = $"{name} at {language}/{theme}";

                        // Whatever a tab's height, its content must be reachable by scrolling.
                        Check(scroller.VerticalScrollBarVisibility == ScrollBarVisibility.Auto,
                            $"{where} cannot scroll, so overflowing content would be unreachable.");
                        checks++;

                        CheckTextNotClipped(scroller, where);
                        checks++;

                        if (directory is not null)
                        {
                            var suffix = $"{(language == UiLanguage.English ? "en" : "ko")}-{theme.ToString().ToLowerInvariant()}";
                            DocumentationScreenshots.Save(window,
                                Path.Combine(directory, $"{DefaultPreviewName(name)}-{suffix}.png"), width, height);
                        }

                        // The rest of a long tab, with everything it can unfold.
                        if (directory is not null && name != "GeneralTab")
                        {
                            var folded = Descendants<Expander>(scroller).ToArray();
                            foreach (var expander in folded) expander.IsExpanded = true;
                            content.Measure(new Size(width, 1700));
                            content.Arrange(new Rect(0, 0, width, 1700));
                            content.UpdateLayout();
                            CheckTextNotClipped(scroller, where + " unfolded");
                            DocumentationScreenshots.Save(window, Path.Combine(directory,
                                $"{DefaultPreviewName(name)}-full-{(language == UiLanguage.English ? "en" : "ko")}-{theme.ToString().ToLowerInvariant()}.png"), width, 1700);
                            foreach (var expander in folded) expander.IsExpanded = false;
                            ArrangeTab(content, tabs, tab, new Size(width, height));
                        }

                        if (name == "GeneralTab")
                        {
                            // Collected across every language and theme, so one failure reports the
                            // whole picture instead of the first combination that happens to overflow.
                            firstTab.Add(($"{language}/{theme}", overflow, width, height));
                        }
                    }

                    var compactSize = new Size(window.MinWidth, window.MinHeight);
                    foreach (var name in new[] { "GeneralTab", "WidgetTab", "AlertsTab", "ConnectionTab" })
                    {
                        var tab = (TabItem)window.FindName(name);
                        var scroller = ArrangeTab(content, tabs, tab, compactSize);
                        var where = $"{name} at compact {language}/{theme}";
                        var heading = (TextBlock)window.FindName("WindowHeading");
                        var first = (TabItem)window.FindName("GeneralTab");
                        Check(heading.TranslatePoint(new Point(heading.ActualWidth, 0), content).X + 6
                            <= first.TranslatePoint(new Point(), content).X, $"{where}: heading meets the tabs.");
                        Check(scroller.VerticalScrollBarVisibility == ScrollBarVisibility.Auto,
                            $"{where} cannot scroll, so overflowing content would be unreachable.");
                        CheckTextNotClipped(scroller, where);
                        checks += 2;
                        if (directory is not null)
                        {
                            var suffix = $"{(language == UiLanguage.English ? "en" : "ko")}-{theme.ToString().ToLowerInvariant()}";
                            DocumentationScreenshots.Save(window,
                                Path.Combine(directory, $"{CompactPreviewName(name)}-{suffix}.png"),
                                compactSize.Width, compactSize.Height);
                        }
                    }

                    tabs.SelectedItem = window.FindName("GeneralTab");
                    ArrangeTab(content, tabs, (TabItem)window.FindName("GeneralTab"), compactSize);
                    var compactScroll = (ScrollViewer)((TabItem)tabs.SelectedItem).Content;
                    snap.BringIntoView();
                    content.UpdateLayout();
                    var label = (TextBlock)window.FindName("EdgeSnapLabel");
                    Check(label.ActualHeight + 0.5 >= label.DesiredSize.Height && snap.ActualWidth >= 44,
                        "The edge option clips at the minimum settings size.");
                    Check(compactScroll.ScrollableHeight >= 0 && compactScroll.VerticalScrollBarVisibility == ScrollBarVisibility.Auto,
                        "Compact settings must keep every option reachable.");
                    checks += 2;

                    CheckWidgetOptionEnablement(window, content);
                    checks += 2;
                    checks += CheckHelpExpander(window, content, tabs, "GeneralTab", "TrayDetails", language, theme);
                    checks += CheckHelpExpander(window, content, tabs, "ConnectionTab", "ConnectionHelp", language, theme);
                    CheckFinancialInput(language, theme, directory);
                    checks++;
                }
                finally { window.Close(); }
            }
            CheckSavingSnapOption();
            checks += 9;
            CheckCancelPreservesSettings();
            CheckUsageBasis();
            checks++;
            CheckApplyKeepsWindowOpen();
            checks++;
            CheckCloseAsksBeforeDiscarding();
            checks++;
            CheckCodexPathFeedback();
            checks++;
            CheckOutsideChanges();
            CheckAlertAndShortcutOptions();
            checks++;
            CheckCaptionTabsTakeClicks();
            checks++;
            CheckInvalidCloseAndHotkey();
            checks++;
        }
        finally
        {
            UiText.SetLanguage(previousLanguage);
            applyTheme.Invoke(null, [AppTheme.Dark]);
        }

        var overflowing = firstTab.Where(entry => entry.Overflow > 0.5).ToArray();
        Check(overflowing.Length == 0,
            "The settings window opens on General, so that tab must fit the size the window "
            + "declares. It does not: "
            + string.Join("; ", overflowing.Select(entry =>
                $"{entry.Where} overflows by {entry.Overflow:n0} DIP at {entry.Width:n0}x{entry.Height:n0}")));

        Console.WriteLine($"PASS: {checks} settings window checks; General fits its declared size in both "
            + $"languages and themes (worst tab overflow {worst:n0} DIP), every tab scrolls, and the "
            + "default/compact EN/KO and Dark/Light previews were rendered.");
    }

    private static void CheckFinancialInput(UiLanguage language, AppTheme theme, string? directory)
    {
        var settings = new AppSettings { Theme = theme, UiLanguage = language, UsageAlertsEnabled = false,
            FinancialAlerts = new() { ClaudeSpendEnabled = true, ClaudeSpendThresholdPercent = 70 } };
        var window = new SettingsWindow(settings);
        try
        {
            var saves = 0;
            window.Saved += _ => saves++;
            var tabs = (TabControl)window.FindName("SettingsTabs");
            var tab = (TabItem)window.FindName("AlertsTab");
            var scroller = ArrangeTab((FrameworkElement)window.Content, tabs, tab, new Size(window.Width, window.Height));
            var expander = (Expander)((StackPanel)window.FindName("FinancialSettingsHost")).Children[0];
            var claude = (TextBox)window.FindName("ClaudeThreshold");
            void Click(string name) => ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(expander.IsEnabled && expander.Header.ToString()!.Contains('1')
                && !((CheckBox)window.FindName("UsageAlertPaceBox")).IsEnabled,
                "Independent financial alerts should show their enabled count even with usage alerts off.");
            ((CheckBox)window.FindName("HotkeyBox")).IsChecked = true;
            foreach (var (name, bad) in new[] { ("ClaudeThreshold", "101%"), ("ClaudeThreshold", "90%%"),
                ("CursorThreshold", ""), ("BalanceThreshold", "-1"), ("BalanceThreshold", "1,2,3"),
                ("ExpiryDays", "1.5"), ("ExpiryDays", "31") })
            {
                var input = (TextBox)window.FindName(name);
                var saved = input.Text;
                input.Text = bad;
                Check(AutomationProperties.GetHelpText(input).Length > 0 && window.HasPendingChanges,
                    $"{name}: missing immediate validation feedback.");
                tabs.SelectedIndex = 0;
                expander.IsExpanded = false;
                Click("ApplyButton");
                Check(tab.IsSelected && expander.IsExpanded && saves == 0 && !settings.GlobalHotkeyEnabled
                    && settings.FinancialAlerts.ClaudeSpendThresholdPercent == 70 && input.Text == bad,
                    $"{name}: invalid Apply changed the live settings or hid the edit.");
                Click("SaveButton");
                Check(saves == 0 && settings.FinancialAlerts.ResetExpiryLeadDays == 3,
                    $"{name}: invalid Save committed an edit.");
                if (directory is not null && bad == "101%")
                {
                    ((FrameworkElement)window.Content).UpdateLayout();
                    CheckTextNotClipped(scroller, "alerts validation");
                    DocumentationScreenshots.Save(window, Path.Combine(directory,
                        $"settings-alerts-validation-{language}-{theme}.png"), window.Width, window.Height);
                }
                input.Text = saved;
                Check(string.IsNullOrEmpty(AutomationProperties.GetHelpText(input)), $"{name}: error stayed after correction.");
            }

            claude.Text = "90%";
            ((TextBox)window.FindName("CursorThreshold")).Text = " 85.5 % ";
            ((TextBox)window.FindName("BalanceThreshold")).Text = "0";
            Click("ApplyButton");
            Check(saves == 1 && claude.Text == "90" && !window.HasPendingChanges
                && settings.FinancialAlerts is { ClaudeSpendThresholdPercent: 90, CursorSpendThresholdPercent: 85.5m,
                    CodexLowBalanceThreshold: 0 } && settings.GlobalHotkeyEnabled,
                "Valid percent, zero or fractional input did not reach the saved settings intact.");
            Check(!window.RefreshIntervalChanged && !window.CodexPathChanged, "A local edit requests a usage check.");
            ((TextBox)window.FindName("CodexExeBox")).Text = @"C:\CycleArc-Samples\codex.exe";
            Click("ApplyButton");
            Check(window.CodexPathChanged && !window.RefreshIntervalChanged, "A Codex path change did not stay scoped.");
            ((ComboBox)window.FindName("RefreshIntervalBox")).SelectedIndex = 0;
            Click("ApplyButton");
            Check(window.RefreshIntervalChanged && !window.CodexPathChanged, "An interval edit reused a prior path change.");
            ((Slider)window.FindName("WidgetOpacityBox")).Value = 0.6;
            Click("ApplyButton");
            Check(!window.RefreshIntervalChanged && !window.CodexPathChanged, "An opacity change requests a usage check.");
        }
        finally { window.Close(); }
    }

    private static void CheckInvalidCloseAndHotkey()
    {
        var settings = new AppSettings();
        var window = new SettingsWindow(settings) { ShowActivated = false, ShowInTaskbar = false,
            Left = TestDesktop.X + 40, Top = TestDesktop.Y + 40, WindowStartupLocation = WindowStartupLocation.Manual };
        try
        {
            window.Show();
            window.ConfirmCloseForTest = () => SettingsCloseChoice.Save;
            var input = (TextBox)window.FindName("ExpiryDays");
            input.Text = "0";
            window.Close();
            window.UpdateLayout();
            Check(window.IsVisible && ((TabItem)window.FindName("AlertsTab")).IsSelected && input.IsVisible
                && settings.FinancialAlerts.ResetExpiryLeadDays == 3, "Save on close accepted an invalid day count.");
            var page = (ScrollViewer)((TabItem)window.FindName("AlertsTab")).Content;
            var error = AccountUiChecks.Descendants<TextBlock>(page).Single(t => t.Text == AutomationProperties.GetHelpText(input));
            Check(input.SelectionLength == input.Text.Length && input.TranslatePoint(new Point(0, 0), page).Y >= -1
                && error.TranslatePoint(new Point(0, error.ActualHeight), page).Y <= page.ActualHeight + 1,
                "After save on close, the invalid input and its error must both be in view.");
            window.ShowHotkeySetting();
            Check(((TabItem)window.FindName("GeneralTab")).IsSelected && ((CheckBox)window.FindName("HotkeyBox")).IsVisible
                && input.Text == "0", "A shortcut warning must reveal its option and preserve other edits.");
            input.Text = "7";
            window.Close();
            Check(!window.IsVisible && settings.FinancialAlerts.ResetExpiryLeadDays == 7, "Corrected close did not commit.");
        }
        finally
        {
            window.ConfirmCloseForTest = () => SettingsCloseChoice.Discard;
            if (window.IsVisible) window.Close();
        }
    }

    // The tabs sit in the window caption. Without the chrome flag a click on one would drag the
    // window instead of switching pages, which an offscreen render cannot show.
    private static void CheckCaptionTabsTakeClicks()
    {
        var window = new SettingsWindow(new AppSettings()) { ShowActivated = false, Left = -20000, Top = -20000 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var caption = System.Windows.Shell.WindowChrome.GetWindowChrome(window).CaptionHeight;
            foreach (var name in new[] { "GeneralTab", "WidgetTab", "AlertsTab", "ConnectionTab", "CloseSettingsButton" })
            {
                var target = (FrameworkElement)window.FindName(name);
                var centre = target.TranslatePoint(new Point(target.ActualWidth / 2, target.ActualHeight / 2), window);
                var hit = window.InputHitTest(centre);
                Check(centre.Y < caption && hit is DependencyObject && target.IsAncestorOf((DependencyObject)hit)
                    && System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(hit),
                    $"A click on {name} moves the window instead of reaching it.");
            }
        }
        finally { window.Close(); }
    }

    private static ScrollViewer ArrangeTab(FrameworkElement content, TabControl tabs, TabItem tab, Size size)
    {
        tabs.SelectedItem = tab;
        content.UpdateLayout();
        content.Measure(size);
        content.Arrange(new Rect(new Point(), size));
        content.UpdateLayout();
        var scroller = (ScrollViewer)tab.Content;
        scroller.ScrollToTop();
        content.UpdateLayout();
        return scroller;
    }

    private static string DefaultPreviewName(string tabName) => tabName switch
    {
        "GeneralTab" => "settings",
        "WidgetTab" => "settings-widget",
        "AlertsTab" => "settings-alerts",
        "ConnectionTab" => "settings-connection",
        _ => throw new ArgumentOutOfRangeException(nameof(tabName))
    };

    private static string CompactPreviewName(string tabName) => tabName switch
    {
        "GeneralTab" => "settings-compact",
        "WidgetTab" => "settings-widget-compact",
        "AlertsTab" => "settings-alerts-compact",
        "ConnectionTab" => "settings-connection-compact",
        _ => throw new ArgumentOutOfRangeException(nameof(tabName))
    };

    private static void CheckTextNotClipped(ScrollViewer scroller, string where)
    {
        foreach (var text in Descendants<TextBlock>(scroller).Where(t =>
                     t.Text.Length > 0 && t.RenderSize.Width > 0 && IsVisibleWithin(t, scroller)))
        {
            var bounds = text.TransformToAncestor(scroller).TransformBounds(new Rect(text.RenderSize));
            // DesiredSize includes Margin; ActualWidth measures only the text element.
            var margin = text.Margin.Left + text.Margin.Right;
            var desiredWidth = Math.Max(0, text.DesiredSize.Width - margin);
            Check(text.ActualWidth + 0.5 >= Math.Min(desiredWidth, Math.Max(0, scroller.ActualWidth - margin))
                && bounds.Left >= -0.5 && bounds.Right <= scroller.ViewportWidth + 0.5,
                $"{where}: '{text.Text}' is clipped horizontally ({text.ActualWidth:n1} < {desiredWidth:n1} DIP).");
        }
    }

    private static bool IsVisibleWithin(DependencyObject element, DependencyObject ancestor)
    {
        for (var current = element; current is not null; current = System.Windows.Media.VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement visual && visual.Visibility != Visibility.Visible) return false;
            if (ReferenceEquals(current, ancestor)) return true;
        }
        return false;
    }

    private static void CheckWidgetOptionEnablement(SettingsWindow window, FrameworkElement content)
    {
        var enabled = (CheckBox)window.FindName("WidgetBox");
        var alwaysOnTop = (CheckBox)window.FindName("WidgetTopBox");
        var clickThrough = (CheckBox)window.FindName("WidgetClickThroughBox");
        var opacity = (Slider)window.FindName("WidgetOpacityBox");

        enabled.IsChecked = false;
        content.UpdateLayout();
        Check(!alwaysOnTop.IsEnabled && !clickThrough.IsEnabled && !opacity.IsEnabled,
            "Disabling the widget must disable its dependent options.");

        enabled.IsChecked = true;
        content.UpdateLayout();
        Check(alwaysOnTop.IsEnabled && clickThrough.IsEnabled && opacity.IsEnabled,
            "Enabling the widget must enable its dependent options.");

        // The mini switch starts from the saved value and counts as an unapplied change.
        var mini = (CheckBox)window.FindName("WidgetMiniBox");
        var apply = (Button)window.FindName("ApplyButton");
        var before = apply.IsEnabled;
        Check(mini.IsChecked == false, "Mini widget is not off by default in Settings.");
        mini.IsChecked = true;
        Check(apply.IsEnabled, "Turning the mini widget on is not an unapplied change.");
        mini.IsChecked = false;
        Check(apply.IsEnabled == before, "Turning the mini widget back off left an unapplied change.");
    }

    private static int CheckHelpExpander(SettingsWindow window, FrameworkElement content, TabControl tabs,
        string tabName, string expanderName, UiLanguage language, AppTheme theme)
    {
        var tab = (TabItem)window.FindName(tabName);
        var scroller = ArrangeTab(content, tabs, tab, new Size(window.Width, window.Height));
        var expander = (Expander)window.FindName(expanderName);
        var where = $"{expanderName} at {language}/{theme}";
        Check(!expander.IsExpanded, $"{where} must be collapsed by default.");
        var checks = 1;

        expander.IsExpanded = true;
        content.UpdateLayout();
        scroller.UpdateLayout();
        var helpContent = expander.Content as FrameworkElement;
        Check(expander.IsExpanded && helpContent is not null
            && helpContent.Visibility == Visibility.Visible
            && helpContent.DesiredSize.Height > 0 && helpContent.RenderSize.Height > 0,
            $"{where} did not reveal its help content.");
        checks++;

        CheckTextNotClipped(scroller, $"{where} expanded");
        checks++;

        scroller.ScrollToEnd();
        content.UpdateLayout();
        scroller.UpdateLayout();
        var expandedContent = helpContent!;
        var bounds = expandedContent.TransformToAncestor(scroller).TransformBounds(new Rect(expandedContent.RenderSize));
        Check(expandedContent.Visibility == Visibility.Visible && expandedContent.RenderSize.Height > 0
            && bounds.Top >= -1 && bounds.Bottom <= scroller.ActualHeight + 1,
            $"{where} help content cannot be reached by scrolling its tab.");
        checks++;

        expander.IsExpanded = false;
        content.UpdateLayout();
        Check(!expander.IsExpanded, $"{where} could not return to its collapsed state.");
        return checks + 1;
    }

    private static void CheckSavingSnapOption()
    {
        var settings = new AppSettings
        {
            WidgetLeft = 600, WidgetTop = 500, FlyoutLeft = 200, FlyoutTop = 300,
            WidgetHorizontalAnchor = HorizontalEdgeAnchor.Right, WidgetVerticalAnchor = VerticalEdgeAnchor.Bottom,
            FlyoutHorizontalAnchor = HorizontalEdgeAnchor.Left, FlyoutVerticalAnchor = VerticalEdgeAnchor.Top
        };
        // Drive the production Save button, without App startup or the user's settings store.
        foreach (var enabled in new[] { true, false, true })
        {
            var window = new SettingsWindow(settings);
            AppSettings? saved = null;
            window.Saved += value => saved = value;
            ((CheckBox)window.FindName("EdgeSnapBox")).IsChecked = enabled;
            ((Button)window.FindName("SaveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(ReferenceEquals(settings, saved) && settings.SnapWindowsToScreenEdges == enabled,
                "The settings save path dropped the edge option.");
            if (enabled && settings.WidgetHorizontalAnchor == HorizontalEdgeAnchor.Right)
                Check(settings.FlyoutHorizontalAnchor == HorizontalEdgeAnchor.Left, "Unrelated Save lost an independent anchor.");
            else
                Check(settings.WidgetHorizontalAnchor == HorizontalEdgeAnchor.None
                    && settings.WidgetVerticalAnchor == VerticalEdgeAnchor.None
                    && settings.FlyoutHorizontalAnchor == HorizontalEdgeAnchor.None
                    && settings.FlyoutVerticalAnchor == VerticalEdgeAnchor.None, "Disabled anchors reattached on Save.");
            Check(settings.WidgetLeft == 600 && settings.FlyoutLeft == 200, "Changing the option moved a saved window.");
        }
    }

    // Apply commits through the Save path without closing; it is enabled only while an edit
    // differs. The opacity slider previews live and a close without applying reverts the preview.
    private static void CheckApplyKeepsWindowOpen()
    {
        var settings = new AppSettings { WidgetOpacity = 0.7, UsageAlertsEnabled = true };
        var window = new SettingsWindow(settings);
        var closed = false;
        var saves = 0;
        var previews = new List<double>();
        window.Closed += (_, _) => closed = true;
        window.Saved += value => { Check(ReferenceEquals(value, settings), "Apply saved a different settings object."); saves++; };
        window.WidgetOpacityPreviewed += previews.Add;
        var apply = (Button)window.FindName("ApplyButton");
        var opacity = (Slider)window.FindName("WidgetOpacityBox");
        var alerts = (CheckBox)window.FindName("UsageAlertsBox");
        try
        {
            Check(!apply.IsEnabled && previews.Count == 0, "Apply is enabled, or a preview ran, before any edit.");
            opacity.Value = 0.5;
            Check(apply.IsEnabled && previews is [var shown] && Math.Abs(shown - 0.5) < 0.001
                && Math.Abs(settings.WidgetOpacity - 0.7) < 0.001,
                "Moving the opacity slider did not preview it without saving.");
            alerts.IsChecked = false;
            alerts.IsChecked = true;
            Check(apply.IsEnabled, "Undoing an unrelated edit hid the pending opacity change.");

            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!closed && saves == 1 && Math.Abs(settings.WidgetOpacity - 0.5) < 0.001 && !apply.IsEnabled,
                "Apply closed the window, skipped the save path or stayed enabled.");

            ((Button)window.FindName("ResetWidgetPositionButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(apply.IsEnabled, "A pending position reset does not enable Apply.");
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(saves == 2 && !window.ResetWidgetPositionOnSave && !apply.IsEnabled,
                "Apply repeated a position reset after it ran.");

            opacity.Value = 0.9;
            ((Button)window.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(closed && saves == 2 && Math.Abs(settings.WidgetOpacity - 0.5) < 0.001
                && Math.Abs(previews[^1] - 0.5) < 0.001,
                "Cancel after Apply lost the applied value or left the unapplied preview on the widget.");

            var floor = new SettingsWindow(new AppSettings { WidgetOpacity = 0.25 });
            try
            {
                Check(!((Button)floor.FindName("ApplyButton")).IsEnabled,
                    "An opacity below the slider floor counts as an edit on open.");
            }
            finally { floor.Close(); }
        }
        finally { if (!closed) window.Close(); }
    }

    // Closing a visible window with edits asks: Stay keeps it open with the edit, Save commits,
    // Discard leaves the settings untouched. Cancel and an unedited close never ask.
    private static void CheckCloseAsksBeforeDiscarding()
    {
        foreach (var (choice, closeByEscape) in new[]
        {
            (SettingsCloseChoice.Stay, false), (SettingsCloseChoice.Save, true), (SettingsCloseChoice.Discard, false)
        })
        {
            var settings = new AppSettings { UsageAlertsEnabled = true };
            var window = new SettingsWindow(settings) { ShowActivated = false, Left = -20000, Top = -20000 };
            var asked = 0;
            var closed = false;
            window.ConfirmCloseForTest = () => { asked++; return choice; };
            window.Closed += (_, _) => closed = true;
            try
            {
                window.Show();
                ((CheckBox)window.FindName("UsageAlertsBox")).IsChecked = false;
                if (closeByEscape)
                    window.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                        PresentationSource.FromVisual(window)!, 0, System.Windows.Input.Key.Escape)
                    { RoutedEvent = UIElement.PreviewKeyDownEvent });
                else
                    ((Button)window.FindName("CloseSettingsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(asked == 1, $"Closing with an edit did not ask exactly once ({choice}).");
                Check(closed == (choice != SettingsCloseChoice.Stay), $"The close prompt answer {choice} did not decide closing.");
                Check(settings.UsageAlertsEnabled == (choice != SettingsCloseChoice.Save),
                    $"The close prompt answer {choice} saved the wrong value.");
            }
            finally
            {
                window.ConfirmCloseForTest = () => SettingsCloseChoice.Discard;
                if (!closed) window.Close();
            }
        }

        var cancelled = new AppSettings { UsageAlertsEnabled = true };
        var cancel = new SettingsWindow(cancelled) { ShowActivated = false, Left = -20000, Top = -20000 };
        var cancelAsked = false;
        cancel.ConfirmCloseForTest = () => { cancelAsked = true; return SettingsCloseChoice.Stay; };
        cancel.Show();
        ((CheckBox)cancel.FindName("UsageAlertsBox")).IsChecked = false;
        ((Button)cancel.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!cancelAsked && !cancel.IsVisible && cancelled.UsageAlertsEnabled, "Cancel asked, stayed open or saved.");

        var unchanged = new SettingsWindow(new AppSettings()) { ShowActivated = false, Left = -20000, Top = -20000 };
        var unchangedAsked = false;
        unchanged.ConfirmCloseForTest = () => { unchangedAsked = true; return SettingsCloseChoice.Stay; };
        unchanged.Show();
        unchanged.Close();
        Check(!unchangedAsked && !unchanged.IsVisible, "Closing settings without edits asked anyway.");
    }

    // The near-limit threshold, the available-again alert and the global shortcut are edits
    // like any other: Apply turns on, Save keeps them, and turning alerts off greys the details.
    // The widget and the tray menu stay usable while settings are open; what they change must show
    // here and survive Save, and an edit waiting here must survive them.
    private static void CheckOutsideChanges()
    {
        var settings = new AppSettings { FloatingWidgetEnabled = true, WidgetMini = true };
        var window = new SettingsWindow(settings);
        try
        {
            CheckBox Box(string name) => (CheckBox)window.FindName(name);
            var apply = (Button)window.FindName("ApplyButton");
            settings.WidgetMini = false;
            window.SyncOutsideChanges();
            Check(Box("WidgetMiniBox").IsChecked == false && !apply.IsEnabled, "Settings kept the old widget kind or called it an edit.");
            Box("WidgetTopBox").IsChecked = false;
            settings.FloatingWidgetEnabled = false;
            settings.WidgetClickThrough = true;
            window.SyncOutsideChanges();
            Check(Box("WidgetBox").IsChecked == false && Box("WidgetClickThroughBox").IsChecked == true && Box("WidgetTopBox").IsChecked == false && apply.IsEnabled,
                "An outside change was missed or dropped a waiting edit.");
            ((Button)window.FindName("SaveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!settings.WidgetMini && !settings.FloatingWidgetEnabled && settings.WidgetClickThrough && !settings.WidgetAlwaysOnTop,
                "Save took back a change made on the widget.");
        }
        finally { window.Close(); }
    }

    private static void CheckAlertAndShortcutOptions()
    {
        var settings = new AppSettings();
        var window = new SettingsWindow(settings);
        try
        {
            var threshold = (ComboBox)window.FindName("UsageAlertThresholdBox");
            var restored = (CheckBox)window.FindName("UsageAlertRestoredBox");
            var pace = (CheckBox)window.FindName("UsageAlertPaceBox");
            var hotkey = (CheckBox)window.FindName("HotkeyBox");
            var apply = (Button)window.FindName("ApplyButton");
            Check(threshold.Items.Count == UsageAlertOptions.NearLimitChoices.Count
                && threshold.SelectedIndex == UsageAlertOptions.NearLimitChoices.ToList().IndexOf(85)
                && restored.IsChecked == true && pace.IsChecked == true && hotkey.IsChecked == false && !apply.IsEnabled,
                "Alert and shortcut options do not open at their defaults.");
            Check(((string)threshold.SelectedItem).StartsWith("15%", StringComparison.Ordinal), "The alert level is not what is left.");
            threshold.SelectedIndex = UsageAlertOptions.NearLimitChoices.ToList().IndexOf(70);
            pace.IsChecked = false;
            Check(apply.IsEnabled, "The early-end alert edit does not enable Apply.");
            restored.IsChecked = false;
            hotkey.IsChecked = true;
            Check(apply.IsEnabled, "Alert or shortcut edits do not enable Apply.");
            ((Button)window.FindName("SaveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(settings.UsageAlertNearLimitPercent == 70 && !settings.UsageAlertRestoredEnabled && !settings.UsageAlertPaceEnabled && settings.GlobalHotkeyEnabled,
                "Save dropped the alert threshold, the available-again choice or the global shortcut.");
        }
        finally { window.Close(); }

        var off = new SettingsWindow(new AppSettings { UsageAlertsEnabled = false });
        try
        {
            Check(!((ComboBox)off.FindName("UsageAlertThresholdBox")).IsEnabled, "Alert details stay active while alerts are off.");
        }
        finally { off.Close(); }
    }

    // A typed path that cannot start Codex says so beside the box; empty means automatic.
    private static void CheckCodexPathFeedback()
    {
        var window = new SettingsWindow(new AppSettings());
        try
        {
            var box = (TextBox)window.FindName("CodexExeBox");
            var problem = (TextBlock)window.FindName("CodexPathProblem");
            Check(problem.Visibility == Visibility.Collapsed, "An empty Codex path shows a problem.");
            box.Text = @"C:\CycleArc-missing-" + Guid.NewGuid().ToString("N") + @"\codex.exe";
            Check(problem.Visibility == Visibility.Visible && problem.Text.Length > 0, "A missing Codex file shows no problem.");
            box.Text = "codex.exe";
            Check(problem.Visibility == Visibility.Visible, "A relative Codex path shows no problem.");
            var real = Path.Combine(Path.GetTempPath(), "cyclearc-codex-" + Guid.NewGuid().ToString("N"), "codex.cmd");
            Directory.CreateDirectory(Path.GetDirectoryName(real)!);
            File.WriteAllText(real, "@echo off");
            try
            {
                box.Text = real;
                Check(problem.Visibility == Visibility.Collapsed, "An existing codex.cmd shows a problem.");
            }
            finally { Directory.Delete(Path.GetDirectoryName(real)!, recursive: true); }
            box.Text = "";
            Check(problem.Visibility == Visibility.Collapsed, "Clearing the Codex path kept its problem.");
            Check(((Button)window.FindName("BrowseCodexButton")).Content is string { Length: > 0 }, "The Codex browse button has no label.");
        }
        finally { window.Close(); }
    }

    // One choice for every surface. The alert thresholds are reworded at once, keep their level,
    // and Apply saves the basis without touching the tray icon.
    private static void CheckUsageBasis()
    {
        var settings = new AppSettings { TrayIconStyle = TrayIconStyle.ProgressRing, UsageAlertNearLimitPercent = 90 };
        var window = new SettingsWindow(settings);
        try
        {
            var basis = (Selector)window.FindName("UsageBasisBox");
            var thresholds = (Selector)window.FindName("UsageAlertThresholdBox");
            var apply = (Button)window.FindName("ApplyButton");
            Check(basis.SelectedIndex == 0 && ((Selector)window.FindName("IconBox")).SelectedIndex == 1 && !apply.IsEnabled,
                "Settings do not open on the saved basis and icon.");
            Check((string)thresholds.SelectedItem == UiText.T("10% left", "10% 남음"), $"The alert threshold reads {thresholds.SelectedItem}.");
            basis.SelectedIndex = 1;
            Check((string)thresholds.SelectedItem == UiText.T("90% used", "90% 사용") && apply.IsEnabled, $"The alert threshold still reads {thresholds.SelectedItem}.");
            AppSettings? saved = null;
            window.Saved += value => saved = value;
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(saved is { UsageDisplayBasis: UsageDisplayBasis.Used, TrayIconStyle: TrayIconStyle.ProgressRing, UsageAlertNearLimitPercent: 90 } && !apply.IsEnabled,
                "Apply did not save the basis alone.");
        }
        finally { window.Close(); }
    }

    private static void CheckCancelPreservesSettings()
    {
        var settings = new AppSettings
        {
            Theme = AppTheme.Light,
            UiLanguage = UiLanguage.Korean,
            TrayIconStyle = TrayIconStyle.ProgressRing,
            StartWithWindows = false,
            SnapWindowsToScreenEdges = true,
            FloatingWidgetEnabled = true,
            WidgetOpacity = 0.7,
            WidgetAlwaysOnTop = true,
            WidgetClickThrough = false,
            CodexExePath = @"C:\CycleArc-original\codex.exe",
            CodexRefreshIntervalMinutes = 10,
            WidgetLeft = 600,
            WidgetTop = 500,
            FlyoutLeft = 200,
            FlyoutTop = 300,
            WidgetHorizontalAnchor = HorizontalEdgeAnchor.Right,
            WidgetVerticalAnchor = VerticalEdgeAnchor.Bottom,
            FlyoutHorizontalAnchor = HorizontalEdgeAnchor.Left,
            FlyoutVerticalAnchor = VerticalEdgeAnchor.Top
        };
        var window = new SettingsWindow(settings);
        try
        {
            ((Selector)window.FindName("ThemeBox")).SelectedIndex = (int)AppTheme.Dark;
            ((Selector)window.FindName("LanguageBox")).SelectedIndex = 1;
            ((Selector)window.FindName("IconBox")).SelectedIndex = 0;
            ((Selector)window.FindName("UsageBasisBox")).SelectedIndex = 1;
            ((CheckBox)window.FindName("StartupBox")).IsChecked = true;
            ((CheckBox)window.FindName("EdgeSnapBox")).IsChecked = false;
            ((CheckBox)window.FindName("WidgetBox")).IsChecked = false;
            ((CheckBox)window.FindName("WidgetTopBox")).IsChecked = false;
            ((CheckBox)window.FindName("WidgetClickThroughBox")).IsChecked = true;
            ((Slider)window.FindName("WidgetOpacityBox")).Value = 0.25;
            ((TextBox)window.FindName("CodexExeBox")).Text = @"C:\CycleArc-changed\codex.exe";
            var refresh = (Selector)window.FindName("RefreshIntervalBox");
            refresh.SelectedIndex = (refresh.SelectedIndex + 1) % refresh.Items.Count;

            ((Button)window.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Check(settings.Theme == AppTheme.Light
                && settings.UiLanguage == UiLanguage.Korean
                && settings.TrayIconStyle == TrayIconStyle.ProgressRing
                && settings.UsageDisplayBasis == UsageDisplayBasis.Left
                && !settings.StartWithWindows
                && settings.SnapWindowsToScreenEdges
                && settings.FloatingWidgetEnabled
                && Math.Abs(settings.WidgetOpacity - 0.7) < 0.001
                && settings.WidgetAlwaysOnTop
                && !settings.WidgetClickThrough
                && settings.CodexExePath == @"C:\CycleArc-original\codex.exe"
                && settings.CodexRefreshIntervalMinutes == 10
                && settings.WidgetLeft == 600 && settings.WidgetTop == 500
                && settings.FlyoutLeft == 200 && settings.FlyoutTop == 300
                && settings.WidgetHorizontalAnchor == HorizontalEdgeAnchor.Right
                && settings.WidgetVerticalAnchor == VerticalEdgeAnchor.Bottom
                && settings.FlyoutHorizontalAnchor == HorizontalEdgeAnchor.Left
                && settings.FlyoutVerticalAnchor == VerticalEdgeAnchor.Top,
                "Cancel changed in-memory preferences or saved window placement.");
        }
        finally { window.Close(); }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
