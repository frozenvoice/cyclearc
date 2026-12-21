using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CycleArc.UI;

/// <summary>Tells a window in plain view from one another application's window lies over.</summary>
internal static class WindowCover
{
    public static bool IsCoveredByAnotherApp(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect)) return false;
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        // The middle and a point well inside each corner. CycleArc's own windows never count,
        // so the widget lying over a corner of the popup does not make it "covered".
        foreach (var (x, y) in new[] { (.5, .5), (.2, .2), (.8, .2), (.2, .8), (.8, .8) })
        {
            var root = GetAncestor(WindowFromPoint(new NativePoint
            {
                X = rect.Left + (int)(width * x), Y = rect.Top + (int)(height * y)
            }), GaRoot);
            if (root == IntPtr.Zero || root == hwnd) continue;
            _ = GetWindowThreadProcessId(root, out var process);
            if (process != Environment.ProcessId) return true;
        }
        return false;
    }

    private const uint GaRoot = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int processId);
}
