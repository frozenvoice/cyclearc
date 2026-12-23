using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Usage;
using CycleArc.Services;

namespace CycleArc.UI;

/// <summary>
/// The card shown while the pointer rests on the tray icon. Windows draws an icon's own tooltip as
/// plain text only, so that text is empty while the pointer is on the icon and back afterwards:
/// keyboard and screen-reader users still get it. The card never activates or takes a click.
/// </summary>
internal sealed class TrayPreview : IDisposable
{
    private const int OpenDelay = WidgetMiniPreview.OpenDelay;
    private const double Gap = 8;
    // The icon has no public handle or id; without them the last reported pointer position is used.
    private static readonly FieldInfo? IconWindow = typeof(NotifyIcon).GetField("_window", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? IconId = typeof(NotifyIcon).GetField("_id", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly NotifyIcon _icon;
    // Runs only while the pointer is on the icon: Windows does not report that it left.
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private string _text;
    private UsageAccountOverview? _overview;
    private TrayIconStyle _style;
    private Window? _window;
    private Border? _frame;
    private System.Drawing.Point _pointer;
    private long _since;
    private bool _dismissed;

    public bool IsHovering => _timer.IsEnabled;
    public bool IsOpen => _window?.IsVisible == true;
    internal Window? Card => _window;

    public TrayPreview(NotifyIcon icon)
    {
        _icon = icon;
        _text = icon.Text;
        icon.MouseMove += (_, _) => PointerMoved();
        icon.MouseDown += (_, _) => Dismiss();
        _timer.Tick += (_, _) => Tick();
    }

    public void Update(UsageAccountOverview overview, TrayIconStyle style)
    {
        _overview = overview;
        _style = style;
        _text = NotifyIconText.Safe(overview.Tooltip);
        if (!IsHovering) _icon.Text = _text;
        if (IsOpen) Open();
    }

    /// <summary>Closes the card until the pointer has left the icon and come back.</summary>
    public void Dismiss()
    {
        _dismissed = true;
        _window?.Hide();
    }

    internal void PointerMoved()
    {
        _pointer = Cursor.Position;
        if (IsHovering) return;
        _dismissed = false;
        _since = Environment.TickCount64;
        _icon.Text = "";
        _timer.Start();
    }

    private void Tick()
    {
        if (!IsPointerOnIcon()) Leave();
        else if (!_dismissed && !IsOpen && Environment.TickCount64 - _since >= OpenDelay) Open();
    }

    internal void Leave()
    {
        _timer.Stop();
        _window?.Hide();
        _icon.Text = _text;
    }

    private bool IsPointerOnIcon()
    {
        var known = IconBounds(_icon);
        var bounds = known ?? new System.Drawing.Rectangle(_pointer, System.Drawing.Size.Empty);
        // The hover area can be a little larger than the reported one.
        var slack = known is null ? 16 : 3;
        bounds.Inflate(slack, slack);
        return bounds.Contains(Cursor.Position);
    }

    private void Open()
    {
        if (_overview is null) return;
        var icon = IconBounds(_icon) ?? new System.Drawing.Rectangle(_pointer.X - 8, _pointer.Y - 8, 16, 16);
        Open(icon, SurfaceUnder(icon), Screen.FromRectangle(icon).WorkingArea);
    }

    internal void Open(System.Drawing.Rectangle icon, System.Drawing.Rectangle surface, System.Drawing.Rectangle work)
    {
        var window = _window ??= CreateWindow();
        var handle = new WindowInteropHelper(window).Handle;
        _frame!.Child = TrayPreviewCard.Create(_overview!, _style);
        // On the icon's monitor first, so the card is measured at that monitor's scale.
        if (!window.IsVisible) Move(handle, work.Left, work.Top);
        Place();
        if (window.IsVisible) return;
        window.Show();
        Place();

        void Place()
        {
            _frame.InvalidateMeasure();
            _frame.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
            var scale = GetDpiForWindow(handle) / 96.0;
            var (x, y) = TrayPreviewLayout.Place(Rect(icon), Rect(surface), (int)Math.Ceiling(_frame.DesiredSize.Width * scale),
                (int)Math.Ceiling(_frame.DesiredSize.Height * scale), (int)Math.Round(Gap * scale), Rect(work));
            Move(handle, x, y);
        }
    }

    private Window CreateWindow()
    {
        _frame = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 11) };
        _frame.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        _frame.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        var window = new Window
        {
            Title = UiText.ProductName, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
            Background = System.Windows.Media.Brushes.Transparent, ShowInTaskbar = false, ShowActivated = false, Topmost = true,
            Focusable = false, IsHitTestVisible = false, SizeToContent = SizeToContent.WidthAndHeight, UseLayoutRounding = true,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"), Content = _frame
        };
        var handle = new WindowInteropHelper(window).EnsureHandle();
        SetWindowLong(handle, ExtendedStyle, GetWindowLong(handle, ExtendedStyle) | Transparent | ToolWindow | NoActivate);
        return window;
    }

    internal static System.Drawing.Rectangle? IconBounds(NotifyIcon icon)
    {
        if (IconWindow?.GetValue(icon) is not NativeWindow { Handle: not 0 } window || IconId?.GetValue(icon) is not { } id) return null;
        var identifier = new IconIdentifier { Size = (uint)Marshal.SizeOf<IconIdentifier>(), Window = window.Handle, Id = Convert.ToUInt32(id) };
        return Shell_NotifyIconGetRect(ref identifier, out var rect) == 0 && rect.Right > rect.Left ? rect.ToRectangle() : null;
    }

    // The taskbar, or the panel of hidden icons.
    private static System.Drawing.Rectangle SurfaceUnder(System.Drawing.Rectangle icon)
    {
        var root = GetAncestor(WindowFromPoint(new System.Drawing.Point(icon.Left + icon.Width / 2, icon.Top + icon.Height / 2)), 2);
        return root != 0 && GetWindowRect(root, out var rect) && rect.ToRectangle().Contains(icon) ? rect.ToRectangle() : icon;
    }

    private static ScreenRect Rect(System.Drawing.Rectangle area) => new(area.X, area.Y, area.Width, area.Height);

    private static void Move(IntPtr handle, int x, int y) => SetWindowPos(handle, -1, x, y, 0, 0, NoSize | NoActivateMove);

    public void Dispose()
    {
        _timer.Stop();
        _window?.Close();
        _window = null;
    }

    private const int ExtendedStyle = -20, Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const uint NoSize = 0x1, NoActivateMove = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct IconIdentifier { public uint Size; public IntPtr Window; public uint Id; public Guid Item; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
        public readonly System.Drawing.Rectangle ToRectangle() => System.Drawing.Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [DllImport("shell32.dll")] private static extern int Shell_NotifyIconGetRect(ref IconIdentifier identifier, out NativeRect rect);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(System.Drawing.Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
