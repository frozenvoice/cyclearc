using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using CycleArc.Codex;
using Forms = System.Windows.Forms;

namespace CycleArc.UiSmoke;

/// <summary>
/// Where checks put their windows: the monitor to the right of the main one, so a run does not
/// cover the desktop somebody is working on. Without such a monitor it is the main one.
/// CYCLEARC_UISMOKE_ALL_MONITORS=1 makes the per-monitor checks visit every monitor.
/// CYCLEARC_UISMOKE_NO_ANIMATION=1 runs as if Windows' "Animation effects" were off, as they are
/// on hosted runners, without touching the setting of the person at this PC.
/// </summary>
internal static class TestDesktop
{
    public static readonly bool AllMonitors = Environment.GetEnvironmentVariable("CYCLEARC_UISMOKE_ALL_MONITORS") == "1";
    public static readonly Forms.Screen Screen = Choose();
    public static readonly Forms.Screen[] Screens = AllMonitors ? Forms.Screen.AllScreens : [Screen];

    /// <summary>Origin, in DIP, that fixed test coordinates are relative to.</summary>
    public static readonly double X;
    public static readonly double Y;

    private const int ExtendedStyleIndex = -20;
    private const int TransparentToInput = 0x20;
    private const int UseDefault = unchecked((int)0x80000000);
    private static readonly HookProc Hook = OnCreate;

    static TestDesktop()
    {
        using var graphics = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
        var scale = graphics.DpiX / 96.0;
        var work = Screen.WorkingArea;
        // Some checks put a second, 760 DIP wide work area left of the first. Keep it on this
        // monitor too when there is room for both.
        var room = !Screen.Primary && work.Width / scale >= 800 + 1920 ? 800 : 0;
        X = Math.Ceiling(work.Left / scale) + room;
        Y = Math.Ceiling(work.Top / scale);
    }

    /// <summary>A synthetic work area given in coordinates relative to the origin.</summary>
    public static ScreenRect Area(int x, int y, int width, int height) => new((int)X + x, (int)Y + y, width, height);

    /// <summary>Windows created on this thread without a position open here instead of on the main monitor.</summary>
    public static void AdoptUnplacedWindows()
    {
        if (!Screen.Primary) SetWindowsHookEx(5, Hook, IntPtr.Zero, GetCurrentThreadId());
    }

    /// <summary>
    /// The real pointer may be resting where a check opens its window, and would hover it. Checks
    /// that use the pointer do so in their own native modes.
    /// </summary>
    public static void IgnorePointer(Window window)
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(window).EnsureHandle())!;
        // The widget sets its own styles again whenever options are applied, so keep the bit through those.
        source.AddHook((IntPtr _, int message, IntPtr kind, IntPtr data, ref bool _) =>
        {
            if (message == 0x007C && kind.ToInt64() == ExtendedStyleIndex) // WM_STYLECHANGING: old style, new style
                Marshal.WriteInt32(data, 4, Marshal.ReadInt32(data, 4) | TransparentToInput);
            return IntPtr.Zero;
        });
        SetWindowLong(source.Handle, ExtendedStyleIndex, GetWindowLong(source.Handle, ExtendedStyleIndex) | TransparentToInput);
    }

    public static void ApplyAnimationSetting()
    {
        if (Environment.GetEnvironmentVariable("CYCLEARC_UISMOKE_NO_ANIMATION") != "1") return;
        // Only this process' cached copy of the setting is replaced.
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        _ = SystemParameters.ClientAreaAnimation;
        var type = typeof(SystemParameters);
        type.GetField("_clientAreaAnimation", flags)!.SetValue(null, false);
        var slot = (int)Enum.Parse(type.GetNestedType("CacheSlot", BindingFlags.NonPublic)!, "ClientAreaAnimation");
        ((BitArray)type.GetField("_cacheValid", flags)!.GetValue(null)!)[slot] = true;
        if (SystemParameters.ClientAreaAnimation) throw new InvalidOperationException("Animation effects could not be turned off for this run.");
        Console.WriteLine("[ui-smoke] Animation effects are off for this run.");
    }

    private static Forms.Screen Choose()
    {
        var primary = Forms.Screen.PrimaryScreen!;
        return Forms.Screen.AllScreens.Where(screen => !screen.Primary && screen.Bounds.Left >= primary.Bounds.Right)
            .OrderBy(screen => screen.Bounds.Left).FirstOrDefault() ?? primary;
    }

    private static IntPtr OnCreate(int code, IntPtr window, IntPtr data)
    {
        if (code == 3) // HCBT_CREATEWND: the position may still be changed here.
        {
            var create = Marshal.ReadIntPtr(data);
            var y = Marshal.OffsetOf<CreateStruct>(nameof(CreateStruct.Y)).ToInt32();
            var x = Marshal.OffsetOf<CreateStruct>(nameof(CreateStruct.X)).ToInt32();
            if (Marshal.ReadInt32(create, x) == UseDefault)
            {
                Marshal.WriteInt32(create, x, Screen.WorkingArea.Left + 100);
                Marshal.WriteInt32(create, y, Screen.WorkingArea.Top + 100);
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, window, data);
    }

    private delegate IntPtr HookProc(int code, IntPtr window, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct CreateStruct
    {
        public IntPtr Parameters, Instance, Menu, Parent;
        public int Height, Width, Y, X, Style;
        public IntPtr Name, Class;
        public uint ExtendedStyle;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int kind, HookProc hook, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr window, IntPtr data);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr window, int index, int value);
}
