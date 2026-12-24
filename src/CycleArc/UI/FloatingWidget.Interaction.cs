using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using CycleArc.Codex;

namespace CycleArc.UI;

public partial class FloatingWidget
{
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
        _pressedProfileId = ModuleAt(e.OriginalSource as DependencyObject)?.ProfileId
            ?? Ancestors(e.OriginalSource as DependencyObject).OfType<WidgetMiniSegment>().FirstOrDefault()?.ProfileId;
        _pressClicks = e.ClickCount;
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

    // The window holds the mouse from the press on, so it would show its move cursor at once.
    // Until the press has become a drag it is still a click on the account.
    private void OnQueryCursor(object sender, QueryCursorEventArgs e)
    {
        if (_drag is not { IsDragging: false } || string.IsNullOrEmpty(_pressedProfileId)) return;
        e.Cursor = System.Windows.Input.Cursors.Hand;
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
            _tray.Suppress(true);
            ClosePreviews();
            SetPosition(position.Left, position.Top);
        }
    }

    private void FinishDrag(bool allowClick) => FinishDragCore(allowClick, false, null);

    private void FinishDragCore(bool allowClick, bool bypassEdgeSnap, System.Windows.Point? pointer)
    {
        var gesture = _drag;
        var pressed = _pressedProfileId;
        var clicks = _pressClicks;
        _pressClicks = 0;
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
            _tray.Suppress(false);
            return;
        }
        if (_sizeApplyPending) Relayout();
        if (gesture is null || !allowClick) return;
        if (!string.IsNullOrEmpty(pressed))
        {
            // The rest of a double-click, like the tray icon's: it must not close the popup its
            // first click opened. It only gives a popup that is open the keyboard back.
            if (clicks > 1 && _clickReachedDetails) { FlyoutFocusRequested?.Invoke(); return; }
            if (IsMini)
            {
                // Keep Ctrl +/- on the widget after a switch; opening details moves on to the popup.
                TakeKeyboardFocus();
                // Focusing the window alone returns the keyboard to the account that had it last.
                MiniPanel.Segments.FirstOrDefault(segment => segment.ProfileId == pressed)?.FocusByPointer();
            }
            _clickReachedDetails = ActivateAccount(pressed);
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
}
