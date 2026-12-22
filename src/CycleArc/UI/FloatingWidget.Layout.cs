using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using CycleArc.Codex;

namespace CycleArc.UI;

public partial class FloatingWidget
{
    private static ScreenRect ScaleWorkArea(ScreenRect area, double factor) =>
        new(area.X, area.Y,
            (int)Math.Round(area.Width * factor, MidpointRounding.AwayFromZero),
            (int)Math.Round(area.Height * factor, MidpointRounding.AwayFromZero));

    private WidgetGridLayout ArrangeModules(int count, ScreenRect area)
    {
        var heights = new double[_modules.Count];
        for (var i = 0; i < _modules.Count; i++)
        {
            _modules[i].Measure(new System.Windows.Size(ModuleWidth, double.PositiveInfinity));
            heights[i] = _modules[i].DesiredSize.Height;
        }
        if (count == 0)
        {
            // Without an account the message is the whole widget.
            EmptyStateText.Measure(new System.Windows.Size(ModuleWidth, double.PositiveInfinity));
            heights = [EmptyStateText.DesiredSize.Height];
        }
        // Children measure unscaled under the LayoutTransform, so the work area is divided by
        // the scale to compare like with like. Wrapping then matches what the scaled widget
        // actually occupies on screen.
        var unscaled = ScaleWorkArea(area, 1 / Math.Max(ZoomScale, 0.01));
        var layout = WidgetGridLayout.For(count, headerHeight: 0, heights, unscaled,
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
            LastLayout = IsMini ? null : ArrangeModules(_modules.Count, target);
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
        // A direct Measure stops at the first element that still counts as measured, and the scroll
        // viewer's own parts sit between it and the modules. Modules bound after a zoom then left
        // the panel at its earlier size, and the window came out too narrow for the hairlines,
        // cutting the last account's border.
        foreach (var start in new DependencyObject[] { ModuleHost, ModuleScroller })
            for (var part = start; part is not null && part != content; part = VisualTreeHelper.GetParent(part))
                (part as UIElement)?.InvalidateMeasure();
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
        if (IsMini) return MiniSize();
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
