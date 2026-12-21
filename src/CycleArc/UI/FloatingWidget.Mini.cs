using System.Windows.Input;
using CycleArc.Codex;

namespace CycleArc.UI;

public partial class FloatingWidget
{
    /// <summary>The expanded account was clicked: open its details, or close them if they are open.</summary>
    public event Action? FlyoutToggleRequested;
    public event Action? FullWidgetRequested;
    public event Action? MiniWidgetRequested;

    private bool _mini;
    private IReadOnlyList<WidgetAccountModel> _models = [];
    private WidgetMiniTray? _tray;
    private WidgetSwitchFade _switchFade = null!;

    /// <summary>The pill is on screen. Without an account the full layout keeps its connect message.</summary>
    public bool IsMini => _mini && _models.Count > 0;
    public WidgetMiniView MiniView => MiniPanel;
    public WidgetMiniTray? MiniTray => _tray;

    private (double Width, double Height) MiniSize() =>
        (WidgetMiniLayout.Width(_models.Count) * ZoomScale, WidgetMiniLayout.Height * ZoomScale);

    private void InitializeMini()
    {
        _switchFade = new WidgetSwitchFade(this, WidgetRoot);
        MiniPanel.Activated += ActivateMini;
        MouseEnter += (_, _) => { if (IsMini && _drag is null) _tray?.RequestShow(); };
        MouseLeave += (_, _) => _tray?.RequestHide();
        MiniPanel.GotKeyboardFocus += (_, _) =>
        {
            if (IsMini && InputManager.Current.MostRecentInputDevice is KeyboardDevice) _tray?.RequestShow();
        };
        MiniPanel.LostKeyboardFocus += (_, _) => { if (!IsMouseOver) _tray?.RequestHide(); };
        IsVisibleChanged += (_, _) => { if (!IsVisible) _tray?.HideNow(); };
        // Before Closed, so a size chosen in the last moment is still saved through this widget.
        Closing += (_, _) => _tray?.Close();
    }

    private void ApplyMini(bool mini)
    {
        if (_mini == mini) return;
        // Without an account both settings show the same connect message.
        if (_models.Count > 0) _switchFade.Begin();
        var keyboard = IsKeyboardFocusWithin;
        _mini = mini;
        if (mini)
        {
            _tray ??= CreateTray();
            _tray.SetZoom(ZoomPercent);
            _tray.SetRefreshing(!WidgetRefreshButton.IsEnabled);
            _tray.SetGroundOpacity(WidgetBackdrop.Opacity);
        }
        // The module grid may have been built for another account count while the pill was shown.
        _shape = (-1, -1, -1);
        ShowMini();
        // The focused button has just been hidden; keep the keyboard on this widget.
        if (keyboard && IsMini) MiniPanel.Segments.FirstOrDefault(segment => segment.Model?.IsExpanded == true)?.Focus();
    }

    private WidgetMiniTray CreateTray()
    {
        var tray = new WidgetMiniTray(this, (Style)FindResource("WidgetIconButton"), ChooseTraySide);
        tray.ZoomChosen += percent => SetZoom(percent);
        tray.RefreshRequested += () => RefreshRequested?.Invoke();
        tray.FullWidgetRequested += () => FullWidgetRequested?.Invoke();
        tray.ContextMenuRequested += () => ContextMenuRequested?.Invoke();
        tray.FocusLeaving += forward =>
        {
            if (MiniPanel.Segments.Count == 0) return;
            (forward ? MiniPanel.Segments[0] : MiniPanel.Segments[^1]).Focus();
        };
        return tray;
    }

    // Rebinds the pill and shows exactly one of the two layouts on the shared ground.
    private void ShowMini()
    {
        var mini = IsMini;
        if (mini) MiniPanel.Bind(_models.Select(WidgetMiniModel.From).ToArray());
        MiniPanel.Visibility = mini ? Visibility.Visible : Visibility.Collapsed;
        WidgetPanel.Visibility = mini ? Visibility.Collapsed : Visibility.Visible;
        WidgetBackdrop.CornerRadius = new CornerRadius(mini ? WidgetMiniLayout.Height / 2 : 12);
        if (mini) _tray?.UpdateLabels();
        else _tray?.HideNow();
    }

    private WidgetMiniTraySide ChooseTraySide(WidgetMiniTraySide preferred) =>
        WidgetMiniLayout.TraySide(Left, MiniSize().Width, ZoomScale, CurrentWorkArea(_workAreas), preferred);

    // A dot changes which account every surface shows; an open popup follows it.
    private void ActivateMini(string profileId)
    {
        if (_closed || MiniPanel.Segments.FirstOrDefault(segment => segment.ProfileId == profileId)?.Model is not { } model) return;
        if (model.IsExpanded) FlyoutToggleRequested?.Invoke();
        else AccountSelected?.Invoke(profileId);
    }

    private void ClosePreviews()
    {
        foreach (var segment in MiniPanel.Segments) segment.Preview.Close();
    }

    // Tab continues from the pill into the tools, which live in their own popup.
    private bool TryMoveIntoTray(Key key, ModifierKeys modifiers)
    {
        if (!IsMini || key != Key.Tab || modifiers is not (ModifierKeys.None or ModifierKeys.Shift)) return false;
        var back = modifiers == ModifierKeys.Shift;
        var edge = back ? MiniPanel.Segments[0] : MiniPanel.Segments[^1];
        return edge.IsKeyboardFocused && _tray?.TakeFocus(last: back) == true;
    }
}
