using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>
/// The popup's even-pace ring mark and the sentence under the ring, on synthetic accounts:
/// both for a healthy server sample with a known reset, hidden for a Desktop history receipt
/// and a stale sample, in EN/KO and every theme, without clipping at 80/100/150% zoom.
/// </summary>
internal static class UsagePaceUiChecks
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
            foreach (var (name, used, tone) in new[]
                     {
                         ("runs-out", 90d, UsagePaceTone.RunsOut),
                         ("tight", 55d, UsagePaceTone.Tight),
                         ("ahead", 30d, UsagePaceTone.Ahead)
                     })
            foreach (var provider in new[] { UsageProviderId.Codex, UsageProviderId.Claude })
            {
                var flyout = new FlyoutWindow();
                try
                {
                    Bind(flyout, Live(provider, used));
                    Check(flyout.Pace?.Tone == tone, $"{provider} {name}: expected {tone}, got {flyout.Pace?.Tone}.");
                    Check(Element(flyout, "PaceNotice").Visibility == Visibility.Visible
                        && Element(flyout, "CodexRingPaceTick").Visibility == Visibility.Visible,
                        $"{provider} {name}: pace sentence or ring mark hidden.");
                    var estimate = ((TextBlock)flyout.FindName("PaceText")).Text;
                    var gap = (TextBlock)flyout.FindName("PaceGapText");
                    Check(tone == UsagePaceTone.RunsOut
                        ? gap.Visibility == Visibility.Visible && gap.Text.Length > 0
                          && estimate + " · " + gap.Text == flyout.Pace!.Text
                        : gap.Visibility == Visibility.Collapsed && estimate == flyout.Pace!.Text,
                        $"{provider} {name}: estimate and gap differ from the projection.");
                    Check(System.Windows.Automation.AutomationProperties.GetHelpText(
                            (Button)flyout.FindName("CyclePeriodButton")) == flyout.Pace!.MarkerText,
                        $"{provider} {name}: ring does not name its mark.");
                    foreach (var zoom in new[] { 80, 100, 150 })
                    {
                        flyout.ApplyWindowSettings(new AppSettings { FlyoutZoomPercent = zoom });
                        var preview = directory is not null && zoom == 100 && theme != AppTheme.System
                            && provider == UsageProviderId.Claude
                            ? System.IO.Path.Combine(directory, $"usage-pace-{name}-{language}-{theme}.png") : null;
                        AccountUiChecks.Render(flyout, 440 * zoom / 100d, null, preview);
                        CheckLayout(flyout, $"{provider} {name} {language} {theme} {zoom}%");
                        count++;
                    }

                    // The same account without a trustworthy rate hides both parts together.
                    Bind(flyout, DesktopHistory(used));
                    CheckHidden(flyout, $"{name} Desktop history");
                    Bind(flyout, Live(provider, used) with { Status = CodexQuotaStatus.Stale });
                    CheckHidden(flyout, $"{provider} {name} stale");
                }
                finally { flyout.Close(); }
            }
            if (theme != AppTheme.System) WidgetMarks(directory, $"{language}-{theme}");
        }
        // Asked of the real session: somebody is running this, so it must not read as locked.
        Check(WindowsSession.ReadFlags() is null or 1 && !WindowsSession.IsLocked() && WindowsSession.IsLocked(0),
            "The session's lock state was misread.");
        Console.WriteLine($"[ui-smoke] usage pace checks passed: {count} layouts");
    }

    // Both widgets mark the countdown of a limit that ends well before it, and no other.
    private static void WidgetMarks(string? directory, string suffix)
    {
        CodexAccountView Account(string id, string name, double used, CodexQuotaStatus status = CodexQuotaStatus.Available) =>
            WidgetFixture.Synthetic(id, name, Live(UsageProviderId.Codex, used) with { Status = status });
        CodexAccountView[] accounts = [Account("early", "Early", 75), Account("steady", "Steady", 30),
            Account("stale", "Stale", 75, CodexQuotaStatus.Stale)];
        foreach (var mini in new[] { false, true })
        {
            var settings = new AppSettings { WidgetMini = mini, WidgetLeft = TestDesktop.X + 300, WidgetTop = TestDesktop.Y + 300 };
            var widget = new FloatingWidget { ShowActivated = false, ShowInTaskbar = false };
            try
            {
                widget.ApplyDisplayOptions(settings);
                widget.BindAccounts(accounts, "early", UsagePeriodPreference.FiveHour, WidgetFixture.Desktop);
                widget.Apply(settings);
                TestDesktop.IgnorePointer(widget);
                widget.Show();
                widget.UpdateLayout();
                if (mini)
                {
                    var segments = widget.MiniView.Segments;
                    Check(segments[0].SlotText.Text.StartsWith(WidgetPeriodLine.PaceMark, StringComparison.Ordinal)
                        && !segments[1].SlotText.Text.Contains('↘') && !segments[2].SlotText.Text.Contains('↘'),
                        $"{suffix}: the mini widget marks the wrong countdown.");
                    Check(segments[0].Model!.AccessibleName.Contains(segments[0].Model!.Limits.Count > 0
                            ? UiText.T("before reset", "소진 예상") : "?", StringComparison.Ordinal), $"{suffix}: the mini mark has no words.");
                    Check(segments[0].Model!.Limits.Count(limit => limit.RunsOutEarly) == 1, $"{suffix}: the preview marks the wrong limits.");
                    Check(segments[0].NameText.ActualWidth > 20, $"{suffix}: the mark leaves no room for the name.");
                }
                else
                {
                    var early = widget.Modules[0].Periods;
                    Check(early[0].ResetText.Text.StartsWith(WidgetPeriodLine.PaceMark, StringComparison.Ordinal)
                        && ((string)early[0].ResetText.ToolTip).Contains(UiText.T("Runs out", "소진 예상"), StringComparison.Ordinal),
                        $"{suffix}: the widget does not mark an early end.");
                    Check(early.Skip(1).Concat(widget.Modules.Skip(1).SelectMany(module => module.Periods))
                        .All(line => !line.ResetText.Text.Contains('↘')), $"{suffix}: the widget marks a limit that is on track or stale.");
                    if (directory is not null) WidgetFixture.RenderWidget(widget, System.IO.Path.Combine(directory, $"usage-pace-widget-{suffix}.png"));
                    // Against the same widget without a mark; accounts in one row stretch together.
                    // Then with the widest countdown, a weekly limit with 23 hours left.
                    var marked = widget.LastLayout!.Height;
                    widget.BindAccounts([Account("early", "Early", 30), .. accounts[1..]], "early", UsagePeriodPreference.FiveHour, WidgetFixture.Desktop);
                    Check(Math.Abs(marked - widget.LastLayout!.Height) < 0.6, $"{suffix}: the mark makes the widget taller.");
                    CodexAccountView Weekly(double used)
                    {
                        var at = DateTimeOffset.Now;
                        return WidgetFixture.Synthetic("early", "Early", Live(UsageProviderId.Codex, 30) with
                        {
                            Windows = [new("seven_day", used, 10080, at.AddHours(23).AddMinutes(59), CodexWindowKind.Weekly)]
                        });
                    }
                    widget.BindAccounts([Weekly(97)], "early", UsagePeriodPreference.Weekly, WidgetFixture.Desktop);
                    Check(widget.Modules[0].Periods[0].ResetText.Text.Contains('↘'), $"{suffix}: the weekly limit is not marked.");
                    marked = widget.LastLayout!.Height;
                    widget.BindAccounts([Weekly(30)], "early", UsagePeriodPreference.Weekly, WidgetFixture.Desktop);
                    Check(Math.Abs(marked - widget.LastLayout!.Height) < 0.6, $"{suffix}: the mark wraps a long countdown.");
                }
                if (mini && directory is not null) WidgetFixture.RenderWidget(widget, System.IO.Path.Combine(directory, $"usage-pace-mini-{suffix}.png"));
            }
            finally { widget.Close(); }
        }
    }

    private static void Bind(FlyoutWindow flyout, CodexQuotaSnapshot snapshot)
    {
        var account = new CodexAccountView(new CodexAccountProfile("pace-fixture",
            @"C:/CycleArc-Samples/pace", UiText.T("Pace sample", "페이스 예시"), true)
            { Provider = snapshot.Provider }, snapshot, "pace@example.invalid") { IsConnected = true };
        var overview = UsageAccountOverview.Create([account], account.Profile.Id, UsagePeriodPreference.FiveHour);
        flyout.BindAccounts(overview.Accounts, overview.SelectedId, false, overview.Preference);
    }

    private static void CheckHidden(FlyoutWindow flyout, string label)
    {
        Check(flyout.Pace is null, $"{label}: a pace was projected.");
        Check(Element(flyout, "PaceNotice").Visibility == Visibility.Collapsed
            && Element(flyout, "PaceGapText").Visibility == Visibility.Collapsed
            && Element(flyout, "CodexRingPaceTick").Visibility == Visibility.Collapsed,
            $"{label}: pace sentence or ring mark stayed visible.");
    }

    private static void CheckLayout(FlyoutWindow flyout, string label)
    {
        var notice = Element(flyout, "PaceNotice");
        var text = (TextBlock)flyout.FindName("PaceText");
        var card = Element(flyout, "CodexCard");
        var noticeBox = notice.TransformToAncestor(card).TransformBounds(new Rect(notice.RenderSize));
        Check(noticeBox.Left >= 0 && noticeBox.Right <= card.ActualWidth + 0.5,
            $"{label}: pace sentence overflows the card.");
        Check(text.ActualWidth <= notice.ActualWidth && text.ActualHeight > 0,
            $"{label}: pace sentence is clipped.");
        var gap = (TextBlock)flyout.FindName("PaceGapText");
        if (gap.Visibility == Visibility.Visible)
            Check(gap.ActualHeight > 0 && gap.ActualHeight <= gap.FontSize * 2
                && gap.TranslatePoint(new Point(), notice).Y >= text.ActualHeight - 0.5,
                $"{label}: the time before reset is not on its own single line.");
        var tick = (Line)flyout.FindName("CodexRingPaceTick");
        var host = Element(flyout, "CodexRingHost");
        foreach (var point in new[] { new Point(tick.X1, tick.Y1), new Point(tick.X2, tick.Y2) })
            Check(point.X >= -4 && point.Y >= -4 && point.X <= host.ActualWidth + 4 && point.Y <= host.ActualHeight + 4,
                $"{label}: ring mark lies outside the ring.");
    }

    // Three hours into a five-hour window with the reset two hours away.
    private static CodexQuotaSnapshot Live(UsageProviderId provider, double used)
    {
        var checkedAt = DateTimeOffset.Now;
        return new(CodexQuotaStatus.Available, null, checkedAt, checkedAt, null, null, null,
            [new("five_hour", used, 300, checkedAt.AddHours(2), CodexWindowKind.FiveHour),
             new("seven_day", 20, 10080, checkedAt.AddDays(5), CodexWindowKind.Weekly)],
            provider == UsageProviderId.Claude ? ClaudeUsagePresentation.LiveDetail : null)
        { Provider = provider };
    }

    private static CodexQuotaSnapshot DesktopHistory(double used)
    {
        var receivedAt = DateTimeOffset.Now.AddMinutes(-12);
        return new(CodexQuotaStatus.Available, null, receivedAt, receivedAt, null, null, null,
            [new("five_hour", used, 300, null, CodexWindowKind.FiveHour),
             new("seven_day", 20, 10080, null, CodexWindowKind.Weekly)], "claude-desktop-history")
        { Provider = UsageProviderId.Claude, LastSuccessfulObservationWasServer = false };
    }

    private static FrameworkElement Element(Window window, string name) => (FrameworkElement)window.FindName(name);

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
