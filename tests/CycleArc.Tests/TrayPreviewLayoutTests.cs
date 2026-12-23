using CycleArc.Codex;

namespace CycleArc.Tests;

public sealed class TrayPreviewLayoutTests
{
    private static readonly ScreenRect Icon = new(1700, 1045, 30, 30);

    [Theory]
    // Bottom taskbar, the hidden-icons panel above it, top taskbar, left taskbar.
    [InlineData(1700, 1045, 0, 1040, 1920, 40, 0, 0, 1920, 1040, 1565, 832)]
    [InlineData(1700, 980, 1600, 900, 240, 130, 0, 0, 1920, 1040, 1565, 692)]
    [InlineData(1700, 5, 0, 0, 1920, 40, 0, 40, 1920, 1040, 1565, 48)]
    [InlineData(10, 900, 0, 0, 60, 1080, 60, 0, 1860, 1080, 68, 815)]
    public void Place_ClearsTheSurfaceTheIconSitsOn(int iconX, int iconY, int sx, int sy, int sw, int sh,
        int wx, int wy, int ww, int wh, int x, int y) =>
        Assert.Equal((x, y), TrayPreviewLayout.Place(new(iconX, iconY, 30, 30), new(sx, sy, sw, sh), 300, 200, 8, new(wx, wy, ww, wh)));

    [Fact]
    public void Place_StaysInsideTheIconsMonitor()
    {
        var work = new ScreenRect(-1920, 0, 1920, 1040);
        var place = TrayPreviewLayout.Place(new(-40, 1045, 30, 30), new(-1920, 1040, 1920, 40), 300, 200, 8, work);
        Assert.Equal((-308, 832), place);
        // Taller than the screen: the top, with the account's name, stays visible.
        Assert.Equal(8, TrayPreviewLayout.Place(Icon, new(0, 1040, 1920, 40), 300, 2000, 8, new(0, 0, 1920, 1040)).Y);
    }
}
