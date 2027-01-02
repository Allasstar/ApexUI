using CoreAnimation;
using UniformTypeIdentifiers;

namespace ApexUI.iOS;

/// iOS and iPadOS backend: one window, drawn with Metal. Created by ApexSceneDelegate.
public sealed class IosPlatform : IPlatform
{
    private readonly HostView       _view = new();
    private readonly HostController _controller;

    internal IosPlatform() => _controller = new HostController(_view);

    public UIViewController Controller => _controller;

    internal static TimeSpan Clock => TimeSpan.FromSeconds(CAAnimation.CurrentMediaTime());

    /// Starts the app and returns at once: iOS owns the event loop.
    public void Run(IPlatformListener listener) => _view.Start(listener);

    internal void Close() => _view.Close();

    public void RequestFrame() => _view.RequestFrame();

    public TimeSpan Now => Clock;

    public float ResizeFrameRate { get; set; } = 60f;

    public bool PrefersTouch => true;

    public void SetTitle(string title) => _controller.Title = title;

    public void SetMinimumSize(float width, float height) { }

    // iPadOS picks the pointer's shape itself.
    public void SetCursor(CursorShape cursor) { }

    public bool CanReadPixels => true;

    public bool TryReadPixel(int x, int y, out SKColor color) => _view.TryReadPixel(x, y, out color);

    public void ShowKeyboard(KeyboardOptions options) => _view.ShowKeyboard(options);

    public void HideKeyboard() => _view.HideKeyboard();

    public void SetBackgroundColor(SKColor color)
    {
        _view.BackgroundColor = UIColor.FromRGB(color.Red, color.Green, color.Blue);
        color.ToHsl(out _, out _, out float lightness);
        _controller.SetStatusBar(lightness > 50f ? UIStatusBarStyle.DarkContent : UIStatusBarStyle.LightContent);
    }

    // ── Clipboard ─────────────────────────────────────────────────────────────

    public string? GetClipboardText() => UIPasteboard.General.String;

    // Reading the text asks the user for permission; this does not.
    public bool HasClipboardText => UIPasteboard.General.HasStrings;

    public void SetClipboardText(string text) => UIPasteboard.General.String = text;

    public byte[]? GetClipboardImage()
    {
        if (!UIPasteboard.General.HasImages) return null;
        using var image = UIPasteboard.General.Image;
        using var data  = image?.AsPNG();
        return data?.ToArray();
    }

    // ── Timers ────────────────────────────────────────────────────────────────

    public IDisposable StartTimer(TimeSpan interval, Action tick)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        return new Ticker(NSTimer.CreateRepeatingTimer(interval, _ => tick()));
    }

    private sealed class Ticker : IDisposable
    {
        private readonly NSTimer _timer;

        public Ticker(NSTimer timer)
        {
            _timer = timer;
            NSRunLoop.Main.AddTimer(timer, NSRunLoopMode.Common);
        }

        // The run loop holds the timer until it is invalidated.
        public void Dispose() => _timer.Invalidate();
    }

    // ── Files ─────────────────────────────────────────────────────────────────

    /// The chosen document is copied into the app, which may not read the original later.
    public Task<string?> OpenFileAsync(FileDialogOptions options)
    {
        var picked = new TaskCompletionSource<string?>();
        var picker = new UIDocumentPickerViewController(ContentTypes(options.Filters), asCopy: true)
        {
            AllowsMultipleSelection = false,
        };
        picker.DidPickDocumentAtUrls += (_, e) => picked.TrySetResult(e.Urls.Length > 0 ? e.Urls[0].Path : null);
        picker.WasCancelled          += (_, _) => picked.TrySetResult(null);
        _controller.PresentViewController(picker, true, null);
        return picked.Task;
    }

    /// iOS exports a finished file, which this path-based call cannot give: always null.
    public Task<string?> SaveFileAsync(FileDialogOptions options) => Task.FromResult<string?>(null);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    // An extension iOS does not know would hide the files it stands for, so then everything is offered.
    private static UTType[] ContentTypes(IReadOnlyList<FileFilter> filters)
    {
        var types = new List<UTType>();
        foreach (var filter in filters)
        {
            foreach (string extension in filter.Extensions)
            {
                if (extension == "*" || UTType.CreateFromExtension(extension) is not { } type) return [UTTypes.Item];
                types.Add(type);
            }
        }
        return types.Count > 0 ? [.. types] : [UTTypes.Item];
    }
}
