namespace ApexUI.Gallery.Examples;

/// Demonstrates workspace panels (SplitPanel, IconTabRail, Section, SubSection, PropertyRow, PropertyStack)
/// and layout primitives (Spacer, Grow, Wrap, Stack, Canvas + RectSlot, Grid with AspectRatio).
public class LayoutExample : Widget
{
    public LayoutExample()
    {
        AddChild(new PaddingBox(
            new Column(

                // ── Workspace Panels (SplitPanel + Inspector) ─────────────────
                new Label { Text = "Workspace Panels — SplitPanel, IconTabRail & Sections", WordWrap = true, Bold = true, Role = TextRole.Heading },
                BuildWorkspaceDemo(),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Spacer and Grow ───────────────────────────────────────────
                new Label { Text = "Spacer & Grow", Bold = true, Role = TextRole.Heading },

                MakeCard(new Column(
                    new Label { Text = "Pushes siblings to opposite edges:" },
                    new Row(
                        new Label { Text = "Left", VAlign = VAlign.Center },
                        new Spacer(),
                        new Button("Right").WithVariant(ButtonVariant.Secondary)
                    ) { Spacing = 8f },
                    new Label { Text = "Multiple spacers split remaining space equally:", WordWrap = true },
                    new Row(
                        new Button("Start").WithVariant(ButtonVariant.Ghost),
                        new Spacer(),
                        new Button("Middle").WithVariant(ButtonVariant.Ghost),
                        new Spacer(),
                        new Button("End").WithVariant(ButtonVariant.Ghost)
                    ) { Spacing = 8f },
                    new Label { Text = "Any child can grow; Grow = 1 and Grow = 2 share leftover width 1:2:", WordWrap = true },
                    new Row(
                        new Button("Fixed").WithVariant(ButtonVariant.Secondary),
                        new Button("Grow 1") { Grow = 1f },
                        new Button("Grow 2") { Grow = 2f }
                    ) { Spacing = 8f },
                    new Label { Text = "Padding works on every widget, here on the Row itself:", WordWrap = true },
                    new Row(
                        new Label { Text = "Padded row" },
                        new Spacer(),
                        new Label { Text = "16 / 8" }
                    ) { Padding = new Thickness(16f, 8f), BackgroundSource = t => t.SurfaceHover, CornerRadius = 6f }
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Wrap ──────────────────────────────────────────────────────
                new Label { Text = "Wrap", Bold = true, Role = TextRole.Heading },

                MakeCard(new Column(
                    new Label { Text = "Children reflow to the next line when they overflow the container width:", WordWrap = true },
                    new Wrap(
                        MakeTag("C#"), MakeTag(".NET"), MakeTag("SkiaSharp"),
                        MakeTag("Silk.NET"), MakeTag("OpenGL"), MakeTag("WebGL2"),
                        MakeTag("GPU Rendering"), MakeTag("UI Framework"), MakeTag("Layout"),
                        MakeTag("2D Graphics"), MakeTag("Vector"), MakeTag("Cross-Platform")
                    ).WithSpacing(6f, 6f)
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Stack ─────────────────────────────────────────────────────
                new Label { Text = "Stack", Bold = true, Role = TextRole.Heading },

                MakeCard(new Column(
                    new Label { Text = "Children share one area, drawn in order (last on top); each keeps its own alignment:", WordWrap = true },
                    BuildLayeredBanner()
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Canvas — Anchored RectSlot ────────────────────────────────
                new Label { Text = "Canvas — Anchored RectSlot", Bold = true, Role = TextRole.Heading },

                MakeCard(new Column(
                    new Label { Text = "Anchor, Pivot (origin), and per-axis Custom / Fill / Wrap sizing inside a Canvas:", WordWrap = true },
                    BuildAnchoredCanvas()
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Grid — Inventory ──────────────────────────────────────────
                new Label { Text = "Grid — Star Columns", Bold = true, Role = TextRole.Heading },

                MakeCard(BuildInventoryGrid()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Grid — Aspect Ratio ───────────────────────────────────────
                new Label { Text = "Grid — Aspect Ratio (1:1 & 16:9)", Bold = true, Role = TextRole.Heading },

                MakeCard(new Column(
                    new Label { Text = "WithColumns(4) + AspectRatio = 1 (square tiles):", WordWrap = true },
                    new Scroll(BuildSquareTileGrid()) { Height = 260f },
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "WithColumns(2) + AspectRatio = 16/9 (widescreen cards):", WordWrap = true },
                    new Scroll(BuildWidescreenCardGrid()) { Height = 300f }
                ).WithSpacing(8f))

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    // ── Workspace SplitPanel + Inspector ──────────────────────────────────────

    private static Widget BuildWorkspaceDemo()
    {
        var info = new Label { Text = "Drag a divider to resize; double-click it to collapse or restore a pane.", WordWrap = true, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

        var left   = Pane("Left pane: 180 wide, fixed (120–360).");
        var center = Pane("Center pane: takes leftover space (min 140).");

        var rail = new IconTabRail()
            .AddTab(new Icon("M4 4h16v16H4z", IconStyle.Stroke), "Transform")
            .AddTab(new Icon("M12 3l9 18H3z", IconStyle.Stroke), "Appearance", hasDot: true)
            .AddTab(new Icon("M12 5a7 7 0 1 0 0 14a7 7 0 1 0 0-14z", IconStyle.Stroke), "Advanced");

        var transformBody = new Column(
            new PropertyRow("Position", new PropertyStack(
                new NumberField("X", 120f).WithUnits("px"),
                new NumberField("Y", 80f).WithUnits("px"))),
            new PropertyRow("Rotation", new NumberField("", 0f).WithUnits("°")),
            new SubSection("Limits", new Column(
                new PropertyRow("Lock aspect", new Checkbox()),
                new PropertyRow("Scale", new PropertyStack(
                    new NumberField("X", 1f).WithStep(0.1f),
                    new NumberField("Y", 1f).WithStep(0.1f)))) { Spacing = 6f })
        ) { Spacing = 6f, Padding = new Thickness(10f) };

        var transformPage  = new Scroll(new Column(
            new Section("Transform", transformBody),
            new Section("Size", PropertyFields("Width", "Height"))));
        var appearancePage = new Scroll(new Column(
            new Section("Appearance", PropertyFields("Fill", "Stroke", "Opacity")))) { IsVisible = false };
        var advancedPage   = new Scroll(new Column(
            new Section("Advanced", PropertyFields("Blend", "Mask")))) { IsVisible = false };

        Widget[] pages = [transformPage, appearancePage, advancedPage];
        rail.SelectionChanged += i =>
        {
            for (int p = 0; p < pages.Length; p++) pages[p].IsVisible = p == i;
        };

        var inspector = new Row(rail, new Stack(transformPage, appearancePage, advancedPage) { Grow = 1f });

        // Three panes side by side need a wide window; a phone keeps two of them, one above the other.
        var workspace = new Adaptive(size => size == WindowClass.Compact ? BuildStackedPanes() : BuildPanes())
        {
            Height           = 380f,
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };
        return new Column(info, workspace).WithSpacing(8f);

        SplitPanel BuildStackedPanes() => new SplitPanel(center, inspector, Orientation.Vertical)
            .WithFixedSide(SplitSide.Second)
            .WithSplitRange(140, 320)
            .WithSplitSize(290)
            .WithMinOtherSize(60);

        SplitPanel BuildPanes()
        {
            var right = new SplitPanel(center, inspector)
                .WithFixedSide(SplitSide.Second)
                .WithSplitRange(220, 420)
                .WithSplitSize(280)
                .WithMinOtherSize(140);

            var split = new SplitPanel(left, right)
                .WithSplitRange(120, 360)
                .WithSplitSize(180)
                .WithMinOtherSize(300);
            split.SplitSizeChanged += s => info.Text = $"Left pane: {s:0} wide";
            split.CollapsedChanged += c => info.Text = c ? "Left pane collapsed" : "Left pane restored";
            return split;
        }
    }

    private static Widget Pane(string text) => new Label
    {
        Text     = text,
        WordWrap = true,
        Padding  = new Thickness(12f),
        VAlign   = VAlign.Top,
    };

    private static Widget PropertyFields(params string[] names)
    {
        var column = new Column { Spacing = 6f, Padding = new Thickness(10f) };
        foreach (var name in names)
            column.Add(new PropertyRow(name, new TextInput()));
        return column;
    }

    // ── Inventory grid ────────────────────────────────────────────────────────

    private static Widget BuildInventoryGrid()
    {
        var items = new (SKColor color, string name, int qty)[]
        {
            (new SKColor(0x33, 0x6B, 0xE6), "Sword",   1),
            (new SKColor(0x60, 0x7D, 0x8B), "Shield",  1),
            (new SKColor(0x4C, 0xAF, 0x50), "Potion",  5),
            (new SKColor(0xFF, 0xB3, 0x00), "Gold",  120),
            (new SKColor(0x9C, 0x27, 0xB0), "Staff",   1),
            (new SKColor(0xF4, 0x43, 0x36), "Dagger",  2),
            (new SKColor(0x00, 0x96, 0x88), "Gem",     7),
            (new SKColor(0x79, 0x55, 0x48), "Arrow",  24),
        };

        const int Cols = 4;
        var grid = new Grid()
            .DefineColumns(GridLength.Star(), GridLength.Star(), GridLength.Star(), GridLength.Star())
            .WithSpacing(8f, 8f);

        for (int i = 0; i < items.Length; i++)
        {
            var (color, name, qty) = items[i];
            grid.Add(MakeItem(color, name, qty), i % Cols, i / Cols);
        }

        return grid;
    }

    private static Widget MakeItem(SKColor iconColor, string name, int qty)
        => new PaddingBox(
            new Column(
                new PaddingBox(
                    new Label
                    {
                        Text     = $"×{qty}",
                        FontSize = 11f,
                        HAlign   = HAlign.Right,
                        VAlign   = VAlign.Bottom,
                        Color    = SKColors.White,
                    },
                    new Thickness(4f, 28f, 4f, 4f)
                ) { Background = iconColor, CornerRadius = 4f },
                new Label { Text = name, Role = TextRole.Small, HAlign = HAlign.Center }
            ).WithSpacing(4f),
            6f
        ) { BackgroundSource = t => t.SurfaceHover, CornerRadius = 6f };

    // ── Layered banner (Stack) ────────────────────────────────────────────────

    private static Widget BuildLayeredBanner()
        => new Stack(
            new Label { Text = "Bottom layer: stretches to fill", Role = TextRole.Small, HAlign = HAlign.Left, VAlign = VAlign.Bottom },
            new Label { Text = "Centered", Role = TextRole.Heading, Bold = true, HAlign = HAlign.Center, VAlign = VAlign.Center },
            new PaddingBox(new Label { Text = "NEW", Role = TextRole.Small, Bold = true, ColorSource = t => t.OnPrimary }, new Thickness(8f, 2f))
            {
                BackgroundSource = t => t.Primary,
                CornerRadius = 10f,
                HAlign = HAlign.Right,
                VAlign = VAlign.Top,
            }
        )
        {
            Height = 110f,
            Padding = new Thickness(12f),
            BackgroundSource = t => t.SurfaceHover,
            CornerRadius = 6f,
        };

    // ── Square tile grid (1:1 AR) ─────────────────────────────────────────────

    private static Widget BuildSquareTileGrid()
    {
        var palette = new SKColor[]
        {
            new(0x33, 0x6B, 0xE6), new(0x60, 0x7D, 0x8B), new(0x4C, 0xAF, 0x50),
            new(0xFF, 0xB3, 0x00), new(0x9C, 0x27, 0xB0), new(0xF4, 0x43, 0x36),
            new(0x00, 0x96, 0x88), new(0x79, 0x55, 0x48),
        };
        const int Cols = 4;
        var grid = new Grid().WithColumns(Cols).WithSpacing(6f, 6f);
        for (int i = 0; i < 16; i++)
        {
            grid.Add(new PaddingBox(
                new Label
                {
                    Text     = $"{i + 1}",
                    FontSize = 22f,
                    Bold     = true,
                    HAlign   = HAlign.Center,
                    VAlign   = VAlign.Center,
                    Color    = SKColors.White,
                },
                4f
            )
            {
                Background   = palette[i % palette.Length],
                CornerRadius = 6f,
                AspectRatio  = 1f,
            }, i % Cols, i / Cols);
        }
        return grid;
    }

    // ── 16:9 card grid ────────────────────────────────────────────────────────

    private static Widget BuildWidescreenCardGrid()
    {
        var palette = new SKColor[]
        {
            new(0x1A, 0x23, 0x7E), new(0x1B, 0x5E, 0x20), new(0xB7, 0x1C, 0x1C),
            new(0x33, 0x69, 0x1E), new(0x01, 0x57, 0x9B), new(0x4A, 0x14, 0x8C),
        };
        const int Cols = 2;
        var grid = new Grid().WithColumns(Cols).WithSpacing(8f, 8f);
        for (int i = 0; i < 6; i++)
        {
            grid.Add(new PaddingBox(
                new Column(
                    new Label { Text = $"Card {i + 1}", FontSize = 16f, Bold = true, Color = SKColors.White },
                    new Label { Text = "16 : 9 by width", Role = TextRole.Small, Color = new SKColor(255, 255, 255, 160) }
                ).WithSpacing(4f),
                12f
            )
            {
                Background   = palette[i % palette.Length],
                CornerRadius = 8f,
                AspectRatio  = 16f / 9f,
            }, i % Cols, i / Cols);
        }
        return grid;
    }

    // ── Anchored Canvas ───────────────────────────────────────────────────────

    private static Widget BuildAnchoredCanvas()
    {
        var anchorPresets = new (string Name, Anchor Value)[]
        {
            ("Top-Left (0, 0)",          Anchor.TopLeft),
            ("Top-Center (0.5, 0)",      Anchor.TopCenter),
            ("Top-Right (1, 0)",         Anchor.TopRight),
            ("Middle-Left (0, 0.5)",     Anchor.MiddleLeft),
            ("Center (0.5, 0.5)",        Anchor.Center),
            ("Middle-Right (1, 0.5)",    Anchor.MiddleRight),
            ("Bottom-Left (0, 1)",       Anchor.BottomLeft),
            ("Bottom-Center (0.5, 1)",   Anchor.BottomCenter),
            ("Bottom-Right (1, 1)",      Anchor.BottomRight),
        };

        var slot = new RectSlot()
            .WithAnchorAndPivot(Anchor.Center)
            .WithSize(140f, 44f)
            .WithInsets(12f);

        var target = new PaddingBox(
            new Label { Text = "Target", Bold = true, Color = SKColors.White, HAlign = HAlign.Center, VAlign = VAlign.Center },
            new Thickness(12f, 8f))
        {
            BackgroundSource = t => t.Primary,
            CornerRadius     = 6f,
        };

        var canvas = new Canvas
        {
            Height           = 190f,
            BackgroundSource = t => t.Background,
            CornerRadius     = 6f,
        };

        canvas.Add(
            new PaddingBox(new Label { Text = "Fill Width + Custom Height (top bar)", FontSize = 12f }, new Thickness(10f, 5f))
            {
                BackgroundSource = t => t.SurfaceHover,
                CornerRadius     = 4f,
            },
            new RectSlot().WithFillWidth(left: 8f, right: 8f).WithHeight(26f).WithPosition(0f, 8f));

        canvas.Add(MakeTag("BL"), new RectSlot().WithAnchorAndPivot(Anchor.BottomLeft).WithPosition(8f, -8f));
        canvas.Add(MakeTag("BR"), new RectSlot().WithAnchorAndPivot(Anchor.BottomRight).WithPosition(-8f, -8f));
        canvas.Add(target, slot);

        var status = new Label { Role = TextRole.Small, WordWrap = true };
        void Apply()
        {
            canvas.SetSlot(target, slot);
            status.Text = $"Anchor ({slot.Anchor.X:0.#}, {slot.Anchor.Y:0.#})  Pivot ({slot.Pivot.X:0.#}, {slot.Pivot.Y:0.#})  Pos ({slot.X:0}, {slot.Y:0})  W: {slot.WidthMode} ({slot.Width:0})  H: {slot.HeightMode} ({slot.Height:0})  Inset: {slot.Insets.Left:0}";
        }
        Apply();

        var anchorDrop = new Dropdown<Anchor> { Width = 160f };
        var pivotDrop  = new Dropdown<Anchor> { Width = 160f };
        foreach (var (name, val) in anchorPresets)
        {
            anchorDrop.AddItem(val, name);
            pivotDrop.AddItem(val, name);
        }
        anchorDrop.SelectedValue = Anchor.Center;
        pivotDrop.SelectedValue  = Anchor.Center;
        anchorDrop.SelectionChanged += a => { slot = slot.WithAnchor(a); Apply(); };
        pivotDrop.SelectionChanged  += p => { slot = slot.WithPivot(p); Apply(); };

        var widthMode = new ToggleGroup<SizeMode>()
            .AddOption(SizeMode.Custom, "Custom")
            .AddOption(SizeMode.Fill,   "Fill")
            .AddOption(SizeMode.Wrap,   "Wrap")
            .WithSelected(SizeMode.Custom)
            .OnChange(m => { slot = slot with { WidthMode = m }; Apply(); });

        var heightMode = new ToggleGroup<SizeMode>()
            .AddOption(SizeMode.Custom, "Custom")
            .AddOption(SizeMode.Fill,   "Fill")
            .AddOption(SizeMode.Wrap,   "Wrap")
            .WithSelected(SizeMode.Custom)
            .OnChange(m => { slot = slot with { HeightMode = m }; Apply(); });

        return new Column(
            canvas,
            status,
            new Wrap(
                new Row(new Label { Text = "Anchor", Role = TextRole.Small, VAlign = VAlign.Center }, anchorDrop).WithSpacing(6f),
                new Row(new Label { Text = "Pivot",  Role = TextRole.Small, VAlign = VAlign.Center }, pivotDrop).WithSpacing(6f),
                new Row(new Label { Text = "W Mode", Role = TextRole.Small, VAlign = VAlign.Center }, widthMode).WithSpacing(6f),
                new Row(new Label { Text = "H Mode", Role = TextRole.Small, VAlign = VAlign.Center }, heightMode).WithSpacing(6f)
            ).WithSpacing(12f, 8f),
            new Wrap(
                new Row(new Label { Text = "X",     Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = -100f, Max = 100f, Value = 0f,   Width = 90f }.OnChange(v => { slot = slot with { X = v }; Apply(); })).WithSpacing(6f),
                new Row(new Label { Text = "Y",     Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = -60f,  Max = 60f,  Value = 0f,   Width = 90f }.OnChange(v => { slot = slot with { Y = v }; Apply(); })).WithSpacing(6f),
                new Row(new Label { Text = "W",     Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 40f,   Max = 260f, Value = 140f, Width = 90f }.OnChange(v => { slot = slot with { Width = v }; Apply(); })).WithSpacing(6f),
                new Row(new Label { Text = "H",     Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 24f,   Max = 120f, Value = 44f,  Width = 90f }.OnChange(v => { slot = slot with { Height = v }; Apply(); })).WithSpacing(6f),
                new Row(new Label { Text = "Inset", Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 0f,    Max = 40f,  Value = 12f,  Width = 90f }.OnChange(v => { slot = slot.WithInsets(v); Apply(); })).WithSpacing(6f)
            ).WithSpacing(12f, 8f)
        ).WithSpacing(10f);
    }

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };

    private static Widget MakeTag(string text)
        => new PaddingBox(
            new Label { Text = text, FontSize = 13f },
            new Thickness(10f, 4f)
        )
        {
            BackgroundSource = t => t.SurfaceHover,
            CornerRadius     = 12f,
        };
}
