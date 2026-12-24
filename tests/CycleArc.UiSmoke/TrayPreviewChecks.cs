using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;
using CycleArc.UI;
using Forms = System.Windows.Forms;

namespace CycleArc.UiSmoke;

/// <summary>
/// The card for the hovered tray icon, with synthetic accounts and an injected icon position. The
/// real pointer is never moved, so Windows hiding its own text tooltip is not covered here.
/// </summary>
internal static class TrayPreviewChecks
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    public static void Run(string? directory = null)
    {
        if (directory is not null) Directory.CreateDirectory(directory);
        var applyTheme = typeof(App).GetMethod("ApplyTheme", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previous = UiText.Language;
        using var tray = new TrayController();
        var preview = (TrayPreview)typeof(TrayController).GetField("_preview", PrivateInstance)!.GetValue(tray)!;
        var icon = (Forms.NotifyIcon)typeof(TrayController).GetField("_icon", PrivateInstance)!.GetValue(tray)!;
        var screen = TestDesktop.Screen;
        var work = screen.WorkingArea;
        var bar = new System.Drawing.Rectangle(work.Left, work.Bottom - 60, work.Width, 60);
        work.Height -= 60;
        var spot = new System.Drawing.Rectangle(bar.Right - 200, bar.Top + 10, 40, 40);
        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.Korean })
            foreach (var theme in new[] { AppTheme.Dark, AppTheme.Light })
            {
                UiText.SetLanguage(language);
                applyTheme.Invoke(null, [theme]);
                var suffix = $"{(language == UiLanguage.Korean ? "ko" : "en")}-{theme.ToString().ToLowerInvariant()}";
                foreach (var (name, accounts, selected, style) in Cases())
                {
                    tray.Update(UsageAccountOverview.Create(accounts, selected), style);
                    preview.Open(spot, bar, work);
                    var card = preview.Card!;
                    card.UpdateLayout();
                    Check(preview.IsOpen && !card.IsActive, $"{suffix} {name}: the card is closed or took the focus.");
                    GetWindowRect(new WindowInteropHelper(card).Handle, out var rect);
                    Check(rect.Left >= work.Left && rect.Right <= work.Right && rect.Top >= work.Top && rect.Bottom < bar.Top && rect.Bottom > bar.Top - 20,
                        $"{suffix} {name}: the card is at {rect.Left},{rect.Top}-{rect.Right},{rect.Bottom}, not just above {bar.Top}.");
                    var texts = Descendants<TextBlock>(card).Where(text => text.IsVisible).ToArray();
                    Check(accounts.Take(9).All(account => texts.Any(text => text.Text == account.DisplayName)), $"{suffix} {name}: an account is missing.");
                    foreach (var text in texts.Where(text => text.TextWrapping == TextWrapping.NoWrap && text.TextTrimming == TextTrimming.None))
                        Check(text.ActualWidth + 0.5 >= text.DesiredSize.Width - text.Margin.Left - text.Margin.Right, $"{suffix} {name} cuts '{text.Text}'.");
                    if (directory is not null)
                        SaveAtDoubleDpi((FrameworkElement)card.Content, Path.Combine(directory, $"tray-preview-{name}-{suffix}.png"));
                }
            }

            // Refreshing replaces the open card's content; closing it lasts until the pointer comes back.
            var three = Cases().First();
            tray.Update(UsageAccountOverview.Create(three.Accounts, "a"), TrayIconStyle.Number);
            Check(preview.IsOpen && Descendants<TextBlock>(preview.Card!).First(text => text.FontWeight == FontWeights.SemiBold).Text == three.Accounts[0].DisplayName,
                "An open card did not follow the selection.");
            preview.Dismiss();
            tray.Update(UsageAccountOverview.Create(three.Accounts, "b"), TrayIconStyle.Number);
            Check(!preview.IsOpen, "A refresh reopened a closed card.");

            // Only the time the pointer is on the icon goes without the native text.
            var native = icon.Text;
            Check(native.Length is > 0 and <= NotifyIconText.MaximumLength && !preview.IsHovering, "The icon lost its native text at rest.");
            preview.PointerMoved();
            Check(icon.Text.Length == 0 && preview.IsHovering, "The native text would show over the card.");
            tray.Update(UsageAccountOverview.Create(three.Accounts, "a"), TrayIconStyle.Number);
            Check(icon.Text.Length == 0, "A refresh brought the native text back under the pointer.");
            preview.Leave();
            Check(icon.Text.Length > 0 && icon.Text != native && !preview.IsHovering && !preview.IsOpen,
                "Leaving did not restore the current native text or left a timer running.");
            // The position comes from fields Windows Forms keeps private. A desktop without a taskbar has none to report.
            Check(typeof(Forms.NotifyIcon).GetField("_window", PrivateInstance) is not null && typeof(Forms.NotifyIcon).GetField("_id", PrivateInstance) is not null
                && (TrayPreview.IconBounds(icon) is not null || FindWindow("Shell_TrayWnd", null) == 0),
                "The icon's position is unavailable, so the card cannot tell when the pointer left.");
        }
        finally
        {
            UiText.SetLanguage(previous);
            applyTheme.Invoke(null, [AppTheme.Dark]);
        }
        Console.WriteLine("PASS: tray preview card in EN/KO Dark/Light, placement, refresh, dismissal and native text restore (synthetic hover).");
    }

    private static (string Name, CodexAccountView[] Accounts, string Selected, TrayIconStyle Style)[] Cases()
    {
        var codex = WidgetMiniChecks.Codex("a", UiText.T("Main", "메인"), 96);
        var claude = WidgetMiniChecks.Claude("b", UiText.T("Claude", "클로드"), 6, 41);
        claude = claude with { Snapshot = claude.Snapshot with { TechnicalDetail = "claude-live", LastSuccessfulObservationWasServer = true } };
        var cursor = WidgetFixture.Synthetic("c", UiText.T("Cursor", "커서"), new(CodexQuotaStatus.Available, "pro", WidgetMiniChecks.Now, WidgetMiniChecks.Now, null, null, null,
        [
            new("cursor-auto", 0.47, null, WidgetMiniChecks.Now.AddDays(12), CodexWindowKind.Other),
            new("cursor-api", 71, null, WidgetMiniChecks.Now.AddDays(12), CodexWindowKind.Other)
        ], null) { Provider = UsageProviderId.Cursor });
        CodexAccountView[] three = [codex, claude, cursor];
        return
        [
            ("claude", three, "b", TrayIconStyle.Number),
            ("codex", three, "a", TrayIconStyle.ProgressRing),
            ("cursor", three, "c", TrayIconStyle.Number),
            ("failed", [codex, WidgetMiniChecks.Failed(claude), cursor], "b", TrayIconStyle.Number),
            ("unknown", [WidgetMiniChecks.Codex("a", UiText.T("A work Codex account with a very long name indeed", "아주 긴 이름을 가진 업무용 Codex 계정입니다 정말로"), null) with { IsConnected = true }], "a", TrayIconStyle.Number),
            ("many", Enumerable.Range(0, 12).Select(i => WidgetMiniChecks.Codex("n" + i, "Account " + i, i * 9)).ToArray(), "n0", TrayIconStyle.Number),
            ("none", [], "", TrayIconStyle.Number)
        ];
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void SaveAtDoubleDpi(FrameworkElement content, string path)
    {
        content.UpdateLayout();
        var size = content.RenderSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * 2),
            (int)Math.Ceiling(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string type, string? title);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
}
