using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;

namespace CycleArc.UI;

/// <summary>Short, one-off movements shared by the full and mini widgets.</summary>
internal static class WidgetMotion
{
    /// Client-area animation is Windows' own "Animation effects" switch.
    public static bool Animates => SystemParameters.ClientAreaAnimation;

    /// <summary>
    /// The base value is always the destination: when the animation ends, or a rebind arrives in
    /// the middle of it, the property is already where it belongs.
    /// </summary>
    public static void Move(FrameworkElement target, DependencyProperty property, double to, TimeSpan duration, bool animate)
    {
        var from = (double)target.GetValue(property);
        target.SetValue(property, to);
        // A movement still under way would keep covering the new value until its own end.
        target.BeginAnimation(property, null);
        if (!animate || from == to) return;
        target.BeginAnimation(property, new DoubleAnimation(from, to, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        });
    }
}

/// <summary>
/// The full widget's refresh glyph: it turns while the shared refresh runs and becomes a check
/// for a moment when every shown account came back healthy. A failed account keeps its own
/// warning icon instead, so the check never contradicts it.
/// </summary>
internal sealed class WidgetRefreshMotion
{
    private const string RefreshGlyph = "\uE72C";
    private const string DoneGlyph = "\uE73E";
    private readonly Button _button;
    private readonly TextBlock _glyph;
    private readonly BindingBase _foreground;
    private readonly RotateTransform _spin = new();
    private readonly DispatcherTimer _doneTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private AnimationClock? _clock;
    private bool _refreshing;

    public event Action? Changed;
    public bool IsDone { get; private set; }
    /// Refreshing or confirming: the button is saying something and should be easy to see.
    public bool IsActive => _refreshing || IsDone;
    internal bool IsSpinning => _clock is not null;

    public WidgetRefreshMotion(Button button, TextBlock glyph)
    {
        _button = button;
        _glyph = glyph;
        _foreground = BindingOperations.GetBindingBase(glyph, TextBlock.ForegroundProperty);
        glyph.RenderTransform = _spin;
        glyph.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        _doneTimer.Tick += (_, _) => ShowDone(false);
        // Hidden with the widget, or behind the mini one: nothing keeps turning off screen.
        button.IsVisibleChanged += (_, _) =>
        {
            if (!button.IsVisible) ShowDone(false);
            UpdateSpin();
        };
    }

    public void Set(bool refreshing, bool healthy)
    {
        if (_refreshing == refreshing) return;
        _refreshing = refreshing;
        // A disabled button fades; while it is the one showing progress it stays readable.
        if (refreshing && WidgetMotion.Animates) _button.Opacity = 1;
        else _button.ClearValue(UIElement.OpacityProperty);
        UpdateSpin();
        ShowDone(!refreshing && healthy && _button.IsVisible);
    }

    private void ShowDone(bool done)
    {
        _doneTimer.Stop();
        IsDone = done;
        _glyph.Text = done ? DoneGlyph : RefreshGlyph;
        if (done && !SystemParameters.HighContrast) _glyph.SetResourceReference(TextBlock.ForegroundProperty, "OkBrush");
        else _glyph.SetBinding(TextBlock.ForegroundProperty, _foreground);
        if (done) _doneTimer.Start();
        Changed?.Invoke();
    }

    private void UpdateSpin()
    {
        if (_refreshing && _button.IsVisible && WidgetMotion.Animates)
        {
            if (_clock is not null) return;
            _clock = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever }.CreateClock();
            _spin.ApplyAnimationClock(RotateTransform.AngleProperty, _clock);
        }
        else if (_clock is not null)
        {
            FlyoutWindow.StopClock(ref _clock);
            _spin.ApplyAnimationClock(RotateTransform.AngleProperty, null);
        }
    }
}
