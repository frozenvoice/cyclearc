using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CycleArc.Codex;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace CycleArc.UI;

/// <summary>
/// The mini widget's pill: the selected account expanded, every other account as a small ring in
/// account-management order. Segments are rebound in place, so a switch animates between two
/// widths whose sum is constant and the window never resizes for it.
/// </summary>
public sealed class WidgetMiniView : Border
{
    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal };
    private readonly List<WidgetMiniSegment> _segments = [];
    private readonly DispatcherTimer _doneTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private bool _refreshing;

    /// Keyboard or accessibility activation. Pointer clicks go through the widget's drag gesture.
    public event Action<string>? Activated;

    public IReadOnlyList<WidgetMiniSegment> Segments => _segments;

    public WidgetMiniView()
    {
        Tag = "WidgetMini";
        Height = WidgetMiniLayout.Height;
        // The shared backdrop draws the border; this keeps its room and takes clicks and drags.
        Padding = new Thickness(5, 1, 5, 1);
        Background = System.Windows.Media.Brushes.Transparent;
        ClipToBounds = true;
        Child = _row;
        _doneTimer.Tick += (_, _) => ShowDone(false);
        Unloaded += (_, _) => ShowDone(false);
    }

    public void Bind(IReadOnlyList<WidgetMiniModel> models)
    {
        Width = WidgetMiniLayout.Width(models.Count);
        while (_segments.Count < models.Count)
        {
            var segment = new WidgetMiniSegment(_segments.Count);
            segment.Activated += () => Activated?.Invoke(segment.ProfileId);
            _segments.Add(segment);
            _row.Children.Add(segment);
        }
        while (_segments.Count > models.Count)
        {
            _segments.RemoveAt(_segments.Count - 1);
            _row.Children.RemoveAt(_row.Children.Count - 1);
        }
        for (var i = 0; i < models.Count; i++) _segments[i].Bind(models[i], _refreshing);
    }

    /// <summary>
    /// Follows the shared refresh. Its end is confirmed only on an account whose own state is
    /// healthy; a failed one keeps its last numbers and its warning instead.
    /// </summary>
    public void SetRefreshing(bool refreshing)
    {
        if (_refreshing == refreshing) return;
        _refreshing = refreshing;
        foreach (var segment in _segments) segment.SetRefreshing(refreshing);
        ShowDone(!refreshing && IsVisible);
    }

    private void ShowDone(bool done)
    {
        _doneTimer.Stop();
        foreach (var segment in _segments) segment.SetDone(done);
        if (done) _doneTimer.Start();
    }
}

/// <summary>One account in the pill, either expanded or its ring alone.</summary>
public sealed class WidgetMiniSegment : Border
{
    private static readonly TimeSpan SwitchTime = TimeSpan.FromSeconds(0.28);
    private static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(0.18);
    private const double InnerHeight = WidgetMiniLayout.Height - 2;

    private readonly WidgetMiniMark _mark = new();
    private readonly System.Windows.Shapes.Path _spinner = new()
    {
        // About a quarter turn, just outside the ring.
        Data = Geometry.Parse("M12,1.7 A10.3,10.3 0 0 1 22.3,12"),
        StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center,
        RenderTransformOrigin = new Point(0.5, 0.5), Visibility = Visibility.Collapsed
    };
    private readonly RotateTransform _spin = new();
    private readonly System.Windows.Shapes.Ellipse _ping = new()
    {
        Width = WidgetMiniLayout.CollapsedRing, Height = WidgetMiniLayout.CollapsedRing, StrokeThickness = 1.5, Opacity = 0, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        RenderTransformOrigin = new Point(0.5, 0.5)
    };
    private readonly ScaleTransform _pingScale = new();
    private readonly System.Windows.Shapes.Path _warning = new()
    {
        Data = Geometry.Parse("M6.5,1 L12,11 L1,11 Z M6.5,4.6 L6.5,7.4 M6.5,8.9 L6.5,9.5"),
        Width = 11, Height = 10, Stretch = Stretch.Uniform, StrokeThickness = 1.1, StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(0, 0, 0, 2), Visibility = Visibility.Collapsed
    };
    private readonly MiniTextRow _text;
    private readonly int _index;
    private readonly WidgetMiniPreview _preview;
    private AnimationClock? _spinClock, _breatheClock;
    private bool _refreshing, _done, _spacePressed, _showsFocus;

    public event Action? Activated;
    public WidgetMiniModel? Model { get; private set; }
    public string ProfileId => Model?.ProfileId ?? "";
    public TextBlock NameText { get; } = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
    public TextBlock ValueText { get; } = new() { FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(5, 0, 0, 0) };
    public TextBlock SlotText { get; } = new() { FontSize = 10, Margin = new Thickness(5, 0, 0, 0) };
    internal WidgetMiniMark Mark => _mark;
    internal FrameworkElement Spinner => _spinner;
    internal FrameworkElement Warning => _warning;
    internal FrameworkElement TextArea => _text;
    internal bool IsPinging { get; private set; }
    internal WidgetMiniPreview Preview => _preview;

    public WidgetMiniSegment(int index)
    {
        _index = index;
        Height = InnerHeight;
        CornerRadius = new CornerRadius(InnerHeight / 2);
        BorderThickness = new Thickness(1);
        BorderBrush = System.Windows.Media.Brushes.Transparent;
        Background = System.Windows.Media.Brushes.Transparent;
        ClipToBounds = true;
        Focusable = true;
        FocusVisualStyle = null;
        Cursor = System.Windows.Input.Cursors.Hand;
        KeyboardNavigation.SetIsTabStop(this, true);

        _spinner.RenderTransform = _spin;
        _spinner.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextBrush");
        _ping.RenderTransform = _pingScale;
        _warning.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "StaleBrush");
        _warning.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "BgBrush");
        NameText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var cell = new Grid { Width = WidgetMiniLayout.DotWidth, Height = InnerHeight };
        cell.Children.Add(_mark);
        cell.Children.Add(_spinner);
        cell.Children.Add(_ping);
        cell.Children.Add(_warning);
        _text = new MiniTextRow(NameText, ValueText, SlotText)
        {
            Width = WidgetMiniLayout.ExpandedWidth - WidgetMiniLayout.DotWidth, Height = InnerHeight
        };
        // A canvas keeps the text at its full width while the segment is still opening. It starts
        // under the focus border, so focusing an account never shifts its content.
        var body = new Canvas { Margin = new Thickness(-1) };
        Canvas.SetLeft(_text, WidgetMiniLayout.DotWidth);
        body.Children.Add(cell);
        body.Children.Add(_text);
        Child = body;

        _preview = new WidgetMiniPreview(this);
        ToolTip = _preview.Tip;
        ToolTipService.SetInitialShowDelay(this, WidgetMiniPreview.OpenDelay);

        Loaded += (_, _) => UpdateActivity();
        IsVisibleChanged += (_, _) =>
        {
            UpdateActivity();
            if (!IsVisible) _preview.Close();
        };
        Unloaded += (_, _) => UpdateActivity();
    }

    public void Bind(WidgetMiniModel model, bool refreshing)
    {
        var previous = Model;
        Model = model;
        if (previous?.ProfileId != model.ProfileId) _spacePressed = false;
        // Another account taking this slot, a first bind and a hidden widget all land directly.
        var animate = previous is not null && previous.ProfileId == model.ProfileId
            && previous.IsExpanded != model.IsExpanded && IsVisible && WidgetMotion.Animates;
        _refreshing = refreshing;
        NameText.Text = model.Name;
        ValueText.Text = model.ShownText;
        ValueText.SetResourceReference(TextBlock.ForegroundProperty, model.IsExhausted ? "DangerBrush" : "TextBrush");
        ApplySlot();

        _mark.Bind(model);
        _ping.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, model.DotBrushKey);
        _warning.Visibility = model.IsExpanded && model.IsWarning ? Visibility.Visible : Visibility.Collapsed;
        // Both widths share one duration and easing, so their sum stays constant.
        WidgetMotion.Move(this, WidthProperty, model.IsExpanded ? WidgetMiniLayout.ExpandedWidth : WidgetMiniLayout.DotWidth, SwitchTime, animate);
        WidgetMotion.Move(_mark, WidgetMiniMark.OpenProperty, model.IsExpanded ? 1 : 0, SwitchTime, animate);
        WidgetMotion.Move(_text, OpacityProperty, model.IsExpanded ? 1 : 0, FadeTime, animate);

        // The ring shows one limit; the same preview lists them all, open or not.
        // A switch closes it, because it was opened for the other state.
        if (previous is not null && previous.IsExpanded != model.IsExpanded) _preview.Close();
        _preview.Bind(model);
        AutomationProperties.SetName(this, model.AccessibleName);
        AutomationProperties.SetHelpText(this, model.IsExpanded
            ? UiText.T("Press Enter or Space to open or close account details.", "Enter 또는 Space를 눌러 계정 상세를 열거나 닫습니다.")
            : UiText.T("Press Enter or Space to show this account.", "Enter 또는 Space를 눌러 이 계정을 표시합니다."));
        if (model.WorsenedFrom(previous)) Ping();
        UpdateActivity();
    }

    public void SetRefreshing(bool refreshing)
    {
        _refreshing = refreshing;
        UpdateActivity();
    }

    public void SetDone(bool done)
    {
        _done = done;
        ApplySlot();
    }

    private void ApplySlot()
    {
        if (Model is not { } model) return;
        var done = _done && model.IsAvailable && !model.IsWarning;
        SlotText.Text = done ? UiText.T("Done", "완료")
            : model.RunsOutEarly ? WidgetPeriodLine.PaceMark + model.ResetText : model.ResetText;
        SlotText.SetResourceReference(TextBlock.ForegroundProperty,
            done ? "OkBrush" : model.IsExhausted ? "DangerBrush" : model.RunsOutEarly ? "NearLimitTextBrush" : "MutedBrush");
    }

    /// <summary>
    /// Repeating clocks run only while a refresh is on and the pill is on screen. Without
    /// animation the same state stays readable as a still arc and dimmed rings.
    /// </summary>
    private void UpdateActivity()
    {
        var active = Model is not null && (_refreshing || Model.IsRefreshing);
        var expanded = Model?.IsExpanded == true;
        var moving = active && IsLoaded && IsVisible && WidgetMotion.Animates;
        _spinner.Visibility = active && expanded ? Visibility.Visible : Visibility.Collapsed;
        if (moving && expanded)
        {
            if (_spinClock is null)
            {
                _spinClock = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever }.CreateClock();
                _spin.ApplyAnimationClock(RotateTransform.AngleProperty, _spinClock);
            }
        }
        else if (_spinClock is not null)
        {
            FlyoutWindow.StopClock(ref _spinClock);
            _spin.ApplyAnimationClock(RotateTransform.AngleProperty, null);
        }

        if (moving && !expanded)
        {
            if (_breatheClock is null)
            {
                _breatheClock = new DoubleAnimation(1, 0.35, TimeSpan.FromSeconds(0.9))
                {
                    BeginTime = TimeSpan.FromSeconds(0.2 * _index), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever
                }.CreateClock();
                _mark.ApplyAnimationClock(OpacityProperty, _breatheClock);
            }
        }
        else if (_breatheClock is not null)
        {
            FlyoutWindow.StopClock(ref _breatheClock);
            _mark.ApplyAnimationClock(OpacityProperty, null);
        }
        _mark.Opacity = active && !expanded && !WidgetMotion.Animates ? 0.6 : 1;
    }

    // An account that became more urgent asks for a look three times; it never takes the pill over.
    private void Ping()
    {
        if (!IsVisible || !WidgetMotion.Animates) return;
        var length = TimeSpan.FromSeconds(1.1);
        var repeat = new RepeatBehavior(3);
        var fade = new DoubleAnimation(0.9, 0, length) { RepeatBehavior = repeat, FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => IsPinging = false;
        IsPinging = true;
        var grow = new DoubleAnimation(0.8, 1.7, length) { RepeatBehavior = repeat, FillBehavior = FillBehavior.Stop };
        _pingScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        _pingScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        _ping.BeginAnimation(OpacityProperty, fade);
    }

    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        ApplySurface();
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ApplySurface();
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        _showsFocus = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        ApplySurface();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        _spacePressed = false;
        base.OnLostKeyboardFocus(e);
        ApplySurface();
    }

    /// <summary>Takes the keyboard after a click. The outline is only for somebody using the keyboard.</summary>
    internal void FocusByPointer()
    {
        Focus();
        _showsFocus = false;
        ApplySurface();
    }

    private void ApplySurface()
    {
        if (IsMouseOver) SetResourceReference(BackgroundProperty, "WidgetModuleHoverBrush");
        else Background = System.Windows.Media.Brushes.Transparent;
        if (IsKeyboardFocused && _showsFocus) SetResourceReference(BorderBrushProperty,
            SystemParameters.HighContrast ? System.Windows.SystemColors.HighlightBrushKey : "AccentBrush");
        else BorderBrush = System.Windows.Media.Brushes.Transparent;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Keyboard.Modifiers != ModifierKeys.None || e.Key is not (Key.Enter or Key.Space)) return;
        e.Handled = true;
        _showsFocus = true;
        ApplySurface();
        if (e.IsRepeat) return;
        if (e.Key == Key.Enter) Activate();
        else _spacePressed = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key != Key.Space || !_spacePressed) return;
        _spacePressed = false;
        e.Handled = true;
        if (Keyboard.Modifiers == ModifierKeys.None) Activate();
    }

    private void Activate()
    {
        if (IsEnabled && IsVisible && ProfileId.Length > 0) Activated?.Invoke();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(WidgetMiniSegment owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider
    {
        protected override string GetClassNameCore() => nameof(WidgetMiniSegment);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Invoke ? this : base.GetPattern(patternInterface);
        public void Invoke()
        {
            if (!owner.IsEnabled) throw new ElementNotEnabledException();
            var requested = owner.ProfileId;
            owner.Dispatcher.BeginInvoke(new Action(() => { if (owner.ProfileId == requested) owner.Activate(); }));
        }
    }

    /// Name, number and reset time on one line. Only the name gives way; the others are never trimmed.
    private sealed class MiniTextRow : System.Windows.Controls.Panel
    {
        public MiniTextRow(params TextBlock[] parts)
        {
            foreach (var part in parts) Children.Add(part);
        }

        protected override Size MeasureOverride(Size available)
        {
            var used = 0d;
            for (var i = 1; i < InternalChildren.Count; i++)
            {
                InternalChildren[i].Measure(new Size(double.PositiveInfinity, available.Height));
                used += InternalChildren[i].DesiredSize.Width;
            }
            InternalChildren[0].Measure(new Size(Math.Max(0, available.Width - used), available.Height));
            return new Size(0, 0); // Width and Height are fixed by the segment.
        }

        protected override Size ArrangeOverride(Size final)
        {
            var x = 0d;
            foreach (UIElement child in InternalChildren)
            {
                var size = child.DesiredSize;
                child.Arrange(new Rect(x, (final.Height - size.Height) / 2, size.Width, size.Height));
                x += size.Width;
            }
            return final;
        }
    }
}
