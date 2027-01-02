using System.Globalization;

namespace ApexUI.Gallery.Examples;

/// Demonstrates text, numeric, slider, dropdown, swatch-grid and reset-hook input widgets with two-way Bindable<T> binding.
public class InputsExample : Widget
{
    public InputsExample()
    {
        // ── Sliders & numeric state ───────────────────────────────────────────
        var volume   = new Bindable<float>(0.5f);
        var age      = new Bindable<int>(25);
        var temp     = new Bindable<float>(20f);
        var quantity = new Bindable<int>(5);
        var opacity  = new Bindable<float>(0.85f);
        var low      = new Bindable<float>(0f);
        var high     = new Bindable<float>(100f);

        var qtyLabel = new Label { Text = $"= {quantity.Value}", VAlign = VAlign.Center };
        quantity.Changed += v => qtyLabel.Text = $"= {v}";

        // ── EditableLabel ─────────────────────────────────────────────────────
        var editableStatus = new Label { Text = "Double-click the title to rename it", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var editable = new EditableLabel("Layer 01")
            .OnCommit(v => editableStatus.Text = $"Committed: \"{v}\"");

        // ── Dropdowns ─────────────────────────────────────────────────────────
        var selectedFruit = new Bindable<string>("apple");
        var fruitStatus   = new Label { Text = "Selected: apple", VAlign = VAlign.Center };
        selectedFruit.Changed += v => fruitStatus.Text = $"Selected: {v}";

        var fruitDropdown = new Dropdown<string>()
            .WithPlaceholder("Pick a fruit…")
            .AddItem("apple",  "Apple")
            .AddItem("banana", "Banana")
            .AddItem("cherry", "Cherry")
            .AddItem("durian", "Durian")
            .Bind(selectedFruit);

        var selectedCity = new Bindable<string>("Tokyo");
        var cityStatus   = new Label { Text = "City: Tokyo", VAlign = VAlign.Center };
        selectedCity.Changed += v => cityStatus.Text = $"City: {v}";

        var searchableDropdown = new Dropdown<string>()
            .WithSearch("Filter cities…")
            .AddItem("Amsterdam", "Amsterdam")
            .AddItem("Berlin",    "Berlin")
            .AddItem("Chicago",   "Chicago")
            .AddItem("Dublin",    "Dublin")
            .AddItem("Edinburgh", "Edinburgh")
            .AddItem("Florence",  "Florence")
            .AddItem("Kyoto",     "Kyoto")
            .AddItem("Lisbon",    "Lisbon")
            .AddItem("Montreal",  "Montreal")
            .AddItem("Oslo",      "Oslo")
            .AddItem("Prague",    "Prague")
            .AddItem("Seoul",     "Seoul")
            .AddItem("Tokyo",     "Tokyo")
            .AddItem("Vienna",    "Vienna")
            .AddItem("Zurich",    "Zurich")
            .Bind(selectedCity);

        var selectedColor = new Bindable<SKColor>(new SKColor(0x37, 0x8A, 0xDD));
        var previewStatus = new Label { Text = "Swatch: #378ADD", VAlign = VAlign.Center };
        selectedColor.Changed += c => previewStatus.Text = $"Swatch: #{c.Red:X2}{c.Green:X2}{c.Blue:X2}";

        var previewDropdown = new Dropdown<SKColor>()
            .WithPreview((ctx, color, rect) =>
            {
                ctx.FillRoundRect(rect, ctx.Theme.CornerRadiusSmall, color);
                ctx.StrokeRoundRect(rect, ctx.Theme.CornerRadiusSmall, ctx.Theme.BorderSubtle);
            })
            .AddItem(new SKColor(0x37, 0x8A, 0xDD), "Ocean Blue")
            .AddItem(new SKColor(0x1D, 0x9E, 0x75), "Emerald")
            .AddItem(new SKColor(0xEF, 0x9F, 0x27), "Amber")
            .AddItem(new SKColor(0xE2, 0x4B, 0x4A), "Crimson")
            .AddItem(new SKColor(0x8B, 0x5C, 0xF6), "Violet")
            .Bind(selectedColor);

        // ── SwatchGrid ────────────────────────────────────────────────────────
        var gridStatus = new Label { Text = "Picked: none", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var swatchGrid = new SwatchGrid<SKColor>()
            .WithTileWidth(68f)
            .WithThumbSize(34f)
            .WithPreview((ctx, color, rect) =>
            {
                float r = MathF.Min(rect.Width, rect.Height) * 0.45f;
                ctx.FillCircle(rect.CenterX, rect.CenterY, r, color);
                ctx.StrokeCircle(rect.CenterX, rect.CenterY, r, ctx.Theme.BorderSubtle, 1f);
            })
            .AddItem(new SKColor(0x37, 0x8A, 0xDD), "Ocean")
            .AddItem(new SKColor(0x1D, 0x9E, 0x75), "Emerald")
            .AddItem(new SKColor(0xEF, 0x9F, 0x27), "Amber")
            .AddItem(new SKColor(0xE2, 0x4B, 0x4A), "Crimson")
            .AddItem(new SKColor(0x8B, 0x5C, 0xF6), "Violet")
            .AddItem(new SKColor(0xEC, 0x48, 0x99), "Rose")
            .OnActivate(c => gridStatus.Text = $"Picked: #{c.Red:X2}{c.Green:X2}{c.Blue:X2}");

        AddChild(new PaddingBox(
            new Column(

                // ── TextInput, TextArea & EditableLabel ───────────────────────
                new Label { Text = "Text Input & Validation", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    MakeFieldRow("Username", new TextInput { Width = 260f }.WithValue("JohnDoe")),
                    MakeFieldRow("Password", new TextInput { Width = 260f }.AsPassword().WithPlaceholder("Enter password").WithValue("hunter2")),
                    MakeFieldRow("Integer (-99..99)", new TextInput { Width = 260f }
                        .AsInteger()
                        .WithPlaceholder("-99 to 99")
                        .WithValidation(s => string.IsNullOrEmpty(s) || InRange(s, -99, 99))),
                    MakeFieldRow("Float", new TextInput { Width = 260f }
                        .AsFloat()
                        .WithPlaceholder("e.g. 3.14")
                        .WithValidation(s => string.IsNullOrEmpty(s) || float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _))),
                    MakeFieldRow("Hex (max 8)", new TextInput { Width = 260f }
                        .WithAllowedChars("0123456789abcdefABCDEF")
                        .WithValidation(s => s.Length <= 8)
                        .WithPlaceholder("e.g. 1A2B3C")),
                    MakeFieldRow("Email", new TextInput { Width = 260f }
                        .WithBlockedChars(" \t")
                        .WithValidation(s => string.IsNullOrEmpty(s) || s.Contains('@'))
                        .WithPlaceholder("user@example.com")),
                    MakeFieldRow("Notes (TextArea)", new TextArea("Several lines; Enter breaks a line") { Width = 260f }
                        .WithLines(3, 6)
                        .WithValue("First line\nSecond line")),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Row(new Label { Text = "EditableLabel:", Width = 130f, VAlign = VAlign.Center }, editable, editableStatus).WithSpacing(12f).WithStackBelow(410f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Sliders ───────────────────────────────────────────────────
                new Label { Text = "Sliders — Two-way Binding", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    MakeSliderRow("Volume (0 – 1.0, continuous)",
                        new Slider().WithMin(0f).WithMax(1f).Bind(volume),
                        new TextInput { Width = 72f }.AsFloat()
                            .WithValidation(s => string.IsNullOrEmpty(s) || InRange(s, 0f, 1f))
                            .BindFloat(volume, "F2")),
                    MakeSliderRow("Age (0 – 120, integer steps)",
                        new Slider().WithMin(0f).WithMax(120f).WithStep(1f).BindInt(age),
                        new TextInput { Width = 72f }.AsInteger()
                            .WithValidation(s => string.IsNullOrEmpty(s) || InRange(s, 0, 120))
                            .BindInt(age)),
                    MakeSliderRow("Temperature (–20 – 50 °C, step 0.5)",
                        new Slider().WithMin(-20f).WithMax(50f).WithStep(0.5f).Bind(temp),
                        new TextInput { Width = 72f }.AsFloat()
                            .WithValidation(s => string.IsNullOrEmpty(s) || InRange(s, -20f, 50f))
                            .BindFloat(temp, "F1"))
                ).WithSpacing(12f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── NumberInput & NumberField ─────────────────────────────────
                new Label { Text = "NumberInput & NumberField", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "NumberInput — integer (0..20), synced float (0..1) and unconstrained pair:", WordWrap = true, Bold = true },
                    new Row(new NumberInput { Width = 150f }.WithMin(0).WithMax(20).BindInt(quantity), qtyLabel).WithSpacing(12f),
                    new Row(
                        new NumberInput(0.85f) { Width = 150f }.WithMin(0f).WithMax(1f).WithStep(0.05f).WithFormat("F2").Bind(opacity),
                        new Slider().WithMin(0f).WithMax(1f).WithStep(0.05f).Bind(opacity)
                    ).WithSpacing(12f),
                    new Wrap(
                        new Row(
                            new Label { Text = "Low:", Width = 40f, VAlign = VAlign.Center },
                            new NumberInput(0f) { Width = 140f }.WithStep(5f).Bind(low)).WithSpacing(8f),
                        new Row(
                            new Label { Text = "High:", Width = 40f, VAlign = VAlign.Center },
                            new NumberInput(100f) { Width = 140f }.WithStep(5f).Bind(high)).WithSpacing(8f)
                    ).WithSpacing(8f, 8f),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "NumberField — drag caption to scrub (Shift ×10), type values, cycle units, or show Mixed:", Bold = true, WordWrap = true },
                    new Wrap(
                        new NumberField("X", 120f) { Width = 120f },
                        new NumberField("Y", 80f) { Width = 120f },
                        new NumberField("°", 0f) { Width = 120f }.WithRange(-180f, 180f),
                        new NumberField("W", 200f) { Width = 140f }
                            .WithUnits("px", "%")
                            .WithUnitConversion((v, _, to) => to == "%" ? v / 4f : v * 4f),
                        new NumberField("H", 0f) { Width = 140f, IsMixed = true }.WithUnits("px")
                    ).WithSpacing(8f, 8f),
                    new Row(
                        new NumberField("Opacity", 0.85f) { Width = 180f }.WithRange(0f, 1f).WithStep(0.01f).Bind(opacity),
                        new Label { Text = "shares its value with the NumberInput and Slider above", WordWrap = true, VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted }
                    ).WithSpacing(8f).WithStackBelow(560f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Dropdown & SwatchGrid ─────────────────────────────────────
                new Label { Text = "Dropdown & SwatchGrid", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Row(fruitDropdown, fruitStatus).WithSpacing(16f),
                    new Row(searchableDropdown, cityStatus).WithSpacing(16f),
                    new Wrap(previewDropdown, previewStatus).WithSpacing(16f, 6f),
                    new Separator { Margin = new Thickness(0, 4f) },
                    BuildLiveDropdown(),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "SwatchGrid — responsive visual tile picker:", WordWrap = true, Bold = true },
                    swatchGrid,
                    gridStatus
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Reset to Default ──────────────────────────────────────────
                new Label { Text = "Reset to Default (ResetHook)", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildResetSample())

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    private static Widget BuildLiveDropdown()
    {
        var fruits   = new ObservableList<string>(["Apple", "Banana", "Cherry", "Mango", "Peach"]);
        var selected = new Bindable<string>("Apple");
        var countLbl = new Label { Text = $"{fruits.Count} items", VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted };
        var selLbl   = new Label { Text = $"Selected: {selected.Value}", VAlign = VAlign.Center };
        selected.Changed += v => selLbl.Text = $"Selected: {v ?? "—"}";

        int nextId = 1;
        var dropdown = new Dropdown<string>()
            .WithItems(fruits)
            .WithPlaceholder("Pick a fruit…")
            .Bind(selected);

        return new Column(
            new Label { Text = "Live Dropdown bound to ObservableList<string>:", WordWrap = true, Bold = true },
            new Wrap(dropdown, selLbl, countLbl).WithSpacing(12f, 6f),
            new Row(
                new Button("+ Add item").OnPress(() =>
                {
                    fruits.Add($"Fruit #{nextId++}");
                    countLbl.Text = $"{fruits.Count} items";
                }),
                new Button("- Remove last").WithVariant(ButtonVariant.Secondary).OnPress(() =>
                {
                    if (fruits.Count == 0) return;
                    fruits.RemoveAt(fruits.Count - 1);
                    countLbl.Text = $"{fruits.Count} item{(fruits.Count == 1 ? "" : "s")}";
                })
            ).WithSpacing(8f)
        ).WithSpacing(8f);
    }

    private static Widget BuildResetSample()
    {
        var scale = new NumberField("Scale", 1f) { Width = 140f }.WithRange(0.1f, 4f).WithStep(0.1f);
        scale.WithReset(() => MathF.Abs(scale.Value - 1f) < 1e-4f, () => scale.Value = 1f);
        var scaleLabel = new Label { Text = "Scale", Width = 80f, VAlign = VAlign.Center }.For(scale);

        var enabled = new Toggle(isChecked: true, label: "Enabled");
        enabled.WithReset(() => enabled.IsChecked, () => enabled.IsChecked = true);

        var defaultAccent = SKColor.FromHex("#3B82F6");
        var accent = new ColorSwatch(defaultAccent);
        accent.WithReset(() => accent.Color == defaultAccent, () => accent.Color = defaultAccent,
            menu => menu.AddItem("Set Neutral", () => accent.Color = SKColor.FromHex("#64748B")));
        var accentLabel = new Label { Text = "Accent", Width = 80f, VAlign = VAlign.Center }.For(accent);

        var mode = new ToggleGroup<string>()
            .AddOption("Auto", "Auto")
            .AddOption("Manual", "Manual")
            .WithSelected("Auto");
        mode.WithReset(() => mode.SelectedValue == "Auto", () => mode.SelectedValue = "Auto");
        var modeLabel = new Label { Text = "Mode", Width = 80f, VAlign = VAlign.Center }.For(mode);

        var section = new Section("Right-click header to reset all", new Column(
            new Row(scaleLabel, scale).WithSpacing(8f),
            enabled,
            new Row(accentLabel, accent).WithSpacing(8f),
            new Row(modeLabel, mode).WithSpacing(8f)
        ) { Spacing = 8f, Padding = new Thickness(16f, 12f, 12f, 8f) });
        ResetHook.Attach(
            section.Header,
            isDefault: () => MathF.Abs(scale.Value - 1f) < 1e-4f && enabled.IsChecked
                          && accent.Color == defaultAccent && mode.SelectedValue == "Auto",
            reset: () =>
            {
                scale.Value = 1f;
                enabled.IsChecked = true;
                accent.Color = defaultAccent;
                mode.SelectedValue = "Auto";
            },
            label: "Reset section");

        return new Column(
            new Label { Text = "Right-click (or hold a finger on) any control, its label, or the section header to reset to default. Reset is disabled when already at the default.", WordWrap = true },
            section
        ).WithSpacing(8f);
    }

    private static Widget MakeFieldRow(string label, Widget input)
        => new Row(new Label { Text = label, Width = 130f, VAlign = VAlign.Center }, input).WithSpacing(12f).WithStackBelow(410f);

    private static Widget MakeSliderRow(string label, Slider slider, TextInput input)
        => new Column(new Label { Text = label }, new Row(input, slider).WithSpacing(8f)).WithSpacing(4f);

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };

    private static bool InRange(string s, float min, float max)
        => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
           && v >= min && v <= max;

    private static bool InRange(string s, int min, int max)
        => int.TryParse(s, out var v) && v >= min && v <= max;
}
