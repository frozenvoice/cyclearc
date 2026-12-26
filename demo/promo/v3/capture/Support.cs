using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.UI;
using Path = System.IO.Path;

namespace CycleArc.PromoCapture;

/// <summary>
/// The time this process believes it is. The views read the wall clock, so the film's 10:24 is made
/// by giving this process alone another UTC offset. Windows' own clock and time zone stay untouched.
/// </summary>
internal static class Clock
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static TimeSpan _offset;
    private static (int Hour, int Minute) _set;

    public static void Set(int hour, int minute)
    {
        // A surface reads the clock several times. Late in a minute, wait for the next one, so a
        // countdown on one surface cannot be a minute behind the same countdown on another.
        var second = DateTime.UtcNow.Second;
        if (second > 50) Thread.Sleep(TimeSpan.FromSeconds(60.5 - second));
        _set = (hour, minute);
        var utc = DateTime.UtcNow;
        var wanted = utc.Date.AddHours(hour).AddMinutes(minute);
        var offset = TimeSpan.FromMinutes(Math.Ceiling((wanted - utc).TotalMinutes));
        // Whole-minute offsets, forward where possible so the date is today's or tomorrow's.
        if (offset < TimeSpan.Zero) offset += TimeSpan.FromDays(1);
        if (offset > TimeSpan.FromHours(14)) offset -= TimeSpan.FromDays(1);
        if (offset != _offset) Apply(offset, utc.Year);
        _offset = offset;
        Check();
    }

    /// Still the minute the surface was bound in.
    public static void Check()
    {
        var shown = DateTimeOffset.Now;
        if ((shown.Hour, shown.Minute) != _set) throw new InvalidOperationException($"The process clock says {shown}, not {_set.Hour}:{_set.Minute:00}.");
    }

    public static string Stamp(int hour, int minute) => new DateTime(2000, 1, 1, hour, minute, 0).ToString("h:mm tt");

    private static void Apply(TimeSpan offset, int year)
    {
        var cache = typeof(TimeZoneInfo).GetField("s_cachedData", Any)!.GetValue(null)!;
        cache.GetType().GetField("_localTimeZone", Any)!.SetValue(cache, TimeZoneInfo.CreateCustomTimeZone("Film", offset, "Film", "Film"));
        var rule = cache.GetType().GetField("_oneYearLocalFromUtc", Any)!;
        rule.SetValue(cache, rule.FieldType.GetConstructors(Any)[0].Invoke([year, offset, null]));
    }
}

/// <summary>The few non-public members the stills need, checked before anything is rendered.</summary>
internal static class Inside
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly MethodInfo? ThemeMethod = typeof(App).GetMethod("ApplyTheme", Hidden);
    private static readonly PropertyInfo? MarkProperty = typeof(WidgetMiniSegment).GetProperty("Mark", Hidden);
    private static readonly PropertyInfo? TextProperty = typeof(WidgetMiniSegment).GetProperty("TextArea", Hidden);
    private static readonly FieldInfo? RingHostField = typeof(WidgetAccountModuleView).GetField("_ringHost", Hidden);
    private static readonly FieldInfo? RingArcField = typeof(WidgetAccountModuleView).GetField("_ringArc", Hidden);
    private static readonly FieldInfo? RingFullField = typeof(WidgetAccountModuleView).GetField("_ringFull", Hidden);
    private static readonly FieldInfo? RingTrackField = typeof(WidgetAccountModuleView).GetField("_ringTrack", Hidden);
    private static readonly MethodInfo? CardMethod = typeof(App).Assembly.GetType("CycleArc.UI.TrayPreviewCard")?
        .GetMethod("Create", Hidden, [typeof(UsageAccountOverview), typeof(TrayIconStyle)]);

    public static void Verify()
    {
        MemberInfo?[] needed = [ThemeMethod, MarkProperty, TextProperty, RingHostField, RingArcField, RingFullField, RingTrackField, CardMethod];
        if (needed.Any(member => member is null)) throw new MissingMemberException("A production member the stills rely on was renamed.");
    }

    public static void ApplyTheme(AppTheme theme) => ThemeMethod!.Invoke(null, [theme]);
    public static WidgetMiniMark Mark(WidgetMiniSegment segment) => (WidgetMiniMark)MarkProperty!.GetValue(segment)!;
    public static FrameworkElement TextArea(WidgetMiniSegment segment) => (FrameworkElement)TextProperty!.GetValue(segment)!;
    public static FrameworkElement PreviewTip(WidgetMiniSegment segment) => (FrameworkElement)segment.ToolTip;
    public static FrameworkElement RingHost(WidgetAccountModuleView module) => (FrameworkElement)RingHostField!.GetValue(module)!;
    public static Shape[] RingShapes(WidgetAccountModuleView module) => [(Shape)RingArcField!.GetValue(module)!, (Shape)RingFullField!.GetValue(module)!];
    public static Shape RingTrack(WidgetAccountModuleView module) => (Shape)RingTrackField!.GetValue(module)!;
    public static StackPanel TrayCard(UsageAccountOverview overview, TrayIconStyle style) => (StackPanel)CardMethod!.Invoke(null, [overview, style])!;
}

internal static class Tree
{
    public static IEnumerable<T> Of<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Of<T>(child)) yield return nested;
        }
    }

    public static T Named<T>(DependencyObject root, string name) where T : FrameworkElement => Of<T>(root).First(item => item.Name == name);
}

internal static class Picture
{
    public static void Write(string path, FrameworkElement root, double width, double height, double scale)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * scale - 0.01), (int)Math.Ceiling(height * scale - 0.01),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// One pixel of a saved still, as '#RRGGBB'.
    public static string Pixel(string path, double x, double y)
    {
        using var stream = File.OpenRead(path);
        var frame = new FormatConvertedBitmap(BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0], PixelFormats.Bgra32, null, 0);
        var pixel = new byte[4];
        frame.CopyPixels(new Int32Rect((int)x, (int)y, 1, 1), pixel, 4, 0);
        return $"#{pixel[2]:X2}{pixel[1]:X2}{pixel[0]:X2}";
    }
}

/// <summary>
/// Reads every visible text before a surface is saved. Anything that could only come from a real
/// person's machine, or that is not English, stops the run. The dump is kept beside the stills.
/// </summary>
internal sealed partial class Gate
{
    private readonly SortedDictionary<string, string[]> _texts = new(StringComparer.Ordinal);

    public void Read(string surface, DependencyObject root)
    {
        var texts = Tree.Of<TextBlock>(root).Where(Shown).Select(block => block.Text.Trim())
            .Where(text => text.Length > 0).ToArray();
        foreach (var text in texts)
        {
            if (Foreign().IsMatch(text)) throw new InvalidOperationException($"{surface}: '{text}' is not English.");
            if (text.Contains('@') && !text.EndsWith("@example.com", StringComparison.Ordinal))
                throw new InvalidOperationException($"{surface}: an address outside example.com.");
            if (text.Contains(@"Users\", StringComparison.OrdinalIgnoreCase)
                || text.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase)
                || text.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{surface}: a name from this computer.");
        }
        _texts.Add(surface, texts);
    }

    public void Finish(string path)
    {
        var dump = new StringBuilder();
        foreach (var (surface, texts) in _texts) dump.Append(surface).Append(": ").AppendJoin(" | ", texts.Select(text => text.ReplaceLineEndings(" "))).Append('\n');
        File.WriteAllText(path, dump.ToString());
        Console.WriteLine($"{_texts.Count} surfaces read, {_texts.Values.Sum(texts => texts.Length)} texts, all English and invented.");
    }

    private static bool Shown(TextBlock block)
    {
        for (DependencyObject? at = block; at is UIElement element; at = VisualTreeHelper.GetParent(at))
            if (element.Visibility != Visibility.Visible) return false;
        return true;
    }

    [GeneratedRegex(@"[ᄀ-ᇿ぀-ヿ㄰-㆏一-鿿가-힯]")]
    private static partial Regex Foreign();
}
