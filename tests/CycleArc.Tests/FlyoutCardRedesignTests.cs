using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Services;

namespace CycleArc.Tests;

public class FlyoutCardRedesignTests
{
    [Fact]
    public void LegendStrings_ExistInKoreanAndEnglish()
    {
        UiText.SetLanguage(UiLanguage.English);
        try
        {
            Assert.Equal("Used", UiText.CodexLegendUsed);
            Assert.Equal("Left", UiText.CodexLegendRemaining);
            UiText.SetLanguage(UiLanguage.Korean);
            Assert.Equal("사용", UiText.CodexLegendUsed);
            Assert.Equal("남음", UiText.CodexLegendRemaining);
        }
        finally
        {
            UiText.SetLanguage(UiLanguage.English);
        }
    }

    [Fact]
    public void FlyoutXaml_ContainsOnlyCodexCard()
    {
        var xaml = File.ReadAllText(Find("src/CycleArc/UI/FlyoutWindow.xaml"));
        Assert.Contains("x:Name=\"CodexCard\"", xaml, StringComparison.Ordinal);
        foreach (var retired in new[] { "GptProCard", "ReasoningCard", "StatusCard", "ExactRemainingPanel", "ReasonTodayBar" })
            Assert.DoesNotContain(retired, xaml, StringComparison.Ordinal);
        foreach (var primitive in new[] { "CodexRingTrack", "CodexRingArcPath", "ArcSegment", "CodexRingFullCircle", "CodexRingValueText" })
            Assert.Contains(primitive, xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("CodexBadge", xaml, StringComparison.Ordinal);
        Assert.Contains("Click=\"OnSettingsClick\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("livecharts", xaml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FlyoutCodeBehind_UsesDetailRingPresentation()
    {
        var uiDirectory = Path.GetDirectoryName(Find("src/CycleArc/UI/FlyoutWindow.xaml.cs"))!;
        var code = string.Join(Environment.NewLine,
            Directory.GetFiles(uiDirectory, "FlyoutWindow*.cs").Select(File.ReadAllText));
        Assert.Contains("CodexRingPresentation.FromDetail(snapshot, UsagePeriod, representative)", code, StringComparison.Ordinal);
        // Cursor's representative limit comes from the rule the widget and tray share.
        Assert.Contains("CursorRingPolicy.Resolve(snapshot, _cursorActivity, now)", code, StringComparison.Ordinal);
        // The popup ring fills with what is left of the limit, from the ring presentation.
        Assert.Contains("RingGeometry.ComputeFillArc(ring.RemainingPercent", code, StringComparison.Ordinal);
        Assert.DoesNotContain("CodexBadge", code, StringComparison.Ordinal);
        Assert.Contains("SettingsRequested?.Invoke()", code, StringComparison.Ordinal);
        Assert.DoesNotContain("ProStatusPresentation", code, StringComparison.Ordinal);
        Assert.DoesNotContain("ReasoningStats", code, StringComparison.Ordinal);
    }

    private static string Find(string relative)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException(relative);
    }
}
