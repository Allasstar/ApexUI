namespace ApexUI.Tests;

public class WaveformViewTests
{
    private static float[] SamplePeaks(int count = 64)
    {
        var peaks = new float[count];
        for (int i = 0; i < count; i++)
            peaks[i] = MathF.Abs(MathF.Sin(i * 0.35f));
        return peaks;
    }

    [Fact]
    public void Measures_default_size_and_respects_explicit_dimensions()
    {
        var wf = new WaveformView();
        wf.Measure(Size.Infinite);
        Assert.Equal(240f + Theme.Light.SpacingXs * 2f, wf.DesiredSize.Width);
        Assert.Equal(48f + Theme.Light.SpacingXs * 2f, wf.DesiredSize.Height);

        wf.Width = 320f;
        wf.Height = 64f;
        wf.Measure(Size.Infinite);
        Assert.Equal(320f, wf.DesiredSize.Width);
        Assert.Equal(64f, wf.DesiredSize.Height);
    }

    [Fact]
    public void Pointer_press_and_drag_scrubs_playhead_and_notifies_end()
    {
        var wf = new WaveformView { Peaks = SamplePeaks(), Height = 56f };
        var scrubbed = new List<float>();
        int ended = 0;
        wf.Scrubbed += p => scrubbed.Add(p);
        wf.ScrubEnded += () => ended++;

        var (_, platform) = TestPlatform.Show(wf, 240, 56);
        platform.Render().Dispose();

        Rect content = wf.ContentBounds;
        float midX = content.X + content.Width * 0.5f;
        float endX = content.X + content.Width * 0.8f;

        platform.Press(midX, content.CenterY);
        platform.Move(endX, content.CenterY);
        platform.Release(endX, content.CenterY);

        Assert.True(scrubbed.Count >= 2);
        Assert.Equal(0.5f, scrubbed[0], 2);
        Assert.Equal(0.8f, wf.Playhead, 2);
        Assert.Equal(1, ended);
    }

    [Fact]
    public void Keyboard_arrows_home_and_end_move_playhead_when_focused()
    {
        var wf = new WaveformView { Peaks = SamplePeaks(), Playhead = 0.5f };
        var (_, platform) = TestPlatform.Show(wf, 200, 48);
        platform.Render().Dispose();

        wf.Focus();
        platform.Key(Key.Right);
        Assert.Equal(0.55f, wf.Playhead, 3);

        platform.Key(Key.Left);
        Assert.Equal(0.50f, wf.Playhead, 3);

        platform.Key(Key.End);
        Assert.Equal(1f, wf.Playhead, 3);

        platform.Key(Key.Home);
        Assert.Equal(0f, wf.Playhead, 3);
    }

    [Fact]
    public void Drawing_with_peaks_playhead_and_selection_allocates_zero_bytes()
    {
        var wf = new WaveformView
        {
            Peaks = SamplePeaks(128),
            Playhead = 0.42f,
            SelectionStart = 0.2f,
            SelectionEnd = 0.7f,
        };
        wf.Measure(new Size(320f, 56f));
        wf.Arrange(new Rect(0f, 0f, 320f, 56f));

        using var surface = SKSurface.Create(new SKImageInfo(320, 56));
        using var ctx = new DrawContext(surface.Canvas, Theme.Dark, 1f);

        long bytes = TestCanvas.MinAllocatedBytes(() => wf.Draw(ctx));
        Assert.Equal(0, bytes);
    }
}
