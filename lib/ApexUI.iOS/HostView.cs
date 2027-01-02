using CoreAnimation;
using ObjCRuntime;
using SkiaSharp.Views.iOS;

namespace ApexUI.iOS;

/// The full-window view: Skia's Metal surface drawn on request, fingers, the on-screen and a hardware keyboard, insets.
internal sealed class HostView : SKMetalView, IUIKeyInput
{
    private readonly Dictionary<IntPtr, int> _touches = [];
    private readonly NSObject _keyboardObserver;
    private IPlatformListener? _listener;
    private SKSurface?      _surface;
    private SKBitmap?       _pixel;
    private KeyboardOptions _keyboard;
    private bool  _editing;
    private int   _nextTouch;
    private nfloat _keyboardHeight;

    public HostView() : base(UIScreen.MainScreen.Bounds)
    {
        // One frame per SetNeedsDisplay instead of a constant loop.
        Paused                = true;
        EnableSetNeedsDisplay = true;
        // Reading a pixel back for the eyedropper needs a readable drawable.
        FramebufferOnly        = false;
        MultipleTouchEnabled   = true;
        UserInteractionEnabled = true;
        PaintSurface     += Paint;
        _keyboardObserver = UIKeyboard.Notifications.ObserveWillChangeFrame(OnKeyboardFrame);
    }

    private float Scale => (float)ContentScaleFactor;

    public void Start(IPlatformListener listener)
    {
        _listener = listener;
        SendSize();
        BecomeFirstResponder();
    }

    public void Close()
    {
        _keyboardObserver.Dispose();
        _listener?.Close();
        _listener = null;
    }

    // ── Frames ────────────────────────────────────────────────────────────────

    public void RequestFrame() => SetNeedsDisplay();

    private void Paint(object? sender, SKPaintMetalSurfaceEventArgs e)
    {
        _surface = e.Surface;
        _listener?.Render(e.Surface.Canvas, IosPlatform.Clock);
        _surface = null;
    }

    public bool TryReadPixel(int x, int y, out SKColor color)
    {
        color = default;
        if (_surface is null) return false;
        _pixel ??= new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!_surface.ReadPixels(_pixel.Info, _pixel.GetPixels(), _pixel.RowBytes, x, y)) return false;
        color = _pixel.GetPixel(0, 0);
        return true;
    }

    public override void LayoutSubviews()
    {
        base.LayoutSubviews();
        SendSize();
    }

    public override void SafeAreaInsetsDidChange()
    {
        base.SafeAreaInsetsDidChange();
        SendInsets();
    }

    private void SendSize()
    {
        if (_listener is null || Bounds.Width <= 0) return;
        float scale = Scale;
        _listener.Resize((float)Bounds.Width * scale, (float)Bounds.Height * scale, scale);
        SendInsets();
        RequestFrame();
    }

    private void SendInsets()
    {
        float scale = Scale;
        var safe = SafeAreaInsets;
        _listener?.InsetsChanged((float)safe.Left * scale, (float)safe.Top * scale, (float)safe.Right * scale,
            (float)safe.Bottom * scale, (float)_keyboardHeight * scale);
    }

    private void OnKeyboardFrame(object? sender, UIKeyboardEventArgs e)
    {
        // In screen coordinates; on an iPad the window may cover only part of the screen.
        var covered = CGRect.Intersect(ConvertRectFromView(e.FrameEnd, null), Bounds);
        _keyboardHeight = covered.IsEmpty ? 0 : covered.Height;
        SendInsets();
        RequestFrame();
    }

    // ── Fingers ───────────────────────────────────────────────────────────────

    public override void TouchesBegan(NSSet touches, UIEvent? evt)     => Send(touches, TouchPhase.Began);
    public override void TouchesMoved(NSSet touches, UIEvent? evt)     => Send(touches, TouchPhase.Moved);
    public override void TouchesEnded(NSSet touches, UIEvent? evt)     => Send(touches, TouchPhase.Ended);
    public override void TouchesCancelled(NSSet touches, UIEvent? evt) => Send(touches, TouchPhase.Cancelled);

    private void Send(NSSet touches, TouchPhase phase)
    {
        float scale = Scale;
        foreach (UITouch touch in touches)
        {
            // UIKit keeps one UITouch object per finger for as long as it is down.
            IntPtr key = touch.Handle;
            if (phase == TouchPhase.Began) _touches[key] = _nextTouch++;
            if (!_touches.TryGetValue(key, out int id)) continue;
            if (phase is TouchPhase.Ended or TouchPhase.Cancelled) _touches.Remove(key);
            var point = touch.LocationInView(this);
            _listener?.Touch(id, phase, (float)point.X * scale, (float)point.Y * scale);
        }
    }

    // ── Text and keys ─────────────────────────────────────────────────────────

    public override bool CanBecomeFirstResponder => true;

    // Without a field the view still takes hardware keys, and this empty view keeps the on-screen keyboard away.
    private readonly UIView _noKeyboard = new();

    public override UIView InputView => _editing ? null! : _noKeyboard;

    public void ShowKeyboard(KeyboardOptions options)
    {
        _keyboard = options;
        _editing  = true;
        BecomeFirstResponder();
        ReloadInputViews();
    }

    public void HideKeyboard()
    {
        if (!_editing) return;
        _editing = false;
        ReloadInputViews();
    }

    public bool HasText => true;

    public void InsertText(string text)
    {
        switch (text)
        {
            case "\n":
                Press(Key.Enter);
                // Like Done on other phones: the field keeps focus, and a tap on it brings the keyboard back.
                if (_editing && !_keyboard.IsMultiLine) HideKeyboard();
                break;
            case "\t":
                Press(Key.Tab);
                break;
            default:
                _listener?.TextEntered(text);
                break;
        }
    }

    public void DeleteBackward() => Press(Key.Backspace);

    // Read by UIKit whenever the keyboard opens or ReloadInputViews runs.
    [Export("keyboardType")]
    public UIKeyboardType KeyboardType => _keyboard.Kind switch
    {
        // The plain number pads have no minus sign.
        KeyboardKind.Integer or KeyboardKind.Decimal => UIKeyboardType.NumbersAndPunctuation,
        _ => UIKeyboardType.Default,
    };

    [Export("isSecureTextEntry")]
    public bool SecureTextEntry => _keyboard.IsPassword;

    [Export("returnKeyType")]
    public UIReturnKeyType ReturnKeyType => _keyboard.IsMultiLine ? UIReturnKeyType.Default : UIReturnKeyType.Done;

    // Corrections replace text already in the field, which UIKeyInput cannot do.
    [Export("autocorrectionType")]
    public UITextAutocorrectionType AutocorrectionType => UITextAutocorrectionType.No;

    [Export("autocapitalizationType")]
    public UITextAutocapitalizationType AutocapitalizationType => UITextAutocapitalizationType.None;

    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        if (!SendKeys(presses, down: true)) base.PressesBegan(presses, evt);
    }

    public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        if (!SendKeys(presses, down: false)) base.PressesEnded(presses, evt);
    }

    public override void PressesCancelled(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        if (!SendKeys(presses, down: false)) base.PressesCancelled(presses, evt);
    }

    // Keys that also type are passed on, and come back through InsertText and DeleteBackward.
    private bool SendKeys(NSSet<UIPress> presses, bool down)
    {
        bool handled = false;
        foreach (UIPress press in presses)
        {
            if (press.Key is not { } uiKey) continue;
            var key = IosKeys.Map(uiKey.KeyCode);
            if (key == Key.Unknown) continue;
            var modifiers = IosKeys.Modifiers(uiKey.ModifierFlags);
            bool command  = (modifiers & (KeyModifiers.Super | KeyModifiers.Control)) != 0;
            if (!command && key is Key.Enter or Key.Backspace or Key.Tab) continue;
            if (down) _listener?.KeyDown(key, modifiers);
            else      _listener?.KeyUp(key, modifiers);
            handled |= command || !IosKeys.Types(key);
        }
        return handled;
    }

    private void Press(Key key)
    {
        _listener?.KeyDown(key, KeyModifiers.None);
        _listener?.KeyUp(key, KeyModifiers.None);
    }
}
