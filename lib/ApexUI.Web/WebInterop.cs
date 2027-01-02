using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace ApexUI.Web;

[SupportedOSPlatform("browser")]
internal static partial class WebInterop
{
    internal const string ModuleName = "apexui";

    [JSImport("attach", ModuleName)]
    internal static partial int Attach(
        string canvasId,
        bool preferWebGl,
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<double> onFrame,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<int, int, double> onResize,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<int, double, double> onPointer,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<double, double, int> onWheel,
        [JSMarshalAs<JSType.Function<JSType.String, JSType.Number>>] Action<string, int> onKey,
        [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> onText,
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<int> onTimer,
        [JSMarshalAs<JSType.Function>] Action onUnload);

    [JSImport("setClipboardHandlers", ModuleName)]
    internal static partial void SetClipboardHandlers(
        int handle,
        [JSMarshalAs<JSType.Function<JSType.String, JSType.Number>>] Action<string, int> onPaste,
        [JSMarshalAs<JSType.Function<JSType.Boolean, JSType.String>>] Func<bool, string?> onCopyOrCut);

    [JSImport("prefersTouch", ModuleName)]
    internal static partial bool PrefersTouch();

    /// onTouch packs the finger's id above the two bits of TouchPhase. onInsets: the on-screen keyboard's height in surface pixels.
    [JSImport("setTouchHandlers", ModuleName)]
    internal static partial void SetTouchHandlers(
        int handle,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<int, double, double> onTouch,
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<double> onInsets);

    [JSImport("showKeyboard", ModuleName)]
    internal static partial void ShowKeyboard(int handle, string inputMode, bool isMultiLine, bool isPassword);

    [JSImport("hideKeyboard", ModuleName)]
    internal static partial void HideKeyboard(int handle);

    [JSImport("setDropHandlers", ModuleName)]
    internal static partial void SetDropHandlers(
        int handle,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<double, double, int> onDropReady);

    [JSImport("getDropFileName", ModuleName)]
    internal static partial string GetDropFileName(int handle, int index);

    [JSImport("getDropFileType", ModuleName)]
    internal static partial string GetDropFileType(int handle, int index);

    [JSImport("getDropFileData", ModuleName)]
    internal static partial byte[] GetDropFileData(int handle, int index);

    [JSImport("clearDropQueue", ModuleName)]
    internal static partial void ClearDropQueue(int handle);

    [JSImport("setGlContextHandlers", ModuleName)]
    internal static partial void SetGlContextHandlers(
        int handle,
        [JSMarshalAs<JSType.Function>] Action onContextLost,
        [JSMarshalAs<JSType.Function>] Action onContextRestored);

    [JSImport("detach", ModuleName)]
    internal static partial void Detach(int handle);

    [JSImport("syncSize", ModuleName)]
    internal static partial void SyncSize(int handle);

    [JSImport("requestFrame", ModuleName)]
    internal static partial void RequestFrame(int handle);

    [JSImport("isWebGl", ModuleName)]
    internal static partial bool IsWebGl(int handle);

    [JSImport("isMacPlatform", ModuleName)]
    internal static partial bool IsMacPlatform();

    [JSImport("makeGlCurrent", ModuleName)]
    internal static partial bool MakeGlCurrent(int handle);

    [JSImport("getGlInfo", ModuleName)]
    internal static partial int GetGlInfo(int handle);

    [JSImport("fallbackTo2D", ModuleName)]
    internal static partial bool FallbackTo2D(int handle);

    [JSImport("blit2D", ModuleName)]
    internal static partial void Blit2D(
        int handle,
        int width,
        int height,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> pixels);

    [JSImport("setTitle", ModuleName)]
    internal static partial void SetTitle(string title);

    [JSImport("setCursor", ModuleName)]
    internal static partial void SetCursor(int handle, string cssCursor);

    [JSImport("setMinimumSize", ModuleName)]
    internal static partial void SetMinimumSize(int handle, float width, float height);

    [JSImport("startTimer", ModuleName)]
    internal static partial int StartTimer(int handle, int intervalMs);

    [JSImport("stopTimer", ModuleName)]
    internal static partial void StopTimer(int handle, int timerId);

    [JSImport("writeClipboard", ModuleName)]
    internal static partial void WriteClipboard(int handle, string text);

    [JSImport("nowMs", ModuleName)]
    internal static partial double NowMs();
}
