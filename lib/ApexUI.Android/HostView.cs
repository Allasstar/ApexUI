using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Views.InputMethods;
using AndroidInputType = Android.Text.InputTypes;

namespace ApexUI.Android;

/// The full-window view: Skia's surface, frames on the display's rhythm, fingers, mouse, keys and insets.
internal sealed class HostView : SurfaceView, ISurfaceHolderCallback2, Choreographer.IFrameCallback
{
    private readonly EglSurface _egl = new();
    private IPlatformListener? _listener;
    private bool _hasSurface;
    private bool _frameRequested;
    private int  _width, _height;
    private (float Left, float Top, float Right, float Bottom, float Keyboard) _insets;
    private int  _mouseButtons;
    private KeyboardOptions _keyboard;
    private bool _editing;

    public HostView(Context context) : base(context)
    {
        Focusable            = true;
        FocusableInTouchMode = true;
        if (OperatingSystem.IsAndroidVersionAtLeast(26)) DefaultFocusHighlightEnabled = false;
        Holder!.AddCallback(this);
    }

    private float Density => Resources!.DisplayMetrics!.Density;

    public void Start(IPlatformListener listener)
    {
        _listener = listener;
        SendInsets();
        if (_width > 0) listener.Resize(_width, _height, Density);
    }

    public void Close()
    {
        Choreographer.Instance!.RemoveFrameCallback(this);
        _listener?.Close();
        _listener = null;
        _egl.Dispose();
    }

    public bool Back() => _listener?.Back() ?? false;

    public bool TryReadPixel(int x, int y, out SKColor color) => _egl.TryReadPixel(x, y, out color);

    // ── Frames ────────────────────────────────────────────────────────────────

    public void RequestFrame()
    {
        if (_frameRequested || !_hasSurface) return;
        _frameRequested = true;
        Choreographer.Instance!.PostFrameCallback(this);
    }

    public void DoFrame(long frameTimeNanos)
    {
        _frameRequested = false;
        RenderFrame(TimeSpan.FromTicks(frameTimeNanos / TimeSpan.NanosecondsPerTick));
    }

    private void RenderFrame(TimeSpan time)
    {
        if (!_hasSurface || _listener is null || _egl.Canvas is not { } canvas) return;
        _listener.Render(canvas, time);
        if (_egl.Present()) return;

        _egl.Dispose();
        _egl.Attach(Holder!.Surface!);
        _egl.Resize(_width, _height);
        RequestFrame();
    }

    public void SurfaceCreated(ISurfaceHolder holder) => _egl.Attach(holder.Surface!);

    public void SurfaceChanged(ISurfaceHolder holder, Format format, int width, int height)
    {
        _hasSurface = true;
        _width      = width;
        _height     = height;
        _egl.Resize(width, height);
        _listener?.Resize(width, height, Density);
        RenderFrame(AndroidPlatform.Clock);
    }

    // Drawn before this returns, so a rotation never shows the old frame stretched.
    public void SurfaceRedrawNeeded(ISurfaceHolder holder) => RenderFrame(AndroidPlatform.Clock);

    public void SurfaceDestroyed(ISurfaceHolder holder)
    {
        _hasSurface     = false;
        _frameRequested = false;
        Choreographer.Instance!.RemoveFrameCallback(this);
        _egl.Detach();
    }

    // ── Insets ────────────────────────────────────────────────────────────────

    public override WindowInsets? OnApplyWindowInsets(WindowInsets? insets)
    {
        if (insets is null) return insets;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var bars     = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            var keyboard = insets.GetInsets(WindowInsets.Type.Ime());
            _insets = (bars.Left, bars.Top, bars.Right, bars.Bottom, keyboard.Bottom);
        }
        else
        {
#pragma warning disable CA1422, CS0618
            int bars = insets.StableInsetBottom;
            int all  = insets.SystemWindowInsetBottom;
            _insets = (insets.SystemWindowInsetLeft, insets.SystemWindowInsetTop, insets.SystemWindowInsetRight,
                Math.Min(bars, all), all > bars ? all : 0);
#pragma warning restore CA1422, CS0618
        }

        SendInsets();
        return insets;
    }

    private void SendInsets()
        => _listener?.InsetsChanged(_insets.Left, _insets.Top, _insets.Right, _insets.Bottom, _insets.Keyboard);

    // ── Fingers and mouse ─────────────────────────────────────────────────────

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e is null || _listener is null) return false;
        if (e.GetToolType(0) == MotionEventToolType.Mouse) return OnMouse(e);

        switch (e.ActionMasked)
        {
            case MotionEventActions.Down or MotionEventActions.PointerDown:
                SendTouch(e, e.ActionIndex, TouchPhase.Began);
                break;
            case MotionEventActions.Move:
                for (int i = 0; i < e.PointerCount; i++) SendTouch(e, i, TouchPhase.Moved);
                break;
            case MotionEventActions.Up or MotionEventActions.PointerUp:
                SendTouch(e, e.ActionIndex, TouchPhase.Ended);
                break;
            case MotionEventActions.Cancel:
                for (int i = 0; i < e.PointerCount; i++) SendTouch(e, i, TouchPhase.Cancelled);
                break;
        }
        return true;
    }

    private void SendTouch(MotionEvent e, int index, TouchPhase phase)
        => _listener?.Touch(e.GetPointerId(index), phase, e.GetX(index), e.GetY(index));

    public override bool OnGenericMotionEvent(MotionEvent? e)
    {
        if (e is null || _listener is null || (e.Source & InputSourceType.ClassPointer) == 0) return base.OnGenericMotionEvent(e);
        if (e.ActionMasked != MotionEventActions.Scroll) return OnMouse(e) || base.OnGenericMotionEvent(e);
        var modifiers = AndroidKeys.Modifiers(e.MetaState);
        _listener.PointerMove(e.GetX(), e.GetY(), modifiers);
        _listener.Wheel(e.GetAxisValue(Axis.Hscroll), e.GetAxisValue(Axis.Vscroll), modifiers);
        return true;
    }

    private bool OnMouse(MotionEvent e)
    {
        var modifiers = AndroidKeys.Modifiers(e.MetaState);
        float x = e.GetX(), y = e.GetY();
        switch (e.ActionMasked)
        {
            case MotionEventActions.Move or MotionEventActions.HoverMove or MotionEventActions.HoverEnter:
                _listener!.PointerMove(x, y, modifiers);
                return true;
            // ButtonPress follows with the button that went down.
            case MotionEventActions.Down:
                return true;
            case MotionEventActions.ButtonPress:
                SetMouseButton(e.ActionButton, down: true, x, y, modifiers);
                return true;
            case MotionEventActions.ButtonRelease:
                SetMouseButton(e.ActionButton, down: false, x, y, modifiers);
                return true;
            case MotionEventActions.Up or MotionEventActions.Cancel:
                SetMouseButton(MotionEventButtonState.Primary, down: false, x, y, modifiers);
                SetMouseButton(MotionEventButtonState.Secondary, down: false, x, y, modifiers);
                SetMouseButton(MotionEventButtonState.Tertiary, down: false, x, y, modifiers);
                return true;
            default:
                return false;
        }
    }

    private void SetMouseButton(MotionEventButtonState state, bool down, float x, float y, KeyModifiers modifiers)
    {
        var button = state switch
        {
            MotionEventButtonState.Primary   => PointerButton.Left,
            MotionEventButtonState.Secondary => PointerButton.Right,
            MotionEventButtonState.Tertiary  => PointerButton.Middle,
            _                                => PointerButton.None,
        };
        if (button == PointerButton.None || (_mouseButtons & (int)state) != 0 == down) return;
        _mouseButtons ^= (int)state;
        if (down) _listener?.PointerDown(x, y, button, modifiers);
        else      _listener?.PointerUp(x, y, button, modifiers);
    }

    // ── Keys ──────────────────────────────────────────────────────────────────

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
    {
        if (e is null || _listener is null || keyCode == Keycode.Back) return base.OnKeyDown(keyCode, e);
        var key  = AndroidKeys.Map(keyCode);
        int text = e.GetUnicodeChar(e.MetaState);
        if (key == Key.Unknown && text == 0) return base.OnKeyDown(keyCode, e);

        if (key != Key.Unknown) _listener.KeyDown(key, AndroidKeys.Modifiers(e.MetaState));
        // A combining accent comes as a negative number; it has no text of its own.
        if (text >= ' ' && text != 0x7F && !e.IsCtrlPressed && !e.IsMetaPressed)
            _listener?.TextEntered(char.ConvertFromUtf32(text));
        return true;
    }

    public override bool OnKeyUp(Keycode keyCode, KeyEvent? e)
    {
        var key = AndroidKeys.Map(keyCode);
        if (e is null || _listener is null || key == Key.Unknown) return base.OnKeyUp(keyCode, e);
        _listener.KeyUp(key, AndroidKeys.Modifiers(e.MetaState));
        return true;
    }

    // ── On-screen keyboard ────────────────────────────────────────────────────

    private InputMethodManager Keyboard => (InputMethodManager)Context!.GetSystemService(Context.InputMethodService)!;

    public void ShowKeyboard(KeyboardOptions options)
    {
        _keyboard = options;
        _editing  = true;
        RequestFocus();
        // Also ends the keyboard's unfinished word, which belongs to where the caret was.
        Keyboard.RestartInput(this);
        Keyboard.ShowSoftInput(this, 0);
    }

    public void HideKeyboard()
    {
        if (!_editing) return;
        _editing = false;
        HideKeyboardKeepingFocus();
        Keyboard.RestartInput(this);
    }

    // After Done the field keeps focus, and a tap on it brings the keyboard back.
    public void HideKeyboardKeepingFocus() => Keyboard.HideSoftInputFromWindow(WindowToken, HideSoftInputFlags.None);

    public override bool OnCheckIsTextEditor() => _editing;

    public override IInputConnection? OnCreateInputConnection(EditorInfo? info)
    {
        if (!_editing || info is null || _listener is null) return null;
        info.InputType = _keyboard.Kind switch
        {
            KeyboardKind.Integer => AndroidInputType.ClassNumber | AndroidInputType.NumberFlagSigned,
            KeyboardKind.Decimal => AndroidInputType.ClassNumber | AndroidInputType.NumberFlagSigned | AndroidInputType.NumberFlagDecimal,
            _ when _keyboard.IsPassword  => AndroidInputType.ClassText | AndroidInputType.TextVariationPassword,
            _ when _keyboard.IsMultiLine => AndroidInputType.ClassText | AndroidInputType.TextFlagMultiLine,
            _ => AndroidInputType.ClassText,
        };
        var action = _keyboard.IsMultiLine ? ImeAction.None : ImeAction.Done;
        info.ImeOptions = (ImeFlags)(int)action | ImeFlags.NoFullscreen | ImeFlags.NoExtractUi;
        return new KeyboardConnection(this, _listener);
    }
}
