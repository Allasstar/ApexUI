using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace ApexUI.Web;

/// Browser WebAssembly backend implementing IPlatform over an HTML5 canvas.
[SupportedOSPlatform("browser")]
public sealed class WebPlatform : IPlatform, IDisposable
{
    private readonly string _canvasId;
    private readonly WebCanvasSurface _surface = new();
    private readonly Dictionary<int, Action> _timers = new();

    private IPlatformListener? _listener;
    private string _title;
    private int _handle;
    private double _startTimeMs;
    private bool _frameRequested;
    private bool _hasInitialSize;
    private bool _resizePending;
    private int _pendingWidth;
    private int _pendingHeight;
    private float _pendingDpr = 1f;
    private double _lastResizeApplyMs;
    private (float Width, float Height) _minimumSize;
    private string? _clipboardText;

    private WebPlatform(string canvasId, string title)
    {
        _canvasId = canvasId;
        _title = title;
    }

    /// Loads the ApexUI JavaScript bridge module and creates a WebPlatform bound to canvasId.
    public static async Task<WebPlatform> CreateAsync(
        string canvasId = "apexui-canvas",
        string title = "ApexUI App",
        string modulePath = "../apexui.js")
    {
        await JSHost.ImportAsync(WebInterop.ModuleName, modulePath);
        return new WebPlatform(canvasId, title);
    }

    public void Run(IPlatformListener listener)
    {
        _listener = listener;
        _startTimeMs = WebInterop.NowMs();
        WebInterop.SetTitle(_title);

        _handle = WebInterop.Attach(
            _canvasId,
            OnFrame,
            OnResize,
            OnPointer,
            OnWheel,
            OnKey,
            OnText,
            OnTimer,
            OnUnload);

        if (_minimumSize.Width > 0f || _minimumSize.Height > 0f)
            WebInterop.SetMinimumSize(_handle, _minimumSize.Width, _minimumSize.Height);

        WebInterop.SyncSize(_handle);
        RequestFrame();
    }

    public void RequestFrame()
    {
        if (_frameRequested || _handle == 0) return;
        _frameRequested = true;
        WebInterop.RequestFrame(_handle);
    }

    public TimeSpan Now => TimeSpan.FromMilliseconds(Math.Max(0.0, WebInterop.NowMs() - _startTimeMs));

    public float ResizeFrameRate { get; set; } = 60f;

    public void SetTitle(string title)
    {
        _title = title;
        if (_handle != 0) WebInterop.SetTitle(title);
    }

    public string? GetClipboardText() => _clipboardText;

    public void SetClipboardText(string text)
    {
        _clipboardText = text;
        WebInterop.WriteClipboard(text);
    }

    public void SetCursor(CursorShape cursor)
    {
        if (_handle != 0) WebInterop.SetCursor(_handle, WebInput.MapCursor(cursor));
    }

    public bool CanReadPixels => true;

    public bool TryReadPixel(int x, int y, out SKColor color)
        => _surface.TryReadPixel(x, y, out color);

    public bool RepeatsKeys => true;

    public IDisposable StartTimer(TimeSpan interval, Action tick)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        int intervalMs = Math.Max(1, (int)Math.Round(interval.TotalMilliseconds));
        int id = WebInterop.StartTimer(_handle, intervalMs);
        _timers[id] = tick;
        return new WebTimer(this, id);
    }

    public Task<string?> OpenFileAsync(FileDialogOptions options) => Task.FromResult<string?>(null);

    public Task<string?> SaveFileAsync(FileDialogOptions options) => Task.FromResult<string?>(null);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    public void SetMinimumSize(float width, float height)
    {
        _minimumSize = (Math.Max(0f, width), Math.Max(0f, height));
        if (_handle != 0) WebInterop.SetMinimumSize(_handle, _minimumSize.Width, _minimumSize.Height);
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            WebInterop.Detach(_handle);
            _handle = 0;
        }
        _timers.Clear();
        _surface.Dispose();
    }

    private void StopTimer(int id)
    {
        if (_timers.Remove(id) && _handle != 0)
            WebInterop.StopTimer(_handle, id);
    }

    private void OnResize(int pixelWidth, int pixelHeight, double dpr)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0) return;

        _pendingWidth = pixelWidth;
        _pendingHeight = pixelHeight;
        _pendingDpr = dpr > 0 ? (float)dpr : 1f;
        _resizePending = true;

        double nowMs = WebInterop.NowMs();
        if (!_hasInitialSize || CanApplyResizeNow(nowMs))
        {
            ApplyPendingResize(nowMs);
        }
        else
        {
            RequestFrame();
        }
    }

    private bool CanApplyResizeNow(double nowMs)
    {
        if (ResizeFrameRate <= 0f) return false;
        return nowMs - _lastResizeApplyMs >= 1000.0 / ResizeFrameRate;
    }

    private void ApplyPendingResize(double nowMs)
    {
        if (!_resizePending) return;
        _resizePending = false;
        _hasInitialSize = true;
        _lastResizeApplyMs = nowMs;

        if (_surface.EnsureSize(_pendingWidth, _pendingHeight))
            _listener?.Resize(_pendingWidth, _pendingHeight, _pendingDpr);
    }

    private void OnFrame(double timestampMs)
    {
        _frameRequested = false;
        if (_listener is null || _handle == 0) return;

        if (_resizePending)
            ApplyPendingResize(timestampMs);

        var canvas = _surface.Canvas;
        if (canvas is null) return;

        var frameTime = TimeSpan.FromMilliseconds(Math.Max(0.0, timestampMs - _startTimeMs));
        _listener.Render(canvas, frameTime);
        _surface.Flush();

        var pixels = _surface.WritablePixels;
        if (!pixels.IsEmpty)
            WebInterop.Blit2D(_handle, _surface.Width, _surface.Height, pixels);
    }

    private void OnPointer(int packed, double x, double y)
    {
        if (_listener is null) return;
        int kind = packed & 0x3;
        var modifiers = WebInput.UnpackModifiers(packed);

        switch (kind)
        {
            case WebInput.PointerMove:
                _listener.PointerMove((float)x, (float)y, modifiers);
                break;
            case WebInput.PointerDown:
                _listener.PointerDown((float)x, (float)y, WebInput.MapButton((packed >> 2) & 0x3), modifiers);
                break;
            case WebInput.PointerUp:
                _listener.PointerUp((float)x, (float)y, WebInput.MapButton((packed >> 2) & 0x3), modifiers);
                break;
        }
    }

    private void OnWheel(double deltaX, double deltaY, int packed)
    {
        if (_listener is null) return;
        int deltaMode = packed & 0x3;
        var modifiers = WebInput.UnpackModifiers(packed);
        var (dx, dy) = WebInput.NormalizeWheel(deltaX, deltaY, deltaMode);
        _listener.Wheel(dx, dy, modifiers);
    }

    private void OnKey(string code, int packed)
    {
        if (_listener is null) return;
        bool isDown = (packed & 1) != 0;
        var modifiers = WebInput.UnpackModifiers(packed);
        var key = WebInput.MapKey(code);
        if (isDown) _listener.KeyDown(key, modifiers);
        else _listener.KeyUp(key, modifiers);
    }

    private void OnText(string text)
    {
        if (_listener is null || string.IsNullOrEmpty(text)) return;
        _listener.TextEntered(text);
    }

    private void OnTimer(int id)
    {
        if (_timers.TryGetValue(id, out var tick))
            tick();
    }

    private void OnUnload()
    {
        _listener?.Close();
        Dispose();
    }

    private sealed class WebTimer(WebPlatform platform, int id) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            platform.StopTimer(id);
        }
    }
}
