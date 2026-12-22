using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Services;
using CycleArc.UI;
using static CycleArc.UiSmoke.WidgetMiniChecks;

namespace CycleArc.UiSmoke;

/// <summary>
/// The full widget's movements in the production window with synthetic accounts. Each one must
/// be seen on the way, end on exactly the picture a new widget shows, and never move or resize
/// the window.
/// </summary>
internal static class WidgetMotionChecks
{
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
                foreach (var compact in new[] { false, true }) ValuesAndSelection(directory, suffix, compact);
                RefreshButton(directory, suffix);
            }
            Urgency();
            SwitchFades(directory);
            HeaderFitsOneAccount(directory);
            HeaderToolsAndCursor();
            SelectedLastModuleIsWhole();
        }
        finally
        {
            UiText.SetLanguage(previous);
            applyTheme.Invoke(null, [AppTheme.Dark]);
        }
        Console.WriteLine($"PASS: full widget motion in EN/KO Dark/Light, full and compact (Windows animation effects {(WidgetMotion.Animates ? "on" : "off")}): "
            + "ring and bar values, selection, refresh and its result, urgency, resting tools, cursor, the fade between full and mini, one-account header and the last selected module at 100-200% layout DPI.");
    }

    private static void ValuesAndSelection(string? directory, string suffix, bool compact)
    {
        CodexAccountView[] before = [WidgetMiniChecks.Codex("a", "Codex", 20), Claude("b", "Claude", 30, 40), Claude("c", "Work", 100, 10)];
        CodexAccountView[] after = [WidgetMiniChecks.Codex("a", "Codex", 65), Claude("b", "Claude", 60, 65), Claude("c", "Work", 0, 10)];
        var widget = Full(before, "a", compact);
        FloatingWidget? fresh = null;
        try
        {
            var place = (widget.Left, widget.Top, widget.ActualWidth, widget.ActualHeight);
            var moved = 0;
            widget.Moved += (_, _) => moved++;
            widget.BindAccounts(after, "c", workAreas: WidgetFixture.Desktop, now: Now);
            Check(widget.Modules[2].IsSelected && widget.Modules[0].RingValueText.Text == "35%", "The new state was not applied at once.");
            var sawRing = false; var sawBar = false; var sawSurface = false;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromSeconds(0.6))
            {
                Wait(0.02);
                sawRing |= Value(widget.Modules[0], "RingPercentProperty") is > 36 and < 79;
                sawBar |= Value(widget.Modules[1].Periods[1], "BarPercentProperty") is > 36 and < 59;
                sawSurface |= widget.Modules[2].Background is SolidColorBrush { HasAnimatedProperties: true };
                Check((widget.Left, widget.Top, widget.ActualWidth, widget.ActualHeight) == place && moved == 0,
                    "A value or selection change moved or resized the widget.");
                if (directory is not null && !compact && sawRing && watch.Elapsed < TimeSpan.FromSeconds(0.1))
                    AccountUiChecks.RenderCurrent((FrameworkElement)widget.Content, Path.Combine(directory, $"widget-motion-middle-{suffix}.png"));
            }
            if (WidgetMotion.Animates)
                Check(sawRing && sawBar && sawSurface, $"{suffix}: a change jumped (ring {sawRing}, bar {sawBar}, surface {sawSurface}).");
            Check(widget.Modules[2].Background == widget.FindResource("WidgetModuleSelectedBrush")
                && widget.Modules[0].Background == Brushes.Transparent, "The selection did not settle on the shared theme colours: "
                + string.Join(", ", widget.Modules.Select(module => $"{module.Background} (pointer {module.IsMouseOver}, selected {module.IsSelected})")) + ".");
            fresh = Full(after, "c", compact);
            Check(Pixels((FrameworkElement)widget.Content).SequenceEqual(Pixels((FrameworkElement)fresh.Content)),
                $"{suffix} compact={compact}: the settled widget is not what a new one shows.");
            if (directory is not null)
                AccountUiChecks.RenderCurrent((FrameworkElement)widget.Content, Path.Combine(directory, $"widget-motion-settled{(compact ? "-compact" : "")}-{suffix}.png"));

            // The same slot showing another account starts at its value; nothing links the two.
            widget.BindAccounts([WidgetMiniChecks.Codex("z", "Other", 90), after[1], after[2]], "c", workAreas: WidgetFixture.Desktop, now: Now);
            Check(Value(widget.Modules[0], "RingPercentProperty") == 10, "Another account's ring moved from the previous account's value.");
            // The same must hold while that slot is still moving and signalling for the account before.
            widget.BindAccounts([WidgetMiniChecks.Codex("z", "Other", 10), after[1], after[2]], "c", workAreas: WidgetFixture.Desktop, now: Now);
            Wait(0.5);
            widget.BindAccounts([WidgetMiniChecks.Codex("z", "Other", 95), after[1], after[2]], "c", workAreas: WidgetFixture.Desktop, now: Now);
            Wait(0.1);
            Check(widget.Modules[0].IsPinging == WidgetMotion.Animates, "A more urgent account does not ask for attention.");
            widget.BindAccounts([WidgetMiniChecks.Codex("y", "Third", 40), after[1], after[2]], "c", workAreas: WidgetFixture.Desktop, now: Now);
            Check(Value(widget.Modules[0], "RingPercentProperty") == 60 && !widget.Modules[0].IsPinging,
                "A slot kept the previous account's movement.");
            // An unknown value is never drawn as a ring on its way to empty.
            widget.BindAccounts([WidgetMiniChecks.Codex("z", "Other", null), after[1], after[2]], "c", workAreas: WidgetFixture.Desktop, now: Now);
            Check(widget.Modules[0].Model!.Ring.IsAvailable == false && Value(widget.Modules[0], "RingPercentProperty") == 0,
                "An unknown limit moves like a real value.");
        }
        finally
        {
            widget.Close();
            fresh?.Close();
        }
    }

    private static void RefreshButton(string? directory, string suffix)
    {
        CodexAccountView[] accounts = [WidgetMiniChecks.Codex("a", "Codex", 41), Claude("b", "Claude", 88, 20)];
        var widget = Full(accounts, "a", compact: false);
        try
        {
            var button = (Button)widget.FindName("WidgetRefreshButton");
            var glyph = (TextBlock)widget.FindName("WidgetRefreshGlyph");
            var idle = Pixels(button);
            widget.SetRefreshing(true);
            Wait(0.3);
            Check(!button.IsEnabled && Turning(glyph) == WidgetMotion.Animates, "The refresh icon does not turn with the refresh.");
            if (WidgetMotion.Animates) Check(button.Opacity == 1, "The turning icon is faded.");
            widget.Hide();
            Check(!Turning(glyph), "The icon keeps turning on a hidden widget.");
            widget.Show();
            Wait(0.1);
            Check(Turning(glyph) == WidgetMotion.Animates, "The icon did not resume with the widget.");
            widget.SetRefreshing(false);
            // Checked at once: the sign lasts 1.5 s, and on a busy desktop a short wait can outlast it.
            Check(button.IsEnabled && !Turning(glyph) && glyph.Text == "\uE73E" && Same(glyph.Foreground, "OkBrush"),
                $"A finished refresh is not confirmed (enabled {button.IsEnabled}, turning {Turning(glyph)}, glyph U+{(int)glyph.Text[0]:X4}).");
            Wait(0.2);
            if (directory is not null)
                AccountUiChecks.RenderCurrent((FrameworkElement)widget.Content, Path.Combine(directory, $"widget-motion-done-{suffix}.png"));
            Wait(1.7);
            Check(glyph.Text == "\uE72C" && Pixels(button).SequenceEqual(idle), "The refresh icon did not come back as it was.");

            widget.SetRefreshing(true);
            widget.BindAccounts([accounts[0], Failed(accounts[1])], "a", workAreas: WidgetFixture.Desktop, now: Now);
            widget.SetRefreshing(false);
            Check(glyph.Text == "\uE72C", "A refresh with a failed account was confirmed as done.");
        }
        finally { widget.Close(); }
    }

    private static void Urgency()
    {
        CodexAccountView[] accounts = [WidgetMiniChecks.Codex("a", "Codex", 60), Claude("b", "Claude", 60, 20)];
        var widget = Full(accounts, "a", compact: false);
        try
        {
            Check(!widget.Modules.Any(module => module.IsPinging), "A first sample asks for attention.");
            // The selected account and a limit outside the ring both count.
            Bind(WidgetMiniChecks.Codex("a", "Codex", 75), Claude("b", "Claude", 60, 90));
            Check(widget.Modules.All(module => module.IsPinging == WidgetMotion.Animates), "A more urgent account does not ask for attention.");
            Wait(3.6);
            Check(!widget.Modules.Any(module => module.IsPinging), "The signal did not stop by itself.");
            Bind(WidgetMiniChecks.Codex("a", "Codex", 78), Claude("b", "Claude", 60, 92));
            Check(!widget.Modules.Any(module => module.IsPinging), "The same urgency asks again.");
            Bind(Failed(WidgetMiniChecks.Codex("a", "Codex", 78)), Claude("b", "Claude", 5, 5));
            Bind(WidgetMiniChecks.Codex("a", "Codex", 78), Claude("b", "Claude", 5, 5));
            Check(!widget.Modules.Any(module => module.IsPinging), "A recovered check or a reset limit asks for attention.");
        }
        finally { widget.Close(); }

        void Bind(params CodexAccountView[] next) => widget.BindAccounts(next, "a", workAreas: WidgetFixture.Desktop, now: Now);
    }

    // The widget is the other layout at once; only the picture of the old one lingers.
    private static void SwitchFades(string? directory)
    {
        var settings = new AppSettings { WidgetLeft = TestDesktop.X + 300, WidgetTop = TestDesktop.Y + 300, WidgetAlwaysOnTop = true };
        var widget = Shown(settings, Three(), "b");
        var fade = (WidgetSwitchFade)typeof(FloatingWidget).GetField("_switchFade", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(widget)!;
        var root = (FrameworkElement)widget.FindName("WidgetRoot");
        FloatingWidget? fresh = null;
        try
        {
            Check(fade.Picture is null, "Opening the widget started a switch.");
            widget.MiniWidgetRequested += () => { settings.WidgetMini = true; widget.Apply(settings); };
            var button = (Button)widget.FindName("WidgetMiniButton");
            foreach (var mini in new[] { true, false })
            {
                var old = (widget.Left, widget.Top, widget.ActualWidth, widget.ActualHeight);
                var foreground = GetForegroundWindow();
                if (mini) button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else { settings.WidgetMini = false; widget.Apply(settings); }
                Check(widget.IsMini == mini && widget.ActualWidth != old.ActualWidth, "The switch waited for its fade.");
                Check(fade.Picture is null != WidgetMotion.Animates, "The switch has no fade, or fades with Windows animations off.");
                if (fade.Picture is { } picture)
                {
                    Check(Same(picture.Left, old.Left) && Same(picture.Top, old.Top) && Same(picture.ActualWidth, old.ActualWidth)
                        && Same(picture.ActualHeight, old.ActualHeight), "The old layout does not stay where it was.");
                    var between = false;
                    var watch = Stopwatch.StartNew();
                    while (fade.Picture is not null && watch.Elapsed < TimeSpan.FromSeconds(2))
                    {
                        Wait(0.02);
                        between |= root.Opacity is > 0.1 and < 0.9 && ((UIElement)picture.Content).Opacity is > 0.1 and < 0.9;
                    }
                    Check(between && !picture.IsVisible, $"The layouts did not crossfade (between {between}).");
                }
                Wait(0.3);
                Check(root.Opacity == 1 && GetForegroundWindow() == foreground, "The switch left the widget faded or took the foreground.");
                fresh = Shown(settings, Three(), "b");
                Check(Pixels(root).SequenceEqual(Pixels((FrameworkElement)fresh.FindName("WidgetRoot"))),
                    $"mini={mini}: the widget after a switch is not what a new one shows.");
                fresh.Close();
            }
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            widget.Hide();
            Check(fade.Picture is null && root.Opacity == 1, "The old layout outlived a hidden widget.");
            widget.Show();
            // Turned back halfway: only the latest picture may remain, and it still ends clean.
            settings.WidgetMini = false; widget.Apply(settings); Wait(0.08);
            settings.WidgetMini = true; widget.Apply(settings);
            Check(widget.OwnedWindows.Count == (WidgetMotion.Animates ? 1 : 0), "A second switch left the first picture behind.");
            Wait(0.5);
            Check(widget.OwnedWindows.Count == 0 && root.Opacity == 1, "A quick switch back did not settle.");
        }
        finally { widget.Close(); fresh?.Close(); }

        // Far below a pixel: sizes that are not whole DIP differ in their last bits.
        static bool Same(double actual, double expected) => Math.Abs(actual - expected) < 0.001;
    }

    private static void HeaderFitsOneAccount(string? directory)
    {
        foreach (var compact in new[] { false, true })
        {
            var widget = Full([Claude("b", "Claude", 60, 20)], "b", compact);
            try
            {
                var header = (FrameworkElement)widget.FindName("WidgetHeader");
                // Borders and padding are drawn in whole pixels, so at 125% the header can gain part of one.
                var pixel = 1 / VisualTreeHelper.GetDpi(widget).DpiScaleX;
                foreach (var name in new[] { "WidgetZoomOutButton", "WidgetRefreshButton", "WidgetMiniButton", "WidgetSettingsButton", "WidgetCloseButton" })
                {
                    var button = (Button)widget.FindName(name);
                    if (compact && name == "WidgetZoomOutButton") { Check(!button.IsVisible, "One compact account keeps the zoom buttons."); continue; }
                    var box = button.TransformToAncestor(header).TransformBounds(new Rect(button.RenderSize));
                    Check(button.IsVisible && box.Left >= 23 && box.Right <= header.ActualWidth + 0.1 && header.ActualWidth <= widget.ActualWidth - 22 + pixel,
                        $"compact={compact}: {name} is cut with one account ({box.Left:0.#}-{box.Right:0.#} of {header.ActualWidth:0.#}, window {widget.ActualWidth:0.#}).");
                }
                if (directory is not null)
                    AccountUiChecks.RenderCurrent((FrameworkElement)widget.Content, Path.Combine(directory, $"widget-one-account{(compact ? "-compact" : "")}.png"));
            }
            finally { widget.Close(); }
        }
    }

    private static void HeaderToolsAndCursor()
    {
        var widget = Full(Three(), "b", compact: false);
        try
        {
            var tools = (FrameworkElement)widget.FindName("WidgetHeaderTools");
            Check(tools.Opacity == (SystemParameters.HighContrast ? 1 : FloatingWidget.RestingToolOpacity), "Unused tools do not step back.");
            Check(((Button)widget.FindName("WidgetSettingsButton")).Focus(), "The settings button refused focus.");
            Wait(0.3);
            Check(tools.Opacity == 1, "Tools stay faded under the keyboard.");
            Check(widget.Cursor == Cursors.SizeAll && widget.Modules.All(module => module.Cursor == Cursors.Hand),
                "Accounts and the rest of the widget share one cursor.");
        }
        finally { widget.Close(); }
    }

    private static void SelectedLastModuleIsWhole()
    {
        var cut = new List<string>();
        foreach (var accounts in new[] { 1, 2, 3, 5 })
        foreach (var scale in new[] { 1.0, 1.25, 1.5, 1.75, 2.0 })
        foreach (var zoom in new[] { 80, 100, 150 })
        foreach (var compact in new[] { false, true })
        {
            var widget = new FloatingWidget();
            try
            {
                var content = (FrameworkElement)widget.Content;
                VisualTreeHelper.SetRootDpi(widget, new DpiScale(scale, scale));
                VisualTreeHelper.SetRootDpi(content, new DpiScale(scale, scale));
                widget.ApplyDisplayOptions(new AppSettings { WidgetCompact = compact });
                widget.SetZoom(zoom, notify: false);
                var shown = Enumerable.Range(0, accounts).Select(i => Claude("n" + i, "Account " + i, 30, 40)).ToArray();
                widget.BindAccounts(shown, shown[^1].Profile.Id, workAreas: WidgetFixture.Desktop, now: Now);
                widget.Relayout(WidgetFixture.Desktop);
                var last = widget.Modules[widget.LastLayout!.Columns - 1];
                var scroller = (FrameworkElement)widget.FindName("ModuleScroller");
                var right = last.TranslatePoint(new Point(last.ActualWidth, 0), scroller).X;
                if (right > scroller.ActualWidth + 0.01)
                    cut.Add($"{accounts} accounts, DPI {scale}, zoom {zoom}, compact={compact}: {right - scroller.ActualWidth:0.###} DIP");
            }
            finally { widget.CloseWithoutActivation(); }
        }
        Check(cut.Count == 0, "The last account on a row is cut:" + Environment.NewLine + string.Join(Environment.NewLine, cut));
    }

    /// <summary>Opt-in: the real pointer. Cursor shapes and the tools under a hover.</summary>
    public static void RunNative()
    {
        UiText.SetLanguage(UiLanguage.Korean);
        typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [AppTheme.Dark]);
        var work = TestDesktop.Screen.WorkingArea;
        var widget = new FloatingWidget { ShowActivated = false };
        var selected = 0;
        GetCursorPos(out var original);
        try
        {
            widget.AccountSelected += _ => selected++;
            widget.Apply(new AppSettings { WidgetPixelLeft = work.Left + 500, WidgetPixelTop = work.Top + 300 });
            widget.BindAccounts(Three(), "b", now: Now);
            widget.Show();
            SetCursorPos(work.Left + 60, work.Top + 60);
            Wait(0.4);
            var tools = (FrameworkElement)widget.FindName("WidgetHeaderTools");
            var module = widget.Modules[0];
            Check(tools.Opacity == FloatingWidget.RestingToolOpacity, "Tools are not at rest without the pointer.");
            var at = module.PointToScreen(new Point(module.ActualWidth / 2, module.ActualHeight / 2));
            Hover(at);
            Check(tools.Opacity == 1, "Hovering the widget did not bring the tools forward.");
            Check(Shape() == Hand, "An account does not show the hand.");
            var title = (FrameworkElement)widget.FindName("ProductTitle");
            Hover(title.PointToScreen(new Point(4, 6)));
            Check(Shape() == Move, "The header does not show the move cursor.");
            Hover(at);
            mouse_event(2, 0, 0, 0, 0);
            Hover(new Point(at.X + 1, at.Y));
            Check(Shape() == Hand, "A press on an account already looks like a drag.");
            Hover(new Point(at.X + 60, at.Y + 40));
            Hover(new Point(at.X + 90, at.Y + 60));
            var dragging = Shape();
            mouse_event(4, 0, 0, 0, 0);
            Wait(0.2);
            Check(dragging == Move && selected == 0, "A drag does not show the move cursor, or it selected the account.");
        }
        finally
        {
            mouse_event(4, 0, 0, 0, 0);
            SetCursorPos(original.X, original.Y);
            widget.Close();
        }
        Console.WriteLine("PASS: real pointer over the full widget: tools under a hover, hand on accounts, move cursor on the header and during a drag.");

        void Hover(Point point) { SetCursorPos((int)point.X, (int)point.Y); Wait(0.35); }
    }

    private static readonly IntPtr Hand = LoadCursor(IntPtr.Zero, 32649);
    private static readonly IntPtr Move = LoadCursor(IntPtr.Zero, 32646);

    private static IntPtr Shape()
    {
        var info = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
        return GetCursorInfo(ref info) ? info.Cursor : IntPtr.Zero;
    }

    private static FloatingWidget Full(CodexAccountView[] accounts, string selected, bool compact) =>
        Shown(new AppSettings { WidgetCompact = compact, WidgetLeft = TestDesktop.X + 300, WidgetTop = TestDesktop.Y + 300 }, accounts, selected);

    private static double Value(DependencyObject target, string property) => (double)target.GetValue(
        (DependencyProperty)target.GetType().GetField(property, BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!);

    private static bool Turning(TextBlock glyph) => ((RotateTransform)glyph.RenderTransform).HasAnimatedProperties;

    private static bool Same(Brush brush, string key) =>
        ((SolidColorBrush)brush).Color == ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    [StructLayout(LayoutKind.Sequential)] private struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public int X, Y; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")] private static extern IntPtr LoadCursor(IntPtr instance, int name);
}
