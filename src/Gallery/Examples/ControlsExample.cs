namespace ApexUI.Gallery.Examples;

/// Demonstrates core controls: Buttons, Typography, Icons, IconButton, ToggleGroup, Toggle, Checkbox, RadioGroup,
/// ProgressBar and Separator.
public class ControlsExample : Widget
{
    private const string Pencil = "M4 20h4L19 9l-4-4L4 16z M13 7l4 4";
    private const string Eraser = "M8 20h12 M5 15l9-9 5 5-9 9H8z";
    private const string Hand   = "M7 11V6a2 2 0 0 1 4 0v5 M11 10V4a2 2 0 0 1 4 0v6 M15 10V6a2 2 0 0 1 4 0v8a7 7 0 0 1-7 7h-1a7 7 0 0 1-6-4l-2-4a2 2 0 0 1 3-2l2 3";
    private const string Undo   = "M9 14L4 9l5-5 M4 9h11a5 5 0 0 1 0 10h-3";
    private const string Redo   = "M15 14l5-5-5-5 M20 9H9a5 5 0 0 0 0 10h3";
    private const string Star   = "M12 2l3 7h7l-5.5 4.5L18.5 21 12 16.5 5.5 21l2-7.5L2 9h7z";

    private enum Tool { Draw, Erase, Pan }

    public ControlsExample()
    {
        // ── Buttons ───────────────────────────────────────────────────────────
        var btnStatus = new Label { Text = "Click any button", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

        // ── Icons & IconButtons ───────────────────────────────────────────────
        var iconStatus = new Label { Text = "Pressed: nothing", Role = TextRole.Small, VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted };
        IconButton MakeIconBtn(string data, string name, bool enabled = true)
            => new(new Icon(data, IconStyle.Stroke), () => iconStatus.Text = $"Pressed: {name}") { IsEnabled = enabled };

        var latched = new IconButton(new Icon(Star, IconStyle.Stroke));
        latched.OnPress(() =>
        {
            latched.IsSelected = !latched.IsSelected;
            iconStatus.Text = latched.IsSelected ? "Star: selected" : "Star: unselected";
        });

        // ── ToggleGroup ───────────────────────────────────────────────────────
        var toolLbl = new Label { Text = "Tool: Draw", Role = TextRole.Small, VAlign = VAlign.Center };
        var sizeLbl = new Label { Text = "Size: Medium", Role = TextRole.Small, VAlign = VAlign.Center };

        var tools = new ToggleGroup<Tool>()
            .AddOption(Tool.Draw,  new Icon(Pencil, IconStyle.Stroke), "Draw")
            .AddOption(Tool.Erase, new Icon(Eraser, IconStyle.Stroke), "Erase")
            .AddOption(Tool.Pan,   new Icon(Hand,   IconStyle.Stroke), "Pan")
            .WithSelected(Tool.Draw)
            .OnChange(t => toolLbl.Text = $"Tool: {t}");

        var sizes = new ToggleGroup<string>()
            .AddOption("Small", "Small")
            .AddOption("Medium", "Medium")
            .AddOption("Large", "Large")
            .WithSelected("Medium")
            .OnChange(s => sizeLbl.Text = $"Size: {s}");

        var verticalGroup = new ToggleGroup<int>(Orientation.Vertical)
            .AddOption(1, "First")
            .AddOption(2, "Second")
            .AddOption(3, "Third")
            .WithSelected(2);
        verticalGroup.HAlign = HAlign.Left;

        // ── Toggles, Checkboxes & RadioGroups ─────────────────────────────────
        var notifications = new Bindable<bool>(true);
        var toggleStatus  = new Label { Text = "Notifications: ON", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        notifications.Changed += v => toggleStatus.Text = v ? "Notifications: ON" : "Notifications: OFF";

        var checkA = new Bindable<bool>(true);
        var checkB = new Bindable<bool>(false);
        var checkC = new Bindable<bool>(true);

        var appearance = new Bindable<string>("System");
        var appearanceStatus = new Label { Text = "Selected: System", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        appearance.Changed += v => appearanceStatus.Text = $"Selected: {v}";

        var heading = new Bindable<string>("North");
        var headingStatus = new Label { Text = "Heading: North", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        heading.Changed += v => headingStatus.Text = $"Heading: {v}";

        // ── ProgressBar & LevelMeter / WaveformView ───────────────────────────
        var fill = new Bindable<float>(0.65f);
        var wfPeaks = new float[64];
        for (int i = 0; i < wfPeaks.Length; i++)
        {
            float u = i / (float)(wfPeaks.Length - 1);
            wfPeaks[i] = MathF.Sin(u * MathF.PI) * (0.35f + 0.55f * MathF.Abs(MathF.Sin(i * 0.65f)));
        }
        var wfStatus = new Label { Text = "Playhead: 35%", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var waveform = new WaveformView
        {
            Height = 56f,
            Peaks = wfPeaks,
            Playhead = 0.35f,
            SelectionStart = 0.2f,
            SelectionEnd = 0.6f,
        }.OnScrub(p => wfStatus.Text = $"Playhead: {MathF.Round(p * 100f):0}%");

        AddChild(new PaddingBox(
            new Column(

                // ── Buttons ───────────────────────────────────────────────────
                new Label { Text = "Buttons", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Wrap(
                        new Button("Primary",   () => btnStatus.Text = "Pressed: Primary"),
                        new Button("Secondary", () => btnStatus.Text = "Pressed: Secondary").WithVariant(ButtonVariant.Secondary),
                        new Button("Ghost",     () => btnStatus.Text = "Pressed: Ghost").WithVariant(ButtonVariant.Ghost),
                        new Button("Disabled") { IsEnabled = false },
                        new Button("Disabled secondary") { IsEnabled = false }.WithVariant(ButtonVariant.Secondary)
                    ).WithSpacing(8f, 8f),
                    btnStatus
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Icons & IconButtons ───────────────────────────────────────
                new Label { Text = "Icons & IconButtons", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Vector icons from SVG path data (filled or stroked), sized by Theme.IconSize or explicit Size.", WordWrap = true },
                    new Row(
                        new Icon(Star),
                        new Icon(Star) { Size = 24f },
                        new Icon(Star) { Size = 32f, ColorSource = t => t.Primary },
                        new Icon(Pencil, IconStyle.Stroke) { Size = 32f },
                        new Icon(Eraser, IconStyle.Stroke) { Size = 32f, ColorSource = t => t.Danger }
                    ).WithSpacing(12f),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "Icon buttons with tooltips, latched selection and disabled state:", WordWrap = true },
                    new Row(
                        new Tooltip(MakeIconBtn(Undo, "Undo"), "Undo"),
                        new Tooltip(MakeIconBtn(Redo, "Redo"), "Redo"),
                        new Tooltip(latched, "Toggle favorite"),
                        new Tooltip(MakeIconBtn(Star, "Disabled", enabled: false), "Disabled"),
                        iconStatus
                    ).WithSpacing(6f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── ToggleGroup ───────────────────────────────────────────────
                new Label { Text = "ToggleGroup", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Segmented single-choice groups with icons or text, horizontal or vertical:", WordWrap = true },
                    new Wrap(tools, toolLbl).WithSpacing(12f, 6f),
                    new Wrap(sizes, sizeLbl).WithSpacing(12f, 6f),
                    verticalGroup
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Toggle & Checkbox ─────────────────────────────────────────
                new Label { Text = "Toggle & Checkbox", Bold = true, Role = TextRole.Heading },
                MakeCard(new SideBySide(
                    new Column(
                        new Label { Text = "Toggle", Bold = true },
                        new Toggle().WithLabel("Notifications").Bind(notifications),
                        toggleStatus,
                        new Toggle(isChecked: false).WithLabel("Auto-save"),
                        new Toggle(isChecked: true,  label: "On (disabled)")  { IsEnabled = false },
                        new Toggle(isChecked: false, label: "Off (disabled)") { IsEnabled = false }
                    ).WithSpacing(8f),
                    new Column(
                        new Label { Text = "Checkbox", Bold = true },
                        new Checkbox().WithLabel("Wi-Fi").Bind(checkA),
                        new Checkbox().WithLabel("Bluetooth").Bind(checkB),
                        new Checkbox().WithLabel("Location").Bind(checkC),
                        new Checkbox(isChecked: true,  label: "Checked (disabled)")   { IsEnabled = false },
                        new Checkbox(isChecked: false, label: "Unchecked (disabled)") { IsEnabled = false }
                    ).WithSpacing(8f))),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── RadioGroup ────────────────────────────────────────────────
                new Label { Text = "RadioGroup", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Vertical:", Bold = true },
                    new RadioGroup<string>()
                        .AddOption("Light",  "Light")
                        .AddOption("Dark",   "Dark")
                        .AddOption("System", "System (default)")
                        .Bind(appearance),
                    appearanceStatus,
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "Horizontal:", Bold = true },
                    new RadioGroup<string>(Orientation.Horizontal, spacing: 20f) { StackBelow = 360f }
                        .AddOption("North", "North")
                        .AddOption("East",  "East")
                        .AddOption("South", "South")
                        .AddOption("West",  "West")
                        .Bind(heading),
                    headingStatus
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── ProgressBar & Separator ───────────────────────────────────
                new Label { Text = "ProgressBar & Separator", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    MakeBarRow("Primary", new ProgressBar().Bind(fill)),
                    MakeBarRow("Success", new ProgressBar { Variant = ProgressBarVariant.Success }.Bind(fill)),
                    MakeBarRow("Warning", new ProgressBar { Variant = ProgressBarVariant.Warning }.Bind(fill)),
                    MakeBarRow("Danger",  new ProgressBar { Variant = ProgressBarVariant.Danger  }.Bind(fill)),
                    new Slider().WithMin(0f).WithMax(1f).Bind(fill),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "LevelMeter (segmented & continuous with peak hold):", Bold = true, WordWrap = true },
                    new Row(
                        new Label { Text = "Segmented", Width = 80f, VAlign = VAlign.Center },
                        new LevelMeter { Grow = 1f, PeakHold = 0.88f }.Bind(fill)
                    ).WithSpacing(12f),
                    new Row(
                        new Label { Text = "Smooth", Width = 80f, VAlign = VAlign.Center },
                        new LevelMeter { Grow = 1f, Segmented = false, PeakHold = 0.94f }.Bind(fill)
                    ).WithSpacing(12f),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "WaveformView (interactive scrubbing & selection):", Bold = true, WordWrap = true },
                    waveform,
                    wfStatus,
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "Horizontal, accent-colored and vertical separators:", WordWrap = true },
                    new Separator(),
                    new Separator { Color = SKColor.FromHex("#378ADD") },
                    new Row(
                        new Label { Text = "Left" },
                        new Separator { Height = 22f }.AsVertical(),
                        new Label { Text = "Middle" },
                        new Separator { Height = 22f }.AsVertical(),
                        new Label { Text = "Right" }
                    ).WithSpacing(12f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Typography ────────────────────────────────────────────────
                new Label { Text = "Typography", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Title role",      Role = TextRole.Title,      Bold = true },
                    new Label { Text = "Heading role",    Role = TextRole.Heading,    Bold = true },
                    new Label { Text = "Subheading role", Role = TextRole.Subheading, Bold = true },
                    new Label { Text = "Body role — default readable text for labels and descriptions.", WordWrap = true },
                    new Label { Text = "Small role — captions, hints and secondary metadata.", WordWrap = true, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted }
                ).WithSpacing(6f))

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    private static Row MakeBarRow(string label, ProgressBar bar)
        => new Row(new Label { Text = label, Width = 64f, VAlign = VAlign.Center }, bar).WithSpacing(12f);

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };
}
