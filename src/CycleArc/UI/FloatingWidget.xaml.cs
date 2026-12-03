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
    private double ModuleWidth => _compact ? WidgetGridLayout.CompactModuleWidth : WidgetGridLayout.ModuleWidth;

    /// <summary>The edges currently attached to the widget, persisted by the app.</summary>
    public WindowEdgeAnchors EdgeAnchors { get; private set; }

    public FloatingWidget()
    {
        InitializeComponent();
        UpdateZoomControls();
        ShowActivated = false;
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

    private static ScreenRect ScaleWorkArea(ScreenRect area, double factor) =>
        new(area.X, area.Y,
            (int)Math.Round(area.Width * factor, MidpointRounding.AwayFromZero),
            (int)Math.Round(area.Height * factor, MidpointRounding.AwayFromZero));

    private WidgetGridLayout ArrangeModules(int count, ScreenRect area)
    {
        WidgetHeader.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var headerHeight = WidgetHeader.DesiredSize.Height + WidgetHeader.Margin.Bottom;
        var heights = new double[_modules.Count];
        for (var i = 0; i < _modules.Count; i++)
        {
            _modules[i].Measure(new System.Windows.Size(ModuleWidth, double.PositiveInfinity));
            heights[i] = _modules[i].DesiredSize.Height;
        }
        // Children measure unscaled under the LayoutTransform, so the work area is divided by
        // the scale to compare like with like. Wrapping then matches what the scaled widget
        // actually occupies on screen.
        var unscaled = ScaleWorkArea(area, 1 / Math.Max(ZoomScale, 0.01));
        var layout = WidgetGridLayout.For(count, headerHeight, heights, unscaled,
            System.Windows.SystemParameters.VerticalScrollBarWidth, ModuleWidth);
        // Zoom is part of the shape: the same account and column counts at a different scale
        // still need the grid rebuilt and remeasured.
        if (_shape != (count, layout.Columns, ZoomPercent)) BuildGrid(count, layout.Columns);
        _shape = (count, layout.Columns, ZoomPercent);
        // Only a grid that no longer fits the monitor scrolls; the panel itself never shrinks text.
        // A grid that fits stays unconstrained, so a sub-pixel rounding difference cannot
        // introduce a scrollbar the layout did not ask for.
        ModuleScroller.MaxHeight = layout.Scrolls ? layout.ModuleViewportHeight : double.PositiveInfinity;
        return layout;
    }

    /// <summary>
    /// Recomputes columns, height and scrolling for the work area the widget now sits on,
    /// without binding new account data. Position recovery still runs when the grid is
    /// unchanged, so an off-screen origin or a shrunken work area is not skipped.
    /// </summary>
    public void Relayout(IReadOnlyList<ScreenRect>? workAreas = null)
        => RelayoutCore(workAreas);

    private void RelayoutCore(IReadOnlyList<ScreenRect>? workAreas = null,
        ScreenRect? fixedTarget = null, (double Left, double Top)? droppedPosition = null,
        bool detectDroppedSnap = false, bool bypassDroppedSnap = false)
    {
        if (_closed || _relayouting || _applying) return;
        if (_drag is not null)
        {
            _sizeApplyPending = true;
            return;
        }
        _sizeApplyPending = false;
        if (workAreas is not null) _workAreas = workAreas;
        _relayouting = true;
        try
        {
            var areas = _workAreas ?? DesktopWorkAreas.For(this);
            var target = fixedTarget ?? CurrentWorkArea(areas);
            LastLayout = ArrangeModules(_modules.Count, target);
            ApplyArrangedLayout();
            if (detectDroppedSnap && droppedPosition is { } dropped)
            {
                // Detection deliberately sees the raw drop before safety recovery, measured
                // against the monitor the pointer was released on: a drop inside that area but
                // away from its edges stays free even if RecoverInto later nudges it inward,
                // while a drop pushed past an edge attaches to it. The same target and final
                // arranged size then feed placement.
                var (width, height) = ArrangedSize();
                EdgeAnchors = WindowEdgeSnap.Detect(dropped.Left, dropped.Top, width, height,
                    target, _snapWindowsToScreenEdges, bypassDroppedSnap).Normalize();
                var position = WindowEdgeSnap.Place(dropped.Left, dropped.Top, width, height,
                    target, EdgeAnchors);
                SetPosition(position.Left, position.Top);
            }
            else
            {
                RecoverTo(target);
            }
        }
        finally { _relayouting = false; }
    }

    private void ApplyArrangedLayout()
    {
        if (Content is not FrameworkElement content) return;
        InvalidateMeasure();
        content.InvalidateMeasure();
        content.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var (width, height) = ArrangedSize();
        content.Arrange(new System.Windows.Rect(new System.Windows.Size(width, height)));
        content.UpdateLayout();
        if (!IsLoaded) return;
        ApplyNativeSize(width, height);
    }

    /// <summary>
    /// SizeToContent will not grow a layered window after it has wrapped, and WPF Width is
    /// clamped to the host's SM_CXMAXTRACK. Relayout therefore writes the arranged DIP size
    /// onto the HWND after the grid is measured, so recovery uses the new footprint.
    /// Tests may inject work areas; this size step stays on the same path as production.
    /// </summary>
    private void ApplyNativeSize(double width, double height)
    {
        if (width <= 0 || height <= 0) return;
        using var activation = new PassiveUpdate();
        SizeToContent = SizeToContent.Manual;
        MinWidth = 0;
        MinHeight = 0;
        Width = width;
        Height = height;
        UpdateLayout();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var toDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice
            ?? Matrix.Identity;
        var pixels = toDevice.Transform(new System.Windows.Point(width, height));
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0,
            Math.Max(1, (int)Math.Round(pixels.X)), Math.Max(1, (int)Math.Round(pixels.Y)),
            SwpNoMove | SwpNoZOrder | SwpNoActivate);
        UpdateLayout();
        _appliedSize = (width, height);
    }

    /// <summary>
    /// The size to give the HWND, in the window's own DIP.
    ///
    /// The two inputs are in different spaces: the grid wraps in unscaled child DIP, because
    /// the modules measure underneath the LayoutTransform, while the panel's DesiredSize is
    /// already scaled by it. Multiplying the grid by the scale puts both in the window's space,
    /// so a zoomed widget gets an HWND that actually holds its content instead of one sized to
    /// the unscaled grid, which clipped above 100% and left a margin below it.
    /// </summary>
    private (double Width, double Height) ArrangedSize()
    {
        var content = Content as FrameworkElement;
        var scale = ZoomScale;
        var width = (LastLayout?.Width ?? 0) * scale;
        var height = (LastLayout?.Height ?? 0) * scale;
        if (content is { DesiredSize.Width: > 0 })
        {
            var slack = HairlineSlack() * scale;
            // Hairline snapping may be a few DIP wider than the formula. A previous
            // five-column DesiredSize must not keep the HWND wide after the grid wraps.
            if (width <= 0 || content.DesiredSize.Width <= width + slack + 2)
                width = Math.Max(width, content.DesiredSize.Width);
        }
        if (content is { DesiredSize.Height: > 0 }
            && (height <= 0 || content.DesiredSize.Height <= height + 2))
            height = Math.Max(height, content.DesiredSize.Height);
        return (width > 0 ? width : 180, height > 0 ? height : 60);
    }

    /// <summary>
    /// Layout rounding snaps each 1 DIP hairline at the window's own DPI, not at the zoomed
    /// scale, so the slack is computed from that DPI and then scaled like the grid. A fixed
    /// 100% here left five zoomed columns at 150% DPI three DIP short of their content.
    /// </summary>
    private double HairlineSlack() =>
        LastLayout?.HairlineRoundingSlack(VisualTreeHelper.GetDpi(this).DpiScaleX) ?? 0;

    private void RecoverTo(ScreenRect target)
    {
        if (_closed || _drag is not null || _applying) return;
        if (WindowState != WindowState.Normal) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero && IsIconic(hwnd)) return;
        // Pixel restore owns the first placement. Clamping DIP Left/Top before that
        // would persist (40,40) and fight WidgetPixelLeft/Top on mixed-DPI restart.
        if (!_positionReady) return;
        // Injected or live work areas only choose the monitor list. Recovery always clamps
        // into the target already used to wrap, after the arranged size has been applied.
        var areas = _workAreas ?? (IsLoaded ? DesktopWorkAreas.For(this) : null);
        if (areas is { Count: > 0 } && !areas.Contains(target))
            target = CurrentWorkArea(areas);
        var (width, height) = ArrangedSize();
        var onTarget = double.IsFinite(Left) && double.IsFinite(Top)
            && Left >= target.X && Left < target.Right && Top >= target.Y && Top < target.Bottom;
        var position = EdgeAnchors.IsAttached
            ? WindowEdgeSnap.Place(Left, Top, width, height, target, EdgeAnchors)
            : onTarget
                ? WidgetPlacement.RecoverInto(Left, Top, width, height, target)
                : WidgetPlacement.Recover(Left, Top, width, height, areas is { Count: > 0 } ? areas : [target]);
        if (position.Left == Left && position.Top == Top) return;
        // A queued cross-monitor recovery can trigger WPF's nested DPI resize too.
        using var activation = new PassiveUpdate();
        SetPosition(position.Left, position.Top);
        Moved?.Invoke(Left, Top);
    }

    private void SetPosition(double left, double top)
    {
        Left = left;
        Top = top;
    }

    private void QueueRelayout()
    {
        if (_closed || _relayoutQueued) return;
        _relayoutQueued = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() =>
        {
            _relayoutQueued = false;
            if (_closed || !IsVisible) return;
            Relayout();
        }));
    }

    private ScreenRect CurrentWorkArea(IReadOnlyList<ScreenRect>? workAreas)
    {
        var areas = workAreas ?? _workAreas ?? DesktopWorkAreas.For(this);
        if (double.IsFinite(Left) && double.IsFinite(Top))
            return WidgetPlacement.AreaContaining(Left, Top, areas);
        var width = ActualWidth > 0 ? ActualWidth : WidgetGridLayout.ModuleWidth;
        var height = ActualHeight > 0 ? ActualHeight : WidgetGridLayout.ModuleWidth;
        return WidgetPlacement.AreaFor(Left, Top, width, height, areas);
    }

    /// <summary>
    /// The monitor a drop belongs to is the one the pointer was released on. The widget's
    /// origin is not enough: pushing the widget partly past the outer edge of a side monitor
    /// leaves the origin on no monitor at all, and a widget straddling two displays should
    /// land where the person let go rather than where its left edge happens to be.
    /// </summary>
    private ScreenRect DropWorkArea(IReadOnlyList<ScreenRect>? areas, System.Windows.Point? pointer)
    {
        if (pointer is not { } released) return CurrentWorkArea(areas);
        if (_workAreas is null && IsLoaded)
        {
            // Live monitors: ask Windows for the pointer's monitor in physical pixels, so a
            // mixed-DPI drag cannot pick a neighbour through a stale DIP transform.
            var live = DesktopWorkAreas.AtCursor(this);
            if (areas is null || areas.Contains(live)) return live;
        }
        return areas is { Count: > 0 }
            ? WidgetPlacement.AreaContaining(released.X, released.Y, areas)
            : CurrentWorkArea(areas);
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
        // The grid is measured unscaled, so a changed scale changes how many modules fit even
        // when the account count has not: relayout rather than trusting the shape cache.
        if (changed) Relayout();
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
        return true;
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (TryHandleZoomShortcut(e.Key, Keyboard.Modifiers)) e.Handled = true;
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
    }

    private void UpdateRefreshLabel(bool refreshing)
    {
        var label = refreshing ? UiText.CodexRefreshing : UiText.RefreshAll;
        WidgetRefreshButton.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(WidgetRefreshButton, label);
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
    public void PreviewBackgroundOpacity(double opacity) => WidgetBackdrop.Opacity = Math.Clamp(opacity, 0.3, 1);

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
            WidgetBackdrop.Opacity = Math.Clamp(settings.WidgetOpacity, 0.3, 1);
            Topmost = settings.WidgetAlwaysOnTop;
            SetClickThrough(settings.WidgetClickThrough);
            Cursor = settings.WidgetClickThrough ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.SizeAll;
            if (_positionReady) RestoreAfterLayout();
            applied = true;
        }
        finally { _applying = false; }
        if (applied) Relayout();
    }

    public void RecoverPosition(IReadOnlyList<ScreenRect>? workAreas = null)
    {
        if (_recoveringPosition || _relayouting || _relayoutQueued || _drag is not null || _applying
            || _restoringPixels || _closed) return;
        // A minimized window's native rectangle is not a position to save or clamp.
        if (WindowState != WindowState.Normal || IsIconic(new WindowInteropHelper(this).Handle)) return;
        var areas = workAreas ?? _workAreas;
        if (areas is null)
        {
            if (!_positionReady) return;
            if (EdgeAnchors.IsAttached && IsLoaded)
            {
                var liveAreas = DesktopWorkAreas.For(this);
                RecoverTo(CurrentWorkArea(liveAreas));
            }
            else
            {
                RecoverPhysicalPosition();
            }
            return;
        }
        _recoveringPosition = true;
        try
        {
            var (width, height) = ArrangedSize();
            var target = WidgetPlacement.AreaContaining(Left, Top, areas);
            var onTarget = double.IsFinite(Left) && double.IsFinite(Top)
                && Left >= target.X && Left < target.Right && Top >= target.Y && Top < target.Bottom;
            var position = EdgeAnchors.IsAttached
                ? WindowEdgeSnap.Place(Left, Top, width, height, target, EdgeAnchors)
                : onTarget
                    ? WidgetPlacement.RecoverInto(Left, Top, width, height, target)
                    : WidgetPlacement.Recover(Left, Top, width, height, areas);
            if (position.Left == Left && position.Top == Top) return;
            Left = position.Left;
            Top = position.Top;
            Moved?.Invoke(Left, Top);
        }
        finally { _recoveringPosition = false; }
    }

    public bool EnsureVisible(bool alwaysOnTop)
    {
        if (_closed) return false;
        var repaired = false;
        if (WindowState != WindowState.Normal)
        {
            using var activation = new PassiveUpdate();
            WindowState = WindowState.Normal;
            repaired = true;
        }
        if (!IsVisible) { Show(); repaired = true; }
        var hwnd = new WindowInteropHelper(this).Handle;
        if (IsIconic(hwnd)) { ShowWindow(hwnd, 4); repaired = true; } // SHOWNOACTIVATE
        var nativeTopmost = (GetWindowLong(hwnd, GwlExstyle) & WsExTopmost) != 0;
        var displaced = alwaysOnTop && IsDisplacedByOrdinaryWindow(hwnd);
        if (!IsWindowVisible(hwnd) || nativeTopmost != alwaysOnTop || displaced || repaired)
        {
            // Native flags can disagree with WPF's cached Visibility/Topmost properties.
            SetWindowPos(hwnd, alwaysOnTop ? new IntPtr(-1) : new IntPtr(-2), 0, 0, 0, 0,
                SwpNoSize | SwpNoMove | SwpNoActivate | SwpShowWindow | SwpNoOwnerZOrder);
            repaired = true;
        }
        RecoverPosition();
        if (repaired) InvalidateVisual();
        return repaired;
    }

    public (int X, int Y)? PixelPosition
    {
        get
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            return hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var rect) ? (rect.Left, rect.Top) : null;
        }
    }

    private void RestoreAfterLayout()
    {
        // Moving onto a different DPI monitor can temporarily retain the old pixel size.
        // Never clamp/persist that intermediate rectangle near a work-area edge.
        _restoringPixels = true;
        RestorePixels();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() =>
        {
            if (_closed) return;
            RestorePixels();
            _restoringPixels = false;
            Relayout();
            // Restoring native pixels is not a user move: WPF may round the saved DIP
            // coordinates here. Relayout still reports any actual safety/anchor recovery.
        }));
    }

    private void RestorePixels()
    {
        if (_savedPixels is { } pixels) SetPixelPosition(pixels.X, pixels.Y);
    }

    private void SetPixelPosition(int x, int y)
    {
        using var activation = new PassiveUpdate();
        SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, x, y, 0, 0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    private void RecoverPhysicalPosition()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!GetWindowRect(hwnd, out var rect)) return;
        var areas = System.Windows.Forms.Screen.AllScreens.OrderByDescending(x => x.Primary)
            .Select(x => new ScreenRect(x.WorkingArea.X, x.WorkingArea.Y, x.WorkingArea.Width, x.WorkingArea.Height)).ToArray();
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var target = WidgetPlacement.AreaContaining(rect.Left, rect.Top, areas);
        var next = WidgetPlacement.RecoverInto(rect.Left, rect.Top, width, height, target);
        if ((int)next.Left == rect.Left && (int)next.Top == rect.Top) return;
        _recoveringPosition = true;
        try
        {
            SetPixelPosition((int)next.Left, (int)next.Top);
            Moved?.Invoke(Left, Top);
        }
        finally { _recoveringPosition = false; }
    }

    private IntPtr AllowArrangedTrackSize(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x0024) return IntPtr.Zero; // WM_GETMINMAXINFO
        var (width, height) = ArrangedSize();
        if (width <= 0 || height <= 0) return IntPtr.Zero;
        var toDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice
            ?? Matrix.Identity;
        var pixels = toDevice.Transform(new System.Windows.Point(width, height));
        var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        info.MaxTrack.X = Math.Max(info.MaxTrack.X, (int)Math.Ceiling(pixels.X));
        info.MaxTrack.Y = Math.Max(info.MaxTrack.Y, (int)Math.Ceiling(pixels.Y));
        Marshal.StructureToPtr(info, lParam, true);
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    private System.Windows.Point PointerOnScreen(System.Windows.Input.MouseEventArgs e) =>
        _dragFromDevice.Transform(PointToScreen(e.GetPosition(this)));

    private void OnPreviewLeftDown(object sender, MouseButtonEventArgs e)
    {
        // Header buttons keep their click. Scrollbar chrome (thumb, track, buttons) must
        // scroll the module grid instead of moving the window or selecting an account.
        if (IsChromeButton(e.OriginalSource as DependencyObject)
            || IsScrollChrome(e.OriginalSource as DependencyObject)) return;
        _dragFromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice
            ?? System.Windows.Media.Matrix.Identity;
        _pressedProfileId = ModuleAt(e.OriginalSource as DependencyObject)?.ProfileId;
        var pointer = PointerOnScreen(e);
        BeginDrag(pointer);
        e.Handled = true;
    }

    public static bool ShouldBeginWindowDrag(DependencyObject? source) =>
        !IsChromeButton(source) && !IsScrollChrome(source);

    private static bool IsChromeButton(DependencyObject? source) =>
        Ancestors(source).OfType<System.Windows.Controls.Primitives.ButtonBase>().Any();

    private static bool IsScrollChrome(DependencyObject? source) =>
        Ancestors(source).OfType<System.Windows.Controls.Primitives.ScrollBar>().Any();

    private static WidgetAccountModuleView? ModuleAt(DependencyObject? source) =>
        Ancestors(source).OfType<WidgetAccountModuleView>().FirstOrDefault();

    // Only visual ancestors: a non-visual original source (an inline, say) has no visual parent.
    private static IEnumerable<DependencyObject> Ancestors(DependencyObject? source)
    {
        for (var node = source; node is Visual or System.Windows.Media.Media3D.Visual3D;
             node = VisualTreeHelper.GetParent(node))
        {
            yield return node;
            if (node is Window) yield break;
        }
    }

    private void OnPreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_drag is null) return;
        if (e.LeftButton != MouseButtonState.Pressed) { FinishDrag(false); return; }
        var pointer = PointerOnScreen(e);
        UpdateDragPosition(pointer);
        e.Handled = true;
    }

    private void OnPreviewLeftUp(object sender, MouseButtonEventArgs e)
    {
        if (_drag is null) return;
        var pointer = PointerOnScreen(e);
        var bypassEdgeSnap = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        UpdateDragPosition(pointer);
        FinishDragCore(true, bypassEdgeSnap, pointer);
        e.Handled = true;
    }

    private void OnLostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e) => FinishDrag(false);

    private void BeginDrag(System.Windows.Point pointer)
    {
        _dragAnchorsCleared = false;
        _drag = new WidgetDragSession(Left, Top, pointer.X, pointer.Y);
        if (!CaptureMouse()) _drag = null;
    }

    private void UpdateDragPosition(System.Windows.Point pointer)
    {
        if (_drag is null) return;
        var position = _drag.Move(pointer.X, pointer.Y);
        if (_drag.IsDragging)
        {
            // Keep a click on an attached widget attached. Release the old anchors only
            // once the drag threshold has actually been crossed.
            if (!_dragAnchorsCleared)
            {
                EdgeAnchors = default;
                _dragAnchorsCleared = true;
            }
            SetPosition(position.Left, position.Top);
        }
    }

    private void FinishDrag(bool allowClick) => FinishDragCore(allowClick, false, null);

    private void FinishDragCore(bool allowClick, bool bypassEdgeSnap, System.Windows.Point? pointer)
    {
        var gesture = _drag;
        var pressed = _pressedProfileId;
        var dropped = (Left, Top);
        _drag = null;
        _pressedProfileId = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        // A move that ended is a move, never an accidental open.
        if (gesture?.IsDragging == true)
        {
            if (!_dragAnchorsCleared) EdgeAnchors = default;
            _dragAnchorsCleared = false;
            if (allowClick) {
                var areas = _workAreas ?? (IsLoaded ? DesktopWorkAreas.For(this) : null);
                var target = DropWorkArea(areas, pointer);
                RelayoutCore(areas, target, dropped, detectDroppedSnap: true,
                    bypassDroppedSnap: bypassEdgeSnap);
            }
            else {
                Relayout();
            }
            Moved?.Invoke(Left, Top);
            return;
        }
        if (_sizeApplyPending) Relayout();
        if (gesture is null || !allowClick) return;
        if (!string.IsNullOrEmpty(pressed))
        {
            // Selecting reuses the existing selection state; it never starts a login or a request.
            OpenAccountDetails(pressed);
            return;
        }

        // A click on the header or empty chrome only focuses this widget. It used to raise
        // FlyoutRequested too, which opened and activated the detail window and took the
        // keyboard with it - so Ctrl +/- typed "at the widget" resized the detail window.
        TakeKeyboardFocus();
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            RefreshRequested?.Invoke();
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Right)
        {
            ContextMenuRequested?.Invoke();
            e.Handled = true;
        }
    }

    private void SetClickThrough(bool enabled)
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        var style = GetWindowLong(hwnd, GwlExstyle);
        style = enabled ? style | WsExTransparent : style & ~WsExTransparent;
        SetWindowLong(hwnd, GwlExstyle, style);
    }

    private const int GwlExstyle = -20;
    private const int WsExTopmost = 0x00000008;
    private const int WsExTransparent = 0x00000020;
    private const uint GwHwndPrev = 3;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const int DwmwaCloaked = 14;

    private static bool IsDisplacedByOrdinaryWindow(IntPtr hwnd)
    {
        // WS_EX_TOPMOST can remain set after a display/shell transition while the
        // native z-order leaves the widget below an ordinary visible window. Only
        // repair that concrete divergence. When all visible predecessors are
        // topmost, leave their existing order unchanged.
        var inspected = 0;
        for (var above = GetWindow(hwnd, GwHwndPrev); above != IntPtr.Zero && inspected++ < 1024;
             above = GetWindow(above, GwHwndPrev))
        {
            if (!IsWindowVisible(above) || IsIconic(above) || IsCloaked(above)) continue;
            if ((GetWindowLong(above, GwlExstyle) & WsExTopmost) == 0) return true;
        }

        return false;
    }

    private static bool IsCloaked(IntPtr hwnd)
    {
        try
        {
            return DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0;
        }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
