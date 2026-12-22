using System.Windows;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.UI;

namespace CycleArc.UiSmoke;

/// <summary>
/// Binds the production widget from synthetic accounts. A fixed work area keeps wrapping
/// deterministic whatever monitor the CI runner reports.
/// </summary>
internal static class WidgetFixture
{
    public static readonly IReadOnlyList<ScreenRect> Desktop = [TestDesktop.Area(0, 0, 1920, 1040)];

    public static void BindOne(FloatingWidget widget, CodexAccountView? account,
        UsagePeriodPreference preference = UsagePeriodPreference.Auto) =>
        widget.BindAccounts(account is null ? [] : [account], account?.Profile.Id ?? "", preference, Desktop);

    public static void BindSnapshot(FloatingWidget widget, CodexQuotaSnapshot snapshot,
        UsagePeriodPreference preference = UsagePeriodPreference.Auto) =>
        BindOne(widget, Synthetic("synthetic-widget", "Widget fixture", snapshot), preference);

    public static CodexAccountView Synthetic(string id, string label, CodexQuotaSnapshot snapshot) =>
        new(new CodexAccountProfile(id, "", label) { Provider = snapshot.Provider }, snapshot);

    public static WidgetAccountModuleView Module(FloatingWidget widget, int index = 0) => widget.Modules[index];

    /// The full widget's tools in their order, named for messages. Opens them; nothing closes them
    /// again before the pointer has had time to leave.
    public static System.Windows.Controls.Button[] OpenTools(FloatingWidget widget)
    {
        var tray = widget.Tray;
        tray.ShowBriefly();
        tray.Surface.UpdateLayout();
        System.Windows.Controls.Button[] tools = [tray.ZoomOutButton, tray.ZoomInButton, tray.RefreshButton, tray.SwitchButton, tray.SettingsButton, tray.CloseButton];
        string[] names = ["Zoom out", "Zoom in", "Refresh", "Mini", "Settings", "Close"];
        for (var i = 0; i < tools.Length; i++) System.Windows.Automation.AutomationProperties.SetAutomationId(tools[i], names[i]);
        return tools;
    }

    public static string ToolName(System.Windows.Controls.Button tool) => System.Windows.Automation.AutomationProperties.GetAutomationId(tool);

    /// The tools fit their own surface in order, and that surface covers no part of the widget.
    public static void CheckTools(FloatingWidget widget, string context)
    {
        var tools = OpenTools(widget);
        var tray = widget.Tray;
        if (!tray.IsOpen) throw new InvalidOperationException($"The tools did not open ({context}).");
        var right = 0d;
        foreach (var tool in tools)
        {
            var box = tool.TransformToAncestor(tray.Surface).TransformBounds(new Rect(tool.RenderSize));
            if (!tool.IsVisible || box.Width < 25 || box.Height < 25 || box.Left < right - 0.1
                || box.Right > tray.Surface.ActualWidth + 0.1 || box.Top < -0.1 || box.Bottom > tray.Surface.ActualHeight + 0.1)
                throw new InvalidOperationException($"{ToolName(tool)} is missing, clipped or out of order ({context}): {box} in {tray.Surface.RenderSize}.");
            right = box.Right;
        }
        var above = tray.Side == WidgetTraySide.Above;
        var gap = above
            ? widget.PointToScreen(new Point(0, 0)).Y - tray.Surface.PointToScreen(new Point(0, tray.Surface.ActualHeight)).Y
            : tray.Surface.PointToScreen(new Point(0, 0)).Y - widget.PointToScreen(new Point(0, widget.ActualHeight)).Y;
        if (gap < 0) throw new InvalidOperationException($"The tools cover the widget by {-gap} px ({context}, {tray.Side}).");
    }

    public static string Status(FloatingWidget widget, int index = 0) => Module(widget, index).StatusText.Text;

    public static string RingValue(FloatingWidget widget, int index = 0) => Module(widget, index).RingValueText.Text;

    public static string Tooltip(FloatingWidget widget, int index = 0) => Module(widget, index).ToolTip as string ?? "";

    /// <summary>
    /// Renders the widget as currently arranged. A shown window is captured at its live
    /// RenderSize so a LastLayout-sized remesaure cannot hide HWND clipping.
    ///
    /// The panel carries the widget's zoom as a LayoutTransform, so RenderSize and LastLayout
    /// are both in unscaled child DIP while the picture has to be the scaled one the screen
    /// shows. At the default 100% the two are the same and nothing changes.
    /// </summary>
    public static void RenderWidget(FloatingWidget widget, string? path)
    {
        var content = (FrameworkElement)widget.Content;
        var scale = widget.ZoomScale;
        if (widget.IsLoaded && content.RenderSize.Width > 0 && content.RenderSize.Height > 0)
        {
            AccountUiChecks.RenderCurrent(content, path, scale);
            return;
        }
        // Measured in the panel's own space, which is already scaled, so no second factor here.
        AccountUiChecks.Render(widget, widget.LastLayout?.Width * scale
            ?? content.DesiredSize.Width, null, path);
    }
}
