using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using CycleArc.Codex;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;

namespace CycleArc.UI;

/// <summary>
/// The mini widget's tools, in their own popup beside the pill. A separate surface keeps the
/// widget's window at the pill's size, so opening the tools never moves it, breaks an edge
/// attachment or gets saved as a position. A popup never activates; its buttons take keyboard
/// focus only after the person tabs into them.
/// </summary>
public sealed class WidgetMiniTray
{
    private static readonly TimeSpan OpenDelay = TimeSpan.FromSeconds(0.3);
    private static readonly TimeSpan CloseDelay = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan BriefDelay = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan ZoomDelay = TimeSpan.FromSeconds(0.6);

    private readonly Window _owner;
    private readonly Func<WidgetMiniTraySide, WidgetMiniTraySide> _chooseSide;
    private readonly Popup _popup;
    private readonly Border _ground = new() { CornerRadius = new CornerRadius(WidgetMiniLayout.Height / 2), BorderThickness = new Thickness(1) };
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _slide = new();
    private readonly RotateTransform _spin = new();
    private readonly DispatcherTimer _openTimer = new() { Interval = OpenDelay };
    private readonly DispatcherTimer _closeTimer = new() { Interval = CloseDelay };
    private readonly DispatcherTimer _zoomTimer = new() { Interval = ZoomDelay };
    private AnimationClock? _spinClock;
    private int _zoom = FlyoutZoom.DefaultPercent;
    private int? _pendingZoom;
    private bool _refreshing, _suppressed, _closed;

    public event Action<int>? ZoomChosen;
    public event Action? RefreshRequested;
    public event Action? FullWidgetRequested;
    public event Action? ContextMenuRequested;
    /// Tab or Escape left the tools; true continues forward past the last one.
    public event Action<bool>? FocusLeaving;

    public Button ZoomOutButton { get; }
    public Button ZoomInButton { get; }
    public Button RefreshButton { get; }
    public Button FullButton { get; }
    public TextBlock PercentText { get; } = new()
    {
        Width = 32, FontSize = 10.5, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };
    public Grid Surface { get; } = new() { Width = WidgetMiniLayout.TrayWidth, Height = WidgetMiniLayout.Height };
    public bool IsOpen => _popup.IsOpen;
    public WidgetMiniTraySide Side { get; private set; }

    private Button[] Buttons => [ZoomOutButton, ZoomInButton, RefreshButton, FullButton];
    private bool HasKeyboard => Surface.IsKeyboardFocusWithin;
    private bool HasPointer => Surface.IsMouseOver || _owner.IsMouseOver;

    public WidgetMiniTray(Window owner, Style buttonStyle, Func<WidgetMiniTraySide, WidgetMiniTraySide> chooseSide)
    {
        _owner = owner;
        _chooseSide = chooseSide;
        ZoomOutButton = MakeButton(buttonStyle, "M3.5,8 L12.5,8");
        ZoomInButton = MakeButton(buttonStyle, "M3.5,8 L12.5,8 M8,3.5 L8,12.5");
        RefreshButton = MakeButton(buttonStyle, "M12.6,5.2 A5.2,5.2 0 1 0 13.2,8.6 M12.9,2.4 L12.9,5.4 L9.9,5.4");
        FullButton = MakeButton(buttonStyle, "M9.5,2.5 L13.5,2.5 L13.5,6.5 M13.5,2.5 L9.3,6.7 M6.5,13.5 L2.5,13.5 L2.5,9.5 M2.5,13.5 L6.7,9.3");
        var icon = (Path)RefreshButton.Content;
        icon.RenderTransformOrigin = new Point(0.5, 0.5);
        icon.RenderTransform = _spin;

        _ground.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        _ground.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        PercentText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var divider = new Border { Width = 1, Height = 14 };
        divider.SetResourceReference(Border.BackgroundProperty, "LineBrush");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 1, 4, 1) };
        foreach (var part in new UIElement[] { ZoomOutButton, PercentText, ZoomInButton, divider, RefreshButton, FullButton })
            row.Children.Add(part);
        // Never fully transparent under the buttons, or clicks between them would fall through.
        Surface.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        Surface.Children.Add(_ground);
        Surface.Children.Add(row);
        Surface.LayoutTransform = _scale;
        Surface.RenderTransform = _slide;
        Surface.UseLayoutRounding = true;
        System.Windows.Documents.TextElement.SetFontFamily(Surface, owner.FontFamily);

        _popup = new Popup
        {
            Child = Surface, PlacementTarget = owner, Placement = PlacementMode.Custom, AllowsTransparency = true,
            StaysOpen = true, CustomPopupPlacementCallback = Place
        };
        ZoomOutButton.Click += (_, _) => StepZoom(increase: false);
        ZoomInButton.Click += (_, _) => StepZoom(increase: true);
        RefreshButton.Click += (_, _) => RequestRefresh();
        FullButton.Click += (_, _) =>
        {
            HideNow();
            FullWidgetRequested?.Invoke();
        };
        Surface.MouseEnter += (_, _) => _closeTimer.Stop();
        Surface.MouseLeave += (_, _) => RequestHide();
        Surface.PreviewKeyDown += OnKeyDown;
        Surface.MouseDown += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Middle) RequestRefresh();
            else if (e.ChangedButton == MouseButton.Right) ContextMenuRequested?.Invoke();
        };
        Surface.PreviewMouseWheel += (_, e) =>
        {
            if (WindowShortcuts.WheelZoom(e.Delta, Keyboard.Modifiers, _pendingZoom ?? _zoom) is not { } next) return;
            e.Handled = true;
            Queue(next);
        };
        Surface.IsKeyboardFocusWithinChanged += (_, _) =>
        {
            if (HasKeyboard) { _closeTimer.Stop(); return; }
            foreach (var button in Buttons) button.Focusable = false;
            RequestHide();
        };
        _openTimer.Tick += (_, _) => { _openTimer.Stop(); Show(); };
        _closeTimer.Tick += (_, _) => { _closeTimer.Stop(); if (!HasPointer && !HasKeyboard) HideNow(); };
        _zoomTimer.Tick += (_, _) => FlushZoom();
        UpdateLabels();
    }

    private static Button MakeButton(Style style, string data)
    {
        var icon = new Path
        {
            Width = 16, Height = 16, Data = Geometry.Parse(data), StrokeThickness = 1.4,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
        };
        var button = new Button
        {
            Style = style, Width = 26, Height = 26, Margin = default, Content = icon,
            // A pointer click must not pull the keyboard away from the app the person is using.
            Focusable = false
        };
        icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding(nameof(Button.Foreground)) { Source = button });
        return button;
    }

    private CustomPopupPlacement[] Place(System.Windows.Size popup, System.Windows.Size target, Point offset)
    {
        // The callback works in device pixels, so the gap is scaled the way the popup already is.
        var gap = popup.Width * WidgetMiniLayout.TrayGap / WidgetMiniLayout.TrayWidth;
        return [new(new Point(Side == WidgetMiniTraySide.Left ? -popup.Width - gap : target.Width + gap, 0), PopupPrimaryAxis.None)];
    }

    private void RequestRefresh()
    {
        if (!_refreshing) RefreshRequested?.Invoke();
    }

    /// The pointer or the keyboard reached the pill.
    public void RequestShow()
    {
        _closeTimer.Stop();
        if (!_popup.IsOpen && !_suppressed) _openTimer.Start();
    }

    public void RequestHide() => HideAfter(CloseDelay);

    /// Shows the new percentage after a wheel or keyboard zoom, then leaves again on its own.
    public void ShowBriefly()
    {
        Show();
        HideAfter(BriefDelay);
    }

    private void HideAfter(TimeSpan delay)
    {
        _openTimer.Stop();
        _closeTimer.Stop();
        if (!_popup.IsOpen) return;
        _closeTimer.Interval = delay;
        _closeTimer.Start();
    }

    /// Hidden for the length of a drag; the side is chosen again afterwards.
    public void Suppress(bool suppressed)
    {
        if (_suppressed == suppressed) return;
        _suppressed = suppressed;
        if (suppressed) HideNow();
        else if (_owner.IsMouseOver) RequestShow();
    }

    private void Show()
    {
        if (_closed || _suppressed || _popup.IsOpen || !_owner.IsVisible) return;
        Side = _chooseSide(WidgetMiniTraySide.Left);
        _popup.IsOpen = true;
        UpdateSpin();
        if (!WidgetMiniView.Animates) return;
        var time = TimeSpan.FromSeconds(0.18);
        Surface.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, time) { FillBehavior = FillBehavior.Stop });
        _slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(Side == WidgetMiniTraySide.Left ? 10 : -10, 0, time)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        });
    }

    public void HideNow()
    {
        _openTimer.Stop();
        _closeTimer.Stop();
        _popup.IsOpen = false;
        FlushZoom();
        UpdateSpin();
    }

    public void Close()
    {
        HideNow();
        _closed = true;
    }

    /// Tab from the pill lands on the first tool, Shift + Tab on the last.
    public bool TakeFocus(bool last = false)
    {
        Show();
        if (!_popup.IsOpen) return false;
        foreach (var button in Buttons) button.Focusable = true;
        return (last ? Buttons.Last(button => button.IsEnabled) : Buttons.First(button => button.IsEnabled)).Focus();
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            FocusLeaving?.Invoke(false);
            HideNow();
            return;
        }
        if (e.Key != Key.Tab) return;
        e.Handled = true;
        var back = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        var stops = Buttons.Where(button => button.IsEnabled).ToList();
        var next = stops.FindIndex(button => button.IsKeyboardFocused) + (back ? -1 : 1);
        if (next >= 0 && next < stops.Count) stops[next].Focus();
        else FocusLeaving?.Invoke(!back);
    }

    private void StepZoom(bool increase) => Queue(FlyoutZoom.Adjust(_pendingZoom ?? _zoom, increase));

    // Only the number follows each press. Resizing on every press would slide the button out
    // from under the pointer, so the size is applied once the presses stop.
    private void Queue(int percent)
    {
        _pendingZoom = percent;
        UpdateLabels();
        _zoomTimer.Stop();
        _zoomTimer.Start();
    }

    private void FlushZoom()
    {
        _zoomTimer.Stop();
        if (_pendingZoom is not { } percent) return;
        _pendingZoom = null;
        if (percent != _zoom) ZoomChosen?.Invoke(percent);
        UpdateLabels();
    }

    /// The widget's applied zoom. A change from elsewhere replaces presses not yet applied.
    public void SetZoom(int percent)
    {
        if (percent != _zoom)
        {
            _pendingZoom = null;
            _zoomTimer.Stop();
        }
        _zoom = percent;
        _scale.ScaleX = _scale.ScaleY = percent / 100d;
        UpdateLabels();
    }

    /// Follows a pill that was resized while the tools are open, changing side only when it must.
    public void Reposition()
    {
        if (!_popup.IsOpen) return;
        Side = _chooseSide(Side);
        Surface.UpdateLayout();
        // Popup has no public "place again"; an offset change runs the placement callback.
        _popup.HorizontalOffset = _popup.HorizontalOffset == 0 ? 0.01 : 0;
    }

    public void SetGroundOpacity(double opacity) => _ground.Opacity = opacity;

    public void SetRefreshing(bool refreshing)
    {
        if (_refreshing == refreshing) return;
        _refreshing = refreshing;
        UpdateLabels();
        UpdateSpin();
    }

    private void UpdateSpin()
    {
        if (_refreshing && _popup.IsOpen && WidgetMiniView.Animates)
        {
            if (_spinClock is not null) return;
            _spinClock = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever }.CreateClock();
            _spin.ApplyAnimationClock(RotateTransform.AngleProperty, _spinClock);
        }
        else if (_spinClock is not null)
        {
            FlyoutWindow.StopClock(ref _spinClock);
            _spin.ApplyAnimationClock(RotateTransform.AngleProperty, null);
        }
    }

    public void UpdateLabels()
    {
        var shown = _pendingZoom ?? _zoom;
        PercentText.Text = $"{shown}%";
        AutomationProperties.SetName(PercentText, UiText.ZoomSizeHint(shown));
        ZoomOutButton.IsEnabled = shown > FlyoutZoom.MinPercent;
        ZoomInButton.IsEnabled = shown < FlyoutZoom.MaxPercent;
        Label(ZoomOutButton, UiText.ZoomOutHint(shown));
        Label(ZoomInButton, UiText.ZoomInHint(shown));
        Label(RefreshButton, _refreshing ? UiText.CodexRefreshing : UiText.RefreshAll);
        Label(FullButton, UiText.T("Switch to the full widget", "큰 위젯으로 바꾸기"));
    }

    private static void Label(Button button, string text)
    {
        button.ToolTip = text;
        AutomationProperties.SetName(button, text);
    }
}
