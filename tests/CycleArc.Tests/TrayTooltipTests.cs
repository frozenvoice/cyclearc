using CycleArc.Services;

namespace CycleArc.Tests;

public class TrayTooltipTests
{
    [Fact]
    public void SafeText_BoundsMultilineInputWithoutNewlineExpansion()
    {
        var multiline = string.Join("\r\n", Enumerable.Repeat(new string('x', 80), 20));

        var safe = NotifyIconText.Safe(multiline);

        Assert.True(safe.Length < 128);
        Assert.DoesNotContain("\r", safe, StringComparison.Ordinal);
    }

    [Fact]
    public void SafeText_TruncationDoesNotEndOnHighSurrogate()
    {
        var text = new string('x', NotifyIconText.MaximumLength - 1) + "\U0001F600";

        var safe = NotifyIconText.Safe(text);

        Assert.True(safe.Length < 128);
        Assert.False(char.IsHighSurrogate(safe[^1]));
    }
}
