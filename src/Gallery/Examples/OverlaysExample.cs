namespace ApexUI.Gallery.Examples;

/// Demonstrates floating UI layers: Dialog (Alert, Confirm, Custom), ContextMenu, MenuButton,
/// Tooltip, Toast and raw modal/anchored Overlay.
public class OverlaysExample : Widget
{
    public OverlaysExample()
    {
        // ── Dialogs ───────────────────────────────────────────────────────────
        var alertDialog = Dialog.Alert("Alert", "This is a simple alert dialog.");

        var confirmResult = new Label { Text = "Confirm: (not yet shown)", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var confirmDialog = Dialog.Confirm(
            "Confirm Action",
            "Are you sure you want to delete this item?",
            onConfirm: () => confirmResult.Text = "Confirm: Delete pressed",
            onCancel:  () => confirmResult.Text = "Confirm: Cancel pressed",
            confirmText: "Delete",
            cancelText:  "Cancel");

        var nameInput    = new TextInput("Enter name…");
        var customResult = new Label { Text = "Custom: (not yet submitted)", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        Dialog? customDialog = null;
        customDialog = new Dialog("Rename", nameInput)
            .AddButton("Cancel", () => customDialog!.Close())
            .AddPrimaryButton("Rename", () =>
            {
                customResult.Text = $"Custom: renamed to \"{nameInput.Value}\"";
                customDialog!.Close();
            });

        // ── ContextMenu ───────────────────────────────────────────────────────
        var bold   = new Bindable<bool>(false);
        var muted  = new Bindable<bool>(false);
        var ctxLog = new Label { Text = "Right-click anywhere in this box" };

        void SyncLabel()
        {
            ctxLog.Bold  = bold.Value;
            ctxLog.Color = muted.Value ? new SKColor(0x88, 0x88, 0x88) : null;
        }
        bold.Changed  += _ => SyncLabel();
        muted.Changed += _ => SyncLabel();

        var contextPanel = new PaddingBox(
            new Column(
                new Label { Text = "Context Menu target", Bold = true, IsHitTestVisible = false },
                ctxLog
            ).WithSpacing(4f),
            16f)
        {
            BackgroundSource = t => t.SurfaceHover,
            CornerRadius     = 8f,
        };

        var menu = new ContextMenu()
            .AddHeader("Format")
            .AddCheckItem("Bold text",  bold)
            .AddCheckItem("Muted text", muted)
            .AddSeparator()
            .AddHeader("Actions")
            .AddItem("Reset label",  () => { bold.Value = false; muted.Value = false; })
            .AddItem("Copy text",    () => ctxLog.Text = "[copied]")
            .AddItem("Disabled item", () => { }, enabled: false);

        ContextMenu.Attach(contextPanel, menu);

        // ── MenuButton ────────────────────────────────────────────────────────
        var menuLog = new Label { Text = "Nothing picked yet", VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted };
        var pen     = new IconButton(new Icon("M4 20l3.5-1L19 7.5 16.5 5 5 16.5z", IconStyle.Stroke));
        var shapes  = new MenuButton(new Icon("M4 4h16v16H4z", IconStyle.Stroke));
        void Pick(string tool)
        {
            pen.IsSelected    = tool == "Pen";
            shapes.IsSelected = tool != "Pen";
            menuLog.Text      = tool;
        }
        pen.OnPress(() => Pick("Pen"));
        shapes
            .AddItem("Rectangle", () => Pick("Rectangle"))
            .AddItem("Ellipse",   () => Pick("Ellipse"))
            .AddSeparator()
            .AddItem("Star",      () => { }, enabled: false);
        var file = new MenuButton("File")
            .AddItem("New",  () => menuLog.Text = "New")
            .AddItem("Open", () => menuLog.Text = "Open");

        // ── Tooltips ──────────────────────────────────────────────────────────
        var tooltipBelow = new Tooltip(
            new Button("Hover me").WithVariant(ButtonVariant.Secondary),
            "Tooltip appears after 0.6 s of hovering.");

        var tooltipAbove = new Tooltip(
            new Button("Hover (above)").WithVariant(ButtonVariant.Secondary),
            "Tooltip above the button.")
            { Position = TooltipPosition.Above };

        // ── Toasts ────────────────────────────────────────────────────────────
        var bottomToast = new Toast();
        var topToast    = new Toast { Placement = ToastPlacement.Top, EdgeOffset = 8f };
        int toastCount  = 0;

        // ── CommandPalette ────────────────────────────────────────────────────
        var paletteResult = new Label { Text = "CommandPalette: (none run yet)", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var palette = new CommandPalette
        {
            Placeholder = "Search actions…",
            ToggleGesture = KeyGesture.Parse("Mod+K"),
        };
        palette.SetItems([
            new CommandPaletteItem { Id = "file.new",       Category = "File", Title = "New Document",         Shortcut = "Ctrl+N",       Keywords = "create blank", Execute = () => paletteResult.Text = "Ran: New Document" },
            new CommandPaletteItem { Id = "file.open",      Category = "File", Title = "Open File…",           Shortcut = "Ctrl+O",       Keywords = "load",         Execute = () => paletteResult.Text = "Ran: Open File" },
            new CommandPaletteItem { Id = "file.save",      Category = "File", Title = "Save Document",        Shortcut = "Ctrl+S",       Keywords = "write",        Execute = () => paletteResult.Text = "Ran: Save Document" },
            new CommandPaletteItem { Id = "edit.undo",      Category = "Edit", Title = "Undo",                 Shortcut = "Ctrl+Z",       Keywords = "revert",       Execute = () => paletteResult.Text = "Ran: Undo" },
            new CommandPaletteItem { Id = "edit.redo",      Category = "Edit", Title = "Redo",                 Shortcut = "Ctrl+Shift+Z", Keywords = "repeat",       Execute = () => paletteResult.Text = "Ran: Redo" },
            new CommandPaletteItem { Id = "view.wireframe", Category = "View", Title = "Toggle Wireframe Mode", Shortcut = "Ctrl+Y",      Keywords = "outline lines", Execute = () => paletteResult.Text = "Ran: Toggle Wireframe Mode" },
            new CommandPaletteItem { Id = "view.grid",      Category = "View", Title = "Toggle Pixel Grid",    Shortcut = "Ctrl+Alt+G",   Keywords = "snap zoom",    Execute = () => paletteResult.Text = "Ran: Toggle Pixel Grid" },
            new CommandPaletteItem { Id = "view.zoomFit",   Category = "View", Title = "Zoom to Fit",          Shortcut = "Shift+1",      Keywords = "frame all",    Execute = () => paletteResult.Text = "Ran: Zoom to Fit" },
        ]);

        // ── Raw Overlays ──────────────────────────────────────────────────────
        var modalOverlay = new Overlay
        {
            IsModal               = true,
            DismissOnClickOutside = false,
            ContentHAlign         = HAlign.Center,
            ContentVAlign         = VAlign.Center,
        };
        modalOverlay.Content = new PaddingBox(
            new Column(
                new Label { Text = "Modal Overlay", Bold = true, Role = TextRole.Heading },
                new Separator(),
                new Label { Text = "A modal Overlay renders above the entire widget tree,\nregardless of how deeply nested the caller is." },
                new Row(
                    new Button("Cancel").WithVariant(ButtonVariant.Ghost).OnPress(() => modalOverlay.Close()),
                    new Button("OK").OnPress(() => modalOverlay.Close())
                ) { Spacing = 8f, HAlign = HAlign.Right }
            ).WithSpacing(12f),
            20f)
        { BackgroundSource = t => t.Surface, CornerRadius = 12f, Width = 380f };

        var anchoredOverlay = new Overlay { DismissOnClickOutside = true };
        anchoredOverlay.Content = new PaddingBox(
            new Column(
                new Label { Text = "Anchored Overlay", Bold = true },
                new Label { Text = "Positioned below the anchor button.\nClick anywhere outside to dismiss." }
            ).WithSpacing(4f),
            new Thickness(12f, 8f))
        { BackgroundSource = t => t.Surface, CornerRadius = 8f };

        Button? popupAnchor = null;
        popupAnchor = new Button("Anchored Popup")
            .WithVariant(ButtonVariant.Secondary)
            .OnPress(() => anchoredOverlay.Open(popupAnchor!, OverlayAnchor.BelowAnchor));

        AddChild(new PaddingBox(
            new Column(

                // ── Dialog ────────────────────────────────────────────────────
                new Label { Text = "Dialog", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Row(
                        new Button("Alert").OnPress(() => alertDialog.Show(Host!)),
                        new Button("Confirm").OnPress(() => confirmDialog.Show(Host!)),
                        new Button("Custom").OnPress(() => customDialog.Show(Host!))
                    ).WithSpacing(8f),
                    confirmResult,
                    customResult
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── ContextMenu & MenuButton ──────────────────────────────────
                new Label { Text = "ContextMenu & MenuButton", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Right-click the box below, or hold a finger on it. Check items stay synced across opens.", WordWrap = true },
                    contextPanel,
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "MenuButton — click or focus + Down to open. Pen and picked shapes stay latched:", WordWrap = true },
                    new Wrap(new Tooltip(pen, "Pen"), new Tooltip(shapes, "Shapes"), file, menuLog).WithSpacing(8f, 6f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Tooltip & Toast ───────────────────────────────────────────
                new Label { Text = "Tooltip & Toast", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Hover either button to see a tooltip (0.6 s delay):", WordWrap = true },
                    new Wrap(tooltipBelow, tooltipAbove).WithSpacing(12f, 8f),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "Toast — non-interactive notification at the bottom or top of the window:", WordWrap = true },
                    new Wrap(
                        new Button("Show bottom toast", () => bottomToast.Show(Host!, $"Message {++toastCount}")),
                        new Button("Show top toast",    () => topToast.Show(Host!, $"Message {++toastCount}")).WithVariant(ButtonVariant.Secondary)
                    ).WithSpacing(8f, 8f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── CommandPalette ────────────────────────────────────────────
                new Label { Text = "CommandPalette", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Modal command launcher with fuzzy subsequence matching, highlight spans, keyboard navigation, and MRU boosting:", WordWrap = true },
                    new Row(
                        new Button("Open Command Palette").OnPress(() => palette.Open(Host!))
                    ).WithSpacing(8f),
                    paletteResult
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Raw Overlay ───────────────────────────────────────────────
                new Label { Text = "Overlay", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Low-level Overlay primitive for custom modal dialogs and anchored popups:", WordWrap = true },
                    new Wrap(
                        new Button("Open Modal Overlay").OnPress(() => modalOverlay.Open(Host!)),
                        popupAnchor
                    ).WithSpacing(12f, 8f)
                ).WithSpacing(10f))

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };
}
