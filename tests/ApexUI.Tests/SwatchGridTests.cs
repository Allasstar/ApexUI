namespace ApexUI.Tests;

public class SwatchGridTests
{
    private static SwatchGrid<string> MakeGrid() => new SwatchGrid<string>()
        .WithTileWidth(60f)
        .WithThumbSize(32f)
        .WithSpacing(4f)
        .WithPreview((ctx, _, rect) => ctx.FillRoundRect(rect, 4f, ctx.Theme.Primary))
        .AddItem("a", "Alpha")
        .AddItem("b", "Beta")
        .AddItem("c", "Gamma")
        .AddItem("d", "Delta")
        .AddItem("e", "Epsilon");

    [Fact]
    public void Measure_wraps_tiles_into_columns_based_on_available_width()
    {
        var grid = MakeGrid();

        // Width 130 fits 2 columns: (130 + 4) / (60 + 4) = 2 -> 3 rows for 5 items.
        grid.Measure(new Size(130f, float.PositiveInfinity));
        float h3Rows = grid.DesiredSize.Height;

        // Width 320 fits 5 columns -> 1 row for 5 items.
        grid.Measure(new Size(320f, float.PositiveInfinity));
        float h1Row = grid.DesiredSize.Height;

        Assert.True(h3Rows > h1Row * 2f);
    }

    [Fact]
    public void Clicking_a_tile_selects_and_activates_it_and_reclicking_reactivates()
    {
        var grid = MakeGrid();
        int selectionChanges = 0;
        var activated = new List<string>();
        grid.SelectionChanged += _ => selectionChanges++;
        grid.ItemActivated += v => activated.Add(v);

        var (_, platform) = TestPlatform.Show(new PaddingBox(grid, 10f), 220, 220);
        platform.Render().Dispose();

        var b = grid.WindowBounds;
        // Width 200 -> 3 columns, cellW = (200 - 8) / 3 = 64. Click second tile (col 1, row 0).
        float x = b.X + 64f + 4f + 32f;
        float y = b.Y + 20f;
        platform.Click(x, y);
        platform.Click(x, y);

        Assert.Equal(1, grid.SelectedIndex);
        Assert.Equal("b", grid.SelectedValue);
        Assert.Equal(1, selectionChanges);
        Assert.Equal(["b", "b"], activated);
    }

    [Fact]
    public void Arrow_keys_navigate_grid_and_enter_activates_selected_item()
    {
        var grid = MakeGrid();
        string? activated = null;
        grid.ItemActivated += v => activated = v;

        var (host, platform) = TestPlatform.Show(new PaddingBox(grid, 10f), 220, 220);
        platform.Render().Dispose();
        host.SetFocus(grid);

        // 3 columns: [0,1,2] / [3,4]
        platform.Key(Key.Right); // 0
        Assert.Equal(0, grid.SelectedIndex);

        platform.Key(Key.Right); // 1
        Assert.Equal(1, grid.SelectedIndex);

        platform.Key(Key.Down);  // 4
        Assert.Equal(4, grid.SelectedIndex);

        platform.Key(Key.Left);  // 3
        Assert.Equal(3, grid.SelectedIndex);

        platform.Key(Key.Enter);
        Assert.Equal("d", activated);
    }

    [Fact]
    public void Hover_updates_hovered_index_and_cursor_and_clears_on_exit()
    {
        var grid = MakeGrid();
        var (_, platform) = TestPlatform.Show(new PaddingBox(grid, 10f), 220, 220);
        platform.Render().Dispose();

        var b = grid.WindowBounds;
        platform.Move(b.X + 20f, b.Y + 20f);
        Assert.Equal(0, grid.HoveredIndex);
        Assert.Equal(CursorShape.Hand, grid.Cursor);

        platform.Move(0f, 0f);
        Assert.Equal(-1, grid.HoveredIndex);
        Assert.Equal(CursorShape.Arrow, grid.Cursor);
    }

    [Fact]
    public void ClearItems_resets_selection_and_renders_empty_state()
    {
        var grid = MakeGrid();
        grid.SelectedIndex = 2;
        grid.ClearItems();

        Assert.Equal(0, grid.Count);
        Assert.Equal(-1, grid.SelectedIndex);

        TestCanvas.Draw(grid, 200, 80);
    }

    [Fact]
    public void Redraw_allocates_zero_bytes()
    {
        var grid = MakeGrid();
        grid.SelectedIndex = 1;
        grid.Measure(new Size(220f, 220f));
        grid.Arrange(new Rect(0f, 0f, 220f, 220f));

        using var surface = SKSurface.Create(new SKImageInfo(220, 220));
        using var ctx = new DrawContext(surface.Canvas, Theme.Light, 1f);

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => grid.Draw(ctx)));
    }
}
