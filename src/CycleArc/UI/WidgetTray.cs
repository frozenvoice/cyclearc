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
/// The widget's tools, in their own popup: beside the mini pill, above or below the full widget.
/// A separate surface never covers an account and keeps the widget's window at its own size, so
/// opening the tools never moves it, breaks an edge attachment or gets saved as a position. A
/// popup never activates; its buttons take keyboard focus only after the person tabs into them.
/// </summary>
public sealed class WidgetTray
{
    private static readonly TimeSpan OpenDelay = TimeSpan.FromSeconds(0.3);
    private static readonly TimeSpan CloseDelay = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan BriefDelay = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan ZoomDelay = TimeSpan.FromSeconds(0.6);
    private static readonly TimeSpan DoneTime = TimeSpan.FromSeconds(1.5);
    private static readonly Geometry RefreshIcon = Geometry.Parse("M12.6,5.2 A5.2,5.2 0 1 0 13.2,8.6 M12.9,2.4 L12.9,5.4 L9.9,5.4");
    private static readonly Geometry DoneIcon = Geometry.Parse("M3.2,8.4 L6.6,11.8 L12.8,4.6");
    private static readonly Geometry GrowIcon = Geometry.Parse("M9.5,2.5 L13.5,2.5 L13.5,6.5 M13.5,2.5 L9.3,6.7 M6.5,13.5 L2.5,13.5 L2.5,9.5 M2.5,13.5 L6.7,9.3");
    private static readonly Geometry ShrinkIcon = Geometry.Parse("M9.3,3.1 L9.3,6.7 L12.9,6.7 M9.3,6.7 L13.7,2.3 M6.7,12.9 L6.7,9.3 L3.1,9.3 M6.7,9.3 L2.3,13.7");

    private readonly Window _owner;
    private readonly Func<WidgetTraySide, WidgetTraySide> _chooseSide;
    private readonly Popup _popup;
    private readonly Border _ground = new() { CornerRadius = new CornerRadius(WidgetMiniLayout.Height / 2), BorderThickness = new Thickness(1) };
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _slide = new();
    private readonly RotateTransform _spin = new();
    private readonly DispatcherTimer _openTimer = new() { Interval = OpenDelay };
    private readonly DispatcherTimer _closeTimer = new() { Interval = CloseDelay };
    private readonly DispatcherTimer _zoomTimer = new() { Interval = ZoomDelay };
    private readonly DispatcherTimer _doneTimer = new() { Interval = DoneTime };
    private AnimationClock? _spinClock;
    private int _zoom = FlyoutZoom.DefaultPercent;
    private int? _pendingZoom;
    private bool _refreshing, _suppressed, _closed, _mini = true;

    public event Action<int>? ZoomChosen;
    public event Action? RefreshRequested;
    /// The other widget shape was asked for: full from the pill, mini from the full widget.
    public event Action? SwitchRequested;
    public event Action? SettingsRequested;
    public event Action? CloseRequested;
    public event Action? ContextMenuRequested;
    /// Tab or Escape left the tools; true continues forward past the last one.
    public event Action<bool>? FocusLeaving;

    public Button ZoomOutButton { get; }
    public Button ZoomInButton { get; }
    public Button RefreshButton { get; }
    public Button SwitchButton { get; }
    /// Only beside the full widget; the pill keeps these in its right-click menu.
    public Button SettingsButton { get; }
    public Button CloseButton { get; }
    public TextBlock PercentText { get; } = new()
    {
        Width = 32, FontSize = 10.5, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };
    public Grid Surface { get; } = new() { Width = WidgetMiniLayout.TrayWidth, Height = WidgetMiniLayout.Height };
    public bool IsOpen => _popup.IsOpen;
    public WidgetTraySide Side { get; private set; }
    private bool Beside => Side is WidgetTraySide.Left or WidgetTraySide.Right;

    /// True for the moment after a refresh in which every shown account came back healthy.
    public bool IsDone { get; private set; }
    internal bool IsSpinning => _spinClock is not null;

    private Button[] Buttons => _mini ? [ZoomOutButton, ZoomInButton, RefreshButton, SwitchButton]
        : [ZoomOutButton, ZoomInButton, RefreshButton, SwitchButton, SettingsButton, CloseButton];
    private bool HasKeyboard => Surface.IsKeyboardFocusWithin;
    private bool HasPointer => Surface.IsMouseOver || _owner.IsMouseOver;

    public WidgetTray(Window owner, Style buttonStyle, Func<WidgetTraySide, WidgetTraySide> chooseSide)
    {
        _owner = owner;
        _chooseSide = chooseSide;
        ZoomOutButton = MakeButton(buttonStyle, Geometry.Parse("M3.5,8 L12.5,8"));
        ZoomInButton = MakeButton(buttonStyle, Geometry.Parse("M3.5,8 L12.5,8 M8,3.5 L8,12.5"));
        RefreshButton = MakeButton(buttonStyle, RefreshIcon);
        SwitchButton = MakeButton(buttonStyle, GrowIcon);
        SettingsButton = MakeButton(buttonStyle, "\uE713");
        CloseButton = MakeButton(buttonStyle, "\uE711");
        var icon = (Path)RefreshButton.Content;
        icon.RenderTransformOrigin = new Point(0.5, 0.5);
        icon.RenderTransform = _spin;

        _ground.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        _ground.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        PercentText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var divider = new Border { Width = 1, Height = 14 };
        divider.SetResourceReference(Border.BackgroundProperty, "LineBrush");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 1, 4, 1) };
        foreach (var part in new UIElement[] { ZoomOutButton, PercentText, ZoomInButton, divider, RefreshButton, SwitchButton, SettingsButton, CloseButton })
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
        SwitchButton.Click += (_, _) => Leave(SwitchRequested);
        SettingsButton.Click += (_, _) => Leave(SettingsRequested);
        CloseButton.Click += (_, _) => Leave(CloseRequested);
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
            SetFocusable(false);
            RequestHide();
        };
        _openTimer.Tick += (_, _) => { _openTimer.Stop(); Show(); };
        _closeTimer.Tick += (_, _) => { _closeTimer.Stop(); if (!HasPointer && !HasKeyboard) HideNow(); };
        _zoomTimer.Tick += (_, _) => FlushZoom();
        _doneTimer.Tick += (_, _) => ShowDone(false);
        SetMini(true);
    }

    private void SetFocusable(bool focusable)
    {
        foreach (var button in Buttons) button.Focusable = focusable;
    }

    private void Leave(Action? request)
    {
        HideNow();
        request?.Invoke();
    }

    /// Which widget the tools belong to. The pill has room beside it; the full widget does not.
    public void SetMini(bool mini)
    {
        if (_mini != mini) HideNow();
        _mini = mini;
        ((Path)SwitchButton.Content).Data = mini ? GrowIcon : ShrinkIcon;
        SettingsButton.Visibility = CloseButton.Visibility = mini ? Visibility.Collapsed : Visibility.Visible;
        Surface.Width = mini ? WidgetMiniLayout.TrayWidth : WidgetMiniLayout.FullTrayWidth;
        UpdateLabels();
    }

    // The gear and the cross are the icon font's, as in the popup's footer.
    private static Button MakeButton(Style style, string glyph)
    {
        var icon = new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 12 };
        var button = new Button { Style = style, Width = 26, Height = 26, Margin = default, Content = icon, Focusable = false };
        icon.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Button.Foreground)) { Source = button });
        return button;
    }

    private static Button MakeButton(Style style, Geometry data)
    {
        var icon = new Path
        {
            Width = 16, Height = 16, Data = data, StrokeThickness = 1.4,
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
        var gap = popup.Height * WidgetMiniLayout.TrayGap / WidgetMiniLayout.Height;
        return [new(Side switch
        {
            WidgetTraySide.Left => new Point(-popup.Width - gap, 0),
            WidgetTraySide.Right => new Point(target.Width + gap, 0),
            WidgetTraySide.Above => new Point(target.Width - popup.Width, -popup.Height - gap),
            _ => new Point(target.Width - popup.Width, target.Height + gap)
        }, PopupPrimaryAxis.None)];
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
        Side = _chooseSide(_mini ? WidgetTraySide.Left : WidgetTraySide.Above);
        _popup.IsOpen = true;
        UpdateSpin();
        if (!WidgetMotion.Animates) return;
        var time = TimeSpan.FromSeconds(0.18);
        Surface.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, time) { FillBehavior = FillBehavior.Stop });
        _slide.BeginAnimation(Beside ? TranslateTransform.XProperty : TranslateTransform.YProperty,
            new DoubleAnimation(Side is WidgetTraySide.Left or WidgetTraySide.Above ? 10 : -10, 0, time)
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
        ShowDone(false);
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
        SetFocusable(true);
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

    /// <param name="healthy">Every shown account came back without a warning.</param>
    public void SetRefreshing(bool refreshing, bool healthy = false)
    {
        if (_refreshing == refreshing) return;
        _refreshing = refreshing;
        UpdateLabels();
        UpdateSpin();
        ShowDone(!_mini && !refreshing && healthy && _popup.IsOpen);
    }

    // A failed account keeps its own warning icon, so the check never contradicts it.
    private void ShowDone(bool done)
    {
        _doneTimer.Stop();
        if (IsDone == done) return;
        IsDone = done;
        var icon = (Path)RefreshButton.Content;
        icon.Data = done ? DoneIcon : RefreshIcon;
        if (done && !SystemParameters.HighContrast) icon.SetResourceReference(Shape.StrokeProperty, "OkBrush");
        else icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding(nameof(Button.Foreground)) { Source = RefreshButton });
        if (done) _doneTimer.Start();
    }

    private void UpdateSpin()
    {
        if (_refreshing && _popup.IsOpen && WidgetMotion.Animates)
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
        PercentText.ToolTip = UiText.ZoomSizeHint(shown);
        AutomationProperties.SetName(PercentText, UiText.ZoomSizeHint(shown));
        ZoomOutButton.IsEnabled = shown > FlyoutZoom.MinPercent;
        ZoomInButton.IsEnabled = shown < FlyoutZoom.MaxPercent;
        Label(ZoomOutButton, UiText.ZoomOutHint(shown));
        Label(ZoomInButton, UiText.ZoomInHint(shown));
        Label(RefreshButton, _refreshing ? UiText.CodexRefreshing : UiText.RefreshAll);
        Label(SwitchButton, _mini ? UiText.T("Switch to the full widget", "큰 위젯으로 바꾸기")
            : UiText.T("Switch to the mini widget", "미니 위젯으로 바꾸기"));
        Label(SettingsButton, UiText.Settings);
        Label(CloseButton, UiText.T("Close widget", "위젯 닫기"));
    }

    private static void Label(Button button, string text)
    {
        button.ToolTip = text;
        AutomationProperties.SetName(button, text);
    }
}
