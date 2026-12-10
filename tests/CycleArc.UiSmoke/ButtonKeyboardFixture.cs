using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CycleArc.UiSmoke;

internal static class ButtonKeyboardFixture
{
    // ButtonBase consults the real mouse and modifier state when processing a raised Space event.
    // Settle pending layout/focus work before key-down. Callers keep down and up in one dispatcher turn.
    internal static bool WaitForSpaceInput(ButtonBase target, Action pump)
    {
        var elapsed = Stopwatch.StartNew();
        do
        {
            pump();
            if (target.IsKeyboardFocused && Mouse.LeftButton == MouseButtonState.Released
                && !NativeLeftDown && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
                return true;
            Thread.Sleep(10);
        } while (elapsed.Elapsed < TimeSpan.FromSeconds(2));
        return false;
    }

    internal static string InputState(ButtonBase target) =>
        $"focus={target.IsKeyboardFocused}, capture={target.IsMouseCaptured}, pressed={target.IsPressed}, " +
        $"left={Mouse.LeftButton}, nativeLeftDown={NativeLeftDown}, modifiers={Keyboard.Modifiers}";

    private static bool NativeLeftDown => (GetAsyncKeyState(0x01) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);
}
