namespace CycleArc.Codex;

public enum FlyoutToggleAction
{
    Show,
    Hide,
    BringToFront
}

public static class FlyoutWindowState
{
    public static bool HidesOnDeactivate => false;

    public static bool IsTopmost(bool pinned) => pinned;

    public static bool AllowsHeaderDrag => true;

    public static bool UseSavedPosition(bool positionConfigured) => positionConfigured;

    public static bool RepositionNearAnchorOnUnpin => false;

    /// <summary>
    /// Pressing the tray icon or the widget takes the foreground from the popup before the click arrives, so a
    /// popup that lost activation this recently was the window the person was using.
    /// </summary>
    public static readonly TimeSpan RecentActivation = TimeSpan.FromMilliseconds(600);

    /// <summary>
    /// The one rule for the tray icon, the shortcut and the shown account in either widget: a
    /// popup in plain view or just in use is hidden, however long ago it was last active, and one
    /// another window covers is brought to the front instead of being hidden unseen.
    /// </summary>
    public static FlyoutToggleAction Toggle(bool visible, bool covered, bool active, DateTimeOffset? lastDeactivated, DateTimeOffset now)
    {
        if (!visible) return FlyoutToggleAction.Show;
        if (active || !covered) return FlyoutToggleAction.Hide;
        return lastDeactivated is { } at && now - at >= TimeSpan.Zero && now - at <= RecentActivation
            ? FlyoutToggleAction.Hide
            : FlyoutToggleAction.BringToFront;
    }
}
