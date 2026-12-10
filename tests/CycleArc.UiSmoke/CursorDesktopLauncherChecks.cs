using CycleArc.Services;

namespace CycleArc.UiSmoke;

internal static class CursorDesktopLauncherChecks
{
    internal static void Run()
    {
        const string executable = @"C:\Custom Cursor\Cursor.exe";
        Check(CursorDesktopLauncher.ExecutablePath(executable) == executable,
            "An absolute custom Cursor installation was rejected.");
        Check(CursorDesktopLauncher.ExecutablePath($"\"{executable}\" --open-url -- \"%1\"") == executable,
            "Cursor protocol arguments were included in the executable path.");
        foreach (var invalid in new string?[]
        {
            null, "", "Cursor.exe", @".\Cursor.exe", @"\Cursor.exe",
            @"\\server\share\Cursor.exe",
            @"C:\Other\cmd.exe", executable + " --open-url", "\"" + executable,
            "C:\\Custom\nCursor\\Cursor.exe"
        })
        {
            Check(CursorDesktopLauncher.ExecutablePath(invalid) is null,
                "An invalid or relative Cursor executable registration was accepted.");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
