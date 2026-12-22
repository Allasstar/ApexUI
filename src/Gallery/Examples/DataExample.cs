namespace ApexUI.Gallery.Examples;

/// Demonstrates data-driven views: VirtualList (2,000 rows & live ObservableList), ListView (selection, reorder,
/// inline EditableLabel), TreeView (expand, multi-select, drag-drop), ReorderList, FoldList and TimelineView.
public class DataExample : Widget
{
    public DataExample()
    {
        AddChild(new PaddingBox(
            new Column(

                // ── ListView & TreeView side by side ──────────────────────────
                new Label { Text = "ListView & TreeView", Bold = true, Role = TextRole.Heading },
                MakeCard(new Grid()
                    .DefineColumns(GridLength.Star(), GridLength.Star())
                    .WithSpacing(20f, 8f)
                    .Add(BuildListView(), 0, 0)
                    .Add(BuildTreeView(), 1, 0)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Inspector lists: ReorderList & FoldList ───────────────────
                new Label { Text = "ReorderList & FoldList", Bold = true, Role = TextRole.Heading },
                MakeCard(new Grid()
                    .DefineColumns(GridLength.Star(), GridLength.Star())
                    .WithSpacing(20f, 8f)
                    .Add(BuildReorderList(), 0, 0)
                    .Add(BuildFoldList(), 1, 0)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── VirtualList — 2,000 rows ──────────────────────────────────
                new Label { Text = "VirtualList — 2,000 Rows", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Only rows in the visible viewport are built, laid out and drawn. Scroll to verify." },
                    BuildLargeVirtualList(),
                    new Label { Text = "2,000 items · ~10 rows rendered at a time", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted }
                ).WithSpacing(8f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── ObservableList → VirtualList live binding ─────────────────
                new Label { Text = "ObservableList — Live VirtualList", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildLiveVirtualList()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── TimelineView ──────────────────────────────────────────────
                new Label { Text = "TimelineView", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildTimelineView()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── HistoryList ───────────────────────────────────────────────
                new Label { Text = "HistoryList", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildHistoryList())

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    // ── ListView ──────────────────────────────────────────────────────────────

    private static Widget BuildListView()
    {
        var planets = new ObservableList<string>(["Mercury", "Venus", "Earth", "Mars", "Jupiter", "Saturn", "Uranus", "Neptune"]);
        var status  = new Label { Text = "Nothing selected", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

        ListView<string>? list = null;
        list = new ListView<string> { Height = 260f }
            .WithReorder()
            .WithItems(planets)
            .WithRowHeight(32f)
            .WithTemplate((name, index) =>
            {
                var label = new EditableLabel(name) { Grow = 1f, VAlign = VAlign.Center };
                label.TextCommitted += text => planets.Set(index, text);
                return new PaddingBox(
                    new Row(new Label { Text = $"{index + 1}.", Width = 24f, VAlign = VAlign.Center }, label),
                    new Thickness(8f, 0f));
            })
            .OnSelectionChange(i => status.Text = i < 0 ? "Nothing selected" : $"Selected: {planets[i]}")
            .OnReorder((from, to) =>
            {
                string moved = planets[from];
                planets.RemoveAt(from);
                planets.Insert(to, moved);
                list!.SelectedIndex = to;
            });

        return new Column(
            new Label { Text = "ListView", Bold = true },
            new Label { Text = "Click or use arrow keys to select. Drag a row to reorder. Double-click a name to rename.", Role = TextRole.Small, WordWrap = true, ColorSource = t => t.OnSurfaceMuted },
            list,
            status
        ).WithSpacing(8f);
    }

    // ── TreeView ──────────────────────────────────────────────────────────────

    private sealed class Entry(string name, bool folder, params Entry[] children)
    {
        public string Name { get; } = name;
        public bool IsFolder { get; } = folder;
        public List<Entry> Children { get; } = [.. children];
    }

    private static Widget BuildTreeView()
    {
        var roots = new List<Entry>
        {
            new("src", true, new Entry("App.cs", false), new Entry("Ui", true, new Entry("Panel.cs", false), new Entry("Row.cs", false))),
            new("tests", true, new Entry("AppTests.cs", false)),
            new("README.md", false),
        };
        var status    = new Label { Text = "Nothing selected", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var selection = new List<Entry>();

        TreeView<Entry>? tree = null;
        tree = new TreeView<Entry>(e => e.Children) { Height = 260f }
            .WithExpandByDefault()
            .WithRoots(roots)
            .WithRowHeight(28f)
            .WithTemplate(e => new Label { Text = e.IsFolder ? e.Name + "/" : e.Name, VAlign = VAlign.Center, Bold = e.IsFolder })
            .WithDrag()
            .OnSelectionChange(() =>
            {
                tree!.GetSelection(selection);
                status.Text = selection.Count == 0 ? "Nothing selected" : $"Selected: {string.Join(", ", selection.Select(e => e.Name))}";
            })
            .OnDrop((items, target) =>
            {
                List<Entry> into = target.Parent?.Children ?? roots;
                int index = target.Index;
                foreach (Entry item in items)
                {
                    List<Entry> from = ParentList(roots, item)!;
                    if (from == into && from.IndexOf(item) < index) index--;
                    from.Remove(item);
                }

                into.InsertRange(index, items);
                tree!.Refresh();
            });
        tree.CanDrop = (_, target) => target.Parent is null || target.Parent.IsFolder;

        return new Column(
            new Label { Text = "TreeView", Bold = true },
            new Label { Text = "Expand folders, Ctrl/Shift-click for multi-select, drag items to move into folders.", Role = TextRole.Small, WordWrap = true, ColorSource = t => t.OnSurfaceMuted },
            tree,
            status
        ).WithSpacing(8f);
    }

    private static List<Entry>? ParentList(List<Entry> list, Entry item)
    {
        if (list.Contains(item)) return list;
        foreach (Entry entry in list)
        {
            if (ParentList(entry.Children, item) is { } found) return found;
        }
        return null;
    }

    // ── ReorderList ───────────────────────────────────────────────────────────

    private sealed class Step(string name, float amount)
    {
        public string Name { get; } = name;
        public float Amount { get; set; } = amount;
        public bool On { get; set; } = true;
        public bool Open { get; set; } = true;
    }

    private static Widget BuildReorderList()
    {
        var steps  = new List<Step> { new("Brightness", 10f), new("Contrast", 25f), new("Saturation", 50f) };
        var status = new Label { Role = TextRole.Small, WordWrap = true, ColorSource = t => t.OnSurfaceMuted };
        var list   = new ReorderList();

        void Describe()
        {
            var parts = new List<string>();
            foreach (Step step in steps) parts.Add(step.On ? $"{step.Name} {step.Amount:0}" : $"({step.Name})");
            status.Text = steps.Count == 0 ? "No steps" : string.Join(" → ", parts);
        }

        void Rebuild()
        {
            list.ClearItems();
            foreach (Step step in steps)
            {
                var amount = new NumberField("Amount", step.Amount).WithRange(0f, 100f).WithStep(0.5f)
                    .OnChange(v => { step.Amount = v; Describe(); });
                list.AddItem(step.Name, amount, step.On, step.Open);
            }
            Describe();
        }

        list.OnReorder((from, to) =>
            {
                Step moved = steps[from];
                steps.RemoveAt(from);
                steps.Insert(to, moved);
                Rebuild();
            })
            .OnToggle((index, on) => { steps[index].On = on; Describe(); })
            .OnRemove(index => { steps.RemoveAt(index); Rebuild(); })
            .OnOpenChange((index, open) => steps[index].Open = open);
        Rebuild();

        var add = new MenuButton("Add") { HAlign = HAlign.Left };
        foreach (string name in new[] { "Brightness", "Contrast", "Saturation", "Hue" })
            add.AddItem(name, () => { steps.Add(new Step(name, 0f)); Rebuild(); });

        return new Column(
            new Label { Text = "ReorderList", Bold = true },
            new Label { Text = "Drag by the grip (or Alt+Up/Down). Eye toggles on/off, header folds, × removes.", Role = TextRole.Small, WordWrap = true, ColorSource = t => t.OnSurfaceMuted },
            list,
            add,
            status
        ).WithSpacing(8f);
    }

    // ── FoldList ──────────────────────────────────────────────────────────────

    private static Widget BuildFoldList()
    {
        const int count = 8;
        string[] kinds = ["Sharp", "Rounded", "Mirrored"];
        var status = new Label { Text = "Pointer over no row", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var list   = new FoldList($"Points ({count})") { MaxVisibleRows = 6 };
        for (int i = 0; i < count; i++)
        {
            int index   = i;
            string kind = kinds[i % kinds.Length];
            var field   = new NumberField("Radius", 4f + i).WithRange(0f, 100f).WithStep(0.5f);
            field.OnChange(v => list.SetRowText(index, kind, Summary(kind, v)));
            list.AddRow($"Point {i + 1}", field, kind, Summary(kind, field.Value));
        }

        list.HoverChanged += index => status.Text = index < 0 ? "Pointer over no row" : $"Pointer over Point {index + 1}";
        var highlight = new NumberField("Highlight (0 = none)", 0f).WithRange(0f, count).WithStep(0.2f).WithFormat("0");
        highlight.OnChange(v => list.HighlightedRow = (int)MathF.Round(v) - 1);

        return new Column(
            new Label { Text = "FoldList", Bold = true },
            new Label { Text = "Multi-open collapsible rows with Expand/Collapse all, row cap (Show all), hover tracking and programmatic highlight.", Role = TextRole.Small, WordWrap = true, ColorSource = t => t.OnSurfaceMuted },
            list,
            status,
            highlight
        ).WithSpacing(8f);

        static string Summary(string kind, float value) => kind == "Sharp" ? "–" : $"{value:0.##} px";
    }

    // ── Large static VirtualList ──────────────────────────────────────────────

    private static Widget BuildLargeVirtualList()
    {
        var palette = new SKColor[]
        {
            SKColor.FromHex("#336BE6"), SKColor.FromHex("#1D9E75"),
            SKColor.FromHex("#E2874B"), SKColor.FromHex("#9C27B0"),
            SKColor.FromHex("#F44336"), SKColor.FromHex("#607D8B"),
        };

        var items = new List<(int Index, string Name, SKColor Color)>(2000);
        for (int i = 0; i < 2000; i++)
            items.Add((i, $"Item #{i + 1:D4}", palette[i % palette.Length]));

        return new VirtualList<(int Index, string Name, SKColor Color)> { Height = 260f }
            .WithItems(items)
            .WithRowHeight(36f)
            .WithTemplate(item =>
            {
                var badge = new PaddingBox(
                    new Label
                    {
                        Text     = $"{item.Index + 1}",
                        FontSize = 11f,
                        Color    = SKColors.White,
                        HAlign   = HAlign.Center,
                        VAlign   = VAlign.Center,
                    }, 4f)
                {
                    Background   = item.Color,
                    CornerRadius = 4f,
                    Width        = 44f,
                };

                return new PaddingBox(
                    new Row(badge, new Label { Text = item.Name, VAlign = VAlign.Center }).WithSpacing(10f),
                    new Thickness(8f, 4f));
            });
    }

    // ── Live VirtualList ──────────────────────────────────────────────────────

    private static Widget BuildLiveVirtualList()
    {
        var items    = new ObservableList<string>(["First item", "Second item", "Third item"]);
        var input    = new TextInput("New item text… (Enter to add)");
        var countLbl = new Label { Text = Count(items.Count), VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted };
        items.Changed += () => countLbl.Text = Count(items.Count);

        void AddItem()
        {
            if (string.IsNullOrWhiteSpace(input.Value)) return;
            items.Add(input.Value.Trim());
            input.WithValue("");
        }

        var list = new VirtualList<string> { Height = 200f }
            .WithItems(items)
            .WithRowHeight(34f)
            .WithTemplate((item, idx) =>
            {
                Func<Theme, SKColor> bg = idx % 2 == 0 ? t => t.Background : t => t.SurfaceHover;
                return new PaddingBox(
                    new Row(
                        new Label { Text = item, VAlign = VAlign.Center },
                        new Spacer(),
                        new Label { Text = $"#{idx + 1}", FontSize = 11f, VAlign = VAlign.Center }
                    ).WithSpacing(8f),
                    new Thickness(12f, 4f))
                {
                    BackgroundSource = bg,
                };
            });

        return new Column(
            new Label { Text = "VirtualList reacts to ObservableList.Changed — add, remove or clear items live:" },
            input.WithSubmit(_ => AddItem()),
            new Row(
                new Button("Add").OnPress(AddItem),
                new Button("Remove last").WithVariant(ButtonVariant.Secondary).OnPress(() =>
                {
                    if (items.Count > 0) items.RemoveAt(items.Count - 1);
                }),
                new Button("Clear all").WithVariant(ButtonVariant.Ghost).OnPress(() => items.Clear()),
                new Spacer(),
                countLbl
            ).WithSpacing(8f),
            list
        ).WithSpacing(10f);
    }

    private static string Count(int n) => $"{n} item{(n == 1 ? "" : "s")}";

    // ── TimelineView ──────────────────────────────────────────────────────────

    private static Widget BuildTimelineView()
    {
        var tracks = new List<TimelineTrack>
        {
            new()
            {
                Id = 1,
                Label = "Transform",
                IsGroupHeader = true,
                Keyframes = [new(0), new(15), new(30), new(48)],
            },
            new()
            {
                Id = 2,
                Label = "Position X",
                Indent = 1,
                AccentColor = SKColor.FromHex("#3B82F6"),
                Keyframes = [new(0), new(15, TimelineKeyShape.Circle), new(48)],
            },
            new()
            {
                Id = 3,
                Label = "Rotation",
                Indent = 1,
                AccentColor = SKColor.FromHex("#10B981"),
                Keyframes = [new(0), new(30, TimelineKeyShape.Circle), new(48)],
            },
            new()
            {
                Id = 4,
                Label = "Opacity",
                Indent = 1,
                AccentColor = SKColor.FromHex("#F59E0B"),
                Keyframes = [new(0, TimelineKeyShape.Square), new(24, TimelineKeyShape.Square)],
            },
        };

        var status = new Label { Text = "Frame 0 · Scrub ruler, marquee or drag keyframes, Ctrl+wheel to zoom", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var timeline = new TimelineView
        {
            Height = 160f,
            TotalFrames = 60,
            Fps = 24f,
            WorkStartFrame = 0,
            WorkEndFrame = 48,
        };
        timeline.SetTracks(tracks);
        timeline.CurrentFrameChanged += f => status.Text = $"Frame {f:0.#} ({f / timeline.Fps:0.00}s)";
        timeline.KeyframesMoved += moves =>
        {
            foreach (TimelineKeyMove move in moves)
            {
                TimelineTrack? track = tracks.Find(t => t.Id == move.TrackId);
                if (track is null) continue;
                var next = new List<TimelineKey>(track.Keyframes);
                int idx = next.FindIndex(k => k.Frame == move.FromFrame);
                if (idx >= 0)
                {
                    TimelineKey moved = next[idx] with { Frame = move.ToFrame };
                    next.RemoveAt(idx);
                    int conflict = next.FindIndex(k => k.Frame == move.ToFrame);
                    if (conflict >= 0) next[conflict] = moved;
                    else next.Add(moved);
                    next.Sort((a, b) => a.Frame.CompareTo(b.Frame));
                    track.Keyframes = next;
                }
            }

            timeline.SetTracks(tracks);
            status.Text = $"Moved {moves.Count} keyframe{(moves.Count == 1 ? "" : "s")}";
        };

        var formatToggle = new ToggleGroup<TimelineTimeFormat>()
            .AddOption(TimelineTimeFormat.Frames, "Frames")
            .AddOption(TimelineTimeFormat.Seconds, "Seconds")
            .WithSelected(TimelineTimeFormat.Frames)
            .OnChange(fmt => timeline.TimeFormat = fmt);

        return new Column(
            new Row(
                new Label { Text = "Scrub the ruler, drag diamond keyframes, box-select on the grid, Ctrl+wheel to zoom, right/middle-drag to pan.", Role = TextRole.Small, WordWrap = true, Grow = 1f, ColorSource = t => t.OnSurfaceMuted },
                formatToggle
            ).WithSpacing(8f),
            timeline,
            status
        ).WithSpacing(8f);
    }

    // ── HistoryList ───────────────────────────────────────────────────────────

    private static Widget BuildHistoryList()
    {
        var steps = new List<HistoryListItem>
        {
            new("Initial State", "10:00:00", Badge: "Saved", IsPinned: true),
            new("Add Rectangle", "10:00:14"),
            new("Move Selection", "10:00:29"),
            new("Adjust Fill Color", "10:01:05"),
            new("Apply Blur Effect", "10:01:22"),
        };
        int current = 3;
        int nextStep = 6;

        var status = new Label { Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var history = new HistoryList { Height = 170f };

        void Sync()
        {
            history.SetItems(steps, current);
            status.Text = $"Step {current + 1} of {steps.Count}: {steps[current].Label}" +
                (current < steps.Count - 1 ? $" ({steps.Count - 1 - current} redo available)" : "");
        }

        history.OnItemActivated(index =>
        {
            current = index;
            Sync();
        });
        Sync();

        return new Column(
            new Label { Text = "Click any step (or use Up/Down/Home/End) to jump through past and future states.", Role = TextRole.Small, WordWrap = true, ColorSource = t => t.OnSurfaceMuted },
            new Row(
                new Button("Undo").WithVariant(ButtonVariant.Secondary).OnPress(() =>
                {
                    if (current > 0) { current--; Sync(); }
                }),
                new Button("Redo").WithVariant(ButtonVariant.Secondary).OnPress(() =>
                {
                    if (current < steps.Count - 1) { current++; Sync(); }
                }),
                new Button("Commit Step").OnPress(() =>
                {
                    if (current < steps.Count - 1) steps.RemoveRange(current + 1, steps.Count - current - 1);
                    steps.Add(new HistoryListItem($"Edit Action #{nextStep++}", $"10:{nextStep:D2}:00"));
                    current = steps.Count - 1;
                    Sync();
                })
            ).WithSpacing(8f),
            history,
            status
        ).WithSpacing(8f);
    }

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };
}
