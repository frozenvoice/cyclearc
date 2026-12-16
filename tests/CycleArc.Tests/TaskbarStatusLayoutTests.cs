using CycleArc.Codex;

namespace CycleArc.Tests;

public class TaskbarStatusLayoutTests
{
    [Fact]
    public void FlyoutPlacement_StaysInWorkArea()
    {
        var (left, top) = FlyoutPlacement.PlaceNear(
            new ScreenRect(1700, 1050, 120, 26),
            TaskbarEdge.Bottom,
            320,
            400,
            new ScreenRect(0, 0, 1920, 1040));
        Assert.InRange(left, 8, 1920 - 328);
        Assert.InRange(top, 8, 1040 - 408);
    }
}
