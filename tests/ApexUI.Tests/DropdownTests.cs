namespace ApexUI.Tests;

public class DropdownTests
{
    private static Dropdown<string> MakeSearchable() => new Dropdown<string>()
        .WithSearch("Filter...")
        .AddItem("arial", "Arial")
        .AddItem("consolas", "Consolas")
        .AddItem("georgia", "Georgia")
        .AddItem("segoe", "Segoe UI")
        .AddItem("verdana", "Verdana")
        .WithSelected("arial");

    [Fact]
    public void Opening_searchable_dropdown_focuses_the_search_field()
    {
        var dropdown = MakeSearchable();
        var (host, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        var b = dropdown.WindowBounds;
        platform.Click(b.CenterX, b.CenterY);
        platform.Render().Dispose();

        Assert.True(dropdown.IsOpen);
        Assert.Equal(1, host.OpenOverlayCount);
        Assert.IsAssignableFrom<TextInput>(host.FocusedWidget);
    }

    [Fact]
    public void Typing_filters_items_case_insensitively_and_enter_selects_highlighted_match()
    {
        var dropdown = MakeSearchable();
        var (host, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        var b = dropdown.WindowBounds;
        platform.Click(b.CenterX, b.CenterY);
        platform.Render().Dispose();

        platform.Type("CON");
        platform.Render().Dispose();
        platform.Key(Key.Enter);

        Assert.False(dropdown.IsOpen);
        Assert.Equal(0, host.OpenOverlayCount);
        Assert.Equal("consolas", dropdown.SelectedValue);
    }

    [Fact]
    public void Arrow_keys_navigate_filtered_items_and_enter_selects()
    {
        var dropdown = MakeSearchable();
        var (_, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        var b = dropdown.WindowBounds;
        platform.Click(b.CenterX, b.CenterY);
        platform.Render().Dispose();

        // "a" matches Arial, Consolas, Georgia, Verdana (Arial is initially highlighted because it is selected).
        platform.Type("a");
        platform.Render().Dispose();

        platform.Key(Key.Down); // Consolas
        platform.Key(Key.Down); // Georgia
        platform.Key(Key.Up);   // Consolas
        platform.Key(Key.Enter);

        Assert.Equal("consolas", dropdown.SelectedValue);
    }

    [Fact]
    public void Escape_closes_popup_without_changing_selection_and_restores_trigger_focus()
    {
        var dropdown = MakeSearchable();
        var (host, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        var b = dropdown.WindowBounds;
        platform.Click(b.CenterX, b.CenterY);
        platform.Render().Dispose();

        platform.Type("ver");
        platform.Key(Key.Escape);

        Assert.False(dropdown.IsOpen);
        Assert.Equal("arial", dropdown.SelectedValue);
        Assert.Same(dropdown.Children[0], host.FocusedWidget);
    }

    [Fact]
    public void Reopening_clears_previous_search_query()
    {
        var dropdown = MakeSearchable();
        var (_, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        var b = dropdown.WindowBounds;
        platform.Click(b.CenterX, b.CenterY);
        platform.Render().Dispose();
        platform.Type("zzz");
        platform.Key(Key.Enter); // No matches: stays open, nothing selected.
        Assert.True(dropdown.IsOpen);
        Assert.Equal("arial", dropdown.SelectedValue);

        platform.Key(Key.Escape);
        Assert.False(dropdown.IsOpen);

        // Reopen: all items are back, Down from Arial moves to Consolas.
        platform.Click(b.CenterX, b.CenterY);
        platform.Render().Dispose();
        platform.Key(Key.Down);
        platform.Key(Key.Enter);

        Assert.Equal("consolas", dropdown.SelectedValue);
    }

    [Fact]
    public void Non_searchable_dropdown_supports_keyboard_navigation_when_open()
    {
        var dropdown = new Dropdown<string>()
            .AddItem("a", "Alpha")
            .AddItem("b", "Beta")
            .AddItem("c", "Gamma")
            .WithSelected("a");
        var (_, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        dropdown.Children[0].Focus();
        platform.Key(Key.Down); // Opens popup (Alpha highlighted)
        platform.Render().Dispose();
        Assert.True(dropdown.IsOpen);

        platform.Key(Key.Down); // Beta
        platform.Key(Key.Down); // Gamma
        platform.Key(Key.Enter);

        Assert.False(dropdown.IsOpen);
        Assert.Equal("c", dropdown.SelectedValue);
    }

    [Fact]
    public void ItemPreview_renders_in_trigger_for_selected_item_and_skips_placeholder()
    {
        var drawn = new List<(string Value, Rect Bounds)>();
        var dropdown = new Dropdown<string>()
            .WithPlaceholder("Pick...")
            .WithPreview((_, value, rect) => drawn.Add((value, rect)))
            .AddItem("a", "Alpha")
            .AddItem("b", "Beta");

        var (host, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        Assert.Empty(drawn);

        dropdown.SelectedValue = "b";
        platform.Render().Dispose();

        Assert.Single(drawn);
        Assert.Equal("b", drawn[0].Value);
        Assert.Equal(host.Theme.SwatchSize, drawn[0].Bounds.Width);
        Assert.Equal(host.Theme.SwatchSize, drawn[0].Bounds.Height);
    }

    [Fact]
    public void ItemPreview_renders_each_item_in_open_popup_list()
    {
        var drawn = new List<(string Value, Rect Bounds)>();
        var dropdown = new Dropdown<string>()
            .WithPreview((_, value, rect) => drawn.Add((value, rect)))
            .AddItem("a", "Alpha")
            .AddItem("b", "Beta")
            .AddItem("c", "Gamma")
            .WithSelected("a");

        var (_, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        var b = dropdown.WindowBounds;
        platform.Click(b.CenterX, b.CenterY);
        drawn.Clear();
        platform.Render().Dispose();

        Assert.True(dropdown.IsOpen);
        // Trigger ("a") + 3 popup items ("a", "b", "c").
        Assert.Equal(4, drawn.Count);
        Assert.Contains(drawn, d => d.Value == "a");
        Assert.Contains(drawn, d => d.Value == "b");
        Assert.Contains(drawn, d => d.Value == "c");
    }

    [Fact]
    public void ItemPreview_honors_custom_preview_size_and_redraws_on_selection_change()
    {
        var drawn = new List<(string Value, Rect Bounds)>();
        var dropdown = new Dropdown<string>()
            .WithPreview((_, value, rect) => drawn.Add((value, rect)), size: 28f)
            .AddItem("a", "Alpha")
            .AddItem("b", "Beta")
            .WithSelected("a");

        var (_, platform) = TestPlatform.Show(new PaddingBox(dropdown, 20f));
        platform.Render().Dispose();

        Assert.Single(drawn);
        Assert.Equal("a", drawn[0].Value);
        Assert.Equal(28f, drawn[0].Bounds.Width);
        Assert.Equal(28f, drawn[0].Bounds.Height);
        Assert.True(dropdown.WindowBounds.Height >= 28f);

        drawn.Clear();
        dropdown.SelectedValue = "b";
        platform.Render().Dispose();

        Assert.Single(drawn);
        Assert.Equal("b", drawn[0].Value);
    }
}
