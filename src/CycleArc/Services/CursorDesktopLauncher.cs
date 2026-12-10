using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace CycleArc.Services;

internal static class CursorDesktopLauncher
{
    internal static bool TryOpen()
    {
        foreach (var candidate in Candidates())
        {
            var executable = ExecutablePath(candidate);
            if (executable is null || !File.Exists(executable)) continue;
            try
            {
                using var process = Process.Start(new ProcessStartInfo(executable)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(executable)!
                });
                if (process is not null) return true;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException
                or IOException or UnauthorizedAccessException or SecurityException)
            {
                // A stale registration must not prevent trying the standard installation.
            }
        }
        return false;
    }

    private static IEnumerable<string?> Candidates()
    {
        const string appPath = @"Software\Microsoft\Windows\CurrentVersion\App Paths\Cursor.exe";
        yield return RegisteredValue(Registry.CurrentUser, appPath);
        yield return RegisteredValue(Registry.LocalMachine, appPath);
        yield return RegisteredValue(Registry.ClassesRoot, @"cursor\shell\open\command");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "cursor", "Cursor.exe");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "cursor", "Cursor.exe");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "cursor", "Cursor.exe");
    }

    private static string? RegisteredValue(RegistryKey root, string path)
    {
        try
        {
            using var key = root.OpenSubKey(path, writable: false);
            return key?.GetValue(null) as string;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    internal static string? ExecutablePath(string? registration)
    {
        if (string.IsNullOrWhiteSpace(registration)) return null;
        var path = registration.Trim();
        if (path[0] == '"')
        {
            var end = path.IndexOf('"', 1);
            if (end < 0) return null;
            path = path[1..end];
        }
        // Launch only the registered executable, without the protocol command's arguments.
        if (!Path.IsPathFullyQualified(path) || path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':'
            || path.Any(char.IsControl)
            || !string.Equals(Path.GetFileName(path), "Cursor.exe", StringComparison.OrdinalIgnoreCase))
            return null;
        return path;
    }
}
