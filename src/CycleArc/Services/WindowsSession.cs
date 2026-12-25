using System.Runtime.InteropServices;

namespace CycleArc.Services;

/// <summary>
/// Whether this Windows session is locked, asked at the moment it matters. A state kept from
/// lock and unlock events could miss one and stop automatic checks for good.
/// </summary>
internal static class WindowsSession
{
    private const int CurrentSession = -1;
    private const int SessionInfoEx = 25; // WTSSessionInfoEx
    // WTSINFOEXW: Level, then level 1 data aligned to 8 bytes: SessionId, SessionState, SessionFlags.
    private const int FlagsOffset = 16;
    private const int LockedFlag = 0; // WTS_SESSIONSTATE_LOCK

    /// <summary>False when Windows does not say, so an unknown state never holds a check back.</summary>
    public static bool IsLocked() => ReadFlags() is { } flags && IsLocked(flags);

    internal static bool IsLocked(int flags) => flags == LockedFlag;

    internal static int? ReadFlags()
    {
        if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, SessionInfoEx, out var buffer, out var bytes)) return null;
        try { return bytes >= FlagsOffset + sizeof(int) && Marshal.ReadInt32(buffer) == 1 ? Marshal.ReadInt32(buffer, FlagsOffset) : null; }
        finally { WTSFreeMemory(buffer); }
    }

    [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
