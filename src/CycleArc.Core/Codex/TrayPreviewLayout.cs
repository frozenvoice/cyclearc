namespace CycleArc.Codex;

/// <summary>Where the card for the hovered tray icon opens, in physical pixels.</summary>
public static class TrayPreviewLayout
{
    /// <param name="icon">The hovered icon.</param>
    /// <param name="surface">The taskbar or the hidden-icons panel the icon sits on, which the card must not cover.</param>
    /// <param name="workArea">The icon's monitor without its taskbar.</param>
    public static (int X, int Y) Place(ScreenRect icon, ScreenRect surface, int width, int height, int gap, ScreenRect workArea)
    {
        var x = icon.X + (icon.Width - width) / 2;
        int y;
        if (surface.Y - gap - height >= workArea.Y) y = surface.Y - gap - height;
        else if (surface.Bottom + gap + height <= workArea.Bottom) y = surface.Bottom + gap;
        // A taskbar along a side leaves room only beside it; the work area's edge keeps the card off it.
        else y = icon.Y + (icon.Height - height) / 2;
        return (Clamp(x, workArea.X + gap, workArea.Right - gap - width), Clamp(y, workArea.Y + gap, workArea.Bottom - gap - height));
    }

    private static int Clamp(int value, int low, int high) => Math.Max(low, Math.Min(value, high));
}
