using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace CycleArc.UI;

/// <summary>
/// Crossfades the widget between its full and mini layouts. The widget itself changes at once,
/// so its size, position and input are never waiting for an animation; a picture of the old
/// layout stays where it was and fades out while the new one fades in.
/// </summary>
internal sealed class WidgetSwitchFade
{
    internal static readonly TimeSpan Time = TimeSpan.FromSeconds(0.22);
    private readonly Window _widget;
    private readonly FrameworkElement _root;
    private Window? _picture;

    public WidgetSwitchFade(Window widget, FrameworkElement root)
    {
        _widget = widget;
        _root = root;
        widget.IsVisibleChanged += (_, _) => { if (!widget.IsVisible) Stop(); };
        widget.Closing += (_, _) => Stop();
    }

    internal Window? Picture => _picture;

    /// <summary>Call while the old layout is still on screen.</summary>
    public void Begin()
    {
        Stop();
        if (!_widget.IsLoaded || !_widget.IsVisible || !WidgetMotion.Animates
            || _widget.ActualWidth <= 0 || _widget.ActualHeight <= 0
            || !GetWindowRect(new WindowInteropHelper(_widget).Handle, out var place)) return;

        var dpi = VisualTreeHelper.GetDpi(_widget);
        var bitmap = new RenderTargetBitmap(Math.Max(1, place.Right - place.Left), Math.Max(1, place.Bottom - place.Top),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bitmap.Render(_widget);
        bitmap.Freeze();
        var picture = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Focusable = false,
            IsHitTestVisible = false, Topmost = _widget.Topmost, Owner = _widget,
            Left = _widget.Left, Top = _widget.Top, Width = _widget.ActualWidth, Height = _widget.ActualHeight,
            Content = new System.Windows.Controls.Image { Source = bitmap, Stretch = Stretch.Fill }
        };
        picture.SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(picture).Handle;
            // Clicks go to whatever is really there, and it never becomes the active window.
            SetWindowLong(handle, ExtendedStyle, GetWindowLong(handle, ExtendedStyle) | Transparent | ToolWindow | NoActivate);
        };
        _picture = picture;
        picture.Show();
        // The widget's own pixels, whatever the scale of the monitor the new window started on.
        SetWindowPos(new WindowInteropHelper(picture).Handle, IntPtr.Zero, place.Left, place.Top,
            place.Right - place.Left, place.Bottom - place.Top, NoZOrder | NoActivatePlacement);

        var leave = new DoubleAnimation(1, 0, Time);
        leave.Completed += (_, _) => { if (ReferenceEquals(_picture, picture)) Stop(); };
        ((UIElement)picture.Content).BeginAnimation(UIElement.OpacityProperty, leave);
        _root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Time) { FillBehavior = FillBehavior.Stop });
    }

    private void Stop()
    {
        if (_picture is not { } picture) return;
        _picture = null;
        _root.BeginAnimation(UIElement.OpacityProperty, null);
        picture.Close();
    }

    private const int ExtendedStyle = -20, Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const uint NoZOrder = 0x0004, NoActivatePlacement = 0x0010;
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
