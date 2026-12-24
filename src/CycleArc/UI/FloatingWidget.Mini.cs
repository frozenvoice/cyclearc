using System.Windows.Input;
using CycleArc.Codex;

namespace CycleArc.UI;

public partial class FloatingWidget
{
    /// <summary>The shown account was clicked: open its details, or close them if they are open.</summary>
    public event Action? FlyoutToggleRequested;
    /// <summary>A double-click ended: an open popup takes the keyboard back; nothing opens or closes.</summary>
    public event Action? FlyoutFocusRequested;
    public event Action? FullWidgetRequested;
    public event Action? MiniWidgetRequested;

    private bool _mini;
    private IReadOnlyList<WidgetAccountModel> _models = [];
    private WidgetTray _tray = null!;
    private WidgetSwitchFade _switchFade = null!;

    /// <summary>The pill is on screen. Without an account the full layout keeps its connect message.</summary>
    public bool IsMini => _mini && _models.Count > 0;
    public WidgetMiniView MiniView => MiniPanel;
    public WidgetTray Tray => _tray;

    private (double Width, double Height) MiniSize() =>
        (WidgetMiniLayout.Width(_models.Count) * ZoomScale, WidgetMiniLayout.Height * ZoomScale);

    private void InitializeMini()
    {
        _switchFade = new WidgetSwitchFade(this, WidgetRoot);
        MiniPanel.Activated += id => ActivateAccount(id);
        _tray = CreateTray();
        MouseEnter += (_, _) => { if (_drag is null) _tray.RequestShow(); };
        MouseLeave += (_, _) => _tray.RequestHide();
        WidgetRoot.GotKeyboardFocus += (_, _) =>
        {
            if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) _tray.RequestShow();
        };
        WidgetRoot.LostKeyboardFocus += (_, _) => { if (!IsMouseOver) _tray.RequestHide(); };
        IsVisibleChanged += (_, _) => { if (!IsVisible) _tray.HideNow(); };
        // Before Closed, so a size chosen in the last moment is still saved through this widget.
        Closing += (_, _) => _tray.Close();
    }

    private void ApplyMini(bool mini)
    {
        if (_mini == mini) return;
        // Without an account both settings show the same connect message.
        if (_models.Count > 0) _switchFade.Begin();
        var keyboard = IsKeyboardFocusWithin;
        _mini = mini;
        // The module grid may have been built for another account count while the pill was shown.
        _shape = (-1, -1, -1);
        ShowMini();
        // The focused button has just been hidden; keep the keyboard on this widget.
        if (keyboard && IsMini) MiniPanel.Segments.FirstOrDefault(segment => segment.Model?.IsExpanded == true)?.Focus();
    }

    private WidgetTray CreateTray()
    {
        var tray = new WidgetTray(this, (Style)FindResource("WidgetIconButton"), ChooseTraySide);
        tray.ZoomChosen += percent => SetZoom(percent);
        tray.RefreshRequested += () => RefreshRequested?.Invoke();
        tray.SwitchRequested += () => (IsMini ? FullWidgetRequested : MiniWidgetRequested)?.Invoke();
        // Hides the widget surface only. Turning the setting off is the app's job; this never exits.
        tray.CloseRequested += () => CloseRequested?.Invoke();
        tray.SettingsRequested += () => SettingsRequested?.Invoke();
        tray.ContextMenuRequested += () => ContextMenuRequested?.Invoke();
        tray.FocusLeaving += forward =>
        {
            var stops = AccountStops;
            if (stops.Count == 0) Focus();
            else stops[forward ? 0 : ^1].Focus();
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
        WidgetBackdrop.CornerRadius = new CornerRadius(mini ? WidgetMiniLayout.Height / 2 : 20);
        _tray.SetMini(mini);
        // Without an account there is nothing for the pill to show.
        _tray.SwitchButton.IsEnabled = _models.Count > 0;
    }

    private IReadOnlyList<FrameworkElement> AccountStops => IsMini ? MiniPanel.Segments : _modules;

    private WidgetTraySide ChooseTraySide(WidgetTraySide preferred) => !IsMini
        ? WidgetMiniLayout.FullTraySide(Top, ArrangedSize().Height, ZoomScale, CurrentWorkArea(_workAreas))
        : WidgetMiniLayout.TraySide(Left, MiniSize().Width, ZoomScale, CurrentWorkArea(_workAreas), preferred);

    // The account already shown opens and closes its details. Another one becomes the shown account
    // on every surface, reusing the existing selection without a login or a request; an open popup
    // follows it. The full widget also opens its details, the pill only switches.
    // Returns whether the popup was asked to open or close.
    private bool ActivateAccount(string profileId)
    {
        if (_closed || _models.FirstOrDefault(model => model.ProfileId == profileId) is not { } model) return false;
        if (model.IsSelected) { FlyoutToggleRequested?.Invoke(); return true; }
        var mini = IsMini;
        AccountSelected?.Invoke(profileId);
        if (mini) return false;
        FlyoutRequested?.Invoke();
        return true;
    }

    private void ClosePreviews()
    {
        foreach (var segment in MiniPanel.Segments) segment.Preview.Close();
    }

    // Tab continues from the accounts into the tools, which live in their own popup.
    private bool TryMoveIntoTray(Key key, ModifierKeys modifiers)
    {
        if (key != Key.Tab || modifiers is not (ModifierKeys.None or ModifierKeys.Shift)) return false;
        var back = modifiers == ModifierKeys.Shift;
        var stops = AccountStops;
        return (stops.Count == 0 || stops[back ? 0 : ^1].IsKeyboardFocused) && _tray.TakeFocus(last: back);
    }
}
