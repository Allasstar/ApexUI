namespace ApexUI.Tests;

public class AdaptiveTests
{
    private static void Resize(TestPlatform platform, float width, float height, float dpi = 1f)
        => platform.Listener.Resize(width, height, dpi);

    [Theory]
    [InlineData(390, 1f, WindowClass.Compact)]
    [InlineData(1170, 3f, WindowClass.Compact)]
    [InlineData(600, 1f, WindowClass.Medium)]
    [InlineData(840, 1f, WindowClass.Expanded)]
    public void Window_class_follows_the_width_in_logical_units(float pixels, float dpi, WindowClass expected)
    {
        var (host, platform) = TestPlatform.Show(new FixedBox(10, 10));
        Resize(platform, pixels, 800, dpi);
        Assert.Equal(expected, host.WindowClass);
    }

    [Fact]
    public void Adaptive_rebuilds_only_when_the_class_changes_and_keeps_shared_widgets()
    {
        var shared = new TextInput().WithValue("draft");
        int builds = 0;
        var adaptive = new Adaptive(size =>
        {
            builds++;
            return size == WindowClass.Compact ? new Column(shared) : new Row(new FixedBox(100, 10), shared);
        });
        var (_, platform) = TestPlatform.Show(adaptive, 1000, 600);
        Assert.IsType<Row>(adaptive.Content);

        Resize(platform, 900, 600);
        Assert.Equal(1, builds);

        Resize(platform, 400, 600);
        Assert.Equal(2, builds);
        Assert.IsType<Column>(adaptive.Content);
        Assert.Single(adaptive.Children);
        Assert.Equal("draft", shared.Value);
        Assert.NotNull(shared.Host);
    }

    private sealed class LifecycleBox : Widget
    {
        public int Attaches, Detaches;
        public LifecycleBox() => Focusable = true;
        protected override void OnAttached(UiHost host) => Attaches++;
        protected override void OnDetached() => Detaches++;
    }

    [Fact]
    public void Widgets_used_by_both_variants_are_never_detached_and_keep_focus()
    {
        var shared = new LifecycleBox();
        var wideOnly = new LifecycleBox();
        var adaptive = new Adaptive(size => size == WindowClass.Compact
            ? new Column(new PaddingBox(shared, 4f))
            : new Row(shared, wideOnly));
        var (host, platform) = TestPlatform.Show(adaptive, 1000, 600);
        shared.Focus();

        Resize(platform, 400, 600);

        Assert.Equal((1, 0), (shared.Attaches, shared.Detaches));
        Assert.Same(shared, host.FocusedWidget);
        Assert.Equal((1, 1), (wideOnly.Attaches, wideOnly.Detaches));
        Assert.Null(wideOnly.Host);

        Resize(platform, 1000, 600);
        Assert.Equal((1, 0), (shared.Attaches, shared.Detaches));
        Assert.Equal((2, 1), (wideOnly.Attaches, wideOnly.Detaches));
    }

    [Fact]
    public void A_widget_taken_by_a_variant_that_drops_it_is_detached()
    {
        var shared = new LifecycleBox();
        var adaptive = new Adaptive(size =>
        {
            if (size != WindowClass.Compact) return new Column(shared);
            _ = new Column(shared);
            return new FixedBox(10, 10);
        });
        var (_, platform) = TestPlatform.Show(adaptive, 1000, 600);

        Resize(platform, 400, 600);

        Assert.Equal(1, shared.Detaches);
        Assert.Null(shared.Host);
    }

    [Fact]
    public void Adaptive_draws_without_a_host()
    {
        var adaptive = new Adaptive(_ => new FixedBox(40, 20));
        adaptive.Measure(new Size(400, 300));
        Assert.Equal(new Size(40, 20), adaptive.DesiredSize);
    }

    [Fact]
    public void A_row_stacks_while_it_is_offered_less_than_its_limit()
    {
        var a = new FixedBox(100, 20);
        var b = new FixedBox(100, 20);
        var row = new Row(a, b).WithSpacing(10).WithStackBelow(300);

        row.Measure(new Size(400, 200));
        row.Arrange(new Rect(0, 0, 400, 200));
        Assert.Equal(new Size(210, 20), row.DesiredSize);
        Assert.Equal(110f, b.LayoutBounds.X);

        row.Measure(new Size(250, 200));
        row.Arrange(new Rect(0, 0, 250, 200));
        Assert.Equal(new Size(100, 50), row.DesiredSize);
        Assert.Equal(0f, b.LayoutBounds.X);
        Assert.Equal(30f, b.LayoutBounds.Y);
    }

    [Fact]
    public void The_root_stays_out_of_the_safe_area_unless_told_otherwise()
    {
        var root = new FixedBox(10, 10) { HAlign = HAlign.Stretch, VAlign = VAlign.Stretch };
        var (host, platform) = TestPlatform.Show(root, 780, 1688, dpiScale: 2f);
        platform.Listener.InsetsChanged(0, 94, 0, 68, 0);
        platform.Render().Dispose();
        Assert.Equal(new Rect(0, 47, 390, 763), root.LayoutBounds);

        host.AvoidSafeArea = false;
        platform.Render().Dispose();
        Assert.Equal(new Rect(0, 0, 390, 844), root.LayoutBounds);
        Assert.Equal(47f, host.SafeArea.Top);
    }

    [Fact]
    public void Opening_the_keyboard_scrolls_the_focused_field_above_it()
    {
        var input  = new TextInput { Height = 40 };
        var scroll = new Scroll(new Column(new FixedBox(200, 500), input, new FixedBox(200, 400)));
        var (_, platform) = TestPlatform.Show(scroll, 400, 600);
        platform.Tap(50, 520);
        Assert.NotNull(platform.Keyboard);

        platform.Listener.InsetsChanged(0, 0, 0, 20, 300);
        platform.Render().Dispose();

        Assert.True(input.WindowBounds.Bottom <= 300f);
        Assert.True(input.WindowBounds.Y >= 0f);
    }

    [Fact]
    public void Keyboard_follows_focus_and_field_type()
    {
        var number = new TextInput().AsInteger();
        number.Height = 40;
        var area   = new TextArea();
        var button = new Button("Done", () => { }) { Height = 40 };
        var (_, platform) = TestPlatform.Show(new Column(number, button, area), 400, 600);

        platform.Tap(50, 20);
        Assert.Equal(KeyboardKind.Integer, platform.Keyboard?.Kind);
        platform.Tap(50, 20);
        Assert.Equal(2, platform.KeyboardShows);
        platform.Tap(50, 100);
        Assert.True(platform.Keyboard?.IsMultiLine);
        platform.Tap(50, 60);
        Assert.Null(platform.Keyboard);
    }

    [Fact]
    public void A_wide_dialog_shrinks_to_a_phone_window_and_stays_above_the_keyboard()
    {
        var text   = new Label { Text = string.Join(' ', Enumerable.Repeat("message", 60)), WordWrap = true };
        var dialog = new Dialog("Title", text).AddPrimaryButton("OK", () => { });
        var (host, platform) = TestPlatform.Show(new FixedBox(10, 10), 390, 844);
        dialog.Show(host);
        platform.Listener.InsetsChanged(0, 40, 0, 0, 300);
        platform.Render().Dispose();

        var bounds = text.WindowBounds;
        Assert.True(bounds.X >= 16f && bounds.Right <= 374f);
        Assert.True(bounds.Y >= 40f && bounds.Bottom <= 544f);
    }

    [Fact]
    public void Back_closes_the_top_popup_then_asks_the_app_then_leaves()
    {
        var (host, platform) = TestPlatform.Show(new FixedBox(10, 10), 390, 844);
        var dialog = Dialog.Confirm("Delete?", "Sure?");
        dialog.Show(host);

        Assert.True(platform.Listener.Back());
        Assert.False(dialog.IsOpen);

        Action<BackEventArgs> handler = e => e.Handled = true;
        host.BackRequested += handler;
        Assert.True(platform.Listener.Back());
        host.BackRequested -= handler;
        Assert.False(platform.Listener.Back());
    }

    [Fact]
    public void Touch_first_platforms_get_controls_a_finger_can_hit()
    {
        var platform = new TestPlatform(390, 844) { PrefersTouch = true };
        var host     = new UiHost(platform);
        var button   = new Button("Save", () => { }) { HAlign = HAlign.Left, VAlign = VAlign.Top };
        host.BindDarkMode(new Bindable<bool>(true)).Run(button);
        platform.Render().Dispose();

        Assert.True(button.LayoutBounds.Height >= 44f);
        Assert.Equal(host.Theme.Background, platform.BackgroundColor);

        host.TouchSizes = false;
        Assert.Equal(Theme.Dark.ButtonPadding, host.Theme.ButtonPadding);
    }
}
