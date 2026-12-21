using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using CycleArc.Codex;
using CycleArc.Providers.Usage;

namespace CycleArc.UI;

public partial class FloatingWidget : Window
{
    public event Action<double, double>? Moved;
    public event Action? FlyoutRequested;
    public event Action? RefreshRequested;
    public event Action? ContextMenuRequested;
    public event Action<string>? AccountSelected;
    public event Action? SettingsRequested;
    public event Action? CloseRequested;

    private WidgetDragSession? _drag;
    private System.Windows.Media.Matrix _dragFromDevice;
    private bool _recoveringPosition;
    private bool _positionReady;
    private bool _applying;
    private bool _restoringPixels;
    private bool _closed;
    private (int X, int Y)? _savedPixels;
    private readonly List<WidgetAccountModuleView> _modules = [];
    private string? _pressedProfileId;
    private (int Count, int Columns, int ZoomPercent) _shape = (-1, -1, -1);
    private IReadOnlyList<ScreenRect>? _workAreas;
    private bool _relayouting;
    private bool _relayoutQueued;
    private bool _sizeApplyPending;
    private (double Width, double Height)? _appliedSize;
    private bool _snapWindowsToScreenEdges = true;
    private bool _dragAnchorsCleared;
    private bool _showMoney, _showResets;
    private bool _compact;
    private WidgetRefreshMotion _refreshMotion = null!;
    private double _toolOpacity = 1;
    // Keeps the muted icons at about 3:1 on the light and dark grounds.
    internal const double RestingToolOpacity = 0.68;
    private double ModuleWidth => _compact ? WidgetGridLayout.CompactModuleWidth : WidgetGridLayout.ModuleWidth;

    /// <summary>The edges currently attached to the widget, persisted by the app.</summary>
    public WindowEdgeAnchors EdgeAnchors { get; private set; }

    public FloatingWidget()
    {
        InitializeComponent();
        InitializeMini();
        InitializeHeaderTools();
        UpdateZoomControls();
        ShowActivated = false;
        // The framework marks this event handled after reading Cursor, hence handledEventsToo.
        AddHandler(Mouse.QueryCursorEvent, new QueryCursorEventHandler(OnQueryCursor), handledEventsToo: true);
        ContentRendered += (_, _) =>
        {
            if (_positionReady) return;
            _positionReady = true;
            RestoreAfterLayout();
        };
        Closed += (_, _) => _closed = true;
        SizeChanged += (_, _) =>
        {
            // Relayout owns recovery for its pass so SizeChanged cannot read a mid-wrap HWND
            // and persist that rectangle. A queued DPI relayout must win over this size event.
            if (_relayouting || _relayoutQueued) return;
            RecoverPosition(_workAreas);
        };
        DpiChanged += (_, _) => QueueRelayout();
        SourceInitialized += (_, _) =>
        {
            if (HwndSource.FromHwnd(new WindowInteropHelper(this).Handle) is { } source)
                source.AddHook(AllowArrangedTrackSize);
        };
    }

    public void CloseWithoutActivation()
    {
        using var activation = new PassiveUpdate();
        Close();
    }

    private sealed class PassiveUpdate : IDisposable
    {
        private static readonly HookCallback Callback = FilterActivation;
        private IntPtr _hook;

        public PassiveUpdate()
        {
            // WPF's nested DPI resize omits NOACTIVATE. Veto activation only on this
            // UI thread during the synchronous widget update, including native creation.
            _hook = SetWindowsHookEx(5, Callback, IntPtr.Zero, GetCurrentThreadId()); // WH_CBT
            if (_hook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        private static IntPtr FilterActivation(int code, IntPtr wParam, IntPtr lParam) =>
            code == 5 ? new IntPtr(1) : CallNextHookEx(IntPtr.Zero, code, wParam, lParam); // HCBT_ACTIVATE

        public void Dispose()
        {
            if (_hook == IntPtr.Zero) return;
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        private delegate IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SetWindowsHookEx(int hook, HookCallback callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
    }

    /// <summary>The layout the last bind produced. Columns, rows and the wrapped size in DIP.</summary>
    public WidgetGridLayout? LastLayout { get; private set; }

    /// <summary>The account modules currently shown, in account-management order.</summary>
    public IReadOnlyList<WidgetAccountModuleView> Modules => _modules;

    /// <summary>
    /// Shows every account the overview says may be displayed, in its existing order, each with
    /// its own ring and every period its provider reported. Rebinding rewrites text in place;
    /// the module grid is rebuilt only when the account count or the column count changes.
    /// </summary>
    public void BindAccounts(IReadOnlyList<CodexAccountView> accounts, string selectedId,
        UsagePeriodPreference preference = UsagePeriodPreference.Auto,
        IReadOnlyList<ScreenRect>? workAreas = null, DateTimeOffset? now = null)
    {
        Title = UiText.WidgetTitle;
        UpdateZoomControls();
        var models = WidgetAccountModel.All(accounts, selectedId, preference, now);
        AccountCountText.Text = UiText.WidgetAccountsConnected(models.Count);
        ToolTip = UiText.ProductName + " · " + AccountCountText.Text;

        EmptyStateText.Text = UiText.T("No account to show. Connect one in Manage accounts.",
            "표시할 계정이 없습니다. 계정 관리에서 연결하세요.");
        EmptyStateText.Visibility = models.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ModuleScroller.Visibility = models.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        EnsureModules(models.Count);
        for (var i = 0; i < models.Count; i++)
        {
            _modules[i].Bind(accounts[i], models[i]);
            _modules[i].BindFinancialSummary(accounts[i].Snapshot, _showMoney, _showResets, now ?? DateTimeOffset.UtcNow);
        }
        _workAreas = workAreas;
        _models = models;
        WidgetMiniButton.IsEnabled = models.Count > 0;
        ShowMini();
        UpdateHeaderTools();
        if (IsMini)
        {
            LastLayout = null;
            ApplyBoundSize();
            return;
        }
        var previous = LastLayout;
        LastLayout = ArrangeModules(models.Count, CurrentWorkArea(_workAreas));
        // A second measure sees DPI-rounded child heights and can move the formula by a
        // pixel even though the status icon did not add a row. Keep the layout already
        // applied when the grid shape is unchanged and the native size still matches.
        if (previous is not null && SameGrid(previous, LastLayout) && ArrangedSizeAlreadyApplied())
            LastLayout = previous;
        ApplyBoundSize();
    }

    private static bool SameGrid(WidgetGridLayout previous, WidgetGridLayout next) =>
        previous.Columns == next.Columns && previous.Rows == next.Rows && previous.Scrolls == next.Scrolls;

    /// <summary>
    /// After a usage bind, the arranged DIP size is applied through the same Relayout path
    /// used for monitor changes. Unchanged numbers skip a native resize and position write.
    /// A drag defers that apply until the pointer is released, on this same window.
    /// </summary>
    private void ApplyBoundSize()
    {
        if (_closed || _relayouting || _applying || !IsLoaded) return;
        if (_drag is not null)
        {
            if (!ArrangedSizeAlreadyApplied()) _sizeApplyPending = true;
            return;
        }
        if (ArrangedSizeAlreadyApplied()) return;
        Relayout();
    }

    private bool ArrangedSizeAlreadyApplied()
    {
        if (_appliedSize is not { } applied) return false;
        var (width, height) = ArrangedSize();
        if (width <= 0 || height <= 0) return false;
        var slack = HairlineSlack() * ZoomScale + 2;
        return Math.Abs(applied.Width - width) <= slack && Math.Abs(applied.Height - height) <= slack;
    }

    private void EnsureModules(int count)
    {
        while (_modules.Count < count)
        {
            var module = new WidgetAccountModuleView();
            module.SetCompact(_compact);
            module.DetailsRequested += () =>
            {
                if (!_closed && _modules.Contains(module)) OpenAccountDetails(module.ProfileId);
            };
            _modules.Add(module);
        }
        if (_modules.Count > count) _modules.RemoveRange(count, _modules.Count - count);
    }

    private void OpenAccountDetails(string profileId)
    {
        AccountSelected?.Invoke(profileId);
        FlyoutRequested?.Invoke();
    }


    private void BuildGrid(int count, int columns)
    {
        ModuleHost.Children.Clear();
        ModuleHost.ColumnDefinitions.Clear();
        ModuleHost.RowDefinitions.Clear();
        if (count == 0) return;
        var rows = (int)Math.Ceiling(count / (double)columns);
        for (var column = 0; column < columns; column++)
        {
            if (column > 0) ModuleHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ModuleHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }
        for (var row = 0; row < rows; row++)
        {
            if (row > 0) ModuleHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ModuleHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        // Reading order stays account order: left to right, then down to the next row.
        for (var index = 0; index < count; index++)
        {
            var column = index % columns;
            var row = index / columns;
            var module = _modules[index];
            Grid.SetColumn(module, column * 2);
            Grid.SetRow(module, row * 2);
            ModuleHost.Children.Add(module);
            if (column > 0) ModuleHost.Children.Add(Separator(vertical: true, (column * 2) - 1, row * 2, 1));
        }
        for (var row = 1; row < rows; row++)
            ModuleHost.Children.Add(Separator(vertical: false, 0, (row * 2) - 1, ModuleHost.ColumnDefinitions.Count));
    }

    private static Border Separator(bool vertical, int column, int row, int span)
    {
        var line = new Border
        {
            Tag = vertical ? "WidgetModuleSeparator" : "WidgetRowSeparator",
            Width = vertical ? WidgetGridLayout.SeparatorThickness : double.NaN,
            Height = vertical ? double.NaN : WidgetGridLayout.SeparatorThickness,
            // A row separator must measure exactly its own thickness, or the rendered grid grows
            // past the height the layout reserved for it. The modules' own padding is the gap.
            Margin = vertical ? new Thickness(0, 6, 0, 6) : new Thickness(6, 0, 6, 0),
            HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Stretch,
            VerticalAlignment = vertical ? VerticalAlignment.Stretch : VerticalAlignment.Center
        };
        line.SetResourceReference(BackgroundProperty, "LineBrush");
        Grid.SetColumn(line, column);
        Grid.SetRow(line, row);
        Grid.SetColumnSpan(line, span);
        return line;
    }

    /// <summary>
    /// This widget's own scale. Independent of the detail flyout: the two share
    /// <see cref="FlyoutZoom"/>'s arithmetic and nothing else, so neither can move the other.
    /// </summary>
    public int ZoomPercent { get; private set; } = FlyoutZoom.DefaultPercent;

    public event Action<int>? ZoomChanged;

    public double ZoomScale => ZoomPercent / 100d;
    // The saved widget opacity, applied to the background layer only.
    public double BackgroundOpacity => WidgetBackdrop.Opacity;

    /// <summary>
    /// Applies a scale to the panel through a LayoutTransform, so measure, arrange, hit-testing
    /// and the native window size all follow it. A render-only transform would leave the window
    /// and its click targets at the old size.
    /// </summary>
    public void SetZoom(int percent, bool notify = true)
    {
        var next = FlyoutZoom.Normalize(percent);
        var changed = next != ZoomPercent;
        ZoomPercent = next;
        WidgetScale.ScaleX = WidgetScale.ScaleY = ZoomScale;
        UpdateZoomControls();
        _tray?.SetZoom(ZoomPercent);
        // The grid is measured unscaled, so a changed scale changes how many modules fit even
        // when the account count has not: relayout rather than trusting the shape cache.
        if (changed)
        {
            Relayout();
            _tray?.Reposition();
        }
        if (changed && notify) ZoomChanged?.Invoke(ZoomPercent);
    }

    private void UpdateZoomControls()
    {
        WidgetZoomPercentText.Text = $"{ZoomPercent}%";
        var sizeHint = UiText.ZoomSizeHint(ZoomPercent);
        WidgetZoomPercentText.ToolTip = sizeHint;
        System.Windows.Automation.AutomationProperties.SetName(WidgetZoomPercentText, sizeHint);
        WidgetZoomOutButton.IsEnabled = ZoomPercent > FlyoutZoom.MinPercent;
        WidgetZoomInButton.IsEnabled = ZoomPercent < FlyoutZoom.MaxPercent;
        var zoomIn = UiText.ZoomInHint(ZoomPercent);
        var zoomOut = UiText.ZoomOutHint(ZoomPercent);
        WidgetZoomInButton.ToolTip = zoomIn;
        WidgetZoomOutButton.ToolTip = zoomOut;
        System.Windows.Automation.AutomationProperties.SetName(WidgetZoomInButton, zoomIn);
        System.Windows.Automation.AutomationProperties.SetName(WidgetZoomOutButton, zoomOut);
        WidgetSettingsButton.ToolTip = UiText.Settings;
        System.Windows.Automation.AutomationProperties.SetName(WidgetSettingsButton, UiText.Settings);
        var mini = UiText.T("Switch to the mini widget", "미니 위젯으로 바꾸기");
        WidgetMiniButton.ToolTip = mini;
        System.Windows.Automation.AutomationProperties.SetName(WidgetMiniButton, mini);
        // Without an account there is nothing for the pill to show.
        WidgetMiniButton.IsEnabled = _models.Count > 0;
        var close = UiText.T("Close widget", "위젯 닫기");
        WidgetCloseButton.ToolTip = close;
        System.Windows.Automation.AutomationProperties.SetName(WidgetCloseButton, close);
        UpdateRefreshLabel(!WidgetRefreshButton.IsEnabled);
    }

    /// <summary>
    /// Handles this window's zoom shortcuts. Called from its own PreviewKeyDown, so it only
    /// ever runs for keystrokes this window received: no global hook, no hotkey registration,
    /// and no effect while another application or a modal dialog has the keyboard.
    /// </summary>
    public bool TryHandleZoomShortcut(Key key, ModifierKeys modifiers)
    {
        if ((modifiers & ModifierKeys.Control) == 0
            || (modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0) return false;
        var next = key switch
        {
            // OemPlus is the unshifted '=' key, which is how Ctrl + is typed on most layouts.
            Key.OemPlus or Key.Add => FlyoutZoom.Adjust(ZoomPercent, increase: true),
            Key.OemMinus or Key.Subtract => FlyoutZoom.Adjust(ZoomPercent, increase: false),
            Key.D0 or Key.NumPad0 => FlyoutZoom.DefaultPercent,
            _ => (int?)null
        };
        if (next is null) return false;
        SetZoom(next.Value);
        if (IsMini) _tray?.ShowBriefly();
        return true;
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (TryHandleZoomShortcut(e.Key, Keyboard.Modifiers)) e.Handled = true;
        else if (TryMoveIntoTray(e.Key, Keyboard.Modifiers)) e.Handled = true;
        else if (WindowShortcuts.IsRefresh(e.Key, Keyboard.Modifiers))
        {
            e.Handled = true;
            if (WidgetRefreshButton.IsEnabled) RefreshRequested?.Invoke();
        }
    }

    // Ctrl + wheel over the widget resizes it, like Ctrl + / Ctrl -; a plain wheel still scrolls.
    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (WindowShortcuts.WheelZoom(e.Delta, Keyboard.Modifiers, ZoomPercent) is not { } next) return;
        e.Handled = true;
        SetZoom(next);
        if (IsMini) _tray?.ShowBriefly();
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetZoom(FlyoutZoom.Adjust(ZoomPercent, increase: true));
        // A header button takes focus inside this window, so the keyboard shortcuts keep
        // working here afterwards rather than falling back to whatever was focused before.
        FocusHeaderButton(sender);
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetZoom(FlyoutZoom.Adjust(ZoomPercent, increase: false));
        FocusHeaderButton(sender);
    }

    private void FocusHeaderButton(object sender)
    {
        if (_closed || !IsVisible) return;
        if (!IsActive) Activate();
        if (sender is System.Windows.Controls.Button { IsEnabled: true } button) button.Focus();
        else Focus();
    }

    /// <summary>
    /// Focuses this window for keyboard input. Only ever called from an explicit click: the
    /// widget still never activates itself on show, rebind, relayout or DPI change.
    /// </summary>
    public void TakeKeyboardFocus()
    {
        if (_closed || !IsVisible) return;
        if (!IsActive) Activate();
        Focus();
    }

    // The one refresh control for the whole widget. It raises the same event the middle
    // click already raises, so tray, flyout and widget all join the one shared refresh.
    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        RefreshRequested?.Invoke();
    }

    /// <summary>
    /// Reflects the shared refresh state. The coordinator merges concurrent callers, so this
    /// only has to stop a second click from looking like a second request; it never tracks a
    /// refresh of its own, and the state is restored on success, failure and cancellation
    /// alike because the coordinator reports every transition.
    /// </summary>
    public void SetRefreshing(bool refreshing)
    {
        WidgetRefreshButton.IsEnabled = !refreshing;
        UpdateRefreshLabel(refreshing);
        _refreshMotion.Set(refreshing, _models.Count > 0
            && !_models.Any(model => model.StatusPresentation?.IsWarning ?? model.IsStale));
        MiniPanel.SetRefreshing(refreshing);
        _tray?.SetRefreshing(refreshing);
    }

    // The tools step back until the pointer or the keyboard reaches the widget, or a refresh has
    // something to show. They stay visible and clickable, and high contrast never dims them.
    private void InitializeHeaderTools()
    {
        _refreshMotion = new WidgetRefreshMotion(WidgetRefreshButton, WidgetRefreshGlyph);
        _refreshMotion.Changed += UpdateHeaderTools;
        MouseEnter += (_, _) => UpdateHeaderTools();
        MouseLeave += (_, _) => UpdateHeaderTools();
        IsKeyboardFocusWithinChanged += (_, _) => UpdateHeaderTools();
        UpdateHeaderTools();
    }

    private void UpdateHeaderTools()
    {
        var clear = IsMouseOver || IsKeyboardFocusWithin || _refreshMotion.IsActive || SystemParameters.HighContrast;
        var opacity = clear ? 1 : RestingToolOpacity;
        if (_toolOpacity == opacity) return;
        _toolOpacity = opacity;
        WidgetMotion.Move(WidgetHeaderTools, OpacityProperty, opacity, TimeSpan.FromSeconds(0.15),
            IsVisible && WidgetMotion.Animates);
    }

    private void UpdateRefreshLabel(bool refreshing)
    {
        var label = refreshing ? UiText.CodexRefreshing : UiText.RefreshAll;
        WidgetRefreshButton.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(WidgetRefreshButton, label);
    }

    private void OnMiniClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        MiniWidgetRequested?.Invoke();
    }

    // A single account is narrower than the title and every tool together. The logo and the
    // buttons stay; the name goes first, then the zoom buttons, which Ctrl + wheel also covers.
    private void FitHeader(WidgetGridLayout layout)
    {
        var width = layout.Width - WidgetGridLayout.ChromeWidth;
        var title = _models.Count == 0 || width >= 270 ? Visibility.Visible : Visibility.Collapsed;
        var zoom = _models.Count == 0 || width >= 212 ? Visibility.Visible : Visibility.Collapsed;
        ProductTitle.Visibility = title;
        AccountCountText.Visibility = title;
        WidgetZoomOutButton.Visibility = WidgetZoomPercentText.Visibility = WidgetZoomInButton.Visibility = zoom;
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SettingsRequested?.Invoke();
    }

    // Hides the widget surface only. Turning the setting off is the app's job; this never exits.
    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        CloseRequested?.Invoke();
    }

    /// <summary>
    /// Loads edge-snap settings without moving the window. This is intentionally separate from
    /// Apply so settings changes can release an existing attachment before a size relayout.
    /// </summary>
    public void ApplyEdgeSnapSettings(AppSettings settings)
    {
        _snapWindowsToScreenEdges = settings.SnapWindowsToScreenEdges;
        EdgeAnchors = _snapWindowsToScreenEdges
            ? new WindowEdgeAnchors(settings.WidgetHorizontalAnchor, settings.WidgetVerticalAnchor).Normalize()
            : default;
    }

    /// Shows an opacity on the ground without saving or relayout, for the settings slider.
    public void PreviewBackgroundOpacity(double opacity)
    {
        WidgetBackdrop.Opacity = Math.Clamp(opacity, 0.3, 1);
        _tray?.SetGroundOpacity(WidgetBackdrop.Opacity);
    }

    public void ApplyDisplayOptions(AppSettings settings)
    {
        _showMoney = settings.WidgetFinancialSummaryEnabled;
        _showResets = settings.WidgetResetSummaryEnabled;
        if (_compact != settings.WidgetCompact)
        {
            _compact = settings.WidgetCompact;
            foreach (var module in _modules) module.SetCompact(_compact);
            // The column count depends on the module width, so the grid is rebuilt.
            _shape = (-1, -1, -1);
        }
        ApplyMini(settings.WidgetMini);
    }

    public void Apply(AppSettings settings)
    {
        ApplyDisplayOptions(settings);
        ApplyEdgeSnapSettings(settings);
        using var activation = new PassiveUpdate();
        _applying = true;
        var applied = false;
        try
        {
            _savedPixels = settings.WidgetPixelLeft is int x && settings.WidgetPixelTop is int y ? (x, y) : null;
            Left = double.IsFinite(settings.WidgetLeft) ? settings.WidgetLeft : 40;
            Top = double.IsFinite(settings.WidgetTop) ? settings.WidgetTop : 40;
            // Only the ground fades; text, rings and icons keep full contrast.
            Opacity = 1;
            PreviewBackgroundOpacity(settings.WidgetOpacity);
            Topmost = settings.WidgetAlwaysOnTop;
            SetClickThrough(settings.WidgetClickThrough);
            Cursor = settings.WidgetClickThrough ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.SizeAll;
            if (_positionReady) RestoreAfterLayout();
            applied = true;
        }
        finally { _applying = false; }
        if (applied) Relayout();
    }
}
