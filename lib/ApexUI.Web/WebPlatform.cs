using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace ApexUI.Web;

/// Browser WebAssembly backend implementing IPlatform over an HTML5 canvas (WebGL2 with 2D fallback).
[SupportedOSPlatform("browser")]
public sealed class WebPlatform : IPlatform, IDisposable
{
    private readonly string _canvasId;
    private readonly bool _preferWebGl;
    private readonly WebGlSurface _glSurface = new();
    private readonly WebCanvasSurface _canvasSurface = new();
    private readonly WebDropStore _dropStore = new();
    private readonly Dictionary<int, Action> _timers = new();

    private IPlatformListener? _listener;
    private string _title;
    private int _handle;
    private bool _useWebGl;
    private bool _contextLost;
    private bool _isMacPlatform;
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
    private bool _clipboardWritten;

    private WebPlatform(string canvasId, string title, bool preferWebGl)
    {
        _canvasId = canvasId;
        _title = title;
        _preferWebGl = preferWebGl;
    }

    /// Loads the ApexUI JavaScript bridge module and creates a WebPlatform bound to canvasId.
    public static async Task<WebPlatform> CreateAsync(
        string canvasId = "apexui-canvas",
        string title = "ApexUI App",
        string modulePath = "../apexui.js",
        bool preferWebGl = true)
    {
        await JSHost.ImportAsync(WebInterop.ModuleName, modulePath);
        return new WebPlatform(canvasId, title, preferWebGl);
    }

    public bool IsGpuAccelerated => _useWebGl;

    public bool TryGetDroppedFile(string virtualPath, [NotNullWhen(true)] out WebDroppedFile? file)
        => _dropStore.TryGet(virtualPath, out file);

    public void ClearDroppedFiles() => _dropStore.Clear();

    public void Run(IPlatformListener listener)
    {
        _listener = listener;
        _startTimeMs = WebInterop.NowMs();
        _isMacPlatform = WebInterop.IsMacPlatform();
        WebInterop.SetTitle(_title);

        _handle = WebInterop.Attach(
            _canvasId,
            _preferWebGl,
            OnFrame,
            OnResize,
            OnPointer,
            OnWheel,
            OnKey,
            OnText,
            OnTimer,
            OnUnload);

        WebInterop.SetClipboardHandlers(_handle, OnClipboardPaste, OnClipboardCopyOrCut);
        WebInterop.SetDropHandlers(_handle, OnDropReady);
        WebInterop.SetTouchHandlers(_handle, OnTouch, OnKeyboardHeight);
        WebInterop.SetGlContextHandlers(_handle, OnContextLost, OnContextRestored);

        if (WebInterop.IsWebGl(_handle))
        {
            if (_glSurface.Initialize())
            {
                _useWebGl = true;
            }
            else
            {
                WebInterop.FallbackTo2D(_handle);
                _useWebGl = false;
            }
        }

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
        _clipboardWritten = true;
        if (_handle != 0) WebInterop.WriteClipboard(_handle, text);
    }

    public void SetCursor(CursorShape cursor)
    {
        if (_handle != 0) WebInterop.SetCursor(_handle, WebInput.MapCursor(cursor));
    }

    public bool CanReadPixels => true;

    public bool TryReadPixel(int x, int y, out SKColor color)
    {
        color = default;
        if (_useWebGl)
            return !_contextLost && _glSurface.TryReadPixel(x, y, out color);
        return _canvasSurface.TryReadPixel(x, y, out color);
    }

    public bool RepeatsKeys => true;

    public bool PrefersTouch { get; } = WebInterop.PrefersTouch();

    public void ShowKeyboard(KeyboardOptions options)
    {
        if (_handle == 0) return;
        string mode = options.Kind switch
        {
            KeyboardKind.Integer => "numeric",
            KeyboardKind.Decimal => "decimal",
            _                    => "text",
        };
        WebInterop.ShowKeyboard(_handle, mode, options.IsMultiLine, options.IsPassword);
    }

    public void HideKeyboard()
    {
        if (_handle != 0) WebInterop.HideKeyboard(_handle);
    }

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
        _dropStore.Clear();
        _glSurface.Dispose();
        _canvasSurface.Dispose();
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
        if (_useWebGl && _contextLost) return;

        _resizePending = false;
        _hasInitialSize = true;
        _lastResizeApplyMs = nowMs;

        bool ready = _useWebGl
            ? EnsureGlSurface(_pendingWidth, _pendingHeight)
            : _canvasSurface.EnsureSize(_pendingWidth, _pendingHeight);

        if (ready)
            _listener?.Resize(_pendingWidth, _pendingHeight, _pendingDpr);
    }

    private bool EnsureGlSurface(int width, int height)
    {
        if (!WebInterop.MakeGlCurrent(_handle)) return false;

        int glInfo = WebInterop.GetGlInfo(_handle);
        int samples = (glInfo >> 8) & 0xFF;
        int stencilBits = glInfo & 0xFF;
        if (stencilBits <= 0) stencilBits = 8;

        if (_glSurface.EnsureSize(width, height, samples, stencilBits))
            return true;

        // If GPU surface creation fails at runtime, fall back to the 2D software surface.
        _glSurface.Dispose();
        _useWebGl = false;
        return WebInterop.FallbackTo2D(_handle) && _canvasSurface.EnsureSize(width, height);
    }

    private void OnFrame(double timestampMs)
    {
        _frameRequested = false;
        if (_listener is null || _handle == 0) return;

        if (_resizePending)
            ApplyPendingResize(timestampMs);

        if (_useWebGl)
        {
            if (_contextLost || !WebInterop.MakeGlCurrent(_handle)) return;
            var glCanvas = _glSurface.Canvas;
            if (glCanvas is null) return;

            var frameTime = TimeSpan.FromMilliseconds(Math.Max(0.0, timestampMs - _startTimeMs));
            _listener.Render(glCanvas, frameTime);
            _glSurface.Flush();
            return;
        }

        var canvas = _canvasSurface.Canvas;
        if (canvas is null) return;

        var swFrameTime = TimeSpan.FromMilliseconds(Math.Max(0.0, timestampMs - _startTimeMs));
        _listener.Render(canvas, swFrameTime);
        _canvasSurface.Flush();

        var pixels = _canvasSurface.WritablePixels;
        if (!pixels.IsEmpty)
            WebInterop.Blit2D(_handle, _canvasSurface.Width, _canvasSurface.Height, pixels);
    }

    private void OnContextLost()
    {
        _contextLost = true;
        _glSurface.HandleContextLost();
    }

    private void OnContextRestored()
    {
        _contextLost = false;
        if (!_useWebGl) return;

        if (_glSurface.Initialize())
        {
            _resizePending = _pendingWidth > 0 && _pendingHeight > 0;
            RequestFrame();
        }
        else
        {
            _useWebGl = false;
            if (WebInterop.FallbackTo2D(_handle) && _pendingWidth > 0 && _pendingHeight > 0)
            {
                _resizePending = true;
                RequestFrame();
            }
        }
    }

    private void OnPointer(int packed, double x, double y)
    {
        if (_listener is null) return;
        int kind = packed & 0x3;
        var modifiers = WebInput.UnpackModifiers(packed, _isMacPlatform);

        switch (kind)
        {
            case WebInput.PointerMove:
                _listener.PointerMove((float)x, (float)y, modifiers);
                break;
            case WebInput.PointerDown:
                _listener.PointerDown((float)x, (float)y, WebInput.MapButton((packed >> 2) & 0x3), modifiers);
                break;
            case WebInput.PointerUp:
            case WebInput.PointerCancel:
                _listener.PointerUp((float)x, (float)y, WebInput.MapButton((packed >> 2) & 0x3), modifiers);
                break;
        }
    }

    private void OnTouch(int packed, double x, double y)
        => _listener?.Touch(packed >> 2, (TouchPhase)(packed & 0x3), (float)x, (float)y);

    private void OnKeyboardHeight(double height) => _listener?.InsetsChanged(0f, 0f, 0f, 0f, (float)height);

    private void OnWheel(double deltaX, double deltaY, int packed)
    {
        if (_listener is null) return;
        int deltaMode = packed & 0x3;
        var modifiers = WebInput.UnpackModifiers(packed, _isMacPlatform);
        var (dx, dy) = WebInput.NormalizeWheel(deltaX, deltaY, deltaMode);
        _listener.Wheel(dx, dy, modifiers);
    }

    private void OnKey(string code, int packed)
    {
        if (_listener is null) return;
        bool isDown = (packed & 1) != 0;
        var modifiers = WebInput.UnpackModifiers(packed, _isMacPlatform);
        var key = WebInput.MapKey(code);
        if (isDown) _listener.KeyDown(key, modifiers);
        else _listener.KeyUp(key, modifiers);
    }

    private void OnText(string text)
    {
        if (_listener is null || string.IsNullOrEmpty(text)) return;
        _listener.TextEntered(text);
    }

    private void OnClipboardPaste(string text, int packedModifiers)
    {
        if (_listener is null) return;
        _clipboardText = text;
        var modifiers = WebInput.UnpackModifiers(packedModifiers, _isMacPlatform);
        if ((modifiers & KeyGesture.PrimaryModifier) == 0)
            modifiers |= KeyGesture.PrimaryModifier;
        _listener.KeyDown(Key.V, modifiers);
        _listener.KeyUp(Key.V, modifiers);
    }

    private string? OnClipboardCopyOrCut(bool isCut)
    {
        if (_listener is null) return null;
        _clipboardWritten = false;
        var key = isCut ? Key.X : Key.C;
        _listener.KeyDown(key, KeyGesture.PrimaryModifier);
        _listener.KeyUp(key, KeyGesture.PrimaryModifier);
        return _clipboardWritten ? _clipboardText : null;
    }

    private void OnDropReady(double x, double y, int count)
    {
        if (count <= 0 || _handle == 0) return;

        var paths = new string[count];
        for (int i = 0; i < count; i++)
        {
            string name = WebInterop.GetDropFileName(_handle, i);
            string type = WebInterop.GetDropFileType(_handle, i);
            byte[] data = WebInterop.GetDropFileData(_handle, i);
            paths[i] = _dropStore.Add(name, type, data);
        }
        WebInterop.ClearDropQueue(_handle);

        _listener?.FilesDropped((float)x, (float)y, paths);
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
