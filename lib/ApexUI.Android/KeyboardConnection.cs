using Android.Views;
using Android.Views.InputMethods;
using Java.Lang;

namespace ApexUI.Android;

/// Turns what the on-screen keyboard writes into the events a physical one sends. The word being composed is typed
/// into the field as it grows; each change takes back only the part that differs, with Backspace.
internal sealed class KeyboardConnection(HostView view, IPlatformListener listener) : BaseInputConnection(view, false)
{
    private string _composing = "";

    public override bool SetComposingText(ICharSequence? text, int newCursorPosition)
    {
        Replace(text?.ToString() ?? "");
        return true;
    }

    public override bool CommitText(ICharSequence? text, int newCursorPosition)
    {
        Replace(text?.ToString() ?? "");
        _composing = "";
        return true;
    }

    public override bool FinishComposingText()
    {
        _composing = "";
        return true;
    }

    // Text already in the field is not reported to the keyboard, so there is nothing to compose again.
    public override bool SetComposingRegion(int start, int end) => true;

    public override bool DeleteSurroundingText(int beforeLength, int afterLength)
    {
        for (int i = 0; i < beforeLength; i++) Press(Key.Backspace);
        for (int i = 0; i < afterLength; i++)  Press(Key.Delete);
        return true;
    }

    public override bool PerformEditorAction(ImeAction actionCode)
    {
        Press(Key.Enter);
        view.HideKeyboardKeepingFocus();
        return true;
    }

    public override bool SendKeyEvent(KeyEvent? e)
    {
        if (e is null) return false;
        if (e.Action == KeyEventActions.Down) view.OnKeyDown(e.KeyCode, e);
        else if (e.Action == KeyEventActions.Up) view.OnKeyUp(e.KeyCode, e);
        return true;
    }

    private void Replace(string next)
    {
        int same = _composing.AsSpan().CommonPrefixLength(next);
        // Never take back half of a surrogate pair.
        if (same > 0 && char.IsHighSurrogate(next[same - 1])) same--;
        for (int i = _composing.Length; i > same; i--) Press(Key.Backspace);
        Type(next[same..]);
        _composing = next;
    }

    private void Type(string text)
    {
        int start = 0;
        while (start < text.Length)
        {
            int end = text.IndexOf('\n', start);
            string line = end < 0 ? text[start..] : text[start..end];
            if (line.Length > 0) listener.TextEntered(line);
            if (end < 0) return;
            Press(Key.Enter);
            start = end + 1;
        }
    }

    private void Press(Key key)
    {
        listener.KeyDown(key, KeyModifiers.None);
        listener.KeyUp(key, KeyModifiers.None);
    }
}
