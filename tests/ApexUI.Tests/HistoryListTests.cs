namespace ApexUI.Tests;

public class HistoryListTests
{
    private static HistoryListItem[] SampleItems() =>
    [
        new("Initial State", "10:00:00", Badge: "Saved", IsPinned: true),
        new("Add Rectangle", "10:00:12"),
        new("Move Selection", "10:00:25"),
        new("Change Fill Color", "10:01:02"),
        new("Resize Object", "10:01:18"),
    ];

    [Fact]
    public void Clicking_rows_activates_exact_past_current_and_future_indices()
    {
        var list = new HistoryList { Height = 200f };
        list.SetItems(SampleItems(), currentIndex: 2, autoScrollToCurrent: false);

        var activated = new List<int>();
        list.ItemActivated += i =>
        {
            activated.Add(i);
            list.SetItems(SampleItems(), currentIndex: i, autoScrollToCurrent: false);
        };

        var (_, platform) = TestPlatform.Show(list, 260, 200);
        platform.Render().Dispose();

        // Click row 0 (past), row 4 (future/redo), row 1 (past).
        platform.Click(100f, HistoryList.DefaultRowHeight * 0.5f);
        platform.Click(100f, HistoryList.DefaultRowHeight * 4.5f);
        platform.Click(100f, HistoryList.DefaultRowHeight * 1.5f);

        Assert.Equal([0, 4, 1], activated);
        Assert.Equal(1, list.CurrentIndex);
    }

    [Fact]
    public void Keyboard_navigation_steps_through_history_and_clamps_to_bounds()
    {
        var list = new HistoryList { Height = 200f };
        HistoryListItem[] items = SampleItems();
        list.SetItems(items, currentIndex: 2, autoScrollToCurrent: false);
        list.ItemActivated += i => list.SetItems(items, currentIndex: i, autoScrollToCurrent: false);

        var (_, platform) = TestPlatform.Show(list, 260, 200);
        platform.Render().Dispose();
        list.Focus();

        platform.Listener.KeyDown(Key.Up, KeyModifiers.None);
        Assert.Equal(1, list.CurrentIndex);

        platform.Listener.KeyDown(Key.Home, KeyModifiers.None);
        Assert.Equal(0, list.CurrentIndex);

        platform.Listener.KeyDown(Key.Up, KeyModifiers.None);
        Assert.Equal(0, list.CurrentIndex);

        platform.Listener.KeyDown(Key.End, KeyModifiers.None);
        Assert.Equal(4, list.CurrentIndex);

        platform.Listener.KeyDown(Key.Down, KeyModifiers.None);
        Assert.Equal(4, list.CurrentIndex);
    }

    [Fact]
    public void Wheel_scroll_and_auto_scroll_handle_long_history_lists()
    {
        var items = new HistoryListItem[80];
        for (int i = 0; i < items.Length; i++)
            items[i] = new HistoryListItem($"Step {i + 1}", $"10:{i / 60:D2}:{i % 60:D2}");

        var list = new HistoryList { Height = 140f };
        var (_, platform) = TestPlatform.Show(list, 260, 140);
        platform.Render().Dispose();

        list.SetItems(items, currentIndex: 79, autoScrollToCurrent: true);
        platform.Render().Dispose();

        // Clicking near the bottom of the viewport hits a late step because autoScrollToCurrent scrolled down.
        int hit = -1;
        list.ItemActivated += i => hit = i;
        platform.Click(100f, 125f);
        Assert.True(hit >= 75, $"Expected scrolled-to-end hit >= 75, got {hit}");

        // Scrolling up reveals earlier rows.
        platform.Listener.PointerMove(100f, 70f, KeyModifiers.None);
        for (int i = 0; i < 15; i++)
            platform.Listener.Wheel(0f, 2f, KeyModifiers.None);
        platform.Render().Dispose();

        platform.Click(100f, 14f);
        Assert.Equal(0, hit);
    }

    [Fact]
    public void Empty_history_renders_cleanly_and_ignores_clicks()
    {
        var list = new HistoryList { Height = 120f }.WithEmptyText("Nothing recorded");
        int activations = 0;
        list.ItemActivated += _ => activations++;

        var (_, platform) = TestPlatform.Show(list, 240, 120);
        platform.Render().Dispose();

        platform.Click(100f, 30f);
        Assert.Equal(0, activations);
        Assert.Equal(-1, list.CurrentIndex);
    }

    [Fact]
    public void Steady_state_redraw_allocates_zero_bytes()
    {
        var list = new HistoryList { Height = 180f };
        list.SetItems(SampleItems(), currentIndex: 2, autoScrollToCurrent: false);
        list.Measure(new Size(260f, 180f));
        list.Arrange(new Rect(0f, 0f, 260f, 180f));

        using var surface = SKSurface.Create(new SKImageInfo(260, 180));
        using var ctx = new DrawContext(surface.Canvas, Theme.Dark, 1f);

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => list.Draw(ctx)));
    }
}
