namespace ApexUI.Tests;

public class CommandPaletteTests
{
    private static CommandPalette MakePalette(out List<string> ran)
    {
        var executed = new List<string>();
        ran = executed;
        var palette = new CommandPalette { ToggleGesture = KeyGesture.Parse("Mod+K") };
        palette.SetItems([
            new CommandPaletteItem { Id = "file.new",      Category = "File", Title = "New Document",         Shortcut = "Ctrl+N",       Keywords = "create blank", Execute = () => executed.Add("file.new") },
            new CommandPaletteItem { Id = "file.save",     Category = "File", Title = "Save Document",        Shortcut = "Ctrl+S",       Keywords = "write disk",   Execute = () => executed.Add("file.save") },
            new CommandPaletteItem { Id = "view.outline",  Category = "View", Title = "Toggle Outline Mode",  Shortcut = "Ctrl+Y",       Keywords = "wireframe",    Execute = () => executed.Add("view.outline") },
            new CommandPaletteItem { Id = "view.grid",     Category = "View", Title = "Toggle Pixel Grid",    Shortcut = "Ctrl+Alt+G",   Keywords = "zoom cells",   Execute = () => executed.Add("view.grid") },
            new CommandPaletteItem { Id = "tool.fill",     Category = "Tool", Title = "Face Flood Fill",      Shortcut = "Shift+F",      Keywords = "bucket paint", Execute = () => executed.Add("tool.fill") },
            new CommandPaletteItem { Id = "edit.disabled", Category = "Edit", Title = "Disabled Action",      Shortcut = "",             CanExecute = () => false,   Execute = () => executed.Add("edit.disabled") },
        ]);
        return palette;
    }

    [Fact]
    public void Fuzzy_matcher_prefers_exact_prefix_and_word_boundaries_with_highlight_spans()
    {
        Assert.True(CommandPaletteMatcher.TryMatch("fff", "Face Flood Fill", "Tool", "", out int boundaryScore, out MatchBits hits, out _));
        Assert.True(hits.Contains(0));  // F
        Assert.True(hits.Contains(5));  // F
        Assert.True(hits.Contains(11)); // F
        Assert.True(boundaryScore > 0);

        Assert.True(CommandPaletteMatcher.TryMatch("save", "Save Document", "File", "", out int prefixScore, out MatchBits prefixHits, out _));
        Assert.True(CommandPaletteMatcher.TryMatch("save", "Auto Save Document", "File", "", out int innerScore, out _, out _));
        Assert.True(prefixScore > innerScore);
        Assert.True(prefixHits.Contains(0) && prefixHits.Contains(1) && prefixHits.Contains(2) && prefixHits.Contains(3));

        // Multi-token across category and title.
        Assert.True(CommandPaletteMatcher.TryMatch("view wire", "Toggle Outline Mode", "View", "wireframe", out _, out _, out MatchBits catHits));
        Assert.True(catHits.Contains(0));

        // Non-matching query rejected.
        Assert.False(CommandPaletteMatcher.TryMatch("zzz", "Save Document", "File", "write", out _, out _, out _));
    }

    [Fact]
    public void Keyboard_navigation_and_enter_execute_highlighted_command_and_close()
    {
        var (host, platform) = TestPlatform.Show(new FixedBox(800, 600), 800, 600);
        var palette = MakePalette(out List<string> ran);

        palette.Open(host);
        platform.Render().Dispose();

        Assert.True(palette.IsOpen);
        // Disabled item is hidden by default.
        Assert.Equal(5, palette.VisibleCount);
        Assert.Equal(0, palette.HighlightedIndex);

        // Down twice moves to "Toggle Outline Mode" (index 2), Up moves back to index 1 ("Save Document").
        platform.Key(Key.Down);
        platform.Key(Key.Down);
        Assert.Equal(2, palette.HighlightedIndex);
        Assert.Equal("view.outline", palette.HighlightedItem!.Id);

        platform.Key(Key.Up);
        Assert.Equal(1, palette.HighlightedIndex);
        Assert.Equal("file.save", palette.HighlightedItem!.Id);

        // Enter executes and closes.
        platform.Key(Key.Enter);
        Assert.False(palette.IsOpen);
        Assert.Equal(["file.save"], ran);
    }

    [Fact]
    public void Typing_filters_items_and_escape_or_toggle_gesture_closes_without_running()
    {
        var (host, platform) = TestPlatform.Show(new FixedBox(800, 600), 800, 600);
        var palette = MakePalette(out List<string> ran);

        palette.Open(host);
        platform.Render().Dispose();

        platform.Type("wire");
        Assert.Equal(1, palette.VisibleCount);
        Assert.Equal("view.outline", palette.GetVisibleItem(0).Id);

        platform.Key(Key.Escape);
        Assert.False(palette.IsOpen);
        Assert.Null(host.FocusedWidget);
        Assert.Empty(ran);

        // Reopen resets query; ToggleGesture (Mod+K) closes it again and clears focus.
        palette.Open(host);
        Assert.Equal("", palette.Query);
        Assert.Equal(5, palette.VisibleCount);
        platform.Key(Key.K, KeyGesture.PrimaryModifier);
        Assert.False(palette.IsOpen);
        Assert.Null(host.FocusedWidget);
    }

    [Fact]
    public void Mru_boosting_promotes_recently_executed_commands()
    {
        var (host, platform) = TestPlatform.Show(new FixedBox(800, 600), 800, 600);
        var palette = MakePalette(out _);

        palette.Open(host);
        Assert.Equal("file.new", palette.GetVisibleItem(0).Id);

        // Filter to "Toggle Pixel Grid" and execute it.
        platform.Type("grid");
        Assert.Equal("view.grid", palette.GetVisibleItem(0).Id);
        platform.Key(Key.Enter);
        Assert.False(palette.IsOpen);

        // Reopen with empty query: "view.grid" is now boosted to top.
        palette.Open(host);
        Assert.Equal("view.grid", palette.GetVisibleItem(0).Id);

        // Typing "toggle" now ranks "Toggle Pixel Grid" ahead of "Toggle Outline Mode" due to MRU boost.
        platform.Type("toggle");
        Assert.Equal(2, palette.VisibleCount);
        Assert.Equal("view.grid", palette.GetVisibleItem(0).Id);
    }

    [Fact]
    public void Renders_cleanly_in_light_and_dark_themes_with_highlights_and_empty_state()
    {
        foreach (Theme theme in (Theme[])[Theme.Light, Theme.Dark])
        {
            var (host, platform) = TestPlatform.Show(new FixedBox(800, 600), 800, 600);
            host.Theme = theme;
            var palette = MakePalette(out _);

            palette.Open(host);
            platform.Render().Dispose();

            platform.Type("out");
            platform.Render().Dispose();

            platform.Type("zzzzz");
            Assert.Equal(0, palette.VisibleCount);
            platform.Render().Dispose();

            palette.Close();
        }
    }

    [Fact]
    public void Clicking_row_executes_command_and_dynamic_can_execute_refreshes_on_open()
    {
        var (host, platform) = TestPlatform.Show(new FixedBox(800, 600), 800, 600);
        bool allowSpecial = false;
        var ran = new List<string>();
        var palette = new CommandPalette();
        var items = new List<CommandPaletteItem>();
        for (int i = 0; i < 15; i++)
        {
            int idx = i;
            items.Add(new CommandPaletteItem
            {
                Id = $"cmd.{idx}",
                Category = "Test",
                Title = $"Action {idx:D2}",
                Execute = () => ran.Add($"cmd.{idx}"),
            });
        }
        items.Add(new CommandPaletteItem
        {
            Id = "cmd.special",
            Category = "Test",
            Title = "Special Dynamic Action",
            CanExecute = () => allowSpecial,
            Execute = () => ran.Add("cmd.special"),
        });
        palette.SetItems(items);

        palette.Open(host);
        Assert.Equal(15, palette.VisibleCount);
        palette.Close();

        allowSpecial = true;
        palette.Open(host);
        Assert.Equal(16, palette.VisibleCount);
        platform.Render().Dispose();

        // Click the first visible row near the center of the palette.
        platform.Click(400f, 145f);
        Assert.False(palette.IsOpen);
        Assert.Single(ran);
    }
}
