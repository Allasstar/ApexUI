namespace ApexUI.Tests;

/// Headless IPlatform: Run returns at once, and tests send events through Listener.
/// Sizes and pointer positions are surface pixels, as from a real backend.
/// Time stands still until Advance moves it, which also runs the timers that came due.
internal sealed class TestPlatform(int pixelWidth = 800, int pixelHeight = 600, float dpiScale = 1f) : IPlatform
{
    private readonly List<TestTimer> _timers = [];
    private string? _clipboard;
    private SKBitmap? _rendering;

    public IPlatformListener Listener { get; private set; } = null!;
    public CursorShape Cursor { get; private set; }
    public int FramesRequested { get; private set; }
    public TimeSpan Now { get; private set; }
    public float ResizeFrameRate { get; set; } = 60f;
    public bool RepeatsKeys { get; set; }
    public KeyRepeat? SystemKeyRepeat { get; set; }
    public int ActiveTimers => _timers.Count(t => !t.IsStopped);

    public static (UiHost Host, TestPlatform Platform) Show(
        Widget root, int pixelWidth = 800, int pixelHeight = 600, float dpiScale = 1f)
    {
        var platform = new TestPlatform(pixelWidth, pixelHeight, dpiScale);
        var host     = new UiHost(platform);
        host.Run(root);
        return (host, platform);
    }

    public void Run(IPlatformListener listener)
    {
        Listener = listener;
        listener.Resize(pixelWidth, pixelHeight, dpiScale);
    }

    public void Click(float x, float y, PointerButton button = PointerButton.Left, KeyModifiers modifiers = KeyModifiers.None)
    {
        Listener.PointerMove(x, y, modifiers);
        Listener.PointerDown(x, y, button, modifiers);
        Listener.PointerUp(x, y, button, modifiers);
    }

    public void Move(float x, float y)    => Listener.PointerMove(x, y, KeyModifiers.None);
    public void Press(float x, float y)   => Listener.PointerDown(x, y, PointerButton.Left, KeyModifiers.None);
    public void Release(float x, float y) => Listener.PointerUp(x, y, PointerButton.Left, KeyModifiers.None);

    public void Touch(TouchPhase phase, float x, float y, int id = 0) => Listener.Touch(id, phase, x, y);

    public void Tap(float x, float y)
    {
        Touch(TouchPhase.Began, x, y);
        Touch(TouchPhase.Ended, x, y);
    }

    /// Drags a finger in steps of 16 ms and leaves it down.
    public void Swipe(float x0, float y0, float x1, float y1, int steps = 8)
    {
        Touch(TouchPhase.Began, x0, y0);
        for (int i = 1; i <= steps; i++)
        {
            Advance(TimeSpan.FromMilliseconds(16));
            Touch(TouchPhase.Moved, x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps);
        }
    }

    public bool PrefersTouch { get; init; }
    public KeyboardOptions? Keyboard { get; private set; }
    public int KeyboardShows { get; private set; }
    public SKColor BackgroundColor { get; private set; }

    public void ShowKeyboard(KeyboardOptions options)
    {
        Keyboard = options;
        KeyboardShows++;
    }

    public void HideKeyboard() => Keyboard = null;
    public void SetBackgroundColor(SKColor color) => BackgroundColor = color;

    public void Key(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        Listener.KeyDown(key, modifiers);
        Listener.KeyUp(key, modifiers);
    }

    public void Drop(float x, float y, params string[] paths) => Listener.FilesDropped(x, y, paths);

    public void Type(string text)
    {
        foreach (var c in text) Listener.TextEntered(c.ToString());
    }

    /// Renders one frame into a raster bitmap of the surface size. The caller disposes it.
    public SKBitmap Render()
    {
        var bitmap = new SKBitmap(pixelWidth, pixelHeight);
        using var canvas = new SKCanvas(bitmap);
        _rendering = bitmap;
        Listener.Render(canvas, Now);
        _rendering = null;
        return bitmap;
    }

    public bool CanReadPixels { get; set; } = true;

    public bool TryReadPixel(int x, int y, out SKColor color)
    {
        color = default;
        if (!CanReadPixels || _rendering is null || x < 0 || y < 0 || x >= pixelWidth || y >= pixelHeight) return false;
        color = _rendering.GetPixel(x, y);
        return true;
    }

    /// Renders one frame and returns how many frames were requested while rendering it.
    public int RenderAndCountRequests()
    {
        int before = FramesRequested;
        Render().Dispose();
        return FramesRequested - before;
    }

    public void Advance(TimeSpan time)
    {
        var end = Now + time;
        while (true)
        {
            var next = _timers.Where(t => !t.IsStopped && t.Due <= end).MinBy(t => t.Due);
            if (next is null) break;
            Now      = next.Due;
            next.Due = Now + next.Interval;
            next.Tick();
        }
        Now = end;
        _timers.RemoveAll(t => t.IsStopped);
    }

    public string Title { get; private set; } = "";

    public void RequestFrame() => FramesRequested++;
    public void SetTitle(string title) => Title = title;
    public string? GetClipboardText() => _clipboard;
    public void SetClipboardText(string text) => _clipboard = text;
    public void SetCursor(CursorShape cursor) => Cursor = cursor;

    public IDisposable StartTimer(TimeSpan interval, Action tick)
    {
        var timer = new TestTimer(interval, tick, Now + interval);
        _timers.Add(timer);
        return timer;
    }

    public Task<string?> OpenFileAsync(FileDialogOptions options) => Task.FromResult<string?>(null);
    public Task<string?> SaveFileAsync(FileDialogOptions options) => Task.FromResult<string?>(null);
    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    public (float Width, float Height) MinimumSize { get; private set; }

    public void SetMinimumSize(float width, float height) => MinimumSize = (width, height);

    private sealed class TestTimer(TimeSpan interval, Action tick, TimeSpan due) : IDisposable
    {
        public TimeSpan Interval  { get; } = interval;
        public Action   Tick      { get; } = tick;
        public TimeSpan Due       { get; set; } = due;
        public bool     IsStopped { get; private set; }

        public void Dispose() => IsStopped = true;
    }
}
