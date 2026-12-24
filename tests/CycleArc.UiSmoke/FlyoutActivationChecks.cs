using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

internal static class FlyoutActivationChecks
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    public static void Run(App app, string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var root = Path.Combine(Path.GetTempPath(), "CycleArc-flyout-" + Guid.NewGuid().ToString("N"));
        var fields = new[] { "_settings", "_codex", "_log", "_flyout", "_widgetController", "_settingsStore", "_settingsWindow", "_accountsWindow" }
            .Select(name => typeof(App).GetField(name, PrivateInstance)!).ToArray();
        var original = fields.Select(field => field.GetValue(app)).ToArray();
        var applyWidget = typeof(App).GetMethod("ApplyWidget", PrivateInstance)!;
        var toggle = typeof(App).GetMethod("ToggleFlyout", PrivateInstance)!;
        var provider = new PassiveFixture();
        var profile = new CodexAccountProfile("default", Path.Combine(root, "synthetic-home"), "Synthetic");
        var store = new CodexAccountStore(root);
        store.Save(new(1, profile.Id, [profile]));
        var manager = new CodexAccountManager(store, profile.HomePath, [provider]);
        var count = 0;
        var focusWindow = new Window { Width = 600, Height = 800, ShowActivated = false, ShowInTaskbar = false,
            Title = "CycleArc synthetic foreground fixture", Left = TestDesktop.X + 100, Top = TestDesktop.Y + 60 };
        try
        {
            Set("_settingsStore", new SettingsStore(Path.Combine(root, "settings.json"))); Set("_settingsWindow", null); Set("_accountsWindow", null);
            Set("_codex", manager); Set("_log", new AppLog(Path.Combine(root, "logs")));
            focusWindow.Show();
            foreach (var language in Enum.GetValues<UiLanguage>())
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                typeof(App).GetMethod("ApplyTheme", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [theme]);
                CheckStableAccountChoices(manager.Accounts[0], provider);
                Pump();
                var settings = new AppSettings { FloatingWidgetEnabled = true, WidgetAlwaysOnTop = true,
                    WidgetLeft = TestDesktop.X + 20, WidgetTop = TestDesktop.Y + 20, FlyoutPinned = false, FlyoutPositionConfigured = true,
                    FlyoutLeft = TestDesktop.X + 100, FlyoutTop = TestDesktop.Y + 60 };
                var flyout = new FlyoutWindow { ShowActivated = false };
                Set("_settings", settings); Set("_flyout", flyout); Set("_widgetController", null);
                try
                {
                    flyout.BindAccounts(manager.Accounts, manager.SelectedId, false);
                    applyWidget.Invoke(app, null); Pump();
                    var controller = (FloatingWidgetController)fields.Single(f => f.Name == "_widgetController").GetValue(app)!;
                    var widget = controller.CurrentWindow!;
                    var openRequests = 0;
                    var activeAfterOpenRequest = false;
                    widget.FlyoutToggleRequested += () => { openRequests++; activeAfterOpenRequest = flyout.IsActive; };
                    // This process owns every fixture window, so the check says which click is over a covered popup.
                    var covered = false;
                    WindowCover.ForTest = _ => covered;
                    Click(widget); Pump();
                    Require(flyout.IsVisible, "First widget click did not open a hidden popup.");

                    // Unpinned means a normal window: another window can cover it without Hide().
                    SetWindowPos(new WindowInteropHelper(focusWindow).Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0013);
                    SetActiveWindow(new WindowInteropHelper(focusWindow).Handle);
                    Pump();
                    Require(flyout.IsVisible && !flyout.IsActive && !flyout.Topmost, "Covered-popup fixture is invalid.");
                    covered = true;
                    Click(widget); Pump();
                    covered = false;
                    Require(flyout.IsVisible, "First widget click hid the covered popup instead of revealing it.");
                    var active = GetActiveWindow();
                    var flyoutHandle = new WindowInteropHelper(flyout).Handle;
                    Require(flyout.IsActive && active == flyoutHandle,
                        $"First widget click did not activate the covered popup: active={flyout.IsActive}, "
                        + $"threadWindow={active.ToInt64():X}, flyout={flyoutHandle.ToInt64():X}, "
                        + $"widget={new WindowInteropHelper(widget).Handle.ToInt64():X}, "
                        + $"fixture={new WindowInteropHelper(focusWindow).Handle.ToInt64():X}, "
                        + $"foreground={GetForegroundWindow().ToInt64():X}, openRequests={openRequests}, "
                        + $"activeAfterOpenRequest={activeAfterOpenRequest}.");
                    if (directory is not null)
                        AccountUiChecks.Render(flyout, 440, null, Path.Combine(directory, $"reopened-{language}-{theme}.png"));
                    Click(widget); Pump();
                    Require(!flyout.IsVisible, "A second click on the shown account did not close the popup.");
                    Click(widget); Pump();
                    Require(flyout.IsVisible && flyout.IsActive, "A third click on the shown account did not open the popup again.");

                    // The tray icon follows the same rule: one click closes a popup in view that
                    // is no longer active, and raises a covered one.
                    SetActiveWindow(new WindowInteropHelper(focusWindow).Handle);
                    covered = true;
                    toggle.Invoke(app, null); Pump();
                    covered = false;
                    Require(flyout.IsVisible && flyout.IsActive, "A tray click hid a covered popup instead of raising it.");
                    SetActiveWindow(new WindowInteropHelper(focusWindow).Handle);
                    toggle.Invoke(app, null); Pump();
                    Require(!flyout.IsVisible, "One tray click did not close a popup in view that was no longer active.");
                    toggle.Invoke(app, null); Pump();

                    flyout.WindowState = WindowState.Minimized;
                    Pump();
                    Click(widget); Pump();
                    Require(flyout.WindowState == WindowState.Normal && flyout.IsVisible && flyout.IsActive
                        && GetActiveWindow() == new WindowInteropHelper(flyout).Handle,
                        "First widget click did not restore and activate the minimized popup.");

                    settings.FlyoutPinned = true;
                    flyout.ApplyWindowSettings(settings);
                    SetActiveWindow(new WindowInteropHelper(focusWindow).Handle);
                    Click(widget); Pump();
                    Require(!flyout.IsVisible, "The shown account did not close a pinned popup in view.");
                    Click(widget); Pump();
                    Require(flyout.IsVisible && flyout.Topmost, "Reopening unpinned the pinned popup.");

                    // Explicit close and tray toggle must still close, and widget inspection reopens.
                    ((Button)flyout.FindName("CloseButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(!flyout.IsVisible, "Explicit close failed.");
                    Click(widget); Pump();
                    Require(flyout.IsVisible, "Widget did not reopen an explicitly closed popup.");
                    toggle.Invoke(app, null);
                    Require(!flyout.IsVisible, "Tray toggle no longer closes the popup.");
                    Click(widget); Pump();
                    Require(flyout.IsVisible, "Widget did not reopen after tray toggle.");
                    // A press on the header or empty chrome is not an inspect gesture: it
                    // focuses the widget and leaves the popup exactly as it was. Opening and
                    // activating the popup here is what used to move the keyboard off the
                    // widget, so a shortcut typed at the widget reached the popup instead.
                    var beforeChrome = flyout.IsVisible;
                    ClickChrome(widget); Pump();
                    Require(flyout.IsVisible == beforeChrome,
                        "A header click changed whether the popup was shown.");
                    Require(GetActiveWindow() == new WindowInteropHelper(widget).Handle && widget.IsActive,
                        "A header click did not leave the keyboard on the widget.");
                    Require(!flyout.IsActive, "A header click activated the popup.");

                    // The mini widget's expanded account opens and closes the same popup.
                    settings.WidgetMini = true;
                    applyWidget.Invoke(app, null); Pump();
                    Require(widget.IsMini && ReferenceEquals(controller.CurrentWindow, widget), "Mini did not apply to the open widget.");
                    Click(widget); Pump();
                    Require(!flyout.IsVisible, "The mini widget's expanded account did not close the open popup.");
                    Click(widget); Pump();
                    Require(flyout.IsVisible && flyout.IsActive, "The mini widget's expanded account did not open the popup.");
                    SetActiveWindow(new WindowInteropHelper(focusWindow).Handle);
                    Click(widget); Pump();
                    Require(!flyout.IsVisible, "The mini widget did not close a popup in view that was no longer active.");

                    WidgetWorksBesideSettings(app, widget, flyout, settings, language, theme);

                    Require(manager.SelectedId == profile.Id && provider.RefreshCalls == 0,
                        "Popup inspection changed the account or fetched usage.");
                    count++;
                }
                finally
                {
                    WindowCover.ForTest = null;
                    ((Window?)fields.Single(f => f.Name == "_accountsWindow").GetValue(app))?.Close();
                    ((Window?)fields.Single(f => f.Name == "_settingsWindow").GetValue(app))?.Close();
                    ((FloatingWidgetController?)fields.Single(f => f.Name == "_widgetController").GetValue(app))?.Dispose();
                    flyout.Close();
                }
            }
        }
        finally
        {
            focusWindow.Close();
            for (var i = 0; i < fields.Length; i++) fields[i].SetValue(app, original[i]);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
        Console.WriteLine($"PASS: {count} production widget/popup interaction scenarios; covered popup raised and visible popup closed by one widget or tray click, minimized restoration, pinned popup, widget usable beside settings and accounts, header click focusing the widget without touching the popup, close/tray toggle, stable account choices across quota/refresh binds with rename/order/membership/provider invalidation, no quota calls.");

        void Set(string name, object? value) => fields.Single(field => field.Name == name).SetValue(app, value);
    }

    // Settings and account management used to be dialogs, which disabled the widget and the popup
    // without a word for as long as they were open.
    private static void WidgetWorksBesideSettings(App app, FloatingWidget widget, FlyoutWindow flyout, AppSettings settings, UiLanguage language, AppTheme theme)
    {
        object? Field(string name) => typeof(App).GetField(name, PrivateInstance)!.GetValue(app);
        bool Enabled(Window window) => IsWindowEnabled(new WindowInteropHelper(window).Handle);
        settings.UiLanguage = language; settings.Theme = theme;
        if (!flyout.IsVisible) { Click(widget); Pump(); }
        typeof(App).GetMethod("ShowSettings", PrivateInstance)!.Invoke(app, null); Pump();
        var window = (SettingsWindow)Field("_settingsWindow")!;
        Require(window.IsVisible && Enabled(widget) && Enabled(flyout), "Open settings disabled the widget or the popup.");
        Click(widget); Pump();
        Require(!flyout.IsVisible && window.IsVisible, "The widget did not close the popup beside settings, or settings went with it.");
        Click(widget); Pump();
        Require(flyout.IsVisible && window.IsVisible, "The widget did not open the popup beside settings.");

        // A change on the widget shows in the open window, which has nothing to save because of it.
        var mini = (CheckBox)window.FindName("WidgetMiniBox");
        Require(settings.WidgetMini && mini.IsChecked == true, "The settings fixture does not start as a mini widget.");
        widget.Tray.SwitchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        Require(!settings.WidgetMini && mini.IsChecked == false && !window.HasPendingChanges, "Settings missed a change made on the widget.");

        // Accounts opened from settings stay above it and are not closed with it.
        ((Button)window.FindName("ManageAccountsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        var accounts = (AccountsWindow)Field("_accountsWindow")!;
        Require(accounts.IsVisible && ReferenceEquals(accounts.Owner, window) && Enabled(widget), "Account management is not above settings, or disabled the widget.");
        ((Button)window.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        Require(Field("_settingsWindow") is null && accounts.IsVisible && accounts.Owner is null, "Closing settings closed account management.");
        accounts.WindowState = WindowState.Minimized; Pump();
        typeof(App).GetMethod("ShowAccounts", PrivateInstance)!.Invoke(app, [null]); Pump();
        Require(accounts.WindowState == WindowState.Normal && ReferenceEquals(Field("_accountsWindow"), accounts), "Reopening account management did not restore the minimized window.");
        // Neither window is a dialog, so their own buttons have to close them.
        ((Button)accounts.FindName("CloseWindowButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        Require(Field("_accountsWindow") is null, "Account management did not close.");
        typeof(App).GetMethod("ShowSettings", PrivateInstance)!.Invoke(app, null); Pump();
        typeof(SettingsWindow).GetMethod("OnCloseRequested", PrivateInstance)!.Invoke(Field("_settingsWindow"), [null, new RoutedEventArgs()]); Pump();
        Require(Field("_settingsWindow") is null, "The settings close button did not close the window.");
    }

    private static void CheckStableAccountChoices(CodexAccountView first, PassiveFixture provider)
    {
        // Keep quota/refresh/membership transitions out of the native activation fixture.
        // This window is never shown and is closed before the foreground scenario starts.
        var flyout = new FlyoutWindow { ShowActivated = false };
        var second = first with { Profile = first.Profile with { Id = "selector-second", Label = "Second account" } };
        var selections = new List<string>();
        var refreshRequests = 0;
        void Select(string id) => selections.Add(id);
        void Refresh() => refreshRequests++;
        flyout.AccountSelected += Select;
        flyout.SyncRequested += Refresh;
        try
        {
            flyout.BindAccounts([first, second], first.Profile.Id, false);
            var overview = (ItemsControl)flyout.FindName("AccountOverview");
            var switcher = (FrameworkElement)flyout.FindName("AccountSwitcher");
            Button[] Rows() => overview.Items.Cast<Button>().ToArray();
            string Name(Button row) => System.Windows.Automation.AutomationProperties.GetName(row);
            bool Selected(Button row) => Name(row).EndsWith(UiText.T("Selected", "선택됨"), StringComparison.Ordinal);
            var original = Rows();
            Require(original.Length == 2 && Selected(original[0]) && !Selected(original[1]) && selections.Count == 0,
                "Initial account choices are missing or emitted a selection.");

            var updated = first with
            {
                Snapshot = first.Snapshot with
                {
                    Windows = first.Snapshot.Windows.Select(window => window with { UsedPercent = 42 }).ToArray(),
                    LastSuccessfulRefresh = first.Snapshot.LastSuccessfulRefresh?.AddMinutes(1)
                }
            };
            var untouched = original[1].Content;
            flyout.BindAccounts([updated, second], first.Profile.Id, false);
            Require(Rows().SequenceEqual(original) && ReferenceEquals(untouched, original[1].Content),
                "A quota update rebuilt unchanged account choices.");
            flyout.BindAccounts([updated with { Snapshot = updated.Snapshot with { Status = CodexQuotaStatus.Refreshing } }, second],
                first.Profile.Id, true);
            flyout.BindAccounts([updated, second], first.Profile.Id, false);
            Require(Rows().SequenceEqual(original) && selections.Count == 0,
                "Refresh status rebuilt account choices or emitted selection.");

            // User selection emits once; the following model bind only moves the selected look.
            original[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(selections.SequenceEqual([second.Profile.Id]), "Account selection did not emit exactly once.");
            flyout.BindAccounts([updated, second], second.Profile.Id, false);
            Require(Rows().SequenceEqual(original) && Selected(original[1]) && !Selected(original[0])
                && flyout.SelectedProfileId == second.Profile.Id && selections.Count == 1,
                "Selection binding replaced options or emitted a duplicate selection.");
            flyout.BindAccounts([updated, second], first.Profile.Id, false);
            Require(Rows().SequenceEqual(original) && Selected(original[0]) && selections.Count == 1,
                "External display selection did not update independently of account choices.");

            var renamed = updated with { Profile = updated.Profile with { Label = "Renamed account" } };
            flyout.BindAccounts([renamed, second], first.Profile.Id, false);
            Require(Name(Rows()[0]).StartsWith("Renamed account", StringComparison.Ordinal)
                && Name(Rows()[0]).Contains("Codex", StringComparison.Ordinal),
                "A renamed account retained an outdated option label.");
            var renamedContent = Rows()[0].Content;
            flyout.BindAccounts([renamed, second], first.Profile.Id, false);
            Require(ReferenceEquals(renamedContent, Rows()[0].Content), "Unchanged renamed options rebuilt again.");

            flyout.BindAccounts([second, renamed], first.Profile.Id, false);
            Require(Rows().SequenceEqual(Enumerable.Reverse(original)) && Selected(Rows()[1]),
                "Account reordering retained an outdated order or lost selection.");
            var anotherProvider = renamed with
            {
                Profile = renamed.Profile with { Provider = UsageProviderId.Claude },
                Snapshot = renamed.Snapshot with { Provider = UsageProviderId.Claude }, IsConnected = true
            };
            flyout.BindAccounts([second, anotherProvider], first.Profile.Id, false);
            Require(Name(Rows()[1]).Contains("Claude", StringComparison.Ordinal),
                "A changed provider retained an outdated option label.");

            var third = first with { Profile = first.Profile with { Id = "selector-third", Label = "Third account" } };
            flyout.BindAccounts([second, anotherProvider, third], first.Profile.Id, false);
            Require(Rows().Length == 3 && (string)Rows()[2].Tag == third.Profile.Id,
                "Adding an account did not add its option.");
            var replacement = third with { Profile = third.Profile with { Id = "selector-replacement" } };
            flyout.BindAccounts([second, anotherProvider, replacement], first.Profile.Id, false);
            Require(Rows().Length == 3 && (string)Rows()[2].Tag == replacement.Profile.Id,
                "Same-count membership replacement retained the old option.");
            flyout.BindAccounts([second], second.Profile.Id, false);
            Require(Rows().Length == 0 && switcher.Visibility == Visibility.Collapsed
                && flyout.SelectedProfileId == second.Profile.Id,
                "Removing accounts retained options or lost the remaining selection.");
            flyout.BindAccounts([], "", false);
            flyout.BindAccounts([], "", false);
            Require(Rows().Length == 0 && selections.Count == 1 && refreshRequests == 0 && provider.RefreshCalls == 0,
                "Empty binding rebuilt options, emitted selection or requested quota.");
        }
        finally
        {
            flyout.AccountSelected -= Select;
            flyout.SyncRequested -= Refresh;
            flyout.Close();
        }
    }

    /// <summary>
    /// Completes the production click gesture on an account module without moving or capturing
    /// the user's pointer. Only a press that landed on a module opens the popup; a press on the
    /// header or empty chrome is a separate gesture, covered by <see cref="ClickChrome"/>.
    /// </summary>
    private static void Click(FloatingWidget widget)
    {
        Press(widget, widget.Modules[0].ProfileId);
    }

    private static void ClickChrome(FloatingWidget widget) => Press(widget, null);

    private static void Press(FloatingWidget widget, string? profileId)
    {
        SetActiveWindow(new WindowInteropHelper(widget).Handle);
        typeof(FloatingWidget).GetField("_pressedProfileId", PrivateInstance)!.SetValue(widget, profileId);
        typeof(FloatingWidget).GetField("_drag", PrivateInstance)!.SetValue(widget,
            new WidgetDragSession(widget.Left, widget.Top, 0, 0));
        typeof(FloatingWidget).GetMethod("FinishDrag", PrivateInstance)!.Invoke(widget, [true]);
    }

    private static void Pump() => AccountUiChecks.PumpUntil(
        Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.Background).Task);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class PassiveFixture : IUsageProvider, IUsageAccountService
    {
        public UsageProviderId Id => UsageProviderId.Codex;
        public IUsageAccountService Create(CodexAccountProfile profile) => this;
        public CodexQuotaSnapshot Snapshot { get; } = CodexQuotaSnapshot.Empty(CodexQuotaStatus.Available) with
        {
            LastSuccessfulRefresh = DateTimeOffset.Now,
            Windows = [new("weekly", 25, 10080, DateTimeOffset.Now.AddDays(5), CodexWindowKind.Weekly)]
        };
        public string? Email => null;
        public string? IdentityFingerprint => null;
        public bool IsRefreshing => false;
        public bool ReceivesPassiveUpdates => true;
        public int RefreshCalls { get; private set; }
        public bool ShouldRefresh(DateTimeOffset now, TimeSpan interval) => false;
        public event Action<CodexQuotaSnapshot>? Changed { add { } remove { } }
        public Task<CodexRefreshResult> RefreshAsync(CancellationToken token)
        {
            RefreshCalls++;
            throw new InvalidOperationException("Inspection must not request quota.");
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetActiveWindow(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
