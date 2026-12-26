using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;
using Button = System.Windows.Controls.Button;
using Size = System.Windows.Size;

namespace CycleArc.PromoCapture;

/// <summary>
/// Stills for the V3 promo: the production popup, widget, mini widget, tools, previews and tray
/// number, bound to the invented accounts in <see cref="Sample"/> and rendered off screen as
/// transparent PNG files. scene.js records where every ring, number and button is, so the film
/// never carries a hand-typed value or coordinate.
///
/// No window is shown, no tray icon registered and no refresh started. Accounts, settings, caches
/// and credentials are never read. Every text on every surface passes <see cref="Gate"/> first.
/// </summary>
internal static class Program
{
    private sealed class OfflineApp : App
    {
        protected override void OnStartup(StartupEventArgs e) { }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentCulture
            = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        var app = new OfflineApp { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/CycleArc;component/UI/Themes.xaml", UriKind.Relative)
        });
        var output = Path.GetFullPath(args.FirstOrDefault() ?? "stills");
        try
        {
            Inside.Verify();
            UiText.SetLanguage(UiLanguage.English);
            DisplayFormatting.Use12HourClock = true;
            UsageDisplay.SetBasis(UsageDisplayBasis.Left);
            new Capture(output).Run();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private sealed class Capture(string output)
    {
        private const double PopupWidth = 440;
        private readonly Dictionary<string, object> _surfaces = [];
        private readonly Dictionary<string, string> _markTracks = [];
        private readonly Gate _gate = new();

        public void Run()
        {
            if (Directory.Exists(output)) Directory.Delete(output, true);
            Directory.CreateDirectory(output);
            Theme(AppTheme.Dark);
            foreach (var id in Sample.Ids)
            {
                Popup("popup-" + id, id, 8);
                Widget("widget-" + id, id, 6, columns: 3);
                Mini("mini-" + id, id, 12);
                Preview("preview-" + id, id, 12);
                TrayCard("card-" + id, id, 6);
                foreach (var other in Sample.Ids)
                {
                    Mini($"mini-{id}-on-{other}", id, 12, other);
                    if (other != id) Switch(id, other);
                }
            }
            Tools(12);
            Countdown();
            for (var left = 0; left <= 100; left++) TrayNumber(left);
            foreach (var size in new[] { 16, 20, 24, 32, 48 }) TrayNumber(72, size);

            _gate.Finish(Path.Combine(output, "texts.txt"));
            var scene = new
            {
                version = AppVersion(),
                hero = Sample.Hero,
                ids = Sample.Ids,
                accounts = Accounts(),
                date = Today(),
                opening = Sample.Opening,
                session = Moments.Select(left => new { left, clock = Clock.Stamp(Sample.Time(left).Hour, Sample.Time(left).Minute), band = Band(100 - left) }),
                colors = Colors(),
                markTracks = _markTracks,
                surfaces = _surfaces
            };
            File.WriteAllText(Path.Combine(output, "scene.js"), "window.SCENE = " + JsonSerializer.Serialize(scene,
                new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + ";\n");
            var bytes = Directory.GetFiles(output).Sum(file => new FileInfo(file).Length);
            Console.WriteLine($"{_surfaces.Count} surfaces, {Directory.GetFiles(output).Length} files, {bytes / 1048576.0:0.0} MB in {output}");
        }

        // ---- Surfaces -------------------------------------------------------------------------

        private void Popup(string name, string selected, double scale, int left = Sample.Opening, bool ringless = false, bool arcless = false)
        {
            var accounts = Sample.At(left);
            var flyout = new FlyoutWindow();
            try
            {
                flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = 100 });
                var root = (FrameworkElement)flyout.Content;
                Dpi(flyout, root, scale);
                flyout.BindAccounts(accounts, selected, false);
                Lay(root, PopupWidth);
                Dpi(flyout, root, scale);
                Lay(root, PopupWidth);

                var ring = (FrameworkElement)flyout.FindName("CodexRingHost");
                var segments = Tree.Of<Button>((DependencyObject)flyout.FindName("AccountOverview")).ToArray();
                // The film takes these three small rings out of the popup and into the widget.
                if (ringless) foreach (var button in segments) Tree.Of<WidgetMiniMark>(button).Single().Opacity = 0;
                // And this large one into the closing mark.
                if (arcless) foreach (var part in new[] { "CodexRingTrack", "CodexRingArcPath", "CodexRingFullCircle" }) ((UIElement)flyout.FindName(part)).Opacity = 0;
                Save(name, root, scale, new
                {
                    ring = Circle(ring, root, 148, 11),
                    value = Box((FrameworkElement)flyout.FindName("CodexRingValueText"), root),
                    period = Box((FrameworkElement)flyout.FindName("RingPeriodText"), root),
                    reset = Box((FrameworkElement)flyout.FindName("RingResetText"), root),
                    countdown = Box((FrameworkElement)flyout.FindName("RingCountdownText"), root),
                    pace = Box((FrameworkElement)flyout.FindName("PaceNotice"), root),
                    rows = Box((FrameworkElement)flyout.FindName("LimitRows"), root),
                    switcher = Box((FrameworkElement)flyout.FindName("AccountSwitcher"), root),
                    segments = segments.ToDictionary(button => (string)button.Tag, button => new
                    {
                        box = Box(button, root),
                        ring = Circle(Tree.Of<WidgetMiniMark>(button).Single(), root, 18, 18 * 7 / 32.0)
                    })
                });
                // The app tints the track of an account near its limit; nine o'clock shows it.
                if (name == "popup-" + Sample.Hero)
                    foreach (var button in segments)
                    {
                        var box = Box(Tree.Of<WidgetMiniMark>(button).Single(), root);
                        _markTracks[(string)button.Tag] = Picture.Pixel(Path.Combine(output, name + ".png"),
                            (box[0] + box[2] / 2 - (18 - 18 * 7 / 32.0) / 2) * scale, (box[1] + box[3] / 2) * scale);
                    }
            }
            finally { flyout.Close(); }
        }

        private void Widget(string name, string selected, double scale, int columns, int left = Sample.Opening, bool arcless = false, bool ringless = false)
        {
            var accounts = Sample.At(left);
            // The widget picks its own columns from the monitor it is on; a narrow one stacks them.
            ScreenRect[] desk = [new(0, 0, columns == 1 ? 400 : 1920, 1080)];
            var widget = new FloatingWidget();
            try
            {
                var settings = new AppSettings { WidgetMini = false };
                var root = (FrameworkElement)widget.Content;
                widget.ApplyDisplayOptions(settings);
                Dpi(widget, root, scale);
                widget.BindAccounts(accounts, selected, UsagePeriodPreference.Auto, desk, DateTimeOffset.Now);
                var width = widget.LastLayout!.Width;
                if (widget.LastLayout.Columns != columns) throw new InvalidOperationException($"{name}: {widget.LastLayout.Columns} columns.");
                Lay(root, width);
                Dpi(widget, root, scale);
                Lay(root, width);
                if (arcless)
                    // The film redraws this one ring while it moves; the app eases it the same way.
                    foreach (var shape in Inside.RingShapes(widget.Modules.Single(module => module.ProfileId == Sample.Hero))) shape.Opacity = 0;
                if (ringless)
                    // Where the popup's rings land.
                    foreach (var module in widget.Modules)
                    foreach (var shape in Inside.RingShapes(module).Append(Inside.RingTrack(module))) shape.Opacity = 0;
                Save(name, root, scale, new
                {
                    modules = widget.Modules.ToDictionary(module => module.ProfileId, module => new
                    {
                        box = Box(module, root),
                        ring = Circle(Inside.RingHost(module), root, 64, 6),
                        value = Box(module.RingValueText, root),
                        name = Box(module.NameText, root)
                    })
                });
            }
            finally { widget.Close(); }
        }

        private void Mini(string name, string selected, double scale, string? hovered = null, int left = Sample.Opening)
        {
            WithMini(selected, scale, left, (widget, root) =>
            {
                if (hovered is not null)
                    widget.MiniView.Segments.Single(segment => segment.ProfileId == hovered)
                        .SetResourceReference(Border.BackgroundProperty, "WidgetModuleHoverBrush");
                Lay(root, WidgetMiniLayout.Width(Sample.Ids.Length));
                Save(name, root, scale, new { segments = Segments(widget, root) });
            });
        }

        /// Every 60 Hz frame of the pill's own account switch: both widths share 0.28 s, the text 0.18 s.
        private void Switch(string from, string to)
        {
            const double scale = 12, seconds = 0.28, fade = 0.18;
            var frames = (int)Math.Ceiling(seconds * 60);
            WithMini(to, scale, Sample.Opening, (widget, root) =>
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var opening = widget.MiniView.Segments.Single(segment => segment.ProfileId == to);
                var closing = widget.MiniView.Segments.Single(segment => segment.ProfileId == from);
                for (var frame = 0; frame <= frames; frame++)
                {
                    var open = ease.Ease(Math.Min(1, frame / 60.0 / seconds));
                    var text = ease.Ease(Math.Min(1, frame / 60.0 / fade));
                    Pose(opening, open, text);
                    Pose(closing, 1 - open, 1 - text);
                    Lay(root, WidgetMiniLayout.Width(Sample.Ids.Length));
                    Save($"switch-{from}-{to}-{frame:00}", root, scale, new { segments = Segments(widget, root) });
                }
            });

            static void Pose(WidgetMiniSegment segment, double open, double text)
            {
                segment.Width = WidgetMiniLayout.DotWidth + (WidgetMiniLayout.ExpandedWidth - WidgetMiniLayout.DotWidth) * open;
                Inside.Mark(segment).Open = open;
                Inside.TextArea(segment).Opacity = text;
            }
        }

        /// What a small ring shows under the pointer. It opens centred on the ring, 5 DIP above the pill.
        private void Preview(string name, string id, double scale)
        {
            WithMini(Sample.Ids.First(other => other != id), scale, Sample.Opening, (widget, root) =>
            {
                var segment = widget.MiniView.Segments.Single(item => item.ProfileId == id);
                var tip = Inside.PreviewTip(segment);
                Dpi(null, tip, scale);
                Lay(tip, null);
                Dpi(null, tip, scale);
                Lay(tip, null);
                Save(name, tip, scale, new { gap = 5 });
            });
        }

        /// The tools beside the pill and above the full widget, at rest and with the switch button pointed at.
        private void Tools(double scale)
        {
            foreach (var mini in new[] { true, false })
            foreach (var hovered in new[] { false, true })
                WithWidget(new AppSettings { WidgetMini = mini }, Sample.Hero, scale, Sample.Opening, (widget, _) =>
                {
                    var tray = widget.Tray;
                    var surface = tray.Surface;
                    Dpi(null, surface, scale);
                    Lay(surface, null);
                    Dpi(null, surface, scale);
                    Lay(surface, null);
                    if (hovered) Tree.Named<Border>(tray.SwitchButton, "WidgetIconChrome").SetResourceReference(Border.BackgroundProperty, "GhostBrush");
                    Lay(surface, null);
                    Save($"tools-{(mini ? "mini" : "full")}{(hovered ? "-on" : "")}", surface, scale, new
                    {
                        gap = WidgetMiniLayout.TrayGap,
                        switchButton = Box(tray.SwitchButton, surface),
                        refreshButton = Box(tray.RefreshButton, surface)
                    });
                });
        }

        /// Every percent of the hero's five hours, then the reset, each on its own clock.
        private static IEnumerable<int> Moments => Enumerable.Range(0, Sample.Opening + 1).Reverse().Append(Sample.Full);

        /// The surfaces that change together, at every one of those moments.
        private void Countdown()
        {
            foreach (var left in Moments)
            {
                Popup($"popup-{left:000}", Sample.Hero, 4, left);
                Widget($"stack-{left:000}", Sample.Hero, 4, 1, left);
                Mini($"mini-{left:000}", Sample.Hero, 8, left: left);
            }
            // The widget eases its ring to a new value, so the film draws that one ring through the reset.
            Widget("stack-reset", Sample.Hero, 4, 1, Sample.Full, arcless: true);
            Popup("popup-reset", Sample.Hero, 4, Sample.Full, arcless: true);
            foreach (var id in Sample.Ids) Widget("stack-" + id, id, 4, 1);
            Popup("popup-ringless", Sample.Hero, 8, ringless: true);
            Widget("widget-ringless", Sample.Hero, 6, 3, ringless: true);
        }

        private void TrayCard(string name, string selected, double scale)
        {
            var card = Inside.TrayCard(UsageAccountOverview.Create(Sample.At(Sample.Opening), selected), TrayIconStyle.Number);
            var chrome = new Border
            {
                // The frame TrayPreview puts around its card.
                Child = card, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 11),
                UseLayoutRounding = true
            };
            chrome.SetResourceReference(Border.BackgroundProperty, "CardBrush");
            chrome.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            chrome.SetResourceReference(System.Windows.Documents.TextElement.FontFamilyProperty, "AppFont");
            chrome.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "TextBrush");
            Dpi(null, chrome, scale);
            Lay(chrome, null);
            Dpi(null, chrome, scale);
            Lay(chrome, null);
            Save(name, chrome, scale, new { });
        }

        private void TrayNumber(int left, int size = 256)
        {
            using var icon = TrayIconRenderer.Render(Sample.Left(left), TrayIconStyle.Number, size);
            using var bitmap = icon.ToBitmap();
            var name = size == 256 ? $"tray-{left:000}" : $"tray-{left:000}-{size}px";
            bitmap.Save(Path.Combine(output, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }

        // ---- Shared setup ---------------------------------------------------------------------

        private static void WithMini(string selected, double scale, int left, Action<FloatingWidget, FrameworkElement> use) =>
            WithWidget(new AppSettings { WidgetMini = true }, selected, scale, left, use);

        private static void WithWidget(AppSettings settings, string selected, double scale, int left, Action<FloatingWidget, FrameworkElement> use)
        {
            var accounts = Sample.At(left);
            var widget = new FloatingWidget();
            try
            {
                var root = (FrameworkElement)widget.Content;
                widget.ApplyDisplayOptions(settings);
                Dpi(widget, root, scale);
                widget.BindAccounts(accounts, selected, UsagePeriodPreference.Auto, [new(0, 0, 1920, 1080)], DateTimeOffset.Now);
                if (widget.IsMini != settings.WidgetMini) throw new InvalidOperationException("The wrong widget layout is showing.");
                Lay(root, settings.WidgetMini ? WidgetMiniLayout.Width(accounts.Length) : widget.LastLayout!.Width);
                Dpi(widget, root, scale);
                use(widget, root);
            }
            finally { widget.Close(); }
        }

        private static Dictionary<string, object> Segments(FloatingWidget widget, FrameworkElement root) =>
            widget.MiniView.Segments.ToDictionary(segment => segment.ProfileId, segment =>
            {
                var mark = Inside.Mark(segment);
                var diameter = WidgetMiniLayout.CollapsedRing + (18 - WidgetMiniLayout.CollapsedRing) * mark.Open;
                return (object)new { box = Box(segment, root), ring = Circle(mark, root, diameter, diameter * 7 / 32), value = segment.ValueText.Text };
            });

        private static void Theme(AppTheme theme) => Inside.ApplyTheme(theme);

        private static void Dpi(Window? window, FrameworkElement root, double scale)
        {
            // Text here is laid out on the device grid. Laying it out at the density it is saved
            // at keeps its spacing right, instead of enlarging positions rounded for 100%.
            var dpi = new DpiScale(scale, scale);
            if (window is not null) VisualTreeHelper.SetRootDpi(window, dpi);
            VisualTreeHelper.SetRootDpi(root, dpi);
            // The app snaps glyphs to whole pixels for ordinary screens. Enlarged six to twelve times
            // there is no pixel grid left to snap to, so let them sit where the font wants them.
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
        }

        private static void Lay(FrameworkElement root, double? width)
        {
            root.InvalidateMeasure();
            root.Measure(new Size(width ?? double.PositiveInfinity, double.PositiveInfinity));
            root.Arrange(new Rect(new Point(), new Size(width ?? root.DesiredSize.Width, root.DesiredSize.Height)));
            root.UpdateLayout();
        }

        private void Save(string name, FrameworkElement root, double scale, object regions)
        {
            _gate.Read(name, root);
            var (width, height) = (root.RenderSize.Width, root.RenderSize.Height);
            Picture.Write(Path.Combine(output, name + ".png"), root, width, height, scale);
            Clock.Check();
            _surfaces.Add(name, new { width = R(width), height = R(height), scale, regions });
        }

        // ---- Values for the film --------------------------------------------------------------

        private static object Accounts() => Sample.At(Sample.Opening).ToDictionary(account => account.Profile.Id, account =>
        {
            var ring = CodexRingPresentation.For(account, UsagePeriodPreference.Auto, DateTimeOffset.Now);
            return new
            {
                name = account.DisplayName, service = account.Profile.Provider.Name(), left = ring.RemainingPercent,
                shown = ring.ShownValueText, band = ring.ShownBand.ToString()
            };
        });

        /// The date the taskbar clock shows, as Windows writes it.
        private static string Today()
        {
            Sample.At(Sample.Opening);
            return DateTimeOffset.Now.ToString("M/d/yyyy", CultureInfo.InvariantCulture);
        }

        private static string Band(double used) => UsageRingBands.From(used).ToString();

        private static object Colors() => new[] { "BgBrush", "CardBrush", "PanelBrush", "LineBrush", "TextBrush", "MutedBrush", "SwitcherBrush", "SwitcherSelectedBrush", "SwitcherTrackBrush" }
            .Concat(Enum.GetValues<UsageRingBand>().Select(UsageRingBands.ArcBrushKey)).Distinct()
            .ToDictionary(key => key, key => ((SolidColorBrush)Application.Current.FindResource(key)).Color.ToString().Replace("#FF", "#", StringComparison.Ordinal));

        private static string AppVersion() => typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?";

        private static double R(double value) => Math.Round(value, 4);

        private static double[] Box(FrameworkElement element, Visual root)
        {
            if (!element.IsArrangeValid || element.Visibility == Visibility.Collapsed) return [0, 0, 0, 0];
            var box = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
            return [R(box.X), R(box.Y), R(box.Width), R(box.Height)];
        }

        private static object Circle(FrameworkElement host, Visual root, double diameter, double stroke)
        {
            var box = Box(host, root);
            return new { x = R(box[0] + box[2] / 2), y = R(box[1] + box[3] / 2), r = R((diameter - stroke) / 2), stroke = R(stroke) };
        }
    }
}
