using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>
/// The display basis on every production surface at once. The same open windows are bound again
/// after each change, as Save does, and 30% used can never pass for 70% left: the number, its
/// caption and the arc or bar all have to turn together.
/// </summary>
internal static class UsageBasisUiChecks
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previous = UiText.Language;
        var count = 0;
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                applyTheme.Invoke(null, [theme]);
                CodexAccountView[] accounts =
                [
                    WidgetMiniChecks.Claude("a", UiText.T("Work", "업무"), 30, 30),
                    WidgetMiniChecks.Codex("b", UiText.T("Main", "메인"), 98),
                    WidgetMiniChecks.Codex("c", UiText.T("Rounded", "반올림"), 100),
                    WidgetMiniChecks.Claude("d", UiText.T("Spent", "소진"), 100, 40),
                    WidgetMiniChecks.Failed(WidgetMiniChecks.Claude("e", UiText.T("Failed", "실패"), 60, 20))
                ];
                var full = WidgetMiniChecks.Shown(new AppSettings { WidgetLeft = TestDesktop.X + 60, WidgetTop = TestDesktop.Y + 300 }, accounts, "a");
                var mini = WidgetMiniChecks.Shown(new AppSettings { WidgetMini = true, WidgetLeft = TestDesktop.X + 60, WidgetTop = TestDesktop.Y + 200 }, accounts, "a");
                var flyout = new FlyoutWindow { ShowActivated = false };
                var manage = new AccountsWindow();
                try
                {
                    foreach (var basis in new[] { UsageDisplayBasis.Left, UsageDisplayBasis.Used, UsageDisplayBasis.Left })
                    {
                        UsageDisplay.SetBasis(basis);
                        var used = basis == UsageDisplayBasis.Used;
                        var (value, caption) = used ? ("30%", UiText.T("Used", "사용")) : ("70%", UiText.T("Left", "남음"));
                        var label = $"{language}/{theme}/{basis}";

                        full.BindAccounts(accounts, "a", UsagePeriodPreference.FiveHour, now: WidgetMiniChecks.Now);
                        WidgetMiniChecks.Wait(0.8);
                        var module = WidgetFixture.Module(full);
                        Check(module.RingValueText.Text == value && module.RingUsedLabel.Text == caption
                            && ((ArcSegment)Field(module, "_ringSegment")).IsLargeArc != used, $"{label}: the widget ring says {module.RingValueText.Text} {module.RingUsedLabel.Text}.");
                        Check(module.Periods.All(line => line.ShownText.Text == value), $"{label}: a widget line counts the other way.");
                        foreach (var text in AccountUiChecks.Descendants<TextBlock>((FrameworkElement)full.Content).Where(text => text.IsVisible && text.TextTrimming == TextTrimming.None && text.TextWrapping == TextWrapping.NoWrap))
                            Check(text.ActualWidth + 0.5 >= text.DesiredSize.Width - text.Margin.Left - text.Margin.Right, $"{label}: the widget cuts '{text.Text}'.");
                        // The longest number, about 100%, still has to fit inside the ring's hole.
                        var approximate = WidgetFixture.Module(full, 2).RingValueText;
                        Check(approximate.ActualWidth <= 44, $"{label}: '{approximate.Text}' is {approximate.ActualWidth:0.#} wide inside the ring.");

                        mini.BindAccounts(accounts, "a", UsagePeriodPreference.FiveHour, now: WidgetMiniChecks.Now);
                        WidgetMiniChecks.Pump();
                        var segments = mini.MiniView.Segments;
                        Check(segments[0].ValueText.Text == value && segments[0].Model!.FillPercent == (used ? 30 : 70), $"{label}: the mini widget says {segments[0].ValueText.Text}.");
                        Check(segments[1].Model!.FillPercent == (used ? 98 : 2) && segments[1].Model!.TintsTrack != used, $"{label}: a collapsed account fills {segments[1].Model!.FillPercent}.");

                        flyout.BindAccounts(accounts, "a", false);
                        AccountUiChecks.Render(flyout, 440, null, directory is null ? null : Path.Combine(directory, $"usage-basis-popup-{Suffix(language, theme, basis)}.png"));
                        var ring = (TextBlock)flyout.FindName("CodexRingValueText");
                        Check(ring.Text == value && ((TextBlock)flyout.FindName("CodexRingSubLabel")).Text == caption
                            && ((ArcSegment)flyout.FindName("CodexRingArcSegment")).IsLargeArc != used, $"{label}: the popup ring says {ring.Text}.");
                        var bar = AccountUiChecks.Descendants<Grid>((FrameworkElement)flyout.Content).Single(grid => Equals(grid.Tag, "LimitBar"));
                        Check(bar.ColumnDefinitions[0].Width.Value == (used ? 30 : 70), $"{label}: the popup bar fills {bar.ColumnDefinitions[0].Width.Value}.");

                        // The hover cards of a collapsed account and of the popup's switcher, and the account window.
                        var tip = segments[4].Preview.Tip;
                        tip.IsOpen = true;
                        WidgetMiniChecks.Pump();
                        CheckWords((FrameworkElement)tip.Content, used ? "60%" : "40%", "mini preview");
                        tip.IsOpen = false;
                        var button = ((ItemsControl)flyout.FindName("AccountOverview")).Items.Cast<Button>().First();
                        var hover = button.ToolTip as FrameworkElement ?? throw new InvalidOperationException("The switcher has no hover card.");
                        hover.Measure(new Size(600, 600));
                        hover.Arrange(new Rect(hover.DesiredSize));
                        CheckWords(hover, value, "switcher hover card");
                        manage.Bind(accounts, "a");
                        AccountUiChecks.Render(manage, manage.Width, null, directory is null ? null : Path.Combine(directory, $"usage-basis-accounts-{Suffix(language, theme, basis)}.png"));
                        CheckWords((FrameworkElement)((ItemsControl)manage.FindName("AccountRows")).Items[0]!, value, "account window", named: false);

                        void CheckWords(FrameworkElement root, string number, string where, bool named = true)
                        {
                            var words = AccountUiChecks.Descendants<TextBlock>(root)
                                .Select(text => new System.Windows.Documents.TextRange(text.ContentStart, text.ContentEnd).Text).ToArray();
                            var other = used ? UiText.T("Left", "남음") : UiText.T("Used", "사용");
                            Check(words.Any(text => text.Contains(number, StringComparison.Ordinal))
                                && (!named || words.Any(text => text.Contains(caption, StringComparison.OrdinalIgnoreCase)))
                                && !words.Any(text => text.Contains(other + " ", StringComparison.OrdinalIgnoreCase)),
                                $"{label}: the {where} says {string.Join(" | ", words)}.");
                        }

                        var overview = UsageAccountOverview.Create(accounts, "a", UsagePeriodPreference.FiveHour);
                        var card = TrayPreviewCard.Create(overview, TrayIconStyle.Number);
                        var host = new Border { Child = card, Padding = new Thickness(12) };
                        host.SetResourceReference(Border.BackgroundProperty, "CardBrush");
                        host.Measure(new Size(400, 800));
                        host.Arrange(new Rect(host.DesiredSize));
                        host.UpdateLayout();
                        var texts = AccountUiChecks.Descendants<TextBlock>(host).Select(text => text.Text).ToArray();
                        Check(texts.Contains($"{caption} {value}") && texts.Contains($"{caption} {(used ? "98%" : "2%")}")
                            && !texts.Any(text => text.StartsWith(used ? UiText.T("Left ", "남음 ") : UiText.T("Used ", "사용 "), StringComparison.Ordinal)),
                            $"{label}: the tray card says {string.Join(" | ", texts)}.");
                        Check(AccountUiChecks.Descendants<Grid>(host).Where(grid => Equals(grid.Tag, "AccountQuotaBar")).All(grid => grid.ColumnDefinitions[0].Width.Value == (used ? 30 : 70)),
                            $"{label}: a tray card bar fills the other way.");
                        Check(overview.Tooltip.Contains(caption.ToLowerInvariant() + " " + value, StringComparison.OrdinalIgnoreCase), $"{label}: the native tooltip says {overview.Tooltip}.");

                        foreach (var style in new[] { TrayIconStyle.Number, TrayIconStyle.ProgressRing })
                        {
                            var view = TrayIconRenderer.Describe(overview.Snapshot, style, 32, preference: UsagePeriodPreference.FiveHour);
                            Check(view.Text == value.TrimEnd('%') && Math.Abs(view.SweepDegrees - (used ? 108 : 252)) < 0.01, $"{label}: the tray icon shows {view.Text}/{view.SweepDegrees}.");
                        }

                        if (directory is not null)
                        {
                            var suffix = Suffix(language, theme, basis);
                            WidgetFixture.RenderWidget(full, Path.Combine(directory, $"usage-basis-widget-{suffix}.png"));
                            AccountUiChecks.RenderCurrent((FrameworkElement)mini.Content, Path.Combine(directory, $"usage-basis-mini-{suffix}.png"), 3);
                            AccountUiChecks.RenderCurrent(host, Path.Combine(directory, $"usage-basis-card-{suffix}.png"), 2);
                        }
                        count++;
                    }
                    CollapsedRingFollowsTheShare();
                    PaceMarkTurnsWithTheRing(directory is null ? null : Path.Combine(directory, $"usage-basis-pace-{language}-{theme}"));
                }
                finally { manage.Close(); flyout.Close(); mini.Close(); full.Close(); }
            }
        }
        finally
        {
            UsageDisplay.SetBasis(UsageDisplayBasis.Left);
            UiText.SetLanguage(previous);
            applyTheme.Invoke(null, [AppTheme.Dark]);
        }
        Console.WriteLine($"PASS: {count} display basis states on the widget, mini widget, popup, their hover cards, pace mark, account window, tray card, tooltip and icon, EN/KO Dark/Light, changed in open windows.");
    }

    // Three of five hours gone and 30% used: the even-pace mark stands at 40% of a ring that shows
    // what is left and at 60% of one that shows what is used, always past the arc's favorable end.
    private static void PaceMarkTurnsWithTheRing(string? path)
    {
        var now = DateTimeOffset.Now;
        var account = WidgetFixture.Synthetic("pace", "Pace", new CodexQuotaSnapshot(CodexQuotaStatus.Available, "max", now, now, null, null, null,
            [new("five", 30, 300, now.AddHours(2), CodexWindowKind.FiveHour)], ClaudeUsagePresentation.LiveDetail)
            { Provider = UsageProviderId.Claude, LastSuccessfulObservationWasServer = true }) with { IsConnected = true };
        var flyout = new FlyoutWindow { ShowActivated = false };
        try
        {
            foreach (var basis in new[] { UsageDisplayBasis.Left, UsageDisplayBasis.Used, UsageDisplayBasis.Left })
            {
                UsageDisplay.SetBasis(basis);
                var used = basis == UsageDisplayBasis.Used;
                flyout.BindAccounts([account], "pace", false);
                AccountUiChecks.Render(flyout, 440, null, path is null ? null : $"{path}-{basis}.png");
                var tick = (System.Windows.Shapes.Line)flyout.FindName("CodexRingPaceTick");
                Check(tick.Visibility == Visibility.Visible, $"{basis}: the even-pace mark is missing.");
                var center = ((FrameworkElement)flyout.FindName("CodexRingTrack")).Width / 2;
                var share = (Math.Atan2(tick.X2 - center, center - tick.Y2) / (2 * Math.PI) + 1) % 1 * 100;
                Check(Math.Abs(share - (used ? 60 : 40)) < 0.5, $"{basis}: the even-pace mark stands at {share:0.#}% of the ring.");
                var text = ((TextBlock)flyout.FindName("PaceText")).Text;
                Check(text.Contains("50%", StringComparison.Ordinal) && text.Contains(used ? UiText.T("used", "사용") : UiText.T("left", "남"), StringComparison.Ordinal),
                    $"{basis}: the pace says {text}.");
            }
        }
        finally { flyout.Close(); UsageDisplay.SetBasis(UsageDisplayBasis.Left); }
    }

    // Drawn pixels, not the model: a collapsed account shows more color the more is left, a used-up
    // one has only its pale track, and a failed check has no usage color at all.
    private static void CollapsedRingFollowsTheShare()
    {
        var accent = ((SolidColorBrush)Application.Current.FindResource("AccentBrush")).Color;
        var near = ((SolidColorBrush)Application.Current.FindResource("RingNearLimitBrush")).Color;
        var (high, low) = (Pixels(WidgetMiniChecks.Codex("x", "x", 10), accent), Pixels(WidgetMiniChecks.Codex("x", "x", 60), accent));
        Check(low > 0 && high > low * 1.7, $"A collapsed ring does not fill with what is left ({high}/{low}).");
        var (solid, open) = (Pixels(WidgetMiniChecks.Codex("x", "x", 98), near), Pixels(WidgetMiniChecks.Codex("x", "x", 98), near, 1));
        Check(solid > 0 && solid < high / 4 && open > 0 && open < high / 2, $"An almost empty account looks full ({solid} collapsed, {open} open, {high} at 90% left).");
        Check(Pixels(WidgetMiniChecks.Failed(WidgetMiniChecks.Codex("x", "x", 10)), accent) == 0, "A failed check still looks current in the pill.");

        static int Pixels(CodexAccountView account, Color color, double open = 0)
        {
            var mark = new WidgetMiniMark { Open = open };
            mark.Bind(WidgetMiniModel.From(WidgetAccountModel.From(account, false, UsagePeriodPreference.FiveHour, WidgetMiniChecks.Now)));
            mark.Measure(new Size(100, 100));
            mark.Arrange(new Rect(mark.DesiredSize));
            const int scale = 4;
            var image = new RenderTargetBitmap((int)(mark.Width * scale), (int)(mark.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            image.Render(mark);
            var data = new byte[image.PixelWidth * image.PixelHeight * 4];
            image.CopyPixels(data, image.PixelWidth * 4, 0);
            return Enumerable.Range(0, data.Length / 4).Count(i => data[i * 4 + 3] > 240
                && Math.Abs(data[i * 4] - color.B) + Math.Abs(data[i * 4 + 1] - color.G) + Math.Abs(data[i * 4 + 2] - color.R) < 24);
        }
    }

    private static string Suffix(UiLanguage language, AppTheme theme, UsageDisplayBasis basis) =>
        $"{basis.ToString().ToLowerInvariant()}-{(language == UiLanguage.Korean ? "ko" : "en")}-{theme.ToString().ToLowerInvariant()}";

    private static object Field(object owner, string name) => owner.GetType().GetField(name, PrivateInstance)!.GetValue(owner)!;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
