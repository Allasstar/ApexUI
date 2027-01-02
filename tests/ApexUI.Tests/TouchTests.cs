namespace ApexUI.Tests;

public class TouchTests
{
    private static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(600);

    private static Column Rows(int count, float height = 50f)
    {
        var column = new Column();
        for (int i = 0; i < count; i++) column.Add(new FixedBox(200, height));
        return column;
    }

    private static float Offset(Widget scroller) => -scroller.ChildTransform.OffsetY;

    [Fact]
    public void A_tap_clicks_once_and_leaves_no_hover_or_press()
    {
        int clicks = 0;
        var button = new Button("Save", () => clicks++);
        var (_, platform) = TestPlatform.Show(button, 200, 50);

        platform.Tap(20, 20);

        Assert.Equal(1, clicks);
        Assert.False(button.IsHovered);
        Assert.False(button.IsPressed);
    }

    [Fact]
    public void A_resting_finger_shows_the_press_before_it_lifts()
    {
        var button = new Button("Save", () => { });
        var (_, platform) = TestPlatform.Show(button, 200, 50);

        platform.Touch(TouchPhase.Began, 20, 20);
        Assert.False(button.IsPressed);
        platform.Advance(TimeSpan.FromMilliseconds(120));
        Assert.True(button.IsPressed);
    }

    [Fact]
    public void Dragging_a_finger_scrolls_the_content_with_it_and_clicks_nothing()
    {
        int clicks = 0;
        var content = new Column(new Button("Top", () => clicks++) { Height = 100 }, new FixedBox(200, 1000));
        var scroll  = new Scroll(content);
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Swipe(50, 90, 50, 20);

        Assert.Equal(70f, Offset(scroll), 0.01f);
        platform.Touch(TouchPhase.Ended, 50, 20);
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void A_press_already_shown_is_cancelled_when_the_finger_starts_to_scroll()
    {
        int clicks = 0;
        var button = new Button("Top", () => clicks++) { Height = 100 };
        var scroll = new Scroll(new Column(button, new FixedBox(200, 1000)));
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Touch(TouchPhase.Began, 50, 90);
        platform.Advance(TimeSpan.FromMilliseconds(120));
        Assert.True(button.IsPressed);
        platform.Touch(TouchPhase.Moved, 50, 50);
        Assert.False(button.IsPressed);
        platform.Touch(TouchPhase.Ended, 50, 50);

        Assert.Equal(0, clicks);
        Assert.Equal(40f, Offset(scroll), 0.01f);
    }

    [Fact]
    public void A_quick_release_keeps_scrolling_and_slows_to_a_stop()
    {
        var scroll = new Scroll(Rows(200));
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Swipe(50, 250, 50, 150);
        platform.Touch(TouchPhase.Ended, 50, 150);
        float atRelease = Offset(scroll);

        for (int i = 0; i < 600; i++)
        {
            platform.Advance(TimeSpan.FromMilliseconds(16));
            platform.Render().Dispose();
        }

        float settled = Offset(scroll);
        Assert.True(settled > atRelease + 50f);
        platform.Advance(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0, platform.RenderAndCountRequests());
        Assert.Equal(settled, Offset(scroll));
    }

    [Fact]
    public void A_finger_that_stops_before_lifting_does_not_fling()
    {
        var scroll = new Scroll(Rows(200));
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Swipe(50, 250, 50, 150);
        platform.Advance(TimeSpan.FromMilliseconds(300));
        platform.Touch(TouchPhase.Ended, 50, 150);
        float atRelease = Offset(scroll);
        platform.Advance(TimeSpan.FromMilliseconds(16));
        platform.Render().Dispose();

        Assert.Equal(atRelease, Offset(scroll));
    }

    [Fact]
    public void Touching_moving_content_stops_it_without_a_click()
    {
        int clicks = 0;
        var column = new Column();
        for (int i = 0; i < 200; i++) column.Add(new Button("Row", () => clicks++) { Height = 50 });
        var scroll = new Scroll(column);
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Swipe(50, 250, 50, 150);
        platform.Touch(TouchPhase.Ended, 50, 150);
        platform.Advance(TimeSpan.FromMilliseconds(16));
        platform.Render().Dispose();
        platform.Tap(50, 100);
        float stopped = Offset(scroll);
        platform.Advance(TimeSpan.FromMilliseconds(16));
        platform.Render().Dispose();

        Assert.Equal(0, clicks);
        Assert.Equal(stopped, Offset(scroll));
    }

    [Fact]
    public void A_slider_in_a_scroll_follows_sideways_fingers_and_leaves_vertical_ones_to_the_scroll()
    {
        var slider = new Slider { Height = 40 };
        var scroll = new Scroll(new Column(slider, new FixedBox(200, 1000)));
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Swipe(20, 20, 150, 22);
        platform.Touch(TouchPhase.Ended, 150, 22);
        float dragged = slider.Value;
        Assert.InRange(dragged, 0.5f, 0.95f);
        Assert.Equal(0f, Offset(scroll));

        platform.Advance(TimeSpan.FromSeconds(1));
        platform.Swipe(20, 30, 22, 5);
        Assert.Equal(dragged, slider.Value);
        Assert.Equal(25f, Offset(scroll), 0.01f);
    }

    [Fact]
    public void An_inner_list_scrolls_before_the_page_and_hands_over_at_its_end()
    {
        var inner = new Scroll(Rows(6)) { Height = 200 };
        var outer = new Scroll(new Column(inner, new FixedBox(200, 1000)));
        var (_, platform) = TestPlatform.Show(outer, 200, 300);

        platform.Swipe(50, 180, 50, 30);
        platform.Touch(TouchPhase.Cancelled, 50, 30);
        Assert.Equal(100f, Offset(inner), 0.01f);
        Assert.Equal(0f, Offset(outer));

        platform.Swipe(50, 180, 50, 130);
        Assert.Equal(50f, Offset(outer), 0.01f);
    }

    [Fact]
    public void Holding_a_finger_still_opens_the_context_menu()
    {
        int clicks = 0;
        var button = new Button("File", () => clicks++);
        var menu   = new ContextMenu().AddItem("Delete", () => { });
        ContextMenu.Attach(button, menu);
        var (_, platform) = TestPlatform.Show(button, 300, 300);

        platform.Touch(TouchPhase.Began, 20, 20);
        platform.Advance(Hold);
        Assert.True(menu.IsOpen);
        platform.Touch(TouchPhase.Ended, 20, 20);

        Assert.True(menu.IsOpen);
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void Holding_a_widget_without_a_menu_still_clicks_on_release()
    {
        int clicks = 0;
        var (_, platform) = TestPlatform.Show(new Button("OK", () => clicks++), 200, 50);

        platform.Touch(TouchPhase.Began, 20, 20);
        platform.Advance(Hold);
        platform.Touch(TouchPhase.Ended, 20, 20);

        Assert.Equal(1, clicks);
    }

    [Fact]
    public void A_reorderable_list_scrolls_at_once_and_reorders_after_a_hold()
    {
        (int From, int To)? moved = null;
        var items = Enumerable.Range(0, 40).ToList();
        var list  = new ListView<int>().WithItems(items).WithTemplate(i => new Label { Text = i.ToString() })
            .WithRowHeight(40).WithReorder().OnReorder((from, to) => moved = (from, to));
        var (_, platform) = TestPlatform.Show(list, 200, 400);

        platform.Swipe(50, 60, 50, 20);
        platform.Touch(TouchPhase.Cancelled, 50, 20);
        Assert.Equal(40f, Offset(list), 0.01f);
        Assert.Null(moved);

        platform.Touch(TouchPhase.Began, 50, 20);
        platform.Advance(Hold);
        platform.Touch(TouchPhase.Moved, 50, 60);
        platform.Touch(TouchPhase.Moved, 50, 125);
        platform.Touch(TouchPhase.Ended, 50, 125);
        Assert.Equal((1, 3), moved);
    }

    [Fact]
    public void Two_fingers_zoom_a_viewport_around_the_point_between_them()
    {
        var viewport = new Viewport();
        var (_, platform) = TestPlatform.Show(viewport, 400, 400);
        platform.Render().Dispose();
        var before = viewport.ViewToContent(200, 200);

        platform.Touch(TouchPhase.Began, 150, 200, id: 0);
        platform.Touch(TouchPhase.Began, 250, 200, id: 1);
        platform.Touch(TouchPhase.Moved, 100, 200, id: 0);
        platform.Touch(TouchPhase.Moved, 300, 200, id: 1);

        Assert.Equal(2f, viewport.Zoom, 0.01f);
        var after = viewport.ViewToContent(200, 200);
        Assert.Equal(before.X, after.X, 0.5f);
        Assert.Equal(before.Y, after.Y, 0.5f);

        float pan = viewport.PanX;
        platform.Touch(TouchPhase.Ended, 300, 200, id: 1);
        platform.Touch(TouchPhase.Moved, 130, 200, id: 0);
        Assert.Equal(pan + 30f, viewport.PanX, 0.01f);
    }

    [Fact]
    public void One_finger_reaches_a_viewport_subclass_as_a_left_drag_when_it_does_not_pan()
    {
        var viewport = new Viewport { TouchPans = false };
        var moves = new List<PointerKind>();
        viewport.PointerMoved += e => moves.Add(e.Kind);
        var (_, platform) = TestPlatform.Show(viewport, 400, 400);

        platform.Swipe(100, 100, 200, 100);

        Assert.Equal(0f, viewport.PanX);
        Assert.NotEmpty(moves);
        Assert.All(moves, kind => Assert.Equal(PointerKind.Touch, kind));
    }

    [Fact]
    public void A_cancelled_finger_releases_the_widget_without_a_click()
    {
        int clicks = 0;
        var button = new Button("OK", () => clicks++);
        var (_, platform) = TestPlatform.Show(button, 200, 50);

        platform.Touch(TouchPhase.Began, 20, 20);
        platform.Advance(TimeSpan.FromMilliseconds(120));
        platform.Touch(TouchPhase.Cancelled, 20, 20);

        Assert.Equal(0, clicks);
        Assert.False(button.IsPressed);
        platform.Tap(20, 20);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void Focus_waits_for_the_finger_to_lift_so_scrolling_opens_no_keyboard()
    {
        var input  = new TextInput { Height = 40 };
        var scroll = new Scroll(new Column(input, new FixedBox(200, 1000)));
        var (host, platform) = TestPlatform.Show(scroll, 200, 300);

        platform.Touch(TouchPhase.Began, 50, 30);
        platform.Advance(TimeSpan.FromMilliseconds(120));
        platform.Touch(TouchPhase.Moved, 50, 10);
        platform.Touch(TouchPhase.Ended, 50, 10);
        Assert.Null(host.FocusedWidget);
        Assert.Null(platform.Keyboard);

        platform.Advance(TimeSpan.FromSeconds(1));
        platform.Tap(50, 10);
        Assert.Equal(input, host.FocusedWidget);
        Assert.NotNull(platform.Keyboard);
    }

    [Fact]
    public void Holding_a_text_field_selects_the_word_and_pastes_over_it()
    {
        var input = new TextInput().WithValue("hello");
        var (_, platform) = TestPlatform.Show(new Column(input), 400, 400);
        platform.SetClipboardText("bye");

        platform.Touch(TouchPhase.Began, 20, 15);
        platform.Advance(Hold);
        platform.Touch(TouchPhase.Ended, 20, 15);
        platform.Render().Dispose();
        // Menu opens at the finger: Cut, Copy, Paste in rows below it.
        float row = Theme.Light.FontSizeBody * Theme.Light.LineHeight + Theme.Light.MenuItemPadding.Vertical + 2f;
        platform.Tap(60, 15 + Theme.Light.PopupPadding.Top + row * 2.5f);

        Assert.Equal("bye", input.Value);
    }

    [Fact]
    public void Scrolling_by_touch_allocates_nothing_per_move()
    {
        var scroll = new Scroll(Rows(200));
        var (_, platform) = TestPlatform.Show(scroll, 200, 300);
        platform.Swipe(50, 250, 50, 150);
        float y = 150f;

        long bytes = TestCanvas.MinAllocatedBytes(() =>
        {
            y = y == 150f ? 140f : 150f;
            platform.Touch(TouchPhase.Moved, 50, y);
        });

        Assert.Equal(0, bytes);
    }
}
