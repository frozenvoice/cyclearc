using CycleArc.Codex;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;

namespace CycleArc.PromoCapture;

/// <summary>
/// The only place the promo's numbers are written down. Every surface in the film and every still
/// for the site binds these three invented accounts, so a value can never differ between shots.
///
///   nickname  left   ring limit       other limit       pace
///   Codex      24 %  5-hour, 2h 50m   weekly 48 %       runs out before its reset
///   Claude     72 %  5-hour, 2h 14m   weekly 65 %       on track
///   Cursor     12 %  Cursor Models    Other Models 59   (Cursor states no pace)
///
/// Claude is the one the film follows down to nothing and back. Its zero is a plain "0%": Codex
/// reports whole percentages, so the app marks a Codex zero as approximate. Codex's own five hours
/// end after the film's session does, so only one ring refills in it.
/// </summary>
internal static class Sample
{
    public const string Hero = "claude";
    public static readonly string[] Ids = ["codex", "claude", "cursor"];

    /// The hero's value when the film opens, and the value a reset brings back.
    public const int Opening = 72, Full = 100;

    // The hero's five hours, busier towards the end. The film plays every percent in between.
    private static readonly (int Hour, int Minute, int Left)[] Session =
    [
        (10, 24, Opening), (10, 41, 66), (10, 56, 60), (11, 9, 53), (11, 21, 46), (11, 32, 39), (11, 42, 33), (11, 50, 27),
        (11, 57, 22), (12, 3, 18), (12, 9, 14), (12, 14, 10), (12, 19, 7), (12, 23, 4), (12, 27, 2), (12, 31, 0)
    ];

    /// The time of day the hero has this much left. A full ring is the reset itself.
    public static (int Hour, int Minute) Time(int left)
    {
        if (left == Full) return (12, 38);
        var next = Array.FindIndex(Session, step => step.Left <= left);
        var to = Session[next];
        var from = Session[Math.Max(0, next - 1)];
        var part = from.Left == to.Left ? 1 : (from.Left - left) / (double)(from.Left - to.Left);
        var minute = (int)Math.Round((from.Hour * 60 + from.Minute) * (1 - part) + (to.Hour * 60 + to.Minute) * part);
        return (minute / 60, minute % 60);
    }

    /// <summary>The accounts while the hero has this much left, on that moment's clock.</summary>
    public static CodexAccountView[] At(int left)
    {
        var (hour, minute) = Time(left);
        Clock.Set(hour, minute);
        var now = DateTimeOffset.Now;
        // The film's 10:24, on the minute.
        var start = now.AddSeconds(-now.Second).AddMilliseconds(-now.Millisecond)
            .AddMinutes((Session[0].Hour - hour) * 60 + Session[0].Minute - minute);
        // The last second of a minute: a time of day and its countdown then name the same minute.
        DateTimeOffset In(int days, int hours, int minutes) => start.AddDays(days).AddHours(hours).AddMinutes(minutes).AddSeconds(59);
        var seen = now.AddSeconds(-20);

        CodexAccountView View(string id, string name, string email, UsageProviderId provider, CodexQuotaSnapshot snapshot) =>
            new(new CodexAccountProfile(id, @"C:\CycleArc-Samples\" + id, name, true) { Provider = provider },
                snapshot with { Provider = provider, LastSuccessfulObservationWasServer = true }, email) { IsConnected = true };

        // Only the hero's five hours move, and the week they are a part of.
        var reset = left == Full;
        var spent = Opening - (reset ? 0 : left);
        return
        [
            View("codex", "Codex", "alex@example.com", UsageProviderId.Codex,
                new(CodexQuotaStatus.Available, "pro", seen, seen, null, null, 2,
                [
                    new("codex-five", 76, CodexWindowClassifier.FiveHourMinutes, In(0, 2, 50), CodexWindowKind.FiveHour),
                    new("codex-week", 52, CodexWindowClassifier.WeeklyMinutes, In(3, 4, 0), CodexWindowKind.Weekly)
                ], null, [In(24, 0, 0), In(41, 0, 0)]) { UsageCredits = new(true, false, 840, "codex", seen) }),
            View("claude", "Claude", "morgan@example.com", UsageProviderId.Claude,
                new(CodexQuotaStatus.Available, "max", seen, seen, null, null, null,
                [
                    new("five_hour", 100 - left, CodexWindowClassifier.FiveHourMinutes, reset ? In(0, 7, 14) : In(0, 2, 14), CodexWindowKind.FiveHour),
                    new("seven_day", 35 + Math.Round(spent / 8.0), CodexWindowClassifier.WeeklyMinutes, In(4, 6, 0), CodexWindowKind.Weekly)
                ], ClaudeUsagePresentation.LiveDetail)
                {
                    ExtraUsage = new(false, null, null, false, "USD", null, seen),
                    ClaudeResetCredits = new(true, [new(1, 1, null, In(20, 0, 0), false, true, false, ["five_hour"])], seen)
                }),
            View("cursor", "Cursor", "jordan@example.com", UsageProviderId.Cursor,
                new(CodexQuotaStatus.Available, "pro", seen, seen, null, null, null,
                [
                    new("cursor-auto", 88, null, In(4, 5, 0), CodexWindowKind.Other),
                    new("cursor-api", 41, null, In(4, 5, 0), CodexWindowKind.Other),
                    new("cursor-on-demand", null, null, null, CodexWindowKind.Other) { IsEnabled = false }
                ], CursorUsagePresentation.LiveDetail))
        ];
    }

    /// The hero at any usage, for the taskbar number.
    public static CodexQuotaSnapshot Left(int left) => new(CodexQuotaStatus.Available, "max", DateTimeOffset.Now, DateTimeOffset.Now, null, null, null,
        [new("five_hour", 100 - left, CodexWindowClassifier.FiveHourMinutes, DateTimeOffset.Now.AddHours(2), CodexWindowKind.FiveHour)],
        ClaudeUsagePresentation.LiveDetail) { Provider = UsageProviderId.Claude, LastSuccessfulObservationWasServer = true };
}
