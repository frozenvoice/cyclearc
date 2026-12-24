using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>Real production views, bound to identical synthetic sources without app startup.</summary>
internal static class UsagePercentUiChecks
{
    private static readonly DateTimeOffset Now = new(2035, 6, 7, 8, 9, 0, TimeSpan.Zero);
    private sealed record Sample(double Used, string WidgetUsed, string WidgetLeft, string DetailUsed, string DetailLeft);
    private static readonly Sample[] Cases =
    [
        new(76.91, "77%", "23%", "76.91%", "23.09%"),
        new(76.5, "77%", "23%", "76.5%", "23.5%"),
        new(76.499, "76%", "24%", "76.5%", "23.5%"),
        new(12.5, "13%", "87%", "12.5%", "87.5%"),
        new(99.6, ">99%", "<1%", "99.6%", "0.4%"),
        new(0.5, "<1%", ">99%", "0.5%", "99.5%"),
        new(1, "1%", "99%", "1%", "99%"),
        new(0, "0%", "100%", "0%", "100%"),
        new(100, "100%", "0%", "100%", "0%"),
        new(0.009, "<1%", ">99%", "<0.01%", ">99.99%"),
        new(99.991, ">99%", "<1%", ">99.99%", "<0.01%")
    ];

    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var count = 0;
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in Enum.GetValues<AppTheme>())
            foreach (var provider in new[] { UsageProviderId.Codex, UsageProviderId.Claude, UsageProviderId.Cursor })
            {
                UiText.SetLanguage(language);
                applyTheme.Invoke(null, [theme]);
                foreach (var zoom in new[] { 80, 100, 150 })
                {
                    // Full contract once per language/provider; layout checks use the
                    // fractional and longest boundary strings at every theme/scale.
                    var samples = theme == AppTheme.Dark && zoom == 100
                        ? Cases : new[] { Cases[0], Cases[4], Cases[5], Cases[8], Cases[9], Cases[10] };
                    var widget = new FloatingWidget { ShowActivated = false };
                    var flyout = new FlyoutWindow { ShowActivated = false };
                    flyout.ShowDetails(true);
                    try
                    {
                        widget.SetZoom(zoom, notify: false);
                        flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = zoom });
                        foreach (var sample in samples)
                        {
                            var account = Account(provider, "target", sample);
                            var other = Account(provider, "other", Cases[3]);
                            var originalWindow = account.Snapshot.Windows[0];
                            flyout.BindAccounts([other, account], account.Profile.Id, false);
                            widget.BindAccounts([account], account.Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
                            WidgetFixture.RenderWidget(widget, null);
                            AccountUiChecks.Render(flyout, 440 * zoom / 100d, null, null);
                            var label = $"{provider}/{language}/{theme}/{zoom}/{sample.Used.ToString(CultureInfo.InvariantCulture)}";
                            CheckViews(widget, flyout, account, sample, label);
                            Check(ReferenceEquals(originalWindow, account.Snapshot.Windows[0])
                                && originalWindow.UsedPercent == sample.Used, label + ": source changed.");

                            if (directory is not null && zoom == 100
                                && (sample == Cases[0] || sample == Cases[4] || sample == Cases[8] || sample == Cases[10]))
                            {
                                var suffix = sample == Cases[0] ? "" : sample == Cases[4] ? "-boundary"
                                    : sample == Cases[8] ? "-rounded-zero" : "-tiny";
                                var path = Path.Combine(directory,
                                    $"usage-percent-{provider.ToString().ToLowerInvariant()}-{(language == UiLanguage.Korean ? "ko" : "en")}-{theme.ToString().ToLowerInvariant()}{suffix}.png");
                                SavePair(widget, flyout, path);
                            }
                            count++;
                        }
                    }
                    finally { flyout.Close(); widget.CloseWithoutActivation(); }
                }
            }
            // Also exercise native, simultaneously visible windows. OfflineApp has no
            // production startup; these controls have no refresh/settings subscribers.
            foreach (var provider in new[] { UsageProviderId.Codex, UsageProviderId.Claude, UsageProviderId.Cursor })
                CheckShownPair(provider);
        }
        finally
        {
            UiText.SetLanguage(UiLanguage.English);
            applyTheme.Invoke(null, [AppTheme.Dark]);
        }
        Console.WriteLine($"PASS: {count} all-provider widget/detail/account-summary WPF cases, EN/KO, Dark/Light/System, 80/100/150; three simultaneous native pairs.");
    }

    private static CodexAccountView Account(UsageProviderId provider, string id, Sample sample) =>
        new(new CodexAccountProfile(id, "", provider.Name() + (id == "target" ? " · Sample" : " · Other")) { Provider = provider },
            new CodexQuotaSnapshot(CodexQuotaStatus.Available, "pro", Now, Now, null, null, null,
                [new CodexQuotaWindow(provider == UsageProviderId.Cursor ? "cursor-auto" : "five_hour",
                    sample.Used, 300, Now.AddHours(2), CodexWindowKind.FiveHour)],
                provider == UsageProviderId.Claude ? "claude-live" : null) { Provider = provider },
            "sample@example.invalid") { IsConnected = true };

    private static void CheckViews(FloatingWidget widget, FlyoutWindow flyout, CodexAccountView account, Sample sample, string label)
    {
        var cursor = account.Profile.Provider == UsageProviderId.Cursor;
        var approximateZero = account.Profile.Provider == UsageProviderId.Codex && sample.Used == 100;
        var widgetLeft = approximateZero ? UiText.T("≈0%", "약 0%") : sample.WidgetLeft;
        var detailLeft = approximateZero ? UiText.T("≈0%", "약 0%") : sample.DetailLeft;
        var module = WidgetFixture.Module(widget);
        // Rings show what is left; the used value keeps its own widget-precision model text.
        Check(module.RingValueText.Text == widgetLeft && module.Model!.RingValueText == sample.WidgetUsed,
            label + ": widget ring.");
        Check(module.Periods.Single().ShownText.Text == widgetLeft,
            label + ": widget remaining.");
        Check(module.StatusText.Visibility == Visibility.Collapsed, label + ": healthy footer reappeared.");
        Check(module.Model!.Ring.UsedPercent == sample.Used && module.Model.Ring.IsDangerLevel == (sample.Used >= 100),
            label + ": geometry/danger input changed.");
        var widgetRing = (Grid)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(module.RingValueText));
        CheckFits(module.RingValueText, widgetRing, 6, label + ": widget ring text");
        var arc = widgetRing.Children.OfType<System.Windows.Shapes.Path>().Single();
        var expectedArc = RingGeometry.ComputeFillArc(100 - sample.Used, 32, 32, 29);
        var actualSegment = (ArcSegment)((PathGeometry)arc.Data).Figures[0].Segments[0];
        Check(arc.Visibility == (expectedArc.Visible ? Visibility.Visible : Visibility.Collapsed), label + ": arc visibility.");
        if (expectedArc.Visible)
            Check(Math.Abs(actualSegment.Point.X - expectedArc.End.X) < 0.0001
                && Math.Abs(actualSegment.Point.Y - expectedArc.End.Y) < 0.0001, label + ": fractional arc.");
        var bandBrush = module.FindResource(UsageRingBands.ArcBrushKey(approximateZero ? UsageRingBand.NearLimit : UsageRingBands.From(sample.Used)));
        Check(ReferenceEquals(arc.Stroke, bandBrush), label + ": widget ring band color.");

        var ringText = (TextBlock)flyout.FindName("CodexRingValueText");
        var detailArc = (System.Windows.Shapes.Path)flyout.FindName("CodexRingArcPath");
        Check(ReferenceEquals(detailArc.Stroke, flyout.FindResource(
            UsageRingBands.ArcBrushKey(approximateZero ? UsageRingBand.NearLimit : UsageRingBands.From(sample.Used)))), label + ": detail ring band color.");
        Check(ringText.Text == detailLeft, label + ": detail ring.");
        CheckFits(ringText, (FrameworkElement)flyout.FindName("CodexRingHost"), 10, label + ": detail ring text");
        var expectedLabel = cursor ? CursorUsagePresentation.QuotaDisplayLabel("cursor-auto")
            : UiText.FiveHourUsed + " / " + UiText.T("left", "남음");
        var row = flyout.DetailRows.Select(border => (Grid)border.Child)
            .Single(grid => ((TextBlock)grid.Children[0]).Text == expectedLabel);
        var value = (TextBlock)row.Children.OfType<StackPanel>().Single().Children[0];
        var remaining = UiText.T($"Left {detailLeft}", $"남음 {detailLeft}");
        Check(value.Text == (cursor ? remaining : $"{sample.DetailUsed} / {detailLeft}"), label + ": detail row.");
        Check(value.ActualWidth + 1 >= value.DesiredSize.Width, label + ": detail row clipped.");
        var card = ((ItemsControl)flyout.FindName("AccountOverview")).Items.Cast<Button>()
            .Single(button => (string)button.Tag == account.Profile.Id);
        // The account row keeps popup precision for what is left, never the widget's integer glyph.
        var summary = UiText.WidgetLeft(detailLeft);
        Check(AccountUiChecks.Descendants<TextBlock>(AccountUiChecks.AccountCard(card)).Any(text => text.Text == summary), label + ": account summary.");
        if (approximateZero)
        {
            Check(!module.Model.Ring.IsExhausted && module.RingUsedLabel.Text == UiText.CodexLegendRemaining,
                label + ": rounded zero claimed confirmed exhaustion.");
            var name = System.Windows.Automation.AutomationProperties.GetName(module);
            Check(name.Contains(detailLeft, StringComparison.Ordinal)
                && !HasExhaustedLabel(name),
                label + ": account peer claimed confirmed exhaustion.");
            var tooltip = module.ToolTip as string ?? "";
            Check(tooltip.Contains(detailLeft, StringComparison.Ordinal)
                && !HasExhaustedLabel(tooltip),
                label + ": tooltip claimed confirmed exhaustion.");
        }
    }

    private static bool HasExhaustedLabel(string text) =>
        text.Split([" · ", Environment.NewLine], StringSplitOptions.TrimEntries)
            .Contains(UsageRingBands.Label(UsageRingBand.Exhausted), StringComparer.Ordinal);

    private static void CheckFits(FrameworkElement text, FrameworkElement host, double inset, string label)
    {
        var bounds = text.TransformToAncestor(host).TransformBounds(new Rect(text.RenderSize));
        Check(bounds.Left >= inset - 1 && bounds.Right <= host.ActualWidth - inset + 1
            && bounds.Top >= -1 && bounds.Bottom <= host.ActualHeight + 1, label + " clipped.");
    }

    private static void CheckShownPair(UsageProviderId provider)
    {
        var widget = new FloatingWidget { ShowActivated = false, Left = TestDesktop.X + 40, Top = TestDesktop.Y + 40 };
        var flyout = new FlyoutWindow { ShowActivated = false, Left = TestDesktop.X + 340, Top = TestDesktop.Y + 40 };
        flyout.ShowDetails(true);
        try
        {
            var target = Account(provider, "target", Cases[0]);
            widget.BindAccounts([target], target.Profile.Id, UsagePeriodPreference.Auto, WidgetFixture.Desktop, Now);
            flyout.BindAccounts([Account(provider, "other", Cases[3]), target], target.Profile.Id, false);
            widget.Show();
            flyout.Show();
            flyout.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(widget.IsVisible && flyout.IsVisible, provider + ": native pair not visible.");
            CheckViews(widget, flyout, target, Cases[0], provider + "/native");
        }
        finally { flyout.Close(); widget.CloseWithoutActivation(); }
    }

    private static void SavePair(FloatingWidget widget, FlyoutWindow flyout, string path)
    {
        // Export actual production visuals at 100% on one canvas; no reconstructed UI.
        var left = (FrameworkElement)widget.Content;
        var right = (FrameworkElement)flyout.Content;
        var leftSize = left.RenderSize;
        var rightSize = right.RenderSize;
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(new VisualBrush(left), null, new Rect(new Point(), leftSize));
            drawing.DrawRectangle(new VisualBrush(right), null, new Rect(new Point(leftSize.Width + 18, 0), rightSize));
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling((leftSize.Width + 18 + rightSize.Width) * 2),
            (int)Math.Ceiling(Math.Max(leftSize.Height, rightSize.Height) * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
