namespace CycleArc.Providers.Claude;

/// <summary>
/// Tracks Claude Desktop's local OAuth access token expiry without writing or renewing credentials.
/// When Claude Desktop is closed long enough for its cached token to expire, CycleArc keeps the
/// last valid usage without raising a sign-in warning and re-checks automatically once Claude
/// Desktop updates its local config files with a usable token.
/// </summary>
public static class ClaudeDesktopSession
{
    public const string ExpiredFailure = "claude-live-session-expired";
}

/// <summary>
/// Cheap metadata stamp for Claude Desktop's credential files so the passive loop can detect
/// token renewal without decrypting or reading config files when nothing changed.
/// </summary>
public interface IClaudeDesktopSessionStampSource
{
    string? ChangeStamp();
}
