namespace ApexUI.Tests;

public class TimelineViewTests
{
    private static TimelineView MakeSampleTimeline(out List<TimelineTrack> tracks)
    {
        tracks =
        [
            new TimelineTrack
            {
                Id = 1,
                Label = "Group A",
                IsGroupHeader = true,
                Keyframes = [new(0), new(10), new(20)],
            },
            new TimelineTrack
            {
                Id = 2,
                Label = "Position X",
                Indent = 1,
                Keyframes = [new(0), new(10, TimelineKeyShape.Circle), new(20)],
            },
            new TimelineTrack
            {
                Id = 3,
                Label = "Opacity",
                Indent = 1,
                Keyframes = [new(5, TimelineKeyShape.Square), new(15)],
            },
        ];

        var timeline = new TimelineView
        {
            TotalFrames = 60,
            Fps = 24f,
            PixelsPerFrame = 10f,
            HeaderColumnWidth = 160f,
            HeaderHeight = 26f,
            RowHeight = 24f,
        };
        timeline.SetTracks(tracks);
        return timeline;
    }

    [Fact]
    public void Scrubbing_time_ruler_updates_current_frame_and_fires_scrub_ended()
    {
        var timeline = MakeSampleTimeline(out _);
        float lastFrame = -1f;
        int scrubEnded = 0;
        timeline.CurrentFrameChanged += f => lastFrame = f;
        timeline.ScrubEnded += () => scrubEnded++;

        var (_, platform) = TestPlatform.Show(timeline, 600, 200);
        platform.Render().Dispose();

        // Click at frame 12 (grid starts at X = 160, 10 px/frame -> 160 + 120 = 280).
        platform.Press(280f, 12f);
        Assert.Equal(12f, timeline.CurrentFrame);
        Assert.Equal(12f, lastFrame);

        // Drag to frame 20 (X = 360).
        platform.Move(360f, 12f);
        Assert.Equal(20f, timeline.CurrentFrame);

        platform.Release(360f, 12f);
        Assert.Equal(1, scrubEnded);
    }

    [Fact]
    public void Clicking_and_dragging_keyframe_emits_moves_and_right_click_cancels()
    {
        var timeline = MakeSampleTimeline(out _);
        var moves = new List<TimelineKeyMove>();
        timeline.KeyframesMoved += m => moves.AddRange(m);

        var (_, platform) = TestPlatform.Show(timeline, 600, 200);
        platform.Render().Dispose();

        // Row 1 (track 2) center Y = 26 + 24 + 12 = 62; keyframe at frame 10 -> X = 260.
        platform.Press(260f, 62f);
        Assert.True(timeline.IsKeySelected(new TimelineKeyId(2, 10)));

        // Drag right by +50 px (+5 frames) then cancel with right click.
        platform.Move(310f, 62f);
        platform.Listener.PointerDown(310f, 62f, PointerButton.Right, KeyModifiers.None);
        platform.Listener.PointerUp(310f, 62f, PointerButton.Right, KeyModifiers.None);
        platform.Release(310f, 62f);
        Assert.Empty(moves);

        // Now drag properly and commit.
        platform.Press(260f, 62f);
        platform.Move(310f, 62f);
        platform.Release(310f, 62f);

        TimelineKeyMove move = Assert.Single(moves);
        Assert.Equal(new TimelineKeyMove(2, 10, 15), move);
        Assert.True(timeline.IsKeySelected(new TimelineKeyId(2, 15)));
    }

    [Fact]
    public void Marquee_drag_selects_keyframes_across_multiple_tracks()
    {
        var timeline = MakeSampleTimeline(out _);
        var (_, platform) = TestPlatform.Show(timeline, 600, 200);
        platform.Render().Dispose();

        // Marquee covering frames 4..16 (X = 200..320) across rows 1 and 2 (Y = 50..98).
        platform.Press(200f, 52f);
        platform.Move(320f, 96f);
        platform.Release(320f, 96f);

        Assert.Equal(3, timeline.SelectedKeyCount);
        Assert.True(timeline.IsKeySelected(new TimelineKeyId(2, 10)));
        Assert.True(timeline.IsKeySelected(new TimelineKeyId(3, 5)));
        Assert.True(timeline.IsKeySelected(new TimelineKeyId(3, 15)));
    }

    [Fact]
    public void Track_header_clicks_toggle_group_expand_and_track_mute()
    {
        var timeline = MakeSampleTimeline(out var tracks);
        int expandedId = 0;
        bool expandedState = true;
        int mutedId = 0;
        bool mutedState = false;
        timeline.TrackExpandToggled += (id, exp) => { expandedId = id; expandedState = exp; };
        timeline.TrackMuteToggled += (id, m) => { mutedId = id; mutedState = m; };

        var (_, platform) = TestPlatform.Show(timeline, 600, 200);
        platform.Render().Dispose();

        // Click group header row 0 (Y = 38).
        platform.Click(40f, 38f);
        Assert.Equal(1, expandedId);
        Assert.False(expandedState);
        Assert.False(tracks[0].IsExpanded);

        // Click mute button near right edge of label column on row 1 (X = 148, Y = 62).
        platform.Click(148f, 62f);
        Assert.Equal(2, mutedId);
        Assert.True(mutedState);
        Assert.True(tracks[1].IsMuted);
    }

    [Fact]
    public void Ctrl_wheel_zooms_around_pointer_and_keys_step_frame()
    {
        var timeline = MakeSampleTimeline(out _);
        int deleteRequested = 0;
        timeline.DeleteSelectedRequested += () => deleteRequested++;

        var (_, platform) = TestPlatform.Show(timeline, 600, 200);
        platform.Render().Dispose();

        float beforePpf = timeline.PixelsPerFrame;
        platform.Move(260f, 62f);
        platform.Listener.Wheel(0f, 1f, KeyModifiers.Control);
        Assert.True(timeline.PixelsPerFrame > beforePpf);

        // Focus timeline and step frames via keyboard.
        platform.Click(200f, 12f);
        float start = timeline.CurrentFrame;
        platform.Key(Key.Right);
        Assert.Equal(start + 1f, timeline.CurrentFrame);
        platform.Key(Key.Right, KeyModifiers.Shift);
        Assert.Equal(start + 11f, timeline.CurrentFrame);
        platform.Key(Key.Home);
        Assert.Equal(0f, timeline.CurrentFrame);
        platform.Key(Key.End);
        Assert.Equal(60f, timeline.CurrentFrame);

        // Select all + Delete raises DeleteSelectedRequested.
        timeline.SelectAllKeys();
        Assert.Equal(5, timeline.SelectedKeyCount);
        platform.Key(Key.Delete);
        Assert.Equal(1, deleteRequested);
    }

    [Fact]
    public void Double_click_and_right_click_emit_track_events_and_middle_drag_pans()
    {
        var timeline = MakeSampleTimeline(out _);
        (int trackId, int frame) doubleClicked = default;
        (int trackId, int frame) contextRequested = default;
        timeline.TrackDoubleClicked += (id, f) => doubleClicked = (id, f);
        timeline.ContextMenuRequested += (id, f, _, _) => contextRequested = (id, f);

        var (_, platform) = TestPlatform.Show(timeline, 600, 200);
        platform.Render().Dispose();

        // Double click row 1 (track 2) at frame 30 (X = 160 + 300 = 460, Y = 62).
        platform.Click(460f, 62f);
        platform.Click(460f, 62f);
        Assert.Equal((2, 30), doubleClicked);

        // Right click without moving requests context menu at frame 25 (X = 410).
        platform.Move(410f, 62f);
        platform.Listener.PointerDown(410f, 62f, PointerButton.Right, KeyModifiers.None);
        platform.Listener.PointerUp(410f, 62f, PointerButton.Right, KeyModifiers.None);
        Assert.Equal((2, 25), contextRequested);

        // Middle drag left pans ScrollFrame forward.
        platform.Move(350f, 62f);
        platform.Listener.PointerDown(350f, 62f, PointerButton.Middle, KeyModifiers.None);
        platform.Move(250f, 62f);
        platform.Listener.PointerUp(250f, 62f, PointerButton.Middle, KeyModifiers.None);
        Assert.Equal(10f, timeline.ScrollFrame, 0.01f);
    }

    [Fact]
    public void Drawing_timeline_view_allocates_nothing()
    {
        var timeline = MakeSampleTimeline(out _);
        timeline.WorkStartFrame = 0;
        timeline.WorkEndFrame = 40;
        timeline.SetCurrentFrame(12f);
        timeline.SetSelectedKeys([new TimelineKeyId(2, 10)]);

        using var surface = SKSurface.Create(new SKImageInfo(600, 220));
        using var ctx = new DrawContext(surface.Canvas, Theme.Dark, 1f);
        timeline.Measure(new Size(600f, 220f));
        timeline.Arrange(new Rect(0f, 0f, 600f, 220f));

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => timeline.Draw(ctx)));
    }
}
