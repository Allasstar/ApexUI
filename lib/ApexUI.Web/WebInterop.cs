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
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<double> onFrame,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<int, int, double> onResize,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<int, double, double> onPointer,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number, JSType.Number>>] Action<double, double, int> onWheel,
        [JSMarshalAs<JSType.Function<JSType.String, JSType.Number>>] Action<string, int> onKey,
        [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> onText,
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<int> onTimer,
        [JSMarshalAs<JSType.Function>] Action onUnload);

    [JSImport("detach", ModuleName)]
    internal static partial void Detach(int handle);

    [JSImport("syncSize", ModuleName)]
    internal static partial void SyncSize(int handle);

    [JSImport("requestFrame", ModuleName)]
    internal static partial void RequestFrame(int handle);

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
    internal static partial void WriteClipboard(string text);

    [JSImport("nowMs", ModuleName)]
    internal static partial double NowMs();
}
