using Android.App;
using Android.Content;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Webkit;
using AndroidColor = Android.Graphics.Color;
using AndroidUri = Android.Net.Uri;

namespace ApexUI.Android;

/// Android backend: one activity, drawn with OpenGL ES on the UI thread. Created by ApexActivity.
public sealed class AndroidPlatform : IPlatform
{
    private const string OpenedFilesFolder = "apexui-opened";

    private readonly ApexActivity _activity;
    private readonly HostView     _view;
    private readonly Handler      _handler = new(Looper.MainLooper!);
    private readonly Dictionary<int, TaskCompletionSource<AndroidUri?>> _pickers = [];
    private int _nextRequest = 1;

    internal AndroidPlatform(ApexActivity activity)
    {
        _activity = activity;
        _view     = new HostView(activity);
    }

    public Activity Activity => _activity;

    public View View => _view;

    // Same clock as Choreographer's frame times.
    internal static TimeSpan Clock => TimeSpan.FromTicks(Java.Lang.JavaSystem.NanoTime() / TimeSpan.NanosecondsPerTick);

    /// Starts the app and returns at once: Android owns the event loop.
    public void Run(IPlatformListener listener) => _view.Start(listener);

    internal void Close() => _view.Close();

    internal bool Back() => _view.Back();

    public void RequestFrame() => _view.RequestFrame();

    public TimeSpan Now => Clock;

    public float ResizeFrameRate { get; set; } = 60f;

    public bool PrefersTouch => true;

    public bool RepeatsKeys => true;

    public void SetTitle(string title) => _activity.Title = title;

    public void SetMinimumSize(float width, float height) { }

    public bool CanReadPixels => true;

    public bool TryReadPixel(int x, int y, out SKColor color) => _view.TryReadPixel(x, y, out color);

    public void ShowKeyboard(KeyboardOptions options) => _view.ShowKeyboard(options);

    public void HideKeyboard() => _view.HideKeyboard();

    public void SetBackgroundColor(SKColor color)
    {
        if (_activity.Window is not { } window) return;
        window.SetBackgroundDrawable(new ColorDrawable(new AndroidColor(color.Red, color.Green, color.Blue)));
        color.ToHsl(out _, out _, out float lightness);
        bool darkIcons = lightness > 50f;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            const int bars = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars);
            window.DecorView.WindowInsetsController?.SetSystemBarsAppearance(darkIcons ? bars : 0, bars);
            return;
        }

#pragma warning disable CA1422, CS0618
        var flags = SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation;
        if (darkIcons) flags |= SystemUiFlags.LightStatusBar;
        if (darkIcons && OperatingSystem.IsAndroidVersionAtLeast(26)) flags |= SystemUiFlags.LightNavigationBar;
        window.DecorView.SystemUiFlags = flags;
#pragma warning restore CA1422, CS0618
    }

    public void SetCursor(CursorShape cursor)
        => _view.PointerIcon = PointerIcon.GetSystemIcon(_activity, cursor switch
        {
            CursorShape.Text             => PointerIconType.Text,
            CursorShape.Hand             => PointerIconType.Hand,
            CursorShape.Crosshair        => PointerIconType.Crosshair,
            CursorShape.ResizeHorizontal => PointerIconType.HorizontalDoubleArrow,
            CursorShape.ResizeVertical   => PointerIconType.VerticalDoubleArrow,
            CursorShape.ResizeNwse       => PointerIconType.TopLeftDiagonalDoubleArrow,
            CursorShape.ResizeNesw       => PointerIconType.TopRightDiagonalDoubleArrow,
            CursorShape.Move             => PointerIconType.AllScroll,
            CursorShape.NotAllowed       => PointerIconType.NoDrop,
            CursorShape.Wait             => PointerIconType.Wait,
            _                            => PointerIconType.Arrow,
        });

    // ── Clipboard ─────────────────────────────────────────────────────────────

    private ClipboardManager Clipboard => (ClipboardManager)_activity.GetSystemService(Context.ClipboardService)!;

    public string? GetClipboardText()
        => Clipboard.PrimaryClip is { ItemCount: > 0 } clip ? clip.GetItemAt(0)?.CoerceToText(_activity) : null;

    // The description alone: reading the text shows the user a "pasted from" message.
    public bool HasClipboardText => Clipboard.PrimaryClipDescription?.HasMimeType("text/*") ?? false;

    public void SetClipboardText(string text) => Clipboard.PrimaryClip = ClipData.NewPlainText(null, text);

    // ── Timers ────────────────────────────────────────────────────────────────

    public IDisposable StartTimer(TimeSpan interval, Action tick)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        return new Ticker(_handler, Math.Max(1, (long)interval.TotalMilliseconds), tick);
    }

    private sealed class Ticker : IDisposable
    {
        private readonly Handler _handler;
        private readonly long    _interval;
        private readonly Action  _tick;
        private readonly Java.Lang.Runnable _run;
        private bool _stopped;

        public Ticker(Handler handler, long interval, Action tick)
        {
            _handler  = handler;
            _interval = interval;
            _tick     = tick;
            _run      = new Java.Lang.Runnable(Run);
            handler.PostDelayed(_run, interval);
        }

        private void Run()
        {
            if (_stopped) return;
            _handler.PostDelayed(_run, _interval);
            _tick();
        }

        public void Dispose()
        {
            if (_stopped) return;
            _stopped = true;
            _handler.RemoveCallbacks(_run);
        }
    }

    // ── Files ─────────────────────────────────────────────────────────────────

    /// The chosen document is copied to the app's cache, because Android hands out a stream and not a path.
    public async Task<string?> OpenFileAsync(FileDialogOptions options)
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        string[] types = MimeTypes(options.Filters);
        if (types.Length > 0) intent.PutExtra(Intent.ExtraMimeTypes, types);

        int request = _nextRequest++;
        var picked  = new TaskCompletionSource<AndroidUri?>();
        _pickers[request] = picked;
        _activity.StartActivityForResult(intent, request);

        var uri = await picked.Task;
        return uri is null ? null : await Task.Run(() => CopyToCache(uri));
    }

    /// Android saves through a stream, which this path-based call cannot give: always null.
    public Task<string?> SaveFileAsync(FileDialogOptions options) => Task.FromResult<string?>(null);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    internal void OnActivityResult(int request, Result result, Intent? data)
    {
        if (_pickers.Remove(request, out var picked))
            picked.SetResult(result == Result.Ok ? data?.Data : null);
    }

    // An extension Android does not know would hide the files it stands for, so then everything is offered.
    private static string[] MimeTypes(IReadOnlyList<FileFilter> filters)
    {
        var types = new List<string>();
        foreach (var filter in filters)
        {
            foreach (string extension in filter.Extensions)
            {
                if (MimeTypeMap.Singleton?.GetMimeTypeFromExtension(extension.ToLowerInvariant()) is not { } type) return [];
                if (!types.Contains(type)) types.Add(type);
            }
        }
        return [.. types];
    }

    private string CopyToCache(AndroidUri uri)
    {
        var resolver = _activity.ContentResolver!;
        string? name = null;
        using (var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null))
            if (cursor is not null && cursor.MoveToFirst()) name = Path.GetFileName(cursor.GetString(0));

        string folder = Path.Combine(_activity.CacheDir!.AbsolutePath, OpenedFilesFolder);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, string.IsNullOrEmpty(name) ? "file" : name);
        using var source = resolver.OpenInputStream(uri)!;
        using var target = File.Create(path);
        source.CopyTo(target);
        return path;
    }
}
