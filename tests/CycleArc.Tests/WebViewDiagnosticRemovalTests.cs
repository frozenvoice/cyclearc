using System.Xml.Linq;
using CycleArc.Services;

namespace CycleArc.Tests;

public class WebViewDiagnosticRemovalTests
{
    [Fact]
    public void SettingsWindow_NoLongerContainsWebViewDiagnosticControls()
    {
        var xaml = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "SettingsWindow.xaml")).ToString();
        Assert.DoesNotContain("TestWebViewButton", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("FullWebViewVerificationButton", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("UseWebViewDefaultButton", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("WebViewResultText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("WebViewComparisonText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("WebViewTechnicalDetailText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("TransportBox", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("WebView2 fallback", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("RegisterButton", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void AppAndSettings_NoLongerWireWebViewDiagnosticCallbacks()
    {
        var appDirectory = Path.GetDirectoryName(Find("src/CycleArc/App.xaml.cs"))!;
        var app = string.Join(Environment.NewLine,
            Directory.GetFiles(appDirectory, "App*.cs").Select(File.ReadAllText));
        var settings = File.ReadAllText(Find("src/CycleArc/UI/SettingsWindow.xaml.cs"));
        Assert.DoesNotContain("WebViewDiagnosticRequested", app, StringComparison.Ordinal);
        Assert.DoesNotContain("FullWebViewVerificationRequested", app, StringComparison.Ordinal);
        Assert.DoesNotContain("UseWebViewDefaultRequested", app, StringComparison.Ordinal);
        Assert.DoesNotContain("RunWebViewDiagnosticAsync", app, StringComparison.Ordinal);
        Assert.DoesNotContain("RunFullWebViewVerificationAsync", app, StringComparison.Ordinal);
        Assert.DoesNotContain("ApplyVerifiedWebViewDefault", app, StringComparison.Ordinal);
        Assert.DoesNotContain("WebViewDiagnosticRequested", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("OnTestWebView", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("OnFullWebViewVerification", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("OnUseWebViewDefault", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("_ => _webViewTransport", app, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowLoginAsync", app, StringComparison.Ordinal);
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
