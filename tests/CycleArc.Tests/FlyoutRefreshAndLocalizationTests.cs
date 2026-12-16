using System.Xml.Linq;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Services;

namespace CycleArc.Tests;

public class FlyoutRefreshAndLocalizationTests
{
    [Fact]
    public void RefreshButton_ExistsWithLocalizedNameAndThemeBrushes()
    {
        var document = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "FlyoutWindow.xaml"));
        XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var button = document.Descendants(ns + "Button")
            .Single(element => (string?)element.Attribute(x + "Name") == "RefreshAllButton");
        Assert.Equal("OnRefreshAllClick", (string?)button.Attribute("Click"));
        Assert.Contains("Refresh all", (string?)button.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml/presentation"))
            ?? (string?)button.Attribute("ToolTip"), StringComparison.OrdinalIgnoreCase);
        var style = document.Descendants(ns + "Style")
            .Single(element => (string?)element.Attribute(x + "Key") == "FlyoutHeaderIconButton");
        var xaml = style.ToString() + button.ToString();
        Assert.Contains("TextBrush", xaml, StringComparison.Ordinal);
        Assert.Contains("GhostBrush", xaml, StringComparison.Ordinal);
        Assert.Contains("AccentBrush", xaml, StringComparison.Ordinal);
        Assert.Contains("DisabledBrush", xaml, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name", document.ToString(), StringComparison.Ordinal);
        Assert.Null(button.Attribute("Visibility"));
        Assert.Contains("ResetCreditsCard", document.ToString(), StringComparison.Ordinal);
        Assert.Contains("CodexRows", document.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("RefreshProgressText", document.ToString(), StringComparison.Ordinal);
        Assert.Equal("True", (string?)button.Attribute("ToolTipService.ShowOnDisabled"));
        var icon = document.Descendants(ns + "Path")
            .Single(element => (string?)element.Attribute(x + "Name") == "RefreshAllIcon");
        Assert.NotNull(icon.Attribute("Data"));
        Assert.DoesNotContain("RotateTransform", icon.ToString(), StringComparison.Ordinal);
        var spinner = document.Descendants(ns + "Viewbox")
            .Single(element => (string?)element.Attribute(x + "Name") == "RefreshSpinner");
        Assert.Equal("Collapsed", (string?)spinner.Attribute("Visibility"));
        Assert.Equal("0.5,0.5", (string?)spinner.Attribute("RenderTransformOrigin"));
        Assert.Contains("RefreshSpinnerRotate", spinner.ToString(), StringComparison.Ordinal);
        Assert.Contains("ArcSegment", spinner.ToString(), StringComparison.Ordinal);
        Assert.Contains("IsLargeArc=\"True\"", spinner.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("IsMouseOver", icon.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Storyboard", button.ToString(), StringComparison.Ordinal);
        var flyoutCode = ReadAll("src/CycleArc/UI", "FlyoutWindow*.cs");
        Assert.Contains("RefreshIndicatorController", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("RepeatBehavior.Forever", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("RefreshSpinnerRotate", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("ApplyAnimationClock", flyoutCode, StringComparison.Ordinal);
        // A finished spinner stops its repeating clock instead of leaving it to tick until a GC.
        Assert.Contains("controller.Stop();", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("HandoffBehavior.SnapshotAndReplace", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("Storyboard.SetTarget", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsureRefreshStoryboard", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("RefreshAllRotate", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("EasingFunction", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("_suppressDeactivateClose", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("OnDeactivated", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("CloseOnDeactivate", flyoutCode, StringComparison.Ordinal);
    }

    [Fact]
    public void FlyoutHeader_UsesOneRefreshSpinnerAndAccessibleStatus()
    {
        var idle = new FlyoutRefreshPresentation(true, false, "");
        Assert.True(idle.ShowNormalStatus);
        Assert.False(idle.ShowRefreshProgress);

        var active = new FlyoutRefreshPresentation(false, true, UiText.RefreshAllProgress);
        Assert.False(active.ShowNormalStatus);
        Assert.True(active.ShowRefreshProgress);

        var flyoutCode = ReadAll("src/CycleArc/UI", "FlyoutWindow*.cs");
        Assert.DoesNotContain("\n        StatusText.Visibility =", flyoutCode, StringComparison.Ordinal);
        Assert.DoesNotContain("RefreshProgressText", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(StatusIndicator", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetHelpText(StatusIndicator", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("SetRefreshing(presentation.Active)", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("RefreshAllIcon.Visibility", flyoutCode, StringComparison.Ordinal);
        Assert.Contains("RefreshSpinner.Visibility", flyoutCode, StringComparison.Ordinal);
        var xaml = File.ReadAllText(Find("src/CycleArc/UI/FlyoutWindow.xaml"));
        Assert.DoesNotContain("Margin=\"0,0,-", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"FlyoutHeaderGrid\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"TitleText\"", xaml, StringComparison.Ordinal);
        Assert.Contains("TextTrimming=\"CharacterEllipsis\"", xaml, StringComparison.Ordinal);
        Assert.Contains("TextWrapping=\"NoWrap\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Width=\"Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Width=\"*\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Grid.Column=\"0\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Grid.Column=\"1\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Grid.Column=\"2\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("RefreshAllRotate", xaml, StringComparison.Ordinal);
        Assert.Contains("RefreshSpinnerRotate", xaml, StringComparison.Ordinal);
        Assert.Contains("IsLargeArc=\"True\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void FlyoutHeader_ProtectsTitleAndKeepsStatusCompactWithDirectCloseLast()
    {
        var document = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "FlyoutWindow.xaml"));
        XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var header = document.Descendants(ns + "Grid")
            .Single(element => (string?)element.Attribute(x + "Name") == "FlyoutHeaderGrid");
        var columns = header.Element(ns + "Grid.ColumnDefinitions")!
            .Elements(ns + "ColumnDefinition")
            .Select(column => (string?)column.Attribute("Width"))
            .ToArray();
        Assert.Equal("Auto", columns[0]);
        Assert.Equal("*", columns[1]);
        // The title keeps its own width; the fixed indicator leaves unused space in the
        // stretch column while each action sizes to itself.
        Assert.All(columns.Skip(2), width => Assert.Equal("Auto", width));
        var title = header.Descendants(ns + "TextBlock")
            .Single(element => (string?)element.Attribute(x + "Name") == "TitleText");
        var titleHost = title.Ancestors().Single(element => element.Parent == header);
        Assert.Equal("0", (string?)titleHost.Attribute("Grid.Column"));
        Assert.Equal("{x:Static text:UiText.ProductName}", (string?)title.Attribute("Text") ?? title.Value.Trim());
        var statusHost = header.Descendants(ns + "Label").Single(element => (string?)element.Attribute(x + "Name") == "StatusIndicator");
        Assert.Equal("1", (string?)statusHost.Attribute("Grid.Column"));
        Assert.Equal("20", (string?)statusHost.Attribute("Width"));
        Assert.Equal("28", (string?)statusHost.Attribute("Height"));
        Assert.Empty(statusHost.Descendants(ns + "TextBlock"));
        Assert.DoesNotContain(header.Descendants(), element => (string?)element.Attribute(x + "Name") is "StatusText" or "RefreshProgressText");
        Assert.NotNull(statusHost.Descendants(ns + "Ellipse").Single(element => (string?)element.Attribute(x + "Name") == "StatusDot"));
        Assert.NotNull(statusHost.Descendants(ns + "Path").Single(element => (string?)element.Attribute(x + "Name") == "StatusWarningIcon"));
        Assert.NotNull(statusHost.Descendants(ns + "Path").Single(element => (string?)element.Attribute(x + "Name") == "StatusPendingIcon"));
        var button = header.Descendants(ns + "Button")
            .Single(element => (string?)element.Attribute(x + "Name") == "RefreshAllButton");
        Assert.Equal("5", (string?)button.Attribute("Grid.Column"));
        // This window's own size controls, left of the rest of the header.
        var zoomOut = header.Descendants(ns + "Button")
            .Single(element => (string?)element.Attribute(x + "Name") == "FlyoutZoomOutButton");
        var zoomIn = header.Descendants(ns + "Button")
            .Single(element => (string?)element.Attribute(x + "Name") == "FlyoutZoomInButton");
        Assert.Equal("2", (string?)zoomOut.Attribute("Grid.Column"));
        var zoomPercent = header.Elements(ns + "TextBlock")
            .Single(element => (string?)element.Attribute(x + "Name") == "FlyoutZoomPercentText");
        Assert.Equal("3", (string?)zoomPercent.Attribute("Grid.Column"));
        Assert.Equal("100%", (string?)zoomPercent.Attribute("Text"));
        Assert.Equal("4", (string?)zoomIn.Attribute("Grid.Column"));
        Assert.Equal("OnZoomOutClick", (string?)zoomOut.Attribute("Click"));
        Assert.Equal("OnZoomInClick", (string?)zoomIn.Attribute("Click"));
        var pin = header.Elements(ns + "ToggleButton")
            .Single(element => (string?)element.Attribute(x + "Name") == "PinButton");
        Assert.Equal("7", (string?)pin.Attribute("Grid.Column"));
        Assert.Equal("False", (string?)pin.Attribute("IsThreeState"));
        Assert.Equal("True", (string?)pin.Attribute("KeyboardNavigation.AcceptsReturn"));
        Assert.Equal("OnPinToggled", (string?)pin.Attribute("Checked"));
        Assert.Equal("OnPinToggled", (string?)pin.Attribute("Unchecked"));
        Assert.Null(pin.Attribute("Click"));
        Assert.Equal("{StaticResource FlyoutPinButton}", (string?)pin.Attribute("Style"));
        Assert.Empty(header.Descendants(ns + "ContextMenu"));
        Assert.Empty(header.Descendants(ns + "MenuItem"));
        var pinIcon = pin.Descendants(ns + "Path").Single(element => (string?)element.Attribute(x + "Name") == "PinIcon");
        Assert.Equal("14", (string?)pinIcon.Attribute("Width"));
        Assert.Equal("14", (string?)pinIcon.Attribute("Height"));
        Assert.NotNull(pinIcon.Descendants(ns + "RotateTransform").Single(element => (string?)element.Attribute(x + "Name") == "PinRotate"));
        var headerStyle = document.Descendants(ns + "Style").Single(element => (string?)element.Attribute(x + "Key") == "FlyoutHeaderIconButton");
        Assert.Equal("ButtonBase", (string?)headerStyle.Attribute("TargetType"));
        Assert.NotNull(headerStyle.Descendants(ns + "Border").Single(element => (string?)element.Attribute(x + "Name") == "HeaderIconChrome"));
        var pinStyle = document.Descendants(ns + "Style").Single(element => (string?)element.Attribute(x + "Key") == "FlyoutPinButton");
        Assert.Equal("ToggleButton", (string?)pinStyle.Attribute("TargetType"));
        Assert.Equal("{StaticResource FlyoutHeaderIconButton}", (string?)pinStyle.Attribute("BasedOn"));
        Assert.Contains(pinStyle.Descendants(ns + "Setter"), element => (string?)element.Attribute("Property") == "Tag"
            && ((string?)element.Attribute("Value"))!.Contains("SystemParameters.HighContrastKey", StringComparison.Ordinal));
        Assert.Contains(pinStyle.Descendants(ns + "Trigger"), element => (string?)element.Attribute("Property") == "IsChecked");
        Assert.Contains(pinStyle.Descendants(ns + "Trigger"), element => (string?)element.Attribute("Property") == "IsPressed");
        Assert.Contains(pinStyle.Descendants(ns + "Trigger"), element => (string?)element.Attribute("Property") == "IsKeyboardFocused");
        Assert.Contains(pinStyle.Descendants(ns + "Trigger"), element => (string?)element.Attribute("Property") == "IsEnabled");
        var settings = header.Descendants(ns + "Button").Single(element => (string?)element.Attribute(x + "Name") == "SettingsButton");
        Assert.Equal("6", (string?)settings.Attribute("Grid.Column"));
        Assert.Equal("OnSettingsClick", (string?)settings.Attribute("Click"));
        var directClose = header.Elements(ns + "Button").Single(element => (string?)element.Attribute(x + "Name") == "CloseButton");
        Assert.Equal((columns.Length - 1).ToString(), (string?)directClose.Attribute("Grid.Column"));
        Assert.Same(directClose, header.Elements(ns + "Button").Last());
        Assert.Equal("OnCloseClick", (string?)directClose.Attribute("Click"));
        Assert.Equal("{StaticResource FlyoutHeaderIconButton}", (string?)directClose.Attribute("Style"));
        Assert.Null(directClose.Attribute("Visibility"));
        var code = ReadAll("src/CycleArc/UI", "FlyoutWindow*.cs");
        Assert.Contains("CloseButton.ToolTip = UiText.Close", code, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(CloseButton, UiText.Close)", code, StringComparison.Ordinal);
        Assert.NotNull(directClose.Descendants(ns + "Path").Single(element => (string?)element.Attribute(x + "Name") == "CloseIcon"));
        Assert.NotEqual((string?)title.Attribute("Grid.Column"), (string?)statusHost.Attribute("Grid.Column"));
        Assert.NotEqual((string?)button.Attribute("Grid.Column"), (string?)statusHost.Attribute("Grid.Column"));
    }

    [Fact]
    public void LocalizationKeys_ExistForCodexAndTaskbar()
    {
        UiText.SetLanguage(UiLanguage.English);
        try
        {
            Assert.Equal("Always show taskbar status", UiText.TaskbarStatusEnabled);
            Assert.Equal("Refresh all", UiText.RefreshAll);
            Assert.Equal("Refreshing...", UiText.RefreshAllProgress);
            Assert.Equal("Pin", UiText.Pin);
            Assert.Equal("Unpin", UiText.Unpin);
            Assert.Equal("Close", UiText.Close);
            Assert.Equal("Syncing", UiText.Syncing);
            Assert.Equal("Codex usage", UiText.CodexUsage);
            Assert.Equal("5-hour used", UiText.FiveHourUsed);
            Assert.Equal("5-hour remaining", UiText.FiveHourRemaining);
            Assert.Equal("Weekly used", UiText.WeeklyUsed);
            Assert.Equal("Weekly remaining", UiText.WeeklyRemaining);
            Assert.Equal("Last checked", UiText.LastChecked);
            Assert.Equal("Reset credits", UiText.ResetCredits);
            Assert.Equal("Codex not found", UiText.CodexNotFound);
            Assert.Equal("Sign in to Codex", UiText.CodexSignIn);
            Assert.Equal("Last data shown · stale", UiText.CodexDataStale);
            Assert.Equal("Recent refresh error", UiText.CodexRecentRefreshError);
            Assert.Equal("Protocol changed", UiText.CodexProtocolChanged);
            Assert.Equal("Request timed out", UiText.CodexTimedOut);
            Assert.Equal("Refreshing...", UiText.CodexRefreshing);
            Assert.Equal("Codex executable path (optional)", UiText.CodexExePath);
            UiText.SetLanguage(UiLanguage.Korean);
            Assert.Equal("작업표시줄 상시 표시", UiText.TaskbarStatusEnabled);
            Assert.Equal("모두 새로고침", UiText.RefreshAll);
            Assert.Equal("동기화 중...", UiText.RefreshAllProgress);
            Assert.Equal("고정", UiText.Pin);
            Assert.Equal("고정 해제", UiText.Unpin);
            Assert.Equal("닫기", UiText.Close);
            Assert.Equal("동기화 중", UiText.Syncing);
            Assert.Equal("5시간 사용량", UiText.FiveHourUsed);
            Assert.Equal("주간 남음", UiText.WeeklyRemaining);
            Assert.Equal("리셋권", UiText.ResetCredits);
            Assert.Equal("Codex를 찾을 수 없음", UiText.CodexNotFound);
            Assert.Equal("Codex에 로그인하세요", UiText.CodexSignIn);
            Assert.Equal("마지막 데이터 표시 · 오래됨", UiText.CodexDataStale);
            Assert.Equal("최근 새로고침 오류", UiText.CodexRecentRefreshError);
            Assert.Equal("프로토콜이 변경됨", UiText.CodexProtocolChanged);
            Assert.Equal("요청 시간이 초과됨", UiText.CodexTimedOut);
            Assert.Equal("새로고침 중...", UiText.CodexRefreshing);
        }
        finally
        {
            UiText.SetLanguage(UiLanguage.English);
        }
    }

    [Fact]
    public void DurationLabels_DoNotInventFiveHourOrWeekly()
    {
        UiText.SetLanguage(UiLanguage.English);
        Assert.Equal("24-hour", CodexDisplayFormatting.DurationLabel(1440));
        Assert.Equal("3-day", CodexDisplayFormatting.DurationLabel(4320));
        Assert.Equal("17 min", CodexDisplayFormatting.DurationLabel(17));
        Assert.NotEqual("5-hour", CodexDisplayFormatting.DurationLabel(240));
        Assert.NotEqual("Weekly", CodexDisplayFormatting.DurationLabel(240));
    }

    private static string ReadAll(string relativeDir, string pattern)
    {
        var dir = Path.GetDirectoryName(Find(Path.Combine(relativeDir, "FlyoutWindow.xaml").Replace('\\', '/')))!;
        return string.Join(Environment.NewLine, Directory.GetFiles(dir, pattern).OrderBy(p => p, StringComparer.Ordinal).Select(File.ReadAllText));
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
