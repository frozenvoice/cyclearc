using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc.UI;

public partial class FlyoutWindow
{
    public void ApplyEdgeSnapSettings(AppSettings settings)
    {
        var previousAnchors = _edgeAnchors;
        _snapWindowsToScreenEdges = settings.SnapWindowsToScreenEdges;
        _edgeAnchors = _snapWindowsToScreenEdges
            ? new WindowEdgeAnchors(settings.FlyoutHorizontalAnchor, settings.FlyoutVerticalAnchor).Normalize()
            : default;
        // A later drop may reattach at identical coordinates after settings clear the anchors.
        if (previousAnchors != _edgeAnchors) _lastPersistedPosition = null;
    }

    public void ApplyWindowSettings(AppSettings settings)
    {
        ApplyUsageCardSettings(settings);
        ApplyEdgeSnapSettings(settings);
        if (!_positionInitialized && !_pixelRestorePending
            && settings.FlyoutPixelLeft is { } pixelLeft && settings.FlyoutPixelTop is { } pixelTop)
        {
            _savedPixels = (pixelLeft, pixelTop);
            _pixelRestorePending = true;
        }
        SetZoom(settings.FlyoutZoomPercent, notify: false);
        Pinned = settings.FlyoutPinned;
        Topmost = FlyoutWindowState.IsTopmost(Pinned);
        ApplyPinGlyph();
    }

    public void RestorePosition(double left, double top) =>
        RestorePositionCore(left, top, preferNativeWorkArea: false);

    private void RestorePositionCore(double left, double top, bool preferNativeWorkArea)
    {
        if (_dragActive) { _relayoutAfterDrag = true; return; }
        var wasInitialized = _positionInitialized;
        preferNativeWorkArea |= _pixelRestorePending && _savedPixels is not null;
        (left, top) = RestoreSavedPixels(left, top);
        var work = SelectWorkArea(left, top, Width, Math.Max(ActualHeight, 1), preferNativeWorkArea);
        PlaceWithin(work, left, top, persist: wasInitialized);
    }

    // One target owns fitting, final measurement, recovery and optional drop detection.
    private void PlaceWithin(ScreenRect work, double left, double top,
        bool detectDrop = false, bool bypass = false, bool persist = true)
    {
        var before = (Left, Top);
        _suppressSizeRelayout = true;
        try
        {
            FitContentToWorkArea(work);
            UpdateLayout();
            var height = Math.Max(ActualHeight, 1);
            if (detectDrop)
                _edgeAnchors = WindowEdgeSnap.Detect(left, top, Width, height, work,
                    _snapWindowsToScreenEdges, bypass);
            var placed = _edgeAnchors.IsAttached || detectDrop
                ? WindowEdgeSnap.Place(left, top, Width, height, work, _edgeAnchors)
                : FlyoutPlacement.ClampToWorkArea(left, top, Width, height, work);
            ApplyPosition(placed.Left, placed.Top);
            _positionInitialized = true;
        }
        finally { _suppressSizeRelayout = false; }
        if (persist && (Math.Abs(before.Left - Left) > .01 || Math.Abs(before.Top - Top) > .01))
            PersistPosition();
    }

    private (double Left, double Top) RestoreSavedPixels(double left, double top)
    {
        if (!_pixelRestorePending || _savedPixels is not { } pixels)
            return (left, top);

        _pixelRestorePending = false;
        SetPixelPosition(pixels.X, pixels.Y);
        var fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice
            ?? Matrix.Identity;
        var restored = fromDevice.Transform(new System.Windows.Point(pixels.X, pixels.Y));
        return double.IsFinite(restored.X) && double.IsFinite(restored.Y)
            ? (restored.X, restored.Y)
            : (left, top);
    }

    private ScreenRect SelectWorkArea(
        double left, double top, double width, double height, bool preferNative)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (preferNative && hwnd != IntPtr.Zero)
        {
            var screen = System.Windows.Forms.Screen.FromHandle(hwnd);
            return ToDipWorkArea(screen.WorkingArea);
        }

        return FlyoutPlacement.SelectWorkArea(left, top, width, height, EnumerateWorkAreas());
    }

    private ScreenRect ToDipWorkArea(System.Drawing.Rectangle area)
    {
        var fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice
            ?? Matrix.Identity;
        var topLeft = fromDevice.Transform(new System.Windows.Point(area.Left, area.Top));
        var bottomRight = fromDevice.Transform(new System.Windows.Point(area.Right, area.Bottom));
        return new ScreenRect(
            (int)Math.Round(topLeft.X),
            (int)Math.Round(topLeft.Y),
            Math.Max(1, (int)Math.Round(bottomRight.X - topLeft.X)),
            Math.Max(1, (int)Math.Round(bottomRight.Y - topLeft.Y)));
    }

    private void ApplyPosition(double left, double top)
    {
        _applyingPosition = true;
        try
        {
            Left = left;
            Top = top;
        }
        finally { _applyingPosition = false; }
    }

    private void QueueSizeRelayout()
    {
        if (_suppressSizeRelayout || _applyingPosition || !IsVisible || !_positionInitialized)
            return;
        if (_dragActive)
        {
            _relayoutAfterDrag = true;
            return;
        }
        if (_sizeRelayoutQueued || _sizeRelayouting) return;
        _sizeRelayoutQueued = true;
        Dispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(RelayoutAfterSize));
    }

    private void RelayoutAfterSize()
    {
        _sizeRelayoutQueued = false;
        if (_suppressSizeRelayout || _applyingPosition || !IsVisible || !_positionInitialized)
            return;
        if (_dragActive)
        {
            _relayoutAfterDrag = true;
            return;
        }

        _sizeRelayouting = true;
        try
        {
            var work = SelectWorkArea(Left, Top, Width, Math.Max(ActualHeight, 1),
                preferNative: _edgeAnchors.IsAttached);
            PlaceWithin(work, Left, Top);
        }
        finally { _sizeRelayouting = false; }
    }

    private void FlushDeferredAfterDrag()
    {
        var deferredZoom = _deferredZoom;
        var relayout = _relayoutAfterDrag;
        _deferredZoom = null;
        _relayoutAfterDrag = false;
        if (deferredZoom is { } zoom) SetZoom(zoom.Percent, zoom.Notify);
        else if (relayout) RefreshWorkArea();
    }

    public void PlaceNearTaskbar()
    {
        UpdateLayout();
        var cursor = System.Windows.Forms.Control.MousePosition;
        var screen = System.Windows.Forms.Screen.FromPoint(cursor);
        var area = screen.WorkingArea;
        var source = PresentationSource.FromVisual(this);
        var fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var topLeft = fromDevice.Transform(new System.Windows.Point(area.Left, area.Top));
        var bottomRight = fromDevice.Transform(new System.Windows.Point(area.Right, area.Bottom));
        _edgeAnchors = default;
        _pixelRestorePending = false;
        ApplyPosition(
            Math.Max(topLeft.X + 8, bottomRight.X - Width - 12),
            Math.Max(topLeft.Y + 8, bottomRight.Y - ActualHeight - 12));
        _positionInitialized = true;
    }

    public void PlaceNear(Rect anchor, TaskbarEdge edge)
    {
        UpdateLayout();
        var work = System.Windows.Forms.Screen.FromPoint(
            new System.Drawing.Point((int)anchor.X, (int)anchor.Y)).WorkingArea;
        var source = PresentationSource.FromVisual(this);
        var fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var workTopLeft = fromDevice.Transform(new System.Windows.Point(work.Left, work.Top));
        var workBottomRight = fromDevice.Transform(new System.Windows.Point(work.Right, work.Bottom));
        var (left, top) = FlyoutPlacement.PlaceNear(
            new ScreenRect((int)anchor.X, (int)anchor.Y, (int)anchor.Width, (int)anchor.Height),
            edge,
            Width,
            ActualHeight,
            new ScreenRect(
                (int)workTopLeft.X,
                (int)workTopLeft.Y,
                (int)(workBottomRight.X - workTopLeft.X),
                (int)(workBottomRight.Y - workTopLeft.Y)));
        _edgeAnchors = default;
        _pixelRestorePending = false;
        ApplyPosition(left, top);
        _positionInitialized = true;
    }

    private ScreenRect CurrentFitWorkArea()
    {
        var cursor = System.Windows.Forms.Control.MousePosition;
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var screen = handle == IntPtr.Zero ? System.Windows.Forms.Screen.FromPoint(cursor)
            : System.Windows.Forms.Screen.FromHandle(handle);
        return ToDipWorkArea(screen.WorkingArea);
    }

    private void FitContentToWorkArea(ScreenRect? target = null)
    {
        var work = target ?? CurrentFitWorkArea();
        var size = new System.Windows.Vector(work.Width, work.Height);
        var scale = Math.Min(ZoomPercent / 100d, Math.Max(1, size.X - 24) / 440d);
        FlyoutScale.ScaleX = FlyoutScale.ScaleY = scale;
        Width = 440 * scale;
        // The account bar and footer keep their height; the content between them scrolls.
        FlyoutSurface.MaxHeight = Math.Max(0, (size.Y - 24) / scale);
    }

    public void RefreshWorkArea()
    {
        if (_dragActive) { _relayoutAfterDrag = true; return; }
        if (IsVisible) RestorePositionCore(Left, Top, preferNativeWorkArea: _edgeAnchors.IsAttached);
        else FitContentToWorkArea();
    }

    private void SetZoom(int percent, bool notify)
    {
        var next = FlyoutZoom.Normalize(percent);
        if (_dragActive) { _deferredZoom = (next, notify); return; }
        // Select before the size changes, then use only this work area for the pass.
        var target = IsVisible
            ? SelectWorkArea(Left, Top, Width, Math.Max(ActualHeight, 1), preferNative: _edgeAnchors.IsAttached)
            : (ScreenRect?)null;
        var changed = next != ZoomPercent;
        ZoomPercent = next;
        UpdateZoomPresentation();
        if (target is { } work) PlaceWithin(work, Left, Top, persist: _positionInitialized);
        else FitContentToWorkArea();
        if (changed && notify) ZoomChanged?.Invoke(ZoomPercent);
    }

    private void UpdateZoomPresentation()
    {
        TitleText.ToolTip = UiText.ProductName + " " + VersionText.Text + Environment.NewLine + UiText.ZoomSizeHint(ZoomPercent);
        UpdateZoomControls();
    }

    private void UpdateZoomControls()
    {
        FlyoutZoomPercentText.Text = $"{ZoomPercent}%";
        var sizeHint = UiText.ZoomSizeHint(ZoomPercent);
        FlyoutZoomPercentText.ToolTip = sizeHint;
        System.Windows.Automation.AutomationProperties.SetName(FlyoutZoomPercentText, sizeHint);
        FlyoutZoomOutButton.IsEnabled = ZoomPercent > FlyoutZoom.MinPercent;
        FlyoutZoomInButton.IsEnabled = ZoomPercent < FlyoutZoom.MaxPercent;
        var zoomIn = UiText.ZoomInHint(ZoomPercent);
        var zoomOut = UiText.ZoomOutHint(ZoomPercent);
        FlyoutZoomInButton.ToolTip = zoomIn;
        FlyoutZoomOutButton.ToolTip = zoomOut;
        System.Windows.Automation.AutomationProperties.SetName(FlyoutZoomInButton, zoomIn);
        System.Windows.Automation.AutomationProperties.SetName(FlyoutZoomOutButton, zoomOut);
    }

    // Same path as the shortcut, so button and keyboard cannot drift apart.
    private void OnZoomInClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetZoom(FlyoutZoom.Adjust(ZoomPercent, increase: true), notify: true);
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetZoom(FlyoutZoom.Adjust(ZoomPercent, increase: false), notify: true);
    }

    public bool TryHandleZoomShortcut(Key key, ModifierKeys modifiers)
    {
        if ((modifiers & ModifierKeys.Control) == 0
            || (modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0) return false;
        var next = key switch
        {
            Key.OemPlus or Key.Add => FlyoutZoom.Adjust(ZoomPercent, increase: true),
            Key.OemMinus or Key.Subtract => FlyoutZoom.Adjust(ZoomPercent, increase: false),
            Key.D0 or Key.NumPad0 => FlyoutZoom.DefaultPercent,
            _ => (int?)null
        };
        if (next is null) return false;
        SetZoom(next.Value, notify: true);
        return true;
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (TryHandleZoomShortcut(e.Key, Keyboard.Modifiers))
        {
            e.Handled = true;
            return;
        }
        if (WindowShortcuts.IsRefresh(e.Key, Keyboard.Modifiers))
        {
            e.Handled = true;
            if (RefreshAllButton.IsEnabled) SyncRequested?.Invoke();
            return;
        }
        if (e.Key == Key.Escape)
        {
            if (PeriodPopup.IsOpen)
            {
                e.Handled = true;
                PeriodPopup.IsOpen = false;
                PeriodMenuButton.Focus();
                return;
            }
            Hide();
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (WindowShortcuts.WheelZoom(e.Delta, Keyboard.Modifiers, ZoomPercent) is not { } next) return;
        e.Handled = true;
        SetZoom(next, notify: true);
    }

    private void OnRefreshAllClick(object sender, RoutedEventArgs e) => SyncRequested?.Invoke();

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnPinToggled(object sender, RoutedEventArgs e)
    {
        var pinned = PinButton.IsChecked == true;
        if (Pinned == pinned) return;
        Pinned = pinned;
        Topmost = FlyoutWindowState.IsTopmost(Pinned);
        ApplyPinGlyph();
        PinChanged?.Invoke(Pinned);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();

    private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!FlyoutWindowState.AllowsHeaderDrag || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (HeaderSourceIsInteractive(e.OriginalSource as DependencyObject))
        {
            return;
        }

        _dragStartLeft = Left;
        _dragStartTop = Top;
        _dragMoved = false;
        _dragActive = true;
        var bypassSnap = false;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            // LocationChanged normally observes native WM_MOVING. The final comparison also
            // covers the last native move when WPF delivers it after DragMove returns.
            if (!_dragMoved && HasMovedPastDragThreshold())
            {
                _dragMoved = true;
                _edgeAnchors = default;
            }
            bypassSnap = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            _dragActive = false;
        }

        if (!_dragMoved)
        {
            // A click on the header is still only a click. In particular, it must not snap or
            // detach an already attached window.
            FlushDeferredAfterDrag();
            return;
        }

        var deferredZoom = _deferredZoom;
        var zoomChanged = deferredZoom is { } pending && pending.Percent != ZoomPercent;
        if (deferredZoom is { } zoom)
        {
            ZoomPercent = zoom.Percent;
            UpdateZoomPresentation();
        }
        _deferredZoom = null;
        _relayoutAfterDrag = false;
        CompleteDragSnap(bypassSnap);
        PersistPosition();
        if (zoomChanged && deferredZoom is { Notify: true }) ZoomChanged?.Invoke(ZoomPercent);
    }

    private bool HasMovedPastDragThreshold() =>
        double.IsFinite(Left) && double.IsFinite(Top)
        && WidgetInteraction.IsDrag(_dragStartLeft, _dragStartTop, Left, Top);

    private void TrackNativeDragMovement()
    {
        if (!_dragActive || _applyingPosition || _dragMoved) return;
        if (!HasMovedPastDragThreshold()) return;
        _dragMoved = true;
        _edgeAnchors = default;
    }

    private void CompleteDragSnap(bool bypassSnap)
    {
        var work = SelectWorkArea(Left, Top, Width, Math.Max(ActualHeight, 1), preferNative: true);
        PlaceWithin(work, Left, Top, detectDrop: true, bypass: bypassSnap, persist: false);
    }

    private void PersistPosition()
    {
        var current = (Left, Top, _edgeAnchors);
        if (_lastPersistedPosition == current) return;
        _lastPersistedPosition = current;
        PositionChanged?.Invoke(Left, Top);
    }

    private void ApplyPinGlyph()
    {
        var label = Pinned ? UiText.Unpin : UiText.Pin;
        // Settings restore assigns Pinned first. The checked-event equality guard keeps
        // restoration silent while mouse, keyboard and UIA toggles share one save path.
        PinButton.IsChecked = Pinned;
        PinButton.ToolTip = label;
        PinRotate.Angle = Pinned ? 0 : -35;
        System.Windows.Automation.AutomationProperties.SetName(PinButton, label);
        System.Windows.Automation.AutomationProperties.SetHelpText(PinButton, Pinned
            ? UiText.T("Pinned. Keep the detail popup above other windows. Activate to unpin.", "고정됨. 상세 팝업을 다른 창 위에 유지합니다. 누르면 고정을 해제합니다.")
            : UiText.T("Unpinned. Activate to keep the detail popup above other windows.", "고정 해제됨. 누르면 상세 팝업을 다른 창 위에 유지합니다."));
    }

    private bool HeaderSourceIsInteractive(DependencyObject? source)
    {
        while (source is Visual && !ReferenceEquals(source, FlyoutSurface))
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.ComboBox
                or System.Windows.Controls.Primitives.ScrollBar or HistoryPlot
                || ReferenceEquals(source, StatusIndicator))
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void SetPixelPosition(int x, int y)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    private IReadOnlyList<ScreenRect> EnumerateWorkAreas()
    {
        var source = PresentationSource.FromVisual(this);
        var fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var areas = new List<ScreenRect>();
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            var area = screen.WorkingArea;
            var topLeft = fromDevice.Transform(new System.Windows.Point(area.Left, area.Top));
            var bottomRight = fromDevice.Transform(new System.Windows.Point(area.Right, area.Bottom));
            areas.Add(new ScreenRect(
                (int)topLeft.X,
                (int)topLeft.Y,
                (int)Math.Max(1, bottomRight.X - topLeft.X),
                (int)Math.Max(1, bottomRight.Y - topLeft.Y)));
        }

        return areas;
    }

}
