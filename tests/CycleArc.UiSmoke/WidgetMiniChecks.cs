using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>
/// The mini widget in the production window with synthetic accounts: its size at every zoom, the
/// texts it must never cut, switching accounts without resizing, the tools beside it, refresh
/// states, and that the full widget is unchanged after going back.
/// </summary>
internal static class WidgetMiniChecks
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    internal static readonly DateTimeOffset Now = new(2026, 3, 4, 9, 30, 0, TimeSpan.Zero);
    private static readonly IReadOnlyList<ScreenRect> Desk = WidgetFixture.Desktop;

    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previous = UiText.Language;
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                applyTheme.Invoke(null, [theme]);
                var suffix = $"{(language == UiLanguage.Korean ? "ko" : "en")}-{theme.ToString().ToLowerInvariant()}";
                States(directory, suffix);
                DotPreviews(directory, suffix);
            }
            UiText.SetLanguage(UiLanguage.Korean);
            applyTheme.Invoke(null, [AppTheme.Dark]);
            SizesAndEdges();
            SwitchingKeepsTheWidth();
            ClicksAndDrags();
            DoubleClicks();
            ClicksLeaveNoFocusRing();
            DotPreviewClosesAndFlips();
            ToolsZoomAndRefresh();
            KeyboardReachesTheTools();
            BackToTheFullWidget();
            ModeSwitchKeepsTheEdge();
            LiveThemeChange(applyTheme);
        }
        finally
        {
            UiText.SetLanguage(previous);
            applyTheme.Invoke(null, [AppTheme.Dark]);
        }
        Console.WriteLine("PASS: mini widget states in EN/KO Dark/Light, exact size and edge attachment at 80/100/150%, constant width "
            + "through a switch, click and drag separation, tool side, delayed zoom, refresh result, keyboard reach and full-widget return.");
    }

    // Every state the pill can be in, at three sizes, with the longest texts that can reach it.
    private static void States(string? directory, string suffix)
    {
        var rows = new (string Name, CodexAccountView[] Accounts, string Selected)[]
        {
            ("normal", [Codex("a", "Codex", 41), Claude("b", "Claude", 88, 20), Claude("c", "Cursor", 77, 10)], "b"),
            ("worse", [Codex("a", "Codex", 41), Claude("b", "Claude", 24, 88), Claude("c", "Cursor", 10, 10)], "b"),
            ("long", [Codex("a", "Codex", 41), Claude("b", "Busy · Codex 업무 계정", 0, 10), Claude("c", "Cursor", 10, 10)], "b"),
            ("exhausted", [Codex("a", "Codex", 41), Claude("b", "Claude", 100, 20), Claude("c", "Cursor", 100, 10)], "b"),
            ("approximate", [Codex("a", "Codex", 100), Claude("b", "Claude", 99.6, 20)], "a"),
            ("almost-full", [Codex("a", "Codex 개인 계정", 0.4), Claude("b", "Claude", 99.6, 20)], "a"),
            ("failed", [Failed(Codex("a", "Codex", 41)), Failed(Claude("b", "Claude", 88, 20)), Claude("c", "Cursor", 77, 10)], "b"),
            ("unknown", [Codex("a", "Codex", null), Claude("b", "Claude", 10, 20)], "a"),
            ("one", [Codex("a", "Codex", 41)], "a"),
            ("ten", Enumerable.Range(0, 10).Select(i => Codex("n" + i, "Account " + i, i * 11)).ToArray(), "n6")
        };
        foreach (var zoom in new[] { 80, 100, 150 })
        foreach (var (name, accounts, selected) in rows)
        {
            var widget = Mini(accounts, selected, zoom);
            try
            {
                var width = WidgetMiniLayout.Width(accounts.Length) * zoom / 100;
                Check(Near(widget.ActualWidth, width) && Near(widget.ActualHeight, WidgetMiniLayout.Height * zoom / 100d),
                    $"{name} at {zoom}% is {widget.ActualWidth:0.##}x{widget.ActualHeight:0.##}, not {width:0.##} wide.");
                Check(!((FrameworkElement)widget.FindName("WidgetPanel")).IsVisible, "The full layout is still showing under the pill.");
                var open = widget.MiniView.Segments.Single(segment => segment.Model!.IsExpanded);
                Check(open.ProfileId == selected, "The expanded account is not the shared selection.");
                foreach (var text in new[] { open.ValueText, open.SlotText })
                {
                    Check(text.Text.Length > 0 && text.ActualWidth + 0.5 >= Natural(text),
                        $"{suffix} {name} {zoom}% cuts '{text.Text}' ({text.ActualWidth:0.#}/{Natural(text):0.#}).");
                    var right = text.TranslatePoint(new Point(text.ActualWidth, 0), open).X;
                    Check(right <= open.ActualWidth, $"{suffix} {name} {zoom}%: '{text.Text}' ends at {right:0.#} of {open.ActualWidth:0.#}.");
                }
                Check(open.NameText.ActualWidth >= 18, $"{suffix} {name} {zoom}% leaves no room for the name ({open.NameText.ActualWidth:0.#}).");
                if (name == "unknown") Check(open.ValueText.Text == "?", "Unknown usage is shown as a number.");
                if (name == "failed")
                    Check(open.Warning.IsVisible && open.ValueText.Text == "12%"
                        && widget.MiniView.Segments[0].Model!.Dot == WidgetMiniDot.Unverified,
                        "A failed check lost its last number or its marks.");
                Check(widget.MiniView.Segments.All(segment => ReferenceEquals(segment.ToolTip, segment.Preview.Tip)), "An account has no preview.");
                if (directory is not null)
                    AccountUiChecks.RenderCurrent((FrameworkElement)widget.Content, Path.Combine(directory, $"mini-widget-{name}-{suffix}-{zoom}.png"), zoom / 100d);
            }
            finally { widget.Close(); }
        }

        // The refreshing pill and the tools, which only exist while the window is live.
        var live = Mini(Three(), "b", 100);
        try
        {
            live.SetRefreshing(true);
            Check(live.MiniView.Segments[1].Spinner.IsVisible && !live.MiniView.Segments[0].Spinner.IsVisible,
                "A refresh is not shown around the expanded ring only.");
            Check(live.MiniView.Segments[1].ValueText.Text == "12%", "A refresh hid the current number.");
            live.Tray.ShowBriefly();
            Wait(0.25);
            if (directory is not null)
            {
                AccountUiChecks.RenderCurrent((FrameworkElement)live.Content, Path.Combine(directory, $"mini-widget-refreshing-{suffix}.png"));
                AccountUiChecks.RenderCurrent(live.Tray.Surface, Path.Combine(directory, $"mini-widget-tools-{suffix}.png"));
            }
            Check(!live.Tray.RefreshButton.IsFocused && live.Tray.RefreshButton.ToolTip as string == UiText.CodexRefreshing,
                "The tools do not show the running refresh.");
            live.SetRefreshing(false);
            Check(live.MiniView.Segments[1].SlotText.Text == UiText.T("Done", "완료"), "A finished refresh is not confirmed.");
            Wait(1.8);
            Check(live.MiniView.Segments[1].SlotText.Text != UiText.T("Done", "완료"), "The confirmation did not give the reset time back.");
        }
        finally { live.Close(); }
    }

    private static void SizesAndEdges()
    {
        // Attached to the right edge, the pill keeps that edge at every size and on return.
        var settings = new AppSettings
        {
            WidgetMini = true, WidgetLeft = TestDesktop.X + 1700, WidgetTop = TestDesktop.Y + 2,
            WidgetHorizontalAnchor = HorizontalEdgeAnchor.Right, WidgetVerticalAnchor = VerticalEdgeAnchor.Top
        };
        var widget = Shown(settings, Three(), "b");
        try
        {
            foreach (var zoom in new[] { 80, 100, 150, 100 })
            {
                widget.SetZoom(zoom);
                Pump();
                Check(Near(widget.Left + widget.ActualWidth, Desk[0].Right - WindowEdgeSnap.MarginDip) && widget.EdgeAnchors.IsAttached,
                    $"At {zoom}% the pill left its edge ({widget.Left + widget.ActualWidth:0.#}).");
                Check(GetWindowRect(new WindowInteropHelper(widget).Handle, out var rect), "No native size.");
                var scale = VisualTreeHelper.GetDpi(widget).DpiScaleX;
                Check(Math.Abs((rect.Right - rect.Left) - 190 * zoom / 100d * scale) <= 1.01
                    && Math.Abs((rect.Bottom - rect.Top) - 28 * zoom / 100d * scale) <= 1.01,
                    $"The native window at {zoom}% is {rect.Right - rect.Left}x{rect.Bottom - rect.Top} px.");
            }
        }
        finally { widget.Close(); }
    }

    private static void SwitchingKeepsTheWidth()
    {
        var accounts = Three();
        var widget = Mini(accounts, "b", 100);
        try
        {
            var left = widget.Left;
            var moved = 0;
            widget.Moved += (_, _) => moved++;
            widget.BindAccounts(accounts, "c", workAreas: Desk, now: Now);
            var middle = 0;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromSeconds(0.4))
            {
                Wait(0.02);
                var widths = widget.MiniView.Segments.Select(segment => segment.Width).ToArray();
                Check(Math.Abs(widths.Sum() - 180) < 0.01, $"The accounts add up to {widths.Sum():0.##} during a switch.");
                if (widths[2] is > 26 and < 130) middle++;
                Check(Near(widget.ActualWidth, 190), "The window resized during a switch.");
            }
            if (SystemParameters.ClientAreaAnimation) Check(middle > 0, "The switch jumped instead of moving.");
            else Console.WriteLine("SKIP: switch animation frames (Windows animation effects are off).");
            Check(widget.MiniView.Segments[2].Width == 132 && widget.MiniView.Segments[1].Width == 24
                && widget.MiniView.Segments[2].Mark.Open == 1 && widget.MiniView.Segments[1].TextArea.Opacity == 0,
                "The switch did not settle on the new account.");
            Check(widget.Left == left && moved == 0, "Switching accounts moved or saved the widget position.");

            // An account that got worse calls for attention without taking the pill over.
            var worse = Three();
            worse[0] = Codex("a", "Codex", 90);
            widget.BindAccounts(worse, "c", workAreas: Desk, now: Now);
            Check(!SystemParameters.ClientAreaAnimation || widget.MiniView.Segments[0].IsPinging, "A worsened account does not ask for attention.");
            Check(widget.MiniView.Segments[2].Model!.IsExpanded, "A worsened account took over the pill.");
        }
        finally { widget.Close(); }
    }

    private static void ClicksAndDrags()
    {
        var widget = Mini(Three(), "b", 100);
        try
        {
            var selected = new List<string>();
            var toggles = 0;
            var opens = 0;
            widget.AccountSelected += selected.Add;
            widget.FlyoutToggleRequested += () => toggles++;
            widget.FlyoutRequested += () => opens++;
            Gesture(widget, "a", 0);
            Check(selected is ["a"] && toggles == 0 && opens == 0, "A dot did not just switch the shown account.");
            Gesture(widget, "b", 0);
            Check(selected.Count == 1 && toggles == 1 && opens == 0, "The expanded account did not ask to toggle its details.");
            widget.Tray.ShowBriefly();
            Check(widget.Tray.IsOpen, "The tools did not open.");
            Gesture(widget, "a", 40);
            Check(selected.Count == 1 && toggles == 1, "A drag that started on an account counted as a click.");
            Check(!widget.IsMouseCaptured, "The drag kept the mouse.");
        }
        finally { widget.Close(); }
    }

    // The same rule for the pill and the full widget: the shown account opens and closes its
    // details, and the rest of a double-click never undoes what its first click did.
    private static void DoubleClicks()
    {
        foreach (var mini in new[] { true, false })
        {
            var widget = Mini(Three(), "b", 100);
            try
            {
                if (!mini) widget.ApplyDisplayOptions(new AppSettings());
                Pump();
                Check(widget.IsMini == mini, "The double-click fixture shows the wrong widget.");
                var events = new List<string>();
                widget.AccountSelected += id => { events.Add("select " + id); widget.BindAccounts(Three(), id, workAreas: Desk, now: Now); };
                widget.FlyoutRequested += () => events.Add("open");
                widget.FlyoutToggleRequested += () => events.Add("toggle");
                widget.FlyoutFocusRequested += () => events.Add("focus");
                Gesture(widget, "b", 0, clicks: 1);
                Gesture(widget, "b", 0, clicks: 2);
                Check(events is ["toggle", "focus"], $"A double-click on the shown account did {string.Join(", ", events)} (mini={mini}).");
                Gesture(widget, "b", 0, clicks: 1);
                Check(events is [_, _, "toggle"], $"A later click did not close the details (mini={mini}).");
                events.Clear();
                Gesture(widget, "a", 0, clicks: 1);
                Gesture(widget, "a", 0, clicks: 2);
                Check(mini ? events is ["select a", "toggle"] : events is ["select a", "open", "focus"],
                    $"A double-click on another account did {string.Join(", ", events)} (mini={mini}).");
            }
            finally { widget.Close(); }
        }
    }

    // Clicking gives the window the keyboard, which used to land on whichever account had it before
    // and outline that one, whatever was clicked.
    private static void ClicksLeaveNoFocusRing()
    {
        var widget = Mini(Three(), "b", 100);
        try
        {
            widget.AccountSelected += id => widget.BindAccounts(Three(), id, workAreas: Desk, now: Now);
            bool Ringed(WidgetMiniSegment segment) => ((SolidColorBrush)segment.BorderBrush).Color.A > 0;
            var segments = widget.MiniView.Segments;
            widget.TakeKeyboardFocus();
            Pump();
            Check(segments[1].Focus() && segments[1].IsKeyboardFocused, "An account cannot take keyboard focus.");
            foreach (var clicked in new[] { 0, 2, 1, 1 })
            {
                Gesture(widget, segments[clicked].ProfileId, 0);
                Check(!segments.Any(Ringed), $"Clicking account {clicked} outlined account {segments.ToList().FindIndex(Ringed)}.");
                Check(segments[clicked].IsKeyboardFocused, $"The keyboard did not follow the click to account {clicked}.");
            }
            var enter = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(segments[1])!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent };
            segments[1].RaiseEvent(enter);
            Check(Ringed(segments[1]) && segments.Count(Ringed) == 1, "Using the keyboard does not outline the focused account.");
        }
        finally { widget.Close(); }
    }

    // What a dot and the open account show under the pointer, for each kind of account, without changing the pill.
    private static void DotPreviews(string? directory, string suffix)
    {
        var rows = new (string Name, CodexAccountView Account)[]
        {
            ("one-limit", Codex("x", "Codex", 41)), ("worse", Claude("x", "Claude", 24, 88)),
            ("exhausted", Claude("x", "Claude", 100, 20)), ("unknown", Codex("x", "Codex", null)),
            ("failed", Failed(Claude("x", "Claude", 88, 20))),
            ("long", Claude("x", "Busy · Codex 업무 계정 이름이 아주 길어서 한 줄에 다 들어가지 않는 경우", 41, 20))
        };
        foreach (var zoom in new[] { 80, 100, 150 })
        foreach (var (name, account) in rows)
        foreach (var open in new[] { false, true })
        {
            var widget = Mini([Codex("a", "Codex", 41), account], open ? "x" : "a", zoom);
            try
            {
                var dot = widget.MiniView.Segments[1];
                var before = (widget.Left, widget.Top, widget.ActualWidth, dot.ActualWidth);
                dot.Preview.Tip.IsOpen = true;
                Pump();
                var content = (FrameworkElement)dot.Preview.Tip.Content;
                var texts = AccountUiChecks.Descendants<TextBlock>(content).ToArray();
                var label = $"Preview {suffix} {name}{(open ? " open" : "")} {zoom}%";
                Check(texts.Length > 0 && texts[0].Text == account.DisplayName, $"{label} does not name the account.");
                Check(dot.Model!.Limits.All(limit => texts.Any(text => text.Text == limit.ShownText)
                    && texts.Any(text => text.Text == limit.ShownResetText)), $"{label} misses a limit or its reset time.");
                Check(texts.Any(text => text.IsVisible && text.Text == dot.Model.StatusText) == dot.Model.IsWarning, $"{label} hides a problem or adds a healthy status.");
                Check(texts.Where(text => text.IsVisible).All(text => text.TranslatePoint(new Point(text.ActualWidth, 0), content).X <= content.ActualWidth + 0.5),
                    $"{label} is cut at its right edge.");
                Check(name != "failed" || dot.Model.StatusText.Length > 0, $"{label}: a failed check looks healthy.");
                Check(texts.Skip(1).Where(text => text.TextWrapping == TextWrapping.NoWrap).All(text => text.ActualWidth + 0.5 >= Natural(text)),
                    $"{label} cuts a number.");
                if (!dot.Model.IsWarning && dot.Model.Limits.Count > 0)
                    Check(dot.Model.Limits.Any(limit => limit.BrushKey == dot.Model.DotBrushKey), $"{label} does not explain the dot's color.");
                var (tip, pill) = (Bounds(dot.Preview.Tip), Bounds(widget));
                Check(tip.Bottom <= pill.Top && pill.Top - tip.Bottom <= 12, $"{label} is not just above the pill ({tip.Bottom}/{pill.Top}).");
                Check(widget.MiniView.Segments[open ? 1 : 0].Model!.IsExpanded
                    && before == (widget.Left, widget.Top, widget.ActualWidth, dot.ActualWidth), $"{label} moved the pill.");
                Check(!widget.IsActive, $"{label} activated the widget.");
                if (directory is not null) AccountUiChecks.RenderCurrent((FrameworkElement)VisualTreeHelper.GetChild(dot.Preview.Tip, 0),
                    Path.Combine(directory, $"mini-preview-{name}{(open ? "-open" : "")}-{suffix}-{zoom}.png"));
                if (directory is not null && name == "worse" && zoom == 150)
                    RenderPlaced([(dot.Preview.Tip, tip), ((FrameworkElement)widget.Content, pill)], Path.Combine(directory, $"mini-preview-placed{(open ? "-open" : "")}-{suffix}.png"));
            }
            finally { widget.Close(); }
        }
    }

    private static void DotPreviewClosesAndFlips()
    {
        var widget = Mini(Three(), "b", 100);
        try
        {
            WidgetMiniSegment Dot() => widget.MiniView.Segments[0];
            void Open()
            {
                Dot().Preview.Tip.IsOpen = true;
                Pump();
                Check(Dot().Preview.Tip.IsOpen, "The preview did not open.");
            }
            Open();
            widget.BindAccounts([Codex("a", "Codex", 63), .. Three()[1..]], "b", now: Now);
            Check(Dot().Preview.Tip.IsOpen && AccountUiChecks.Descendants<TextBlock>((FrameworkElement)Dot().Preview.Tip.Content)
                .Any(text => text.Text.Contains("37%", StringComparison.Ordinal)), "An open preview kept old numbers after a refresh.");
            Gesture(widget, "a", 40);
            Check(!Dot().Preview.Tip.IsOpen, "The preview stayed open through a drag.");
            Open();
            widget.BindAccounts(Three(), "a", now: Now);
            Check(!Dot().Preview.Tip.IsOpen && ReferenceEquals(Dot().ToolTip, Dot().Preview.Tip), "The preview stayed over the account it became.");
            widget.BindAccounts(Three(), "b", now: Now);
            widget.Top = TestDesktop.Screen.WorkingArea.Top;
            Open();
            Check(Bounds(Dot().Preview.Tip).Top >= Bounds(widget).Bottom, "At the top edge the preview did not open below the pill.");
            widget.Hide();
            Check(!Dot().Preview.Tip.IsOpen, "The preview outlived a hidden widget.");
        }
        finally { widget.Close(); }
    }

    // The windows as they stand on screen, without what is behind them.
    private static void RenderPlaced((FrameworkElement Content, Rect Bounds)[] parts, string path)
    {
        var all = parts.Select(part => part.Bounds).Aggregate(Rect.Union);
        var bitmap = new RenderTargetBitmap((int)all.Width, (int)all.Height, 96, 96, PixelFormats.Pbgra32);
        foreach (var (content, bounds) in parts)
        {
            var size = new Size(bounds.Width, bounds.Height);
            // Bounds are device pixels, so the content is drawn at the scale that fills them.
            var dpi = 96 * VisualTreeHelper.GetDpi(content).DpiScaleX;
            var own = new RenderTargetBitmap((int)size.Width, (int)size.Height, dpi, dpi, PixelFormats.Pbgra32);
            own.Render(content);
            var placed = new DrawingVisual();
            using (var drawing = placed.RenderOpen())
                drawing.DrawImage(own, new Rect(new Point(bounds.X - all.X, bounds.Y - all.Y), size));
            bitmap.Render(placed);
        }
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static Rect Bounds(Visual visual)
    {
        Check(GetWindowRect(((HwndSource)PresentationSource.FromVisual(visual)!).Handle, out var rect), "A window has no bounds.");
        return new Rect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private static void ToolsZoomAndRefresh()
    {
        var widget = Mini(Three(), "b", 100);
        try
        {
            var tray = widget.Tray;
            var saved = new List<int>();
            var refreshes = 0;
            var full = 0;
            widget.ZoomChanged += saved.Add;
            widget.RefreshRequested += () => refreshes++;
            widget.FullWidgetRequested += () => full++;
            var foreground = GetForegroundWindow();

            tray.ShowBriefly();
            Pump();
            Check(tray.IsOpen && tray.Side == WidgetTraySide.Left, "With room on the left the tools did not open there.");
            Check(GetForegroundWindow() == foreground && !widget.IsActive, "Opening the tools took the foreground.");
            var popup = (HwndSource)PresentationSource.FromVisual(tray.Surface)!;
            Check(GetWindowRect(popup.Handle, out var tools) && GetWindowRect(new WindowInteropHelper(widget).Handle, out var pill)
                && tools.Right < pill.Left && pill.Left - tools.Right <= 12 && Math.Abs(tools.Top - pill.Top) <= 1,
                "The tools are not directly beside the pill.");

            var position = (widget.Left, widget.Top);
            Press(tray.ZoomInButton);
            Press(tray.ZoomInButton);
            Check(tray.PercentText.Text == "120%" && widget.ZoomPercent == 100 && saved.Count == 0,
                "A zoom press resized the pill under the pointer.");
            Wait(0.9);
            Check(widget.ZoomPercent == 120 && saved is [120] && tray.PercentText.Text == "120%", "The chosen size was not applied once.");
            Check((widget.Left, widget.Top) == position, "Zooming moved an unattached pill.");

            tray.ShowBriefly();
            Press(tray.ZoomOutButton);
            tray.HideNow();
            Check(widget.ZoomPercent == 110 && saved is [120, 110], "Closing the tools dropped a chosen size.");

            Check(widget.TryHandleZoomShortcut(Key.D0, ModifierKeys.Control) && widget.ZoomPercent == 100 && tray.IsOpen
                && tray.PercentText.Text == "100%", "A zoom shortcut does not show the new size.");
            Wait(1.7);
            Check(!tray.IsOpen, "The tools stayed after a zoom shortcut.");

            tray.ShowBriefly();
            Press(tray.RefreshButton);
            widget.SetRefreshing(true);
            Press(tray.RefreshButton);
            Check(refreshes == 1, "The tools started a second refresh.");
            widget.SetRefreshing(false);

            // At the left edge there is no room, so the same tools open on the other side.
            tray.HideNow();
            widget.Left = TestDesktop.X + 2;
            var placed = widget.Left; // on whole pixels, so not always the value asked for
            tray.ShowBriefly();
            Check(Near(placed, TestDesktop.X + 2), "The pill did not reach the left edge.");
            Check(tray.Side == WidgetTraySide.Right && widget.Left == placed, "At the left edge the tools did not open on the right.");
            Press(tray.SwitchButton);
            Check(full == 1 && !tray.IsOpen, "The full-widget button did nothing or left the tools open.");

            tray.ShowBriefly();
            widget.Hide();
            Check(!tray.IsOpen, "The tools outlived a hidden widget.");
        }
        finally { widget.Close(); }

        // The last press before closing is still saved.
        var closing = Mini(Three(), "b", 100);
        var kept = 0;
        closing.ZoomChanged += percent => kept = percent;
        closing.Tray.ShowBriefly();
        Press(closing.Tray.ZoomInButton);
        closing.Close();
        Check(kept == 110 && !closing.Tray.IsOpen, "Closing the widget dropped a chosen size or left the tools open.");
    }

    private static void KeyboardReachesTheTools()
    {
        var widget = Mini(Three(), "b", 100);
        try
        {
            widget.TakeKeyboardFocus();
            Pump();
            var tray = widget.Tray;
            var last = widget.MiniView.Segments[^1];
            Check(last.Focus() && last.IsKeyboardFocused, "An account cannot take keyboard focus.");
            Send(widget, last, Key.Tab);
            Check(tray.IsOpen && tray.ZoomOutButton.IsKeyboardFocused, "Tab from the last account does not reach the tools.");
            Send(null, tray.ZoomOutButton, Key.Tab);
            Check(tray.ZoomInButton.IsKeyboardFocused, "Tab does not move through the tools.");
            Send(null, tray.ZoomInButton, Key.Escape);
            Pump();
            Check(!tray.IsOpen && last.IsKeyboardFocused, "Escape does not return from the tools to the accounts.");
            var selected = new List<string>();
            widget.AccountSelected += selected.Add;
            var enter = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(last)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent };
            last.RaiseEvent(enter);
            Check(selected is ["c"], "Enter on a dot does not show that account.");
        }
        finally { widget.Close(); }
    }

    private static void BackToTheFullWidget()
    {
        foreach (var compact in new[] { false, true })
        {
            var accounts = Three();
            var full = Shown(new AppSettings { WidgetCompact = compact, WidgetLeft = TestDesktop.X + 300, WidgetTop = TestDesktop.Y + 300 }, accounts, "b");
            try
            {
                var size = (full.ActualWidth, full.ActualHeight);
                full.Apply(new AppSettings { WidgetCompact = compact, WidgetMini = true, WidgetLeft = TestDesktop.X + 300, WidgetTop = TestDesktop.Y + 300 });
                Pump();
                Check(full.IsMini && Near(full.ActualWidth, 190), "Turning mini on did not shrink the widget.");
                // Bound while mini, with a different account count, then back.
                full.BindAccounts(accounts[..2], "b", workAreas: Desk, now: Now);
                Pump();
                Check(Near(full.ActualWidth, 166), "The pill did not follow the account count.");
                full.BindAccounts(accounts, "b", workAreas: Desk, now: Now);
                full.Apply(new AppSettings { WidgetCompact = compact, WidgetLeft = TestDesktop.X + 300, WidgetTop = TestDesktop.Y + 300 });
                Pump();
                Check(!full.IsMini && Near(full.ActualWidth, size.ActualWidth) && Near(full.ActualHeight, size.ActualHeight),
                    $"The full widget came back as {full.ActualWidth:0.#}x{full.ActualHeight:0.#}, not {size.ActualWidth:0.#}x{size.ActualHeight:0.#}.");
                Check(full.Modules.Count == 3 && full.Modules.All(module => module.IsVisible && module.IsCompact == compact),
                    "The full widget lost its accounts.");
                full.BindAccounts([], "", workAreas: Desk, now: Now);
                full.Apply(new AppSettings { WidgetMini = true, WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40 });
                Check(!full.IsMini && ((FrameworkElement)full.FindName("EmptyStateText")).IsVisible, "Without accounts the connect message is gone.");
            }
            finally { full.Close(); }
        }
    }

    // Attached to the right and bottom edges, both directions and an account change stay attached.
    private static void ModeSwitchKeepsTheEdge()
    {
        var settings = new AppSettings
        {
            WidgetLeft = TestDesktop.X + 1700, WidgetTop = TestDesktop.Y + 900,
            WidgetHorizontalAnchor = HorizontalEdgeAnchor.Right, WidgetVerticalAnchor = VerticalEdgeAnchor.Bottom
        };
        var accounts = Three();
        var widget = Shown(settings, accounts, "b");
        // The app keeps the saved position in step the same way.
        widget.Moved += (left, top) =>
        {
            (settings.WidgetLeft, settings.WidgetTop) = (left, top);
            (settings.WidgetHorizontalAnchor, settings.WidgetVerticalAnchor) = (widget.EdgeAnchors.Horizontal, widget.EdgeAnchors.Vertical);
            if (widget.PixelPosition is { } pixels) (settings.WidgetPixelLeft, settings.WidgetPixelTop) = (pixels.X, pixels.Y);
        };
        try
        {
            Attached("full");
            foreach (var mini in new[] { true, false, true })
            {
                settings.WidgetMini = mini;
                widget.Apply(settings);
                Pump();
                Check(widget.IsMini == mini, "The saved mode was not applied.");
                Attached(mini ? "mini" : "full");
            }
            widget.BindAccounts(accounts[..2], "b", workAreas: Desk, now: Now);
            Pump();
            Attached("mini with two accounts");
            widget.BindAccounts(accounts, "b", workAreas: Desk, now: Now);
            Pump();
            Attached("mini with three accounts");
        }
        finally { widget.Close(); }

        void Attached(string what)
        {
            var right = widget.Left + widget.ActualWidth;
            var bottom = widget.Top + widget.ActualHeight;
            Check(Near(right, Desk[0].Right - WindowEdgeSnap.MarginDip) && Near(bottom, Desk[0].Bottom - WindowEdgeSnap.MarginDip)
                && widget.EdgeAnchors.Horizontal == HorizontalEdgeAnchor.Right && widget.EdgeAnchors.Vertical == VerticalEdgeAnchor.Bottom,
                $"The {what} widget left its corner (right {right:0.#}, bottom {bottom:0.#}).");
        }
    }

    // An open pill and its tools repaint for a new theme exactly as ones opened in it.
    private static void LiveThemeChange(MethodInfo applyTheme)
    {
        CodexAccountView[] accounts = [Failed(Codex("a", "Codex", 41)), Claude("b", "Claude", 88, 20), Claude("c", "Cursor", 100, 10)];
        applyTheme.Invoke(null, [AppTheme.Dark]);
        var open = Mini(accounts, "b", 100);
        FloatingWidget? fresh = null;
        try
        {
            open.PreviewBackgroundOpacity(0.5);
            open.Tray.ShowBriefly();
            Wait(0.4); // Past the fade-in.
            var dark = (Pixels((FrameworkElement)open.Content), Pixels(open.Tray.Surface));
            applyTheme.Invoke(null, [AppTheme.Light]);
            Pump();
            var after = (Pixels((FrameworkElement)open.Content), Pixels(open.Tray.Surface));
            fresh = Mini(accounts, "b", 100);
            fresh.PreviewBackgroundOpacity(0.5);
            fresh.Tray.ShowBriefly();
            Wait(0.4); // Past the fade-in.
            Check(!after.Item1.SequenceEqual(dark.Item1) && !after.Item2.SequenceEqual(dark.Item2), "A theme change did not repaint the pill or its tools.");
            Check(after.Item1.SequenceEqual(Pixels((FrameworkElement)fresh.Content)), "The open pill kept colours of the previous theme.");
            Check(after.Item2.SequenceEqual(Pixels(fresh.Tray.Surface)), "The open tools kept colours of the previous theme.");
            // Only the ground fades: the space before the first dot is half clear, a ring is solid.
            var ground = after.Item1[(14 * 190 + 8) * 4 + 3];
            Check(ground is > 118 and < 138 && after.Item1.Where((_, i) => i % 4 == 3).Max() == 255,
                $"The opacity setting did not fade only the ground (alpha {ground}).");
        }
        finally
        {
            open.Close();
            fresh?.Close();
        }
    }

    internal static byte[] Pixels(FrameworkElement element)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        return pixels;
    }

    /// <summary>
    /// Opt-in: the real pointer over a real pill. Hover delays, a click on a dot, a click on the
    /// tools and a drag, which the synthetic checks above only reach through the same methods.
    /// </summary>
    public static void RunNative()
    {
        UiText.SetLanguage(UiLanguage.Korean);
        typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [AppTheme.Dark]);
        var accounts = Three();
        var work = TestDesktop.Screen.WorkingArea;
        var widget = new FloatingWidget { ShowActivated = false };
        var selected = new List<string>();
        var toggles = 0;
        GetCursorPos(out var original);
        try
        {
            widget.AccountSelected += id => { selected.Add(id); widget.BindAccounts(accounts, id, now: Now); };
            widget.FlyoutToggleRequested += () => toggles++;
            widget.Apply(new AppSettings { WidgetMini = true, WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40, WidgetPixelLeft = work.Left + 500, WidgetPixelTop = work.Top + 300 });
            widget.BindAccounts(accounts, "b", now: Now);
            widget.Show();
            Pump();
            var tray = widget.Tray;
            Point At(FrameworkElement element) => element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
            void Hover(Point point) => SetCursorPos((int)point.X, (int)point.Y);

            Hover(At(widget.MiniView.Segments[1]));
            Wait(0.15);
            Check(!tray.IsOpen, "The tools opened before the hover delay.");
            Wait(0.5);
            Check(tray.IsOpen, "Hovering the pill did not open the tools.");
            Hover(At(tray.ZoomInButton));
            Wait(0.8);
            Check(tray.IsOpen, "The tools closed on the way to them.");

            var zoomAt = At(tray.ZoomInButton);
            var foreground = GetForegroundWindow();
            for (var i = 0; i < 2; i++) { mouse_event(2, 0, 0, 0, 0); Wait(0.05); mouse_event(4, 0, 0, 0, 0); Wait(0.1); }
            Check(tray.PercentText.Text == "120%" && widget.ZoomPercent == 100 && Same(At(tray.ZoomInButton), zoomAt),
                "Two quick presses on + did not land on the same button.");
            Wait(0.8);
            Check(widget.ZoomPercent == 120 && tray.IsOpen, "The size was not applied, or the tools closed under the pointer.");
            Check(GetForegroundWindow() == foreground, "Pressing a tool took the foreground from the app in use.");
            SetCursorPos(work.Left + 60, work.Top + 60);
            Wait(1);
            Check(!tray.IsOpen, "The tools did not close after the pointer left.");

            // Passing over a dot shows nothing; staying on it previews it without selecting it.
            var preview = widget.MiniView.Segments[0].Preview.Tip;
            Hover(At(widget.MiniView.Segments[0]));
            Wait(0.12);
            Check(!preview.IsOpen, "Passing over a dot opened its preview.");
            Wait(0.7);
            Check(preview.IsOpen && tray.IsOpen && selected.Count == 0 && widget.MiniView.Segments[1].Model!.IsExpanded,
                $"Staying on a dot did not just preview it (preview {preview.IsOpen}, tools {tray.IsOpen}).");
            Check(!Bounds(preview).IntersectsWith(Bounds(tray.Surface)), "The preview covers the tools.");
            Check(GetForegroundWindow() == foreground, "The preview took the foreground from the app in use.");
            SetCursorPos(work.Left + 60, work.Top + 60);
            Wait(0.4);
            Check(!preview.IsOpen, "The preview stayed after the pointer left.");
            Hover(At(widget.MiniView.Segments[0]));
            Wait(0.6);
            EdgeSnapNativeInput.Click(widget, At(widget.MiniView.Segments[0]));
            Wait(0.4);
            Check(!preview.IsOpen, "The preview stayed over the account that was clicked.");
            Check(selected is ["a"] && widget.MiniView.Segments[0].Model!.IsExpanded && toggles == 0, "Clicking a dot did not expand it.");
            EdgeSnapNativeInput.Click(widget, At(widget.MiniView.Segments[0]));
            Check(toggles == 1 && selected.Count == 1, "Clicking the expanded account did not toggle its details.");

            var from = At(widget.MiniView.Segments[0]);
            EdgeSnapNativeInput.Drag(widget, from, new Point(from.X + 160, from.Y + 90));
            Check(selected.Count == 1 && toggles == 1 && Math.Abs(widget.PixelPosition!.Value.X - (work.Left + 660)) <= 3,
                $"A real drag clicked, or did not move the pill (x {widget.PixelPosition!.Value.X}).");
            Check(widget.IsMini && !tray.IsOpen, "The tools stayed open through a drag.");

            // A click-through pill leaves the pointer to the window behind it, tools included.
            var pixels = widget.PixelPosition!.Value;
            widget.Apply(new AppSettings { WidgetMini = true, WidgetClickThrough = true, WidgetLeft = TestDesktop.X + 40, WidgetTop = TestDesktop.Y + 40, WidgetPixelLeft = pixels.X, WidgetPixelTop = pixels.Y });
            Pump();
            Hover(At(widget.MiniView.Segments[1]));
            Wait(0.7);
            Check(!tray.IsOpen, "A click-through pill opened its tools.");
        }
        finally
        {
            SetCursorPos(original.X, original.Y);
            widget.Close();
        }
        Console.WriteLine("PASS: real pointer over the mini widget: hover delays, tool presses without taking the foreground, dot click, details toggle and drag.");
    }

    private static bool Same(Point a, Point b) => Math.Abs(a.X - b.X) < 1 && Math.Abs(a.Y - b.Y) < 1;

    internal static CodexAccountView[] Three() =>
        [Codex("a", "Codex", 41), Claude("b", "Claude", 88, 20), Claude("c", "Cursor", 77, 10)];

    internal static CodexAccountView Codex(string id, string label, double? weekly) => WidgetFixture.Synthetic(id, label,
        new(CodexQuotaStatus.Available, "pro", Now, Now, null, null, null,
            [new("week", weekly, 10080, Now.AddDays(6).AddHours(3), CodexWindowKind.Weekly)], null) { Provider = UsageProviderId.Codex });

    internal static CodexAccountView Claude(string id, string label, double five, double week) => WidgetFixture.Synthetic(id, label,
        new(CodexQuotaStatus.Available, "max", Now, Now, null, null, null,
        [
            new("five", five, 300, Now.AddHours(23).AddMinutes(50), CodexWindowKind.FiveHour),
            new("week", week, 10080, Now.AddDays(4), CodexWindowKind.Weekly)
        ], null) { Provider = UsageProviderId.Claude });

    internal static CodexAccountView Failed(CodexAccountView account) =>
        account with { Snapshot = account.Snapshot with { Status = CodexQuotaStatus.Stale } };

    private static FloatingWidget Mini(CodexAccountView[] accounts, string selected, int zoom)
    {
        var widget = Shown(new AppSettings { WidgetMini = true, WidgetLeft = TestDesktop.X + 400, WidgetTop = TestDesktop.Y + 300 }, accounts, selected, zoom);
        Check(widget.IsMini, "The mini widget is not showing.");
        return widget;
    }

    internal static FloatingWidget Shown(AppSettings settings, CodexAccountView[] accounts, string selected, int zoom = 100)
    {
        var widget = new FloatingWidget { ShowActivated = false, ShowInTaskbar = false };
        widget.ApplyEdgeSnapSettings(settings);
        widget.ApplyDisplayOptions(settings);
        widget.SetZoom(zoom, notify: false);
        widget.BindAccounts(accounts, selected, UsagePeriodPreference.FiveHour, Desk, Now);
        widget.Apply(settings);
        TestDesktop.IgnorePointer(widget);
        widget.Show();
        Pump();
        return widget;
    }

    private static double Natural(TextBlock text)
    {
        var copy = new TextBlock { Text = text.Text, FontSize = text.FontSize, FontWeight = text.FontWeight, FontFamily = text.FontFamily };
        // Off the tree the inherited text settings are lost, and they change measured widths.
        TextOptions.SetTextFormattingMode(copy, TextOptions.GetTextFormattingMode(text));
        TextOptions.SetTextRenderingMode(copy, TextOptions.GetTextRenderingMode(text));
        copy.UseLayoutRounding = text.UseLayoutRounding;
        copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return copy.DesiredSize.Width;
    }

    private static void Gesture(FloatingWidget widget, string profileId, double distance, int clicks = 1)
    {
        typeof(FloatingWidget).GetField("_pressClicks", PrivateInstance)!.SetValue(widget, clicks);
        var session = new WidgetDragSession(widget.Left, widget.Top, 0, 0);
        typeof(FloatingWidget).GetField("_pressedProfileId", PrivateInstance)!.SetValue(widget, profileId);
        typeof(FloatingWidget).GetField("_drag", PrivateInstance)!.SetValue(widget, session);
        if (distance > 0)
        {
            typeof(FloatingWidget).GetMethod("UpdateDragPosition", PrivateInstance)!.Invoke(widget, [new Point(distance, distance)]);
            Check(!widget.Tray.IsOpen, "The tools stayed open during a drag.");
        }
        typeof(FloatingWidget).GetMethod("FinishDrag", PrivateInstance)!.Invoke(widget, [true]);
        Pump();
    }

    private static void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void Send(FloatingWidget? widget, UIElement target, Key key)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(args);
        // The product reads the real modifier keys and focus, so somebody using the PC can interfere.
        Check(args.Handled, $"{key} was not handled{(widget is null ? " by the tools" : "")} (modifiers {Keyboard.Modifiers}, "
            + $"focus {Keyboard.FocusedElement?.GetType().Name ?? "elsewhere"}, window active {widget?.IsActive}).");
    }

    private static bool Near(double actual, double expected) => Math.Abs(actual - expected) < 1.01;

    internal static void Pump() => Wait(0);

    internal static void Wait(double seconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(Math.Max(0.01, seconds)) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] internal struct NativePoint { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] internal static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] internal static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);
}
