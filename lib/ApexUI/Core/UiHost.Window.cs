namespace ApexUI.Core;

// The window the app adapts to: its width class, and the parts a phone covers with a notch, system bars or keyboard.
public sealed partial class UiHost
{
    private float _insetLeft, _insetTop, _insetRight, _insetBottom;
    private float _keyboardPixels;
    private bool  _revealFocused;
    private List<Widget>? _moving;

    /// The window in logical units, including what SafeArea and the keyboard cover.
    public Size WindowSize => new(_pixelWidth / PixelScale, _pixelHeight / PixelScale);

    /// How wide the window is. Changes when it is resized, rotated, or UiScale changes.
    public WindowClass WindowClass { get; private set; } = WindowClass.Expanded;

    /// Raised before the next layout. Adaptive rebuilds its content from it.
    public event Action<WindowClass>? WindowClassChanged;

    /// Whether the platform is used with fingers first: a phone, a tablet, or a browser on one.
    public bool PrefersTouch => Platform.PrefersTouch;

    /// Enlarges the selected theme's controls for fingers (Theme.WithTouchSizes). Default: PrefersTouch.
    /// Applies to themes chosen with BindTheme, BindDarkMode and BindFontFamily, not to one assigned to Theme.
    public bool TouchSizes
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            ApplyTheme();
        }
    }

    /// What system bars, rounded corners and a notch cover at each edge, in logical units.
    public Thickness SafeArea
    {
        get
        {
            float s = PixelScale;
            return new Thickness(_insetLeft / s, _insetTop / s, _insetRight / s, _insetBottom / s);
        }
    }

    /// Height of the on-screen keyboard over the window's bottom edge, 0 while it is hidden.
    public float KeyboardHeight => _keyboardPixels / PixelScale;

    /// Keeps the root out of SafeArea and above the keyboard (default true). Turn off for an app that draws
    /// behind the system bars and reads SafeArea itself. Popups and dialogs always stay in ContentArea.
    public bool AvoidSafeArea
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            InvalidateAllLayout();
        }
    } = true;

    /// The window without SafeArea and the keyboard.
    public Rect ContentArea
    {
        get
        {
            var size = WindowSize;
            var safe = SafeArea;
            return new Rect(0f, 0f, size.Width, size.Height)
                .Deflate(safe with { Bottom = Math.Max(safe.Bottom, KeyboardHeight) });
        }
    }

    /// The system's Back button or gesture with no popup left to close.
    public event Action<BackEventArgs>? BackRequested;

    void IPlatformListener.InsetsChanged(float left, float top, float right, float bottom, float keyboardHeight)
    {
        if (left == _insetLeft && top == _insetTop && right == _insetRight && bottom == _insetBottom
            && keyboardHeight == _keyboardPixels) return;

        _revealFocused |= keyboardHeight > _keyboardPixels;
        _insetLeft      = left;
        _insetTop       = top;
        _insetRight     = right;
        _insetBottom    = bottom;
        _keyboardPixels = keyboardHeight;
        InvalidateAllLayout();
    }

    // Escape is what popups, menus and fields already listen to.
    bool IPlatformListener.Back()
    {
        if (IsPickingPixel)
        {
            CancelPixelPick();
            return true;
        }

        for (int i = _overlays.Count - 1; i >= 0; i--)
        {
            var overlay = _overlays[i];
            if (!overlay.IsHitTestVisible) continue;
            // In a text field Escape undoes the typing; Back should keep it.
            if (_focused is { EditsText: true }) ClearFocus();
            SendKeyDown(Key.Escape, KeyModifiers.None, repeat: false);
            _lastInputWasKeyboard = false;
            if (!_keyArgs.Handled && _overlays.Contains(overlay)) overlay.Close();
            return true;
        }

        var e = new BackEventArgs();
        BackRequested?.Invoke(e);
        return e.Handled;
    }

    /// Runs move, which may take widgets out of the window and put them back in a tree that was built outside it.
    /// Only those still outside afterwards are detached: a detach on the way would free images and drop focus.
    internal void MoveWidgets(Action move)
    {
        // Adaptive content can hold another Adaptive, which is rebuilt inside the outer one's move.
        if (_moving is not null)
        {
            move();
            return;
        }

        _moving = [];
        move();
        var moved = _moving;
        _moving = null;
        foreach (var widget in moved) widget.DetachIfOrphaned();
    }

    internal bool DetachLater(Widget widget)
    {
        if (_moving is null) return false;
        _moving.Add(widget);
        return true;
    }

    private void UpdateWindowClass()
    {
        if (_pixelWidth <= 0f) return;
        var next = WindowClasses.FromWidth(WindowSize.Width);
        if (next == WindowClass) return;
        WindowClass = next;
        WindowClassChanged?.Invoke(next);
    }

    // The keyboard may have covered the field that opened it. Called once the smaller layout is in place.
    private void RevealFocused()
    {
        if (!_revealFocused) return;
        _revealFocused = false;
        if (_focused is not { } focused || _keyboardPixels <= 0f) return;
        for (var p = focused.Parent; p is not null; p = p.Parent)
            if (p is Scroll scroll) scroll.ScrollIntoView(focused);
    }

    private void UpdateKeyboard()
    {
        if (_focused is { EditsText: true } field)
        {
            Platform.ShowKeyboard(field.KeyboardOptions);
            _revealFocused |= _keyboardPixels > 0f;
        }
        else
        {
            Platform.HideKeyboard();
        }
    }
}
