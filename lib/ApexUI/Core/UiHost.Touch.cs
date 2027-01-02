namespace ApexUI.Core;

// Fingers. A finger that lands may become a tap, a drag of the widget under it, scrolling, zooming or a right click,
// so the press is held back until it is clear which:
//   lifted in place           → press and release, a click
//   rested for PressDelay     → press, so the widget shows it; still cancelled if the finger starts to scroll
//   rested for HoldDelay      → right click (or, where DragsAfterHold, a drag once it moves)
//   moved past TouchSlop      → the nearest widget that drags or scrolls that way decides
// Presses, moves and releases then reach widgets exactly as from a mouse, with Kind = Touch.
public sealed partial class UiHost
{
    private static readonly TimeSpan PressDelay       = TimeSpan.FromMilliseconds(90);
    private static readonly TimeSpan HoldDelay        = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan VelocityWindow   = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan MaxFlingStep     = TimeSpan.FromMilliseconds(50);
    private const float TouchSlop     = 8f;
    private const float MinFlingSpeed = 60f;    // units per second
    private const float MaxFlingSpeed = 6000f;
    private const float FlingFriction = 2.6f;   // speed falls by e^-FlingFriction each second

    private enum TouchState { None, Waiting, Pressed, Held, Dragging, Scrolling, Zooming, Ignored }

    private readonly Action           _onPressDelay;
    private readonly Action           _onHold;
    private readonly Action<TimeSpan> _onFling;

    private TouchState _touchState;
    private int     _fingerId = -1, _secondFingerId = -1;
    private Widget? _touchHit;
    private float   _touchStartX, _touchStartY;
    private float   _touchX, _touchY;
    private float   _secondX, _secondY;
    private IDisposable? _pressTimer;
    private IDisposable? _holdTimer;

    private Widget? _scrollWidget;   // also an ITouchScrollable; null swallows the finger
    private Widget? _zoomWidget;     // also an ITouchZoomable

    private readonly (TimeSpan Time, float X, float Y)[] _touchSamples = new (TimeSpan, float, float)[8];
    private int _touchSampleCount;

    private Widget?  _flingWidget;
    private float    _flingX, _flingY;
    private TimeSpan _flingTime;

    void IPlatformListener.Touch(int id, TouchPhase phase, float px, float py)
    {
        EnsureLayout();
        float x = px / PixelScale;
        float y = py / PixelScale;
        PointerKind = PointerKind.Touch;
        _lastInputWasKeyboard = false;

        switch (phase)
        {
            case TouchPhase.Began when _fingerId < 0:       BeginTouch(id, x, y);       break;
            case TouchPhase.Began when _secondFingerId < 0: BeginSecondTouch(id, x, y); break;
            case TouchPhase.Moved when id == _fingerId:
                MoveTouch(x, y);
                break;
            case TouchPhase.Moved when id == _secondFingerId:
                ZoomTo(_touchX, _touchY, x, y);
                break;
            case TouchPhase.Ended or TouchPhase.Cancelled when id == _secondFingerId:
                _secondFingerId = -1;
                ZoomToScroll();
                break;
            case TouchPhase.Ended or TouchPhase.Cancelled when id == _fingerId:
                if (_touchState == TouchState.Zooming)
                {
                    _fingerId       = _secondFingerId;
                    _secondFingerId = -1;
                    _touchX         = _secondX;
                    _touchY         = _secondY;
                    ZoomToScroll();
                    break;
                }
                if (phase == TouchPhase.Ended) LiftTouch(x, y);
                EndTouch();
                break;
        }
    }

    private void BeginTouch(int id, float x, float y)
    {
        _fingerId = id;
        _touchStartX = _touchX = x;
        _touchStartY = _touchY = y;
        _touchSampleCount = 0;
        AddSample(x, y);

        if (PickMove(x, y))
        {
            _touchState = TouchState.Waiting;
            return;
        }

        _touchHit = HitTestAll(x, y);
        // A finger on content that is still moving stops and holds it; it presses nothing.
        if (_flingWidget is { } moving && IsWithin(_touchHit, moving))
        {
            StopFling();
            _scrollWidget = moving;
            _touchState   = TouchState.Scrolling;
            return;
        }

        StopFling();
        _touchState = TouchState.Waiting;
        _pressTimer = Platform.StartTimer(PressDelay, _onPressDelay);
        _holdTimer  = Platform.StartTimer(HoldDelay, _onHold);
    }

    private void BeginSecondTouch(int id, float x, float y)
    {
        if (_touchState is not (TouchState.Waiting or TouchState.Pressed or TouchState.Scrolling) || IsPickingPixel) return;
        var target = _touchHit;
        while (target is not null && target is not ITouchZoomable) target = target.Parent;
        if (target is null) return;

        StopTouchTimers();
        CancelPress();
        _secondFingerId = id;
        _secondX        = x;
        _secondY        = y;
        _zoomWidget     = target;
        _touchState     = TouchState.Zooming;
    }

    private void MoveTouch(float x, float y)
    {
        if (PickMove(x, y))
        {
            _touchX = x;
            _touchY = y;
            return;
        }

        switch (_touchState)
        {
            case TouchState.Waiting or TouchState.Pressed or TouchState.Held:
                if (MathF.Abs(x - _touchStartX) < TouchSlop && MathF.Abs(y - _touchStartY) < TouchSlop) return;
                StopTouchTimers();
                StartMoving(x, y);
                break;

            case TouchState.Dragging:
                MoveAt(x, y);
                break;

            case TouchState.Scrolling:
                ScrollFinger(_scrollWidget, x - _touchX, y - _touchY);
                break;

            case TouchState.Zooming:
                ZoomTo(x, y, _secondX, _secondY);
                return;
        }

        _touchX = x;
        _touchY = y;
        AddSample(x, y);
    }

    // The finger left its starting point: decide whether it drags the widget it landed on or scrolls an ancestor.
    private void StartMoving(float x, float y)
    {
        float dx = x - _touchStartX;
        float dy = y - _touchStartY;
        if (_touchState != TouchState.Held && FindScrollTarget(dx, dy, out _scrollWidget))
        {
            CancelPress();
            ClearHover();
            _touchState = TouchState.Scrolling;
            return;
        }

        if (_touchState == TouchState.Waiting) PressAt(_touchStartX, _touchStartY, PointerButton.Left);
        FocusOnPress(_touchHit);
        _touchState = TouchState.Dragging;
        MoveAt(x, y);
    }

    // True when the finger scrolls: target is the nearest widget that moved, or failing that the nearest one with
    // content along the axis, which is at its end and will move once the finger turns back.
    private bool FindScrollTarget(float dx, float dy, out Widget? target)
    {
        var axis = MathF.Abs(dx) > MathF.Abs(dy) ? Axes.Horizontal : Axes.Vertical;
        target = null;
        for (var w = _touchHit; w is not null; w = w.Parent)
        {
            var (lx, ly) = w.PointFromWindow(_touchStartX, _touchStartY);
            if ((w.TouchDragAt(lx, ly) & axis) != 0) return target is not null;
            if (w is not ITouchScrollable scrollable || !scrollable.CanScroll(axis)) continue;
            if (ScrollFinger(w, dx, dy))
            {
                target = w;
                return true;
            }
            target ??= w;
        }
        return target is not null;
    }

    // Maps a window distance into the widget's layout units, so content inside a zoomed view stays under the finger.
    private static bool ScrollFinger(Widget? widget, float dx, float dy)
    {
        if (widget is not ITouchScrollable scrollable || widget.Host is null) return false;
        float scale = ScaleOf(widget);
        return scrollable.ScrollByTouch(dx / scale, dy / scale);
    }

    private static float ScaleOf(Widget widget)
    {
        float scale = 1f;
        for (var p = widget.Parent; p is not null; p = p.Parent) scale *= p.ChildTransform.Scale;
        return scale;
    }

    private void LiftTouch(float x, float y)
    {
        if (IsPickingPixel)
        {
            PickPress(x, y, PointerButton.Left);
            return;
        }

        switch (_touchState)
        {
            case TouchState.Waiting:
                PressAt(_touchStartX, _touchStartY, PointerButton.Left);
                Tap(_touchStartX, _touchStartY);
                break;

            case TouchState.Pressed:
                Tap(x, y);
                break;

            case TouchState.Held:
                CancelPress();
                RightClick();
                break;

            case TouchState.Dragging:
                ReleaseAt(x, y, PointerButton.Left);
                break;

            case TouchState.Scrolling:
                AddSample(x, y);
                StartFling();
                break;
        }
    }

    private void Tap(float x, float y)
    {
        var before = _focused;
        // The press may have closed the popup the finger was on.
        if (_touchHit is null || _touchHit.Host == this) FocusOnPress(_touchHit);
        ReleaseAt(x, y, PointerButton.Left);
        // The user may have closed the keyboard; a tap on the field that still has focus brings it back.
        if (before is { EditsText: true } && before == _focused) UpdateKeyboard();
    }

    // Everything a finger leaves behind. Also runs when the system takes the finger away.
    private void EndTouch()
    {
        StopTouchTimers();
        if (_fingerId < 0) return;
        CancelPress();
        _fingerId     = _secondFingerId = -1;
        _touchState   = TouchState.None;
        _touchHit     = null;
        _scrollWidget = null;
        _zoomWidget   = null;
        ClearHover();
    }

    private void ClearHover()
    {
        UpdateHover(null, _touchX, _touchY);
        _pointerX = _pointerY = float.NaN;
    }

    // Ends a press without a release or click; widgets reset their drags in OnPointerCaptureLost.
    private void CancelPress()
    {
        if (_buttonsDown == 0) return;
        _buttonsDown = 0;
        var pressed = _pressed;
        _pressed = null;
        if (pressed is not null)
        {
            pressed.IsPressed = false;
            pressed.Invalidate();
        }
        if (_capture is not null) ReleaseCapture();
    }

    private void StopTouchTimers()
    {
        _pressTimer?.Dispose();
        _holdTimer?.Dispose();
        _pressTimer = _holdTimer = null;
    }

    private void PressHeldFinger()
    {
        _pressTimer?.Dispose();
        _pressTimer = null;
        if (_touchState != TouchState.Waiting) return;
        EnsureLayout();
        _touchState = TouchState.Pressed;
        PressAt(_touchStartX, _touchStartY, PointerButton.Left);
    }

    private void HoldFinger()
    {
        StopTouchTimers();
        if (_touchState is not (TouchState.Waiting or TouchState.Pressed)) return;
        EnsureLayout();
        for (var w = _touchHit; w is not null; w = w.Parent)
        {
            var (lx, ly) = w.PointFromWindow(_touchStartX, _touchStartY);
            if (!w.DragsAfterHold && w.TouchDragAt(lx, ly) == Axes.None) continue;
            _touchState = TouchState.Held;
            return;
        }

        if (!RightClick()) return;
        CancelPress();
        ClearHover();
        _touchState = TouchState.Ignored;
    }

    // Sent beside the left press, which stays as it was when no widget wants the right one.
    private bool RightClick()
    {
        if (_touchHit is not { } hit || hit.Host != this) return false;
        int overlays = _overlays.Count;
        FillPointer(_pointerArgs, _touchStartX, _touchStartY, PointerButton.Right, 1);
        Route(hit, InputKind.PointerPressed, _pointerArgs);
        bool handled = _pointerArgs.Handled;
        if (hit.Host != this) return true;
        FillPointer(_pointerArgs, _touchStartX, _touchStartY, PointerButton.Right, 1);
        Route(hit, InputKind.PointerReleased, _pointerArgs);
        return handled || _pointerArgs.Handled || _overlays.Count > overlays;
    }

    // ── Two fingers ───────────────────────────────────────────────────────────

    private void ZoomTo(float x1, float y1, float x2, float y2)
    {
        float before = MathF.Max(1f, MathF.Sqrt(Square(_secondX - _touchX) + Square(_secondY - _touchY)));
        float after  = MathF.Max(1f, MathF.Sqrt(Square(x2 - x1) + Square(y2 - y1)));
        float fromX  = (_touchX + _secondX) * 0.5f, fromY = (_touchY + _secondY) * 0.5f;
        float toX    = (x1 + x2) * 0.5f,            toY   = (y1 + y2) * 0.5f;
        (_touchX, _touchY, _secondX, _secondY) = (x1, y1, x2, y2);

        if (_zoomWidget is not { Host: not null } widget) return;
        float scale  = ScaleOf(widget);
        var (lx, ly) = widget.PointFromWindow(toX, toY);
        ((ITouchZoomable)widget).ZoomByTouch(lx, ly, after / before, (toX - fromX) / scale, (toY - fromY) / scale);
    }

    private static float Square(float v) => v * v;

    // One finger left: it goes on panning what the two zoomed.
    private void ZoomToScroll()
    {
        if (_touchState != TouchState.Zooming) return;
        _scrollWidget     = _zoomWidget is ITouchScrollable ? _zoomWidget : null;
        _zoomWidget       = null;
        _touchState       = TouchState.Scrolling;
        _touchSampleCount = 0;
        AddSample(_touchX, _touchY);
    }

    // ── Fling ─────────────────────────────────────────────────────────────────

    private void AddSample(float x, float y)
    {
        _touchSamples[_touchSampleCount % _touchSamples.Length] = (Platform.Now, x, y);
        _touchSampleCount++;
    }

    private void StartFling()
    {
        if (_scrollWidget is null) return;
        var now    = Platform.Now;
        var newest = _touchSamples[(_touchSampleCount - 1) % _touchSamples.Length];
        var oldest = newest;
        int kept   = Math.Min(_touchSampleCount, _touchSamples.Length);
        for (int i = 2; i <= kept; i++)
        {
            var sample = _touchSamples[(_touchSampleCount - i) % _touchSamples.Length];
            if (now - sample.Time > VelocityWindow) break;
            oldest = sample;
        }

        float seconds = (float)(newest.Time - oldest.Time).TotalSeconds;
        if (seconds <= 0f) return;
        _flingX = Math.Clamp((newest.X - oldest.X) / seconds, -MaxFlingSpeed, MaxFlingSpeed);
        _flingY = Math.Clamp((newest.Y - oldest.Y) / seconds, -MaxFlingSpeed, MaxFlingSpeed);
        if (MathF.Max(MathF.Abs(_flingX), MathF.Abs(_flingY)) < MinFlingSpeed) return;

        _flingWidget = _scrollWidget;
        _flingTime   = now;
        RequestAnimationFrame(_onFling);
    }

    private void Fling(TimeSpan frameTime)
    {
        if (_flingWidget is not { } widget) return;
        var step = frameTime - _flingTime;
        if (step <= TimeSpan.Zero)
        {
            RequestAnimationFrame(_onFling);
            return;
        }

        _flingTime = frameTime;
        float seconds = (float)(step < MaxFlingStep ? step : MaxFlingStep).TotalSeconds;
        float decay   = MathF.Exp(-FlingFriction * seconds);
        float travel  = (1f - decay) / FlingFriction;
        bool  moved   = ScrollFinger(widget, _flingX * travel, _flingY * travel);
        _flingX *= decay;
        _flingY *= decay;

        if (!moved || MathF.Max(MathF.Abs(_flingX), MathF.Abs(_flingY)) < MinFlingSpeed * 0.25f) StopFling();
        else RequestAnimationFrame(_onFling);
    }

    private void StopFling() => _flingWidget = null;
}
