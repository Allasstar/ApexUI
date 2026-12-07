namespace ApexUI.Web;

internal static class WebInput
{
    public const int PointerMove   = 0;
    public const int PointerDown   = 1;
    public const int PointerUp     = 2;
    public const int PointerCancel = 3;

    public static Key MapKey(string code) => code switch
    {
        "KeyA" => Key.A,
        "KeyB" => Key.B,
        "KeyC" => Key.C,
        "KeyD" => Key.D,
        "KeyE" => Key.E,
        "KeyF" => Key.F,
        "KeyG" => Key.G,
        "KeyH" => Key.H,
        "KeyI" => Key.I,
        "KeyJ" => Key.J,
        "KeyK" => Key.K,
        "KeyL" => Key.L,
        "KeyM" => Key.M,
        "KeyN" => Key.N,
        "KeyO" => Key.O,
        "KeyP" => Key.P,
        "KeyQ" => Key.Q,
        "KeyR" => Key.R,
        "KeyS" => Key.S,
        "KeyT" => Key.T,
        "KeyU" => Key.U,
        "KeyV" => Key.V,
        "KeyW" => Key.W,
        "KeyX" => Key.X,
        "KeyY" => Key.Y,
        "KeyZ" => Key.Z,

        "Digit0" => Key.D0,
        "Digit1" => Key.D1,
        "Digit2" => Key.D2,
        "Digit3" => Key.D3,
        "Digit4" => Key.D4,
        "Digit5" => Key.D5,
        "Digit6" => Key.D6,
        "Digit7" => Key.D7,
        "Digit8" => Key.D8,
        "Digit9" => Key.D9,

        "F1"  => Key.F1,
        "F2"  => Key.F2,
        "F3"  => Key.F3,
        "F4"  => Key.F4,
        "F5"  => Key.F5,
        "F6"  => Key.F6,
        "F7"  => Key.F7,
        "F8"  => Key.F8,
        "F9"  => Key.F9,
        "F10" => Key.F10,
        "F11" => Key.F11,
        "F12" => Key.F12,

        "Space"       => Key.Space,
        "Enter"       => Key.Enter,
        "Tab"         => Key.Tab,
        "Backspace"   => Key.Backspace,
        "Escape"      => Key.Escape,
        "Insert"      => Key.Insert,
        "Delete"      => Key.Delete,
        "ArrowLeft"   => Key.Left,
        "ArrowRight"  => Key.Right,
        "ArrowUp"     => Key.Up,
        "ArrowDown"   => Key.Down,
        "Home"        => Key.Home,
        "End"         => Key.End,
        "PageUp"      => Key.PageUp,
        "PageDown"    => Key.PageDown,
        "CapsLock"    => Key.CapsLock,
        "ScrollLock"  => Key.ScrollLock,
        "NumLock"     => Key.NumLock,
        "PrintScreen" => Key.PrintScreen,
        "Pause"       => Key.Pause,
        "ContextMenu" => Key.Menu,

        "Quote"        => Key.Apostrophe,
        "Comma"        => Key.Comma,
        "Minus"        => Key.Minus,
        "Period"       => Key.Period,
        "Slash"        => Key.Slash,
        "Semicolon"    => Key.Semicolon,
        "Equal"        => Key.Equal,
        "BracketLeft"  => Key.LeftBracket,
        "Backslash"    => Key.Backslash,
        "BracketRight" => Key.RightBracket,
        "Backquote"    => Key.GraveAccent,

        "Numpad0"        => Key.Keypad0,
        "Numpad1"        => Key.Keypad1,
        "Numpad2"        => Key.Keypad2,
        "Numpad3"        => Key.Keypad3,
        "Numpad4"        => Key.Keypad4,
        "Numpad5"        => Key.Keypad5,
        "Numpad6"        => Key.Keypad6,
        "Numpad7"        => Key.Keypad7,
        "Numpad8"        => Key.Keypad8,
        "Numpad9"        => Key.Keypad9,
        "NumpadDecimal"  => Key.KeypadDecimal,
        "NumpadDivide"   => Key.KeypadDivide,
        "NumpadMultiply" => Key.KeypadMultiply,
        "NumpadSubtract" => Key.KeypadSubtract,
        "NumpadAdd"      => Key.KeypadAdd,
        "NumpadEnter"    => Key.KeypadEnter,
        "NumpadEqual"    => Key.KeypadEqual,

        "ShiftLeft"    => Key.ShiftLeft,
        "ShiftRight"   => Key.ShiftRight,
        "ControlLeft"  => Key.ControlLeft,
        "ControlRight" => Key.ControlRight,
        "AltLeft"      => Key.AltLeft,
        "AltRight"     => Key.AltRight,
        "MetaLeft"     => Key.SuperLeft,
        "MetaRight"    => Key.SuperRight,

        _ => Key.Unknown,
    };

    public static PointerButton MapButton(int button) => button switch
    {
        0 => PointerButton.Left,
        1 => PointerButton.Middle,
        2 => PointerButton.Right,
        _ => PointerButton.None,
    };

    public static KeyModifiers UnpackModifiers(int packed, bool mapMetaToControl = false)
    {
        var mods = (KeyModifiers)((packed >> 4) & 0xF);
        if (mapMetaToControl && (mods & KeyModifiers.Super) != 0)
            mods = (mods & ~KeyModifiers.Super) | KeyModifiers.Control;
        return mods;
    }

    public static (float DeltaX, float DeltaY) NormalizeWheel(double deltaX, double deltaY, int deltaMode)
    {
        float scale = deltaMode switch
        {
            1 => 1f / 3f,   // DOM_DELTA_LINE: 3 lines per notch
            2 => 3f,        // DOM_DELTA_PAGE: ~3 notches per page
            _ => 1f / 100f, // DOM_DELTA_PIXEL: ~100px per notch
        };
        // DOM positive deltaY scrolls down; ApexUI positive deltaY scrolls up.
        return ((float)(-deltaX * scale), (float)(-deltaY * scale));
    }

    public static string MapCursor(CursorShape cursor) => cursor switch
    {
        CursorShape.Text             => "text",
        CursorShape.Hand             => "pointer",
        CursorShape.Crosshair        => "crosshair",
        CursorShape.ResizeHorizontal => "ew-resize",
        CursorShape.ResizeVertical   => "ns-resize",
        CursorShape.ResizeNwse       => "nwse-resize",
        CursorShape.ResizeNesw       => "nesw-resize",
        CursorShape.Move             => "move",
        CursorShape.NotAllowed       => "not-allowed",
        CursorShape.Wait             => "wait",
        _                            => "default",
    };
}
