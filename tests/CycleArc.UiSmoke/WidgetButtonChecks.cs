using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>Production widget geometry and input, using synthetic accounts and no app startup.</summary>
internal static class WidgetButtonChecks
{
    private static readonly DateTimeOffset Now = new(2035, 6, 7, 8, 9, 0, TimeSpan.Zero);
    private static readonly MethodInfo ApplyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;

    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var previousLanguage = UiText.Language;
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                ApplyTheme.Invoke(null, [theme]);
                var suffix = $"{language}-{theme}".ToLowerInvariant();
                foreach (var accountCount in new[] { 1, 3, 5 })
                foreach (var zoom in new[] { 80, 100, 150 })
                    CheckTargets(directory, accountCount, zoom, suffix);
                CheckKeyboardAndStates(directory, suffix);
            }
        }
        finally
        {
            UiText.SetLanguage(previousLanguage);
            ApplyTheme.Invoke(null, [AppTheme.Dark]);
        }
        Console.WriteLine($"PASS: production widget tools geometry, target edges, WPF keyboard traversal/Enter/Space, focus and local high-contrast resource fixtures in EN/KO Dark/Light; 1/3/5 accounts, 80/100/150% app zoom. OS high contrast={SystemParameters.HighContrast}. Local resource overrides do not establish actual OS high-contrast rendering.");
    }

    private static void CheckTargets(string? directory, int accountCount, int zoom, string suffix)
    {
        var key = $"{suffix}-{accountCount}-{zoom}";
        var widget = new FloatingWidget { ShowActivated = false, Left = TestDesktop.X + 60, Top = TestDesktop.Y + 160 };
        try
        {
            var accounts = Accounts(accountCount);
            widget.SetZoom(zoom, notify: false);
            widget.BindAccounts(accounts, accounts[0].Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
            widget.Show();
            Pump();
            WidgetFixture.CheckTools(widget, key);
            var surface = widget.Tray.Surface;
            foreach (var button in WidgetFixture.OpenTools(widget))
            {
                Check(!FloatingWidget.ShouldBeginWindowDrag(button), WidgetFixture.ToolName(button) + " starts widget drag.");
                // Disabled controls are deliberately excluded by WPF InputHitTest (the 80% and 150% limits).
                if (!button.IsEnabled) continue;
                foreach (var point in new[] { new Point(0.5, button.ActualHeight / 2), new Point(button.ActualWidth - 0.5, button.ActualHeight / 2),
                    new Point(button.ActualWidth / 2, 0.5), new Point(button.ActualWidth / 2, button.ActualHeight - 0.5) })
                    Check(IsWithin(surface.InputHitTest(button.TranslatePoint(point, surface)) as DependencyObject, button),
                        $"{key}/{WidgetFixture.ToolName(button)} misses its own edge at {point}.");
            }
            if (directory is not null)
            {
                WidgetFixture.RenderWidget(widget, Path.Combine(directory, $"widget-buttons-{key}.png"));
                AccountUiChecks.RenderCurrent(surface, Path.Combine(directory, $"widget-tools-{key}.png"), zoom / 100d);
            }
        }
        finally { widget.CloseWithoutActivation(); }
    }

    private static void CheckKeyboardAndStates(string? directory, string suffix)
    {
        var widget = new FloatingWidget { ShowActivated = false, Left = TestDesktop.X + 60, Top = TestDesktop.Y + 60 };
        var originalActive = GetActiveWindow();
        try
        {
            var accounts = Accounts(1);
            widget.BindAccounts(accounts, accounts[0].Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
            widget.Show(); Pump();
            SetActiveWindow(new WindowInteropHelper(widget).Handle); Pump();
            var module = widget.Modules[0];
            var tray = widget.Tray;
            Check(module.Focus(), "The account refused focus."); Pump();
            SendKey(module, Key.Tab, Keyboard.PreviewKeyDownEvent); Pump();
            var buttons = WidgetFixture.OpenTools(widget);
            var refreshes = 0; var settings = 0; var closes = 0; var flyouts = 0;
            var selections = new List<string>();
            widget.RefreshRequested += () => refreshes++;
            widget.SettingsRequested += () => settings++;
            widget.CloseRequested += () => closes++;
            // The only account is the shown one, so it toggles its details and never selects again.
            widget.FlyoutToggleRequested += () => flyouts++;
            widget.FlyoutRequested += () => selections.Add("open");
            widget.AccountSelected += selections.Add;
            Check(tray.IsOpen && buttons[0].IsKeyboardFocused, "Tab from the last account does not reach the tools.");
            for (var i = 1; i < buttons.Length; i++)
            {
                SendKey(buttons[i - 1], Key.Tab, Keyboard.PreviewKeyDownEvent); Pump();
                Check(buttons[i].IsKeyboardFocused, "Tab does not reach " + WidgetFixture.ToolName(buttons[i]) + ".");
            }
            SendKey(buttons[^1], Key.Tab, Keyboard.PreviewKeyDownEvent); Pump();
            Check(module.IsKeyboardFocused, "Tab does not come back from the tools to the accounts.");
            foreach (var button in buttons)
            {
                // Leave both zoom steps away from a size limit: disabling a limit button
                // intentionally removes it from keyboard traversal and is covered separately.
                widget.SetZoom(button == buttons[0] ? 120 : 100, notify: false); Pump();
                // Mini, Settings and Close put the tools away, so each round opens them again.
                void Reach() { tray.TakeFocus(); button.Focus(); Pump(); }
                Reach();
                Check(button.ToolTip is string tip && !string.IsNullOrWhiteSpace(tip)
                    && !string.IsNullOrWhiteSpace(AutomationProperties.GetName(button)), WidgetFixture.ToolName(button) + " lacks accessible name or tooltip.");
                Check(button.Focus(), WidgetFixture.ToolName(button) + " refused keyboard focus."); Pump();
                var clicks = 0;
                RoutedEventHandler count = (_, _) => clicks++;
                button.AddHandler(ButtonBase.ClickEvent, count, handledEventsToo: true);
                try
                {
                    SendKey(button, Key.Enter, Keyboard.KeyDownEvent);
                    SendKey(button, Key.Enter, Keyboard.KeyUpEvent);
                    Check(clicks == 1, WidgetFixture.ToolName(button) + " Enter did not activate exactly once.");
                    Reach();
                    if (!ButtonKeyboardFixture.WaitForSpaceInput(button, Pump))
                        throw new InvalidOperationException($"{suffix}/{WidgetFixture.ToolName(button)} Space input did not settle: clicks={clicks}, {ButtonKeyboardFixture.InputState(button)}.");
                    SendKey(button, Key.Space, Keyboard.KeyDownEvent);
                    if (!button.IsPressed || clicks != 1)
                        throw new InvalidOperationException($"{suffix}/{WidgetFixture.ToolName(button)} Space-down expected one prior Enter click and a pressed button: clicks={clicks}, {ButtonKeyboardFixture.InputState(button)}.");
                    CheckChrome(button, (bool)button.Tag);
                    if (directory is not null && button == buttons[2])
                        AccountUiChecks.RenderCurrent(tray.Surface, Path.Combine(directory, $"widget-buttons-pressed-{suffix}.png"));
                    SendKey(button, Key.Space, Keyboard.KeyUpEvent);
                    if (clicks != 2 || button.IsPressed)
                        throw new InvalidOperationException($"{suffix}/{WidgetFixture.ToolName(button)} Space-up expected one Enter click, one Space click and a released button: clicks={clicks}, {ButtonKeyboardFixture.InputState(button)}.");
                    Reach();
                    foreach (var highContrast in new[] { false, true, false })
                    {
                        button.Resources[SystemParameters.HighContrastKey] = highContrast; Pump();
                        Check(Equals(button.Tag, highContrast), "Live high-contrast override did not resolve on " + WidgetFixture.ToolName(button));
                        CheckChrome(button, highContrast);
                        if (directory is not null && button == buttons[2])
                            AccountUiChecks.RenderCurrent(tray.Surface, Path.Combine(directory, $"widget-buttons-focus-{suffix}-{(highContrast ? "hc-fixture" : "normal")}.png"));
                        button.IsEnabled = false; Pump(); CheckChrome(button, highContrast);
                        var rejected = false;
                        try { Invoke(button).Invoke(); } catch (ElementNotEnabledException) { rejected = true; }
                        Check(rejected && clicks == 2, WidgetFixture.ToolName(button) + " disabled UIA input was accepted.");
                        button.IsEnabled = true;
                        Reach();
                    }
                }
                finally { button.RemoveHandler(ButtonBase.ClickEvent, count); button.Resources.Remove(SystemParameters.HighContrastKey); button.IsEnabled = true; }
            }
            Check(refreshes == 2 && settings == 2 && closes == 2 && flyouts == 0 && selections.Count == 0,
                "Tool keyboard activation crossed into account/detail actions.");
            Check(module.Focus(), "Account module refused keyboard focus."); Pump();
            var position = (widget.Left, widget.Top);
            foreach (var highContrast in new[] { false, true, false })
            {
                module.Resources[SystemParameters.HighContrastKey] = highContrast; Pump();
                var expected = (Brush)module.FindResource(highContrast ? SystemColors.HighlightBrushKey : "AccentBrush");
                Check(SameBrush(module.BorderBrush, expected), "Account keyboard focus border is absent or stale.");
            }
            // Without the keyboard, high contrast still outlines the selected account.
            module.Resources[SystemParameters.HighContrastKey] = true;
            Keyboard.ClearFocus(); Pump();
            Check(module.IsSelected && SameBrush(module.BorderBrush, (Brush)module.FindResource(SystemColors.ControlTextBrushKey)),
                "High contrast does not mark the selected account.");
            module.Resources[SystemParameters.HighContrastKey] = false; Pump();
            Check(module.BorderBrush == Brushes.Transparent && module.Focus(), "The high-contrast outline stayed."); Pump();
            module.Resources.Remove(SystemParameters.HighContrastKey);
            SendKey(module, Key.Enter, Keyboard.KeyDownEvent);
            SendKey(module, Key.Enter, Keyboard.KeyUpEvent);
            Check(flyouts == 1 && selections.Count == 0, "Account Enter did not toggle its details exactly once.");
            SendKey(module, Key.Space, Keyboard.KeyDownEvent);
            Check(flyouts == 1, "Account Space activated before release.");
            SendKey(module, Key.Space, Keyboard.KeyUpEvent);
            Check(flyouts == 2 && selections.Count == 0, "Account Space did not toggle its details exactly once.");
            SendKey(module, Key.Space, Keyboard.KeyDownEvent);
            Keyboard.ClearFocus();
            SendKey(module, Key.Space, Keyboard.KeyUpEvent);
            Check(flyouts == 2, "Account Space activated after focus left the account.");
            Check(module.Focus(), "Account module refused keyboard focus."); Pump();
            var modulePeer = UIElementAutomationPeer.CreatePeerForElement(module)!;
            Check(modulePeer.GetAutomationControlType() == AutomationControlType.Button
                && !string.IsNullOrWhiteSpace(modulePeer.GetName()), "Account details lacks a named UIA Button peer.");
            Invoke(module).Invoke(); Pump();
            Check(flyouts == 3 && selections.Count == 0,
                "Enabled account UIA Invoke did not toggle its details exactly once.");
            module.IsEnabled = false;
            var disabledRejected = false;
            try { Invoke(module).Invoke(); } catch (ElementNotEnabledException) { disabledRejected = true; }
            Check(disabledRejected && flyouts == 3, "Disabled account UIA Invoke was accepted.");
            module.IsEnabled = true;
            var replacement = accounts[0] with { Profile = accounts[0].Profile with { Id = "widget-button-rebound" } };
            Invoke(module).Invoke();
            widget.BindAccounts([replacement], replacement.Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
            Pump();
            Check(flyouts == 3 && selections.Count == 0, "Queued account UIA Invoke opened a rebound profile.");
            Check(module.Focus(), "Rebound account refused keyboard focus."); Pump();
            SendKey(module, Key.Space, Keyboard.KeyDownEvent);
            widget.BindAccounts(accounts, accounts[0].Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
            SendKey(module, Key.Space, Keyboard.KeyUpEvent); Pump();
            Check(flyouts == 3 && selections.Count == 0, "Account Space release opened a rebound profile.");
            Check(widget.Left == position.Left && widget.Top == position.Top, "Keyboard activation moved the widget.");
            Check(FloatingWidget.ShouldBeginWindowDrag(module), "Keyboard detail access disabled account dragging.");
        }
        finally { widget.CloseWithoutActivation(); if (originalActive != IntPtr.Zero) SetActiveWindow(originalActive); }
    }

    private static void CheckChrome(Button button, bool highContrast)
    {
        button.ApplyTemplate();
        var chrome = (Border)button.Template.FindName("WidgetIconChrome", button);
        if (!button.IsEnabled)
        {
            Check(button.Opacity == (highContrast ? 1 : .45), "Disabled opacity changed the high-contrast contract.");
            if (highContrast) Check(SameBrush(button.Foreground, (Brush)button.FindResource(SystemColors.GrayTextBrushKey)), "Disabled high-contrast text is stale.");
            return;
        }
        Check(button.IsKeyboardFocused, "Focus fixture lost keyboard focus.");
        var focusBrush = (Brush)button.FindResource(highContrast ? SystemColors.HighlightTextBrushKey : "AccentBrush");
        Check(chrome.BorderThickness == new Thickness(highContrast && button.IsPressed ? 2 : 1)
            && SameBrush(chrome.BorderBrush, focusBrush), "Widget button focus border is invisible.");
        if (highContrast)
        {
            Check(SameBrush(chrome.Background, (Brush)button.FindResource(SystemColors.HighlightBrushKey))
                && SameBrush(button.Foreground, (Brush)button.FindResource(SystemColors.HighlightTextBrushKey)), "High-contrast focused/pressed colors are stale.");
        }
        else if (button.IsPressed)
            Check(SameBrush(chrome.Background, (Brush)button.FindResource("SelectionBrush"))
                && SameBrush(button.Foreground, (Brush)button.FindResource("TextBrush")),
                "Pressed button foreground/background do not preserve readable theme contrast.");
    }

    private static IInvokeProvider Invoke(UIElement button) => (IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button)!.GetPattern(PatternInterface.Invoke)!;

    // Explicit interactive mode: only synthetic windows; default suite never sends native input.
    public static void RunNative(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var key in new[] { 0x01, 0x02, 0x10, 0x11, 0x12, 0x5B, 0x5C })
            Check((GetAsyncKeyState(key) & 0x8000) == 0, "Native widget checks require released mouse/modifier keys.");
        var foreground = GetForegroundWindow();
        var widget = new FloatingWidget { ShowActivated = false, Left = TestDesktop.X + 100, Top = TestDesktop.Y + 100 };
        try
        {
            var accounts = Accounts(1);
            widget.BindAccounts(accounts, accounts[0].Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
            widget.Show(); Pump();
            Check(SetForegroundWindow(new WindowInteropHelper(widget).Handle), "Could not foreground synthetic widget for native input.");
            Pump();
            var refresh = widget.Tray.RefreshButton;
            var settings = widget.Tray.SettingsButton;
            var close = widget.Tray.CloseButton;
            var refreshed = 0; var configured = 0; var hidden = 0; var opened = 0;
            widget.RefreshRequested += () => refreshed++;
            widget.SettingsRequested += () => configured++;
            widget.CloseRequested += () => hidden++;
            widget.FlyoutRequested += () => opened++;
            widget.FlyoutToggleRequested += () => opened++;
            foreach (var button in new[] { refresh, settings, close })
            {
                // The tools have their own HWND, which a press on Settings or Close puts away again.
                WidgetFixture.OpenTools(widget); Pump();
                var clicked = 0;
                RoutedEventHandler count = (_, _) => clicked++;
                button.AddHandler(ButtonBase.ClickEvent, count, handledEventsToo: true);
                var position = (widget.Left, widget.Top);
                try
                {
                    foreach (var y in new[] { 1.0, button.ActualHeight - 1.0 })
                    {
                        WidgetFixture.OpenTools(widget); Pump();
                        EdgeSnapNativeInput.Click(widget, button.PointToScreen(new Point(button.ActualWidth / 2, y)));
                    }
                    Check(clicked == 2, WidgetFixture.ToolName(button) + " native edge clicks did not activate exactly once each.");
                    Check(widget.Left == position.Left && widget.Top == position.Top && opened == 0,
                        "Native button click moved widget or opened account details.");
                }
                finally { button.RemoveHandler(ButtonBase.ClickEvent, count); }
            }
            Check(refreshed == 2 && configured == 2 && hidden == 2, "Native button routing counts differ.");
            Check(widget.Tray.TakeFocus() && refresh.Focus(), "Native refresh keyboard focus failed."); Pump();
            NativeKey(widget, 0x0D); NativeKey(widget, 0x20);
            Check(refreshed == 4, "Native Enter/Space did not refresh exactly once each.");
            widget.Tray.HideNow();
            var module = widget.Modules[0];
            Check(module.Focus(), "Native account focus failed."); Pump();
            NativeKey(widget, 0x0D); NativeKey(widget, 0x20);
            Check(opened == 2, "Native account Enter/Space did not toggle details once each.");
            var modulePoint = module.PointToScreen(new Point(module.ActualWidth / 2, module.ActualHeight / 2));
            var before = (widget.Left, widget.Top);
            NativeMouseGesture(widget, modulePoint, modulePoint + new Vector(70, 45));
            Check(Math.Abs(widget.Left - before.Left) > 10 && opened == 2,
                "Native account drag did not move the widget or accidentally opened details.");
            WidgetFixture.RenderWidget(widget, Path.Combine(directory, "widget-buttons-native.png"));
            Console.WriteLine($"PASS: native SendInput mouse edge clicks, Enter/Space and account drag on synthetic production widget. Host DPI={VisualTreeHelper.GetDpi(widget).DpiScaleX * 100:0}%.");
        }
        finally
        {
            widget.CloseWithoutActivation();
            if (foreground != IntPtr.Zero) Check(SetForegroundWindow(foreground), "Could not restore foreground after native widget checks.");
        }
    }

    private static void NativeKey(Window widget, ushort key, bool shift = false)
    {
        var hwnd = new WindowInteropHelper(widget).Handle;
        var shifted = false;
        var pressed = false;
        try
        {
            RequireForeground(hwnd);
            if (shift) { SendNative(hwnd, KeyInput(0x10, false)); shifted = true; }
            SendNative(hwnd, KeyInput(key, false)); pressed = true; Pump();
            SendNative(hwnd, KeyInput(key, true)); pressed = false; Pump();
        }
        finally
        {
            // Release anything this fixture pressed even if foreground changed while held.
            // Cleanup sends only key-up; new gestures are refused after a foreground mismatch.
            if (pressed) ReleaseNative(KeyInput(key, true));
            if (shifted) ReleaseNative(KeyInput(0x10, true));
            Pump();
        }
    }

    private static void NativeMouseGesture(Window widget, Point start, Point? end = null)
    {
        var hwnd = new WindowInteropHelper(widget).Handle;
        RequireForeground(hwnd);
        Check(GetCursorPos(out var original), "Could not save cursor before native widget gesture.");
        var operation = Task.Run(() =>
        {
            var pressed = false;
            try
            {
                RequireForeground(hwnd);
                Check(SetCursorPos((int)Math.Round(start.X), (int)Math.Round(start.Y)), "Could not place synthetic pointer.");
                Thread.Sleep(80);
                Check(WindowFromPoint(new NativePoint { X = (int)Math.Round(start.X), Y = (int)Math.Round(start.Y) }) == hwnd,
                    "Native widget mouse input aborted: the target point belongs to another HWND.");
                SendNative(hwnd, MouseInput(0x0002)); pressed = true;
                Thread.Sleep(80);
                if (end is { } finish)
                    for (var step = 1; step <= 8; step++)
                    {
                        RequireForeground(hwnd);
                        Check(SetCursorPos((int)Math.Round(start.X + (finish.X - start.X) * step / 8),
                            (int)Math.Round(start.Y + (finish.Y - start.Y) * step / 8)), "Could not move synthetic pointer.");
                        Thread.Sleep(25);
                    }
                SendNative(hwnd, MouseInput(0x0004)); pressed = false;
                Thread.Sleep(80);
            }
            finally
            {
                if (pressed) ReleaseNative(MouseInput(0x0004));
                PostMessage(hwnd, 0x001F, IntPtr.Zero, IntPtr.Zero); // Cancel stranded move/capture.
                SetCursorPos(original.X, original.Y);
            }
        });
        AccountUiChecks.PumpUntil(operation); Pump();
    }

    private static void RequireForeground(IntPtr hwnd) => Check(GetForegroundWindow() == hwnd,
        "Native widget input aborted: the foreground is no longer the synthetic widget.");
    private static void SendNative(IntPtr hwnd, NativeInput input)
    {
        RequireForeground(hwnd);
        Check(SendInput(1, [input], Marshal.SizeOf<NativeInput>()) == 1, "Interactive desktop rejected native widget input.");
    }
    private static void ReleaseNative(NativeInput input) => SendInput(1, [input], Marshal.SizeOf<NativeInput>());
    private static NativeInput KeyInput(ushort key, bool up) => new() { Type = 1, Data = new NativeInputData { Keyboard = new NativeKeyboard { VirtualKey = key, Flags = up ? 2u : 0u } } };
    private static NativeInput MouseInput(uint flags) => new() { Type = 0, Data = new NativeInputData { Mouse = new NativeMouse { Flags = flags } } };
    private static void SendKey(UIElement target, Key key, RoutedEvent routedEvent) => target.RaiseEvent(
        new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target), Environment.TickCount, key) { RoutedEvent = routedEvent });
    private static void Move(UIElement from, FocusNavigationDirection direction, UIElement expected, string action)
    {
        Check(from.MoveFocus(new TraversalRequest(direction)), action + " traversal refused."); Pump();
        Check(expected.IsKeyboardFocused, action + " focused an unexpected widget element.");
    }
    private static bool SameBrush(Brush? left, Brush? right) => left is SolidColorBrush a && right is SolidColorBrush b && a.Color == b.Color && a.Opacity == b.Opacity;

    private static CodexAccountView[] Accounts(int count) => Enumerable.Range(0, count).Select(i =>
        WidgetFixture.Synthetic("widget-button-" + i, UiText.T("Account ", "계정 ") + (i + 1),
            new CodexQuotaSnapshot(CodexQuotaStatus.Available, "pro", Now.AddMinutes(-2), Now.AddMinutes(-2), null, null, null,
            [new("five", 28 + i * 10, CodexWindowClassifier.FiveHourMinutes, Now.AddMinutes(35), CodexWindowKind.FiveHour),
             new("week", 17 + i * 8, CodexWindowClassifier.WeeklyMinutes, Now.AddDays(2), CodexWindowKind.Weekly)], null))).ToArray();

    private static bool IsWithin(DependencyObject? node, DependencyObject ancestor)
    {
        for (var current = node; current is not null; current = VisualTreeHelper.GetParent(current))
            if (ReferenceEquals(current, ancestor)) return true;
        return false;
    }

    private static void Pump()
    {
        for (var i = 0; i < 4; i++)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rectangle);
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, NativeInput[] inputs, int size);
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] private struct NativeInput { public uint Type; public NativeInputData Data; }
    [StructLayout(LayoutKind.Explicit)] private struct NativeInputData
    {
        [FieldOffset(0)] public NativeKeyboard Keyboard;
        [FieldOffset(0)] public NativeMouse Mouse;
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativeKeyboard { public ushort VirtualKey, Scan; public uint Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeMouse { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
}
