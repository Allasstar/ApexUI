namespace ApexUI.Widgets;

/// Cut, Copy, Paste and Select all for a text field held with a finger, which has no keys for them.
internal static class TextEditMenu
{
    public static void Show(Widget field, PointerEventArgs e, bool hasSelection, bool canCopy, Action cut, Action copy, Action paste, Action selectAll)
    {
        if (field.Host is not { } host) return;
        // Choosing an item takes focus from the field, so each action takes it back first.
        void OnField(Action action)
        {
            field.Focus();
            action();
        }

        var menu = new ContextMenu()
            .AddItem("Cut", () => OnField(cut), hasSelection && canCopy)
            .AddItem("Copy", () => OnField(copy), hasSelection && canCopy)
            .AddItem("Paste", () => OnField(paste), host.Platform.HasClipboardText)
            .AddItem("Select all", () => OnField(selectAll));
        if (field.AttachedReset is { } reset)
            menu.AddSeparator().AddItem(reset.Label, () => reset.Reset(), !reset.IsDefault());
        menu.Show(host, e.WindowX, e.WindowY);
    }
}
