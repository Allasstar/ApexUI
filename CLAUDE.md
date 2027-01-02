# ApexUI — Code Organization Rules

## Projects and namespaces

Folder rule: **`lib/` holds library projects only** (one subfolder per project: `lib/ApexUI/` platform-neutral core, `lib/ApexUI.Desktop/` desktop backend). **`src/` holds only code that uses ApexUI**: examples and apps. Tests live in `tests/`.

| Folder | Project | Namespace |
|--------|---------|-----------|
| `lib/ApexUI/Core/` | `ApexUI` (class library) | `ApexUI.Core` |
| `lib/ApexUI/Layout/` | `ApexUI` | `ApexUI.Layout` |
| `lib/ApexUI/Widgets/` | `ApexUI` | `ApexUI.Widgets` |
| `lib/ApexUI/Extensions/` | `ApexUI` | `ApexUI.Extensions` |
| `lib/ApexUI.Desktop/` | `ApexUI.Desktop` (Silk.NET backend) | `ApexUI.Desktop` |
| `lib/ApexUI.Web/` | `ApexUI.Web` (WebAssembly backend) | `ApexUI.Web` |
| `lib/ApexUI.Android/` | `ApexUI.Android` (net10.0-android backend) | `ApexUI.Android` |
| `lib/ApexUI.iOS/` | `ApexUI.iOS` (net10.0-ios backend) | `ApexUI.iOS` |
| `tests/ApexUI.Tests/` | `ApexUI.Tests` (xUnit) | `ApexUI.Tests` |
| `src/Gallery/Examples/` | `Gallery` (exe) | `ApexUI.Gallery.Examples` |
| `src/Gallery.Web/`, `src/Gallery.Android/`, `src/Gallery.iOS/` | the same examples on the other platforms, started with `GalleryApp.Run(host)` | `ApexUI.Gallery` |

`ApexUI.sln`: core, desktop, web, tests. `ApexUI.Mobile.sln`: Android and iOS (need the `android` / `ios` workloads). Keep mobile projects out of `ApexUI.sln`.

`lib/ApexUI/GlobalUsings.cs` imports all `ApexUI.*` + `SkiaSharp` inside the library only. Consumers (Gallery, tests, apps) declare their own usings.

## Rules

1. **Reusable framework code → `lib/ApexUI/`** (or another `lib/` project) with an `ApexUI.*` namespace. SDK globbing picks up new files; no `<Compile>` entries.
2. **Demo code → `src/Gallery/`**. Every widget appears there with its main states.
3. **New namespace folder in `lib/ApexUI/`**: add `global using ApexUI.NewNs;` to `lib/ApexUI/GlobalUsings.cs` and to the Gallery's and tests' `GlobalUsings.cs`.
4. **NuGet**: framework deps in `lib/ApexUI/ApexUI.csproj` with exact versions; app-only deps in the app's project.
5. **Examples → `src/Gallery/Examples/`**: one `Widget` subclass per file, named `<Topic>Example`, all state via constructor closures. Every page has to fit a 390-wide phone: `Wrap`, `WithStackBelow`, `SideBySide`, `WordWrap` or `Adaptive` instead of wide rows (`GallerySmokeTests` checks it).
6. **Tests** for layout, input routing and state changes go in `tests/ApexUI.Tests/`. Layout can be tested without a window.
7. **`UPDATE.md`**: every addition, change and API break gets an entry.

---

## Testing

`tests/ApexUI.Tests/` (xUnit). Test names are sentences about behavior: `Tab_skips_hidden_and_disabled_widgets_and_their_descendants`.

| Helper | Use |
|---|---|
| `FixedBox(w, h)` | leaf with a fixed content size |
| `CountingBox(w, h)` | counts `Measures`, `Arranges`, `Draws`; `Resize(w, h)` invalidates layout |
| `TestPanel` | container with public `Add`/`Remove` |
| `TransformPanel` | container with a settable `ChildTransform` |
| `TestPlatform.Show(root, w, h, dpi)` | `(UiHost, TestPlatform)`; `Click/Move/Press/Release/Key/Type`, `Listener.*` for raw events, `Render()` (dispose the bitmap), `Advance(time)` runs timers, `FramesRequested`, `RenderAndCountRequests()`, `Cursor`; fingers: `Tap`, `Swipe` (leaves the finger down), `Touch(phase, x, y, id)`; `Keyboard`, `KeyboardShows`, `BackgroundColor`; `new TestPlatform { PrefersTouch = true }` |
| `TestCanvas.Draw(widget, w, h, theme)` | off-screen layout and draw |
| `TestCanvas.MinAllocatedBytes(action)` | bytes allocated after warm-up; assert 0 for hot paths |

- Layout: `Measure` + `Arrange` on the widget directly, assert `DesiredSize` / `LayoutBounds`.
- Input, focus, invalidation: `TestPlatform.Show`. Positions are surface pixels; `Render()` first when the test needs layout to have run.
- Tests see the library's internals (`InternalsVisibleTo`), e.g. `Widget.IsLayoutDirty`.
- New block → tests for its layout, input and state changes. Bug fix → regression test.

---

## Dev launcher

`dev.sh` (menu without arguments; `dev.cmd` / `dev.command` start it on Windows / macOS). Bash 3.2 compatible, LF line endings.

```
./dev.sh run [desktop|phone|web|android|ios]      phone: desktop app in a phone-sized window; android: device or emulator; ios: Simulator
./dev.sh build [all|desktop|web|android|ios|mobile]
./dev.sh package [windows|macos|linux|web|web-aot|android|ios|all|<rid>]   → publish/ (git-ignored)
./dev.sh test [-f <filter>]
./dev.sh setup <web|android|ios>                  installs the workload, and the Android SDK + JDK
-r Release, -s <id> device, --aot
```

Making or running an iOS app needs a Mac with Xcode; elsewhere the iOS projects only compile.

---

## Build profiles

Publish profiles live in `src/Gallery/Gallery.csproj`.

| Profile | Command | Output |
|---|---|---|
| `Full` (default) | `dotnet publish src/Gallery` | `src/Gallery/bin/Publish/Full/` |
| `SingleFile` | `dotnet publish src/Gallery -p:BuildProfile=SingleFile` | `src/Gallery/bin/Publish/SingleFile/` |
| `MinSize` | `dotnet publish src/Gallery -p:BuildProfile=MinSize` | `src/Gallery/bin/Publish/MinSize/` (trimmed) |

Development: `dotnet build`, `dotnet test`, `dotnet run --project src/Gallery`.

---

## Core API

### `Widget` · `lib/ApexUI/Core/Widget.cs`

```csharp
// Override in subclasses (Widget.Layout.cs). Both work inside Padding: MeasureCore gets the space inside
// Margin and Padding and returns the content size; ArrangeCore gets ContentBounds and must arrange every
// visible child (a skipped one keeps its previous slot). Default: children overlap (Stack).
protected virtual Size MeasureCore(Size available);
protected virtual void ArrangeCore(Rect finalRect);
protected virtual void DrawCore(DrawContext ctx);
protected virtual void DrawOverChildren(DrawContext ctx);   // after the children, before the focus ring
// Measure/Arrange are cached: same constraint / rect and not invalidated → return at once.

Widget? HitTest(float x, float y);   // (x, y) in this widget's layout space
void Invalidate();        // redraw on the next frame (asks the host for one)
void InvalidateLayout();  // re-layout and redraw on the next frame; stops at an ancestor already marked

// Per-child data for custom panels (cleared when the child leaves its parent)
protected static object? GetParentData(Widget child);
protected static void SetParentData(Widget child, object? data);

// Coordinates: LayoutBounds are absolute in the widget's layout space.
Transform2D ChildTransform { get; protected set; }   // maps children's space into this one (draw, hit-test, pointer X/Y); render-only
Rect WindowBounds;                                    // LayoutBounds through all ancestors' ChildTransform
(float X, float Y) PointFromWindow(float x, float y);
// Setters: `set => SetLayoutProperty(ref field, value);` or `SetRenderProperty(...)`; both skip unchanged values.
// Never change widget state inside MeasureCore/ArrangeCore/DrawCore: an invalidation there schedules another frame.

// Child management (protected)
void AddChild(Widget child);
void RemoveChild(Widget child);
void RemoveAllChildren();  // public
protected virtual void OnChildRemoved(Widget child);  // drop per-child bookkeeping
// AddChild moves a child that already has a parent (no detach/attach when it stays in the same window).
ChildList Children;   // read-only; foreach uses a struct enumerator, no allocation

// Lifecycle: a widget is attached while it is in a tree shown by a UiHost (root or an overlay).
UiHost? Host;                                        // null while not attached
protected virtual void OnAttached(UiHost host);      // Host already set
protected virtual void OnDetached();                 // Host still set; release resources here
protected IDisposable Observe<T>(Bindable<T> source, Action<T> onChanged);         // use in Bind methods
protected IDisposable Observe<T>(ObservableList<T> source, Action onChanged);
// Observe subscribes now, unsubscribes on detach, re-subscribes and re-syncs on attach. Never write `source.Changed +=` in a widget.

// Layout
float Width, Height;           // NaN = auto; include Padding
float MinWidth, MaxWidth, MinHeight, MaxHeight;
float AspectRatio;             // NaN = no constraint
AspectRatioMode AspectRatioMode;
Thickness Margin;              // outside LayoutBounds
Thickness Padding;             // inside LayoutBounds, applied by Widget for every subclass; DefaultPadding(Theme) until set
float Grow;                    // share of a LinearPanel's leftover length (0 = none)
HAlign HAlign;  // Left | Center | Right | Stretch
VAlign VAlign;  // Top | Center | Bottom | Stretch

// Visual
SKColor Background;
Func<Theme, SKColor>? BackgroundSource;  // theme-aware, overrides Background (Label has the same ColorSource)
float CornerRadius;   // DefaultCornerRadius(Theme) until set
float Opacity;   // 0..1
bool  IsVisible;

bool IsEnabled, IsHitTestVisible;
bool IsEnabledInTree;   // false when this or an ancestor is disabled; draw disabled looks with it
bool IsHovered;   // pointer over this widget or a descendant
bool IsPressed;   // pressed here, until all buttons are released
bool IsFocused;
bool Focusable;   // takes focus by click, Tab/Shift+Tab, Focus()
CursorShape? Cursor;   // null = parent's cursor
bool HasPointerCapture;
bool Focus();
bool CapturePointer(); void ReleasePointerCapture();
Size DesiredSize;
Rect LayoutBounds;
protected Theme Theme;   // host's theme, Theme.Light while detached; read it in MeasureCore/ArrangeCore/DrawCore
protected virtual Thickness DefaultPadding(Theme theme);      // themed defaults; a set value wins
protected virtual float     DefaultCornerRadius(Theme theme);
// Never hardcode colors, font sizes, radii, paddings or control sizes in a widget: use a Theme token.
Rect ContentBounds;   // LayoutBounds minus Padding

// Input (Widget.Input.cs). Each event: protected virtual On…(args) first (widget behavior), then the public event.
// Routed (bubble from Source to the root until e.Handled):
event Action<PointerEventArgs>?   PointerPressed, PointerReleased, PointerMoved, Click;  // Click = left press+release on the same widget
event Action<WheelEventArgs>?     Wheel;
event Action<KeyEventArgs>?       KeyDown, KeyUp;      // from the focused widget
event Action<TextInputEventArgs>? TextEntered;         // typed text, separate from keys
event Action<FileDropEventArgs>?  FilesDropped;        // files dropped from the system on the widget under the drop point
// Not routed:
event Action<PointerEventArgs>? PointerEntered, PointerExited;   // per widget in the hover chain
event Action? GotFocus, LostFocus, PointerCaptureLost;
protected virtual void DrawFocusRing(DrawContext ctx);   // drawn when focused from the keyboard; override to change or hide
// Built-in widgets override the On… methods; set e.Handled only for what the widget acts on.
// A finger arrives as the same events with Kind = Touch: press and click after a tap, press and moves for a drag, right click for a hold.
Axes TouchDrag;   // directions a finger drags this widget in, where an ancestor would otherwise scroll (None, Horizontal, Vertical, Both)
protected internal virtual Axes TouchDragAt(float x, float y);   // per point
protected internal virtual bool DragsAfterHold;                  // a finger rests first, then drags (reorderable rows)
virtual KeyboardOptions KeyboardOptions;   // on-screen keyboard while focused and EditsText; (KeyboardKind Kind = Text, IsMultiLine, IsPassword)
// Event args objects are reused by the host: read them during the call, never store them.

enum HAlign          { Left, Center, Right, Stretch }
enum VAlign          { Top, Center, Bottom, Stretch }
enum AspectRatioMode { WidthControlsHeight, HeightControlsWidth }
```

---

### `Bindable<T>` · `lib/ApexUI/Core/Bindable.cs`

```csharp
Bindable<T>(T initial = default!)
T Value { get; set; }
event Action<T>? Changed
```

---

### `UiHost` · `lib/ApexUI/Core/UiHost.cs`

Platform-neutral app host: tree, layout, drawing, input routing, overlays, focus, theme. Implements `IPlatformListener`.

```csharp
UiHost(IPlatform platform)
void Run(Widget root)          // sets Root, then platform.Run(this)
IPlatform Platform   { get; }
Widget?   Root       { get; set; }
Theme     Theme      { get; set; }   // re-measures everything when changed
ThemeRegistry Themes { get; }       // per host; starts with BuiltInThemes; register before building theme pickers
float     DpiScale   { get; }       // display scaling reported by the platform
float     PixelScale { get; }       // DpiScale × UiScale, applied once as the canvas transform
float     UiScale    { get; set; }   // clamped 0.1–10; scales entire tree uniformly
float     ResizeFrameRate { get; set; }   // redraws/s while the window is resized (default 60); 0 = only when it ends
UiHost BindResizeFrameRate(Bindable<float>)

UiHost BindUiScale(Bindable<float>)
UiHost BindTheme(Bindable<string>)      // name in Themes
UiHost BindDarkMode(Bindable<bool>)     // dark or light variant of that name
UiHost BindFontFamily(Bindable<string>) // overrides the selected theme's FontFamily

// Window and phone (UiHost.Window.cs). Logical units.
WindowClass WindowClass { get; }   // Compact < 600 ≤ Medium < 840 ≤ Expanded
event Action<WindowClass>? WindowClassChanged;  Size WindowSize { get; }
bool      PrefersTouch { get; }          // phone, tablet, or a browser on one
bool      TouchSizes { get; set; }       // selected theme through Theme.WithTouchSizes(); default PrefersTouch
Thickness SafeArea { get; }              // system bars, notch
float     KeyboardHeight { get; }        // on-screen keyboard; the focused field is scrolled above it
bool      AvoidSafeArea { get; set; }    // default true: root stays in ContentArea; overlays always do
Rect      ContentArea { get; }
event Action<BackEventArgs>? BackRequested;   // Back with no popup to close; set Handled, else the app is left
PointerKind PointerKind { get; }         // latest pointer event: Mouse or Touch

void RequestAnimationFrame(Action<TimeSpan> callback)   // once, before the next frame; re-request to animate. Cache the delegate.
// Frames are drawn only when something invalidates; an idle window renders nothing.

Widget? FocusedWidget { get; }
Widget? PointerCapture { get; }
bool    IsFocusVisible { get; }    // focus came from the keyboard → focus rings are drawn
bool    MoveFocus(bool forward);   // Tab order; stays inside the topmost modal overlay
void    ClearFocus();
event Action<KeyEventArgs>? UnhandledKeyDown;   // keys no widget handled (app shortcuts); runs before Tab navigation
event Action<KeyEventArgs>? UnhandledKeyUp;     // releases no widget handled, also with nothing focused (end held-key modes)
bool    HasModalOverlay { get; }   // a dialog is open; app-wide shortcuts wait
KeyModifiers Modifiers { get; }    // held modifiers as of the latest input event
KeyRepeat KeyRepeat { get; set; }  // (Delay, Interval) for held keys; SystemKeyRepeat or KeyRepeat.Default (500 ms, 30/s).
                                   // The last key pressed repeats as KeyDown with IsRepeat until released; modifiers never repeat
event Action<KeyModifiers>? ModifiersChanged   // a modifier went down or up, whatever has focus
void PickPixel(Action<SKColor> picked, Action? cancelled = null)   // eyedropper: next left press picks the drawn pixel; Escape cancels
void CancelPixelPick(); bool IsPickingPixel, CanPickPixels; SKColor PickPreviewColor   // pointer reaches no widget while picking
```

### `CommandManager`, `Command`, `KeyGesture` · `lib/ApexUI/Core/`

```csharp
CommandManager()
Command Add(string name, string label, Action execute, params string[] gestures)   // "Mod+Shift+Z", "F", "Equal"
Command? Find(string name);  Command this[string name];  bool Execute(string name);  event Action<Command>? Executed
void Attach(UiHost host) / Detach()   // runs the first enabled command matching an unhandled key press
bool SuspendWhileEditingText = true   // ignore shortcuts while FocusedWidget.EditsText; always ignored while HasModalOverlay
bool HandleKey(KeyEventArgs e)

Command: string Name, Label, Tooltip ("Undo (Ctrl+Z)"); ReadOnlySpan<KeyGesture> Gestures
         Bindable<bool> Enabled; bool IsEnabled; bool Execute()   // no-op while disabled
         bool Repeats   // held shortcut runs again on each repeat; default false (repeats are used up)
Button.WithCommand(command) / IconButton.WithCommand(command)    // press runs it; IsEnabled follows it

readonly record struct KeyGesture(Key Key, KeyModifiers Modifiers = None)
static KeyGesture Parse(string) / bool TryParse(string, out KeyGesture)   // Mod = Cmd on macOS, Ctrl elsewhere
static KeyModifiers PrimaryModifier;  bool Matches(KeyEventArgs);  string ToString()   // "Ctrl+Shift+Z"
```

### `AppPlatform`, `WindowClass` · `lib/ApexUI/Core/`

```csharp
static class AppPlatform   // what the app runs on, for system features; use WindowClass for layout
PlatformKind Kind (Windows | MacOS | Linux | Web | Android | iOS)
bool IsWindows, IsMacOS, IsLinux, IsWeb, IsAndroid, IsIOS;  bool IsDesktop, IsMobile (Android or iOS app, not a browser)
T windowClass.Select<T>(compact, medium, expanded)
```

### `Adaptive` · `lib/ApexUI/Layout/Adaptive.cs`

```csharp
Adaptive(Func<WindowClass, Widget> build)   // runs build again when the window class changes; Widget? Content
// Widgets reused by several variants move over with state, focus and images. Built for Expanded until shown.
```

### `ITouchScrollable`, `ITouchZoomable` · `lib/ApexUI/Core/Touch.cs`

```csharp
bool CanScroll(Axes axis);  bool ScrollByTouch(float dx, float dy)   // false = nothing moved, an ancestor gets it
void ZoomByTouch(float x, float y, float factor, float dx, float dy)
// Implemented by Scroll, VirtualList, TextArea, Viewport, TimelineView, CurveGraph, NodeGraph; scrolling only: HistoryList, CommandPalette's results.
// UiHost adds momentum.
```

### `IPlatform` · `lib/ApexUI/Core/IPlatform.cs`

The only seam to the OS. Nothing outside `lib/ApexUI.Desktop/` may reference Silk.NET; Android and UIKit types stay in their own backend.

```csharp
void Run(IPlatformListener listener)   // call listener.Resize before the first Render
void RequestFrame()            // render once, soon; render only when asked (and after Resize)
TimeSpan Now { get; }          // monotonic clock (same as Render's frameTime); used for double-click timing
float ResizeFrameRate { get; set; }   // redraws/s during a user resize, 0 = after it ends; desktop draws from the size callbacks
void SetTitle(string title)
string? GetClipboardText(); void SetClipboardText(string)
bool HasClipboardText   // without reading it: phones notify the user about a read
bool PrefersTouch => false; void ShowKeyboard(KeyboardOptions) { }; void HideKeyboard() { }   // typed text comes back as TextEntered, Backspace and Enter as KeyDown
void SetBackgroundColor(SKColor) { }   // behind the app, for readable system bar icons
byte[]? GetClipboardImage() => null   // encoded picture (desktop: Windows "PNG" format, else the screenshot bitmap as PNG)
void SetCursor(CursorShape)
IDisposable StartTimer(TimeSpan interval, Action tick)   // UI thread; dispose to stop
Task<string?> OpenFileAsync(FileDialogOptions) / SaveFileAsync(FileDialogOptions)   // null = cancelled; awaiting code resumes on the UI thread
Task<string?> PickFolderAsync(string title)   // null = cancelled
void SetMinimumSize(float width, float height)   // logical units, 0 = no limit; desktop applies it from the main loop
bool RepeatsKeys => false            // true: the backend sends its own key repeats; false: UiHost makes them
KeyRepeat? SystemKeyRepeat => null   // the system's delay and rate (desktop: read on Windows)
bool CanReadPixels => false; bool TryReadPixel(int x, int y, out SKColor c)   // one pixel of the frame being rendered (UiHost calls it inside Render); desktop reads its surface
IGpuWorker? GpuWorker => null   // GPU context on its own thread; made on first use (UI thread), released on close. Desktop: hidden window's GL context
// IGpuWorker: Task<T> RunAsync<T>(Func<GRContext, T> work, CancellationToken) — jobs run in order; read results back to raster before returning
// FileDialogOptions(string Title, IReadOnlyList<FileFilter> Filters, string? SuggestedFileName); FileFilter(string Name, IReadOnlyList<string> Extensions) without dots
// Desktop: Win32 common dialogs and the COM folder picker (STA thread, owned by the window), osascript on macOS, zenity/kdialog on Linux.

// IPlatformListener: Resize, Render(SKCanvas, TimeSpan frameTime), PointerMove/Down/Up(…, KeyModifiers), Wheel(dx, dy, KeyModifiers),
//                    KeyDown/KeyUp(Key, KeyModifiers) (a backend with RepeatsKeys sends KeyDown again while held), TextEntered(string),
//                    FilesDropped(x, y, paths) (default no-op), Close,
//                    Touch(id, TouchPhase, x, y) (Began | Moved | Ended | Cancelled; not also as PointerDown),
//                    InsetsChanged(left, top, right, bottom, keyboardHeight), bool Back() (false = leave the app)
// Resize(pixelWidth, pixelHeight, dpiScale). Sizes and pointer positions are surface pixels; UiHost converts to logical units.
// Everything above the platform (layout, drawing, fonts, input) is in logical units.
```

### `DesktopPlatform` · `lib/ApexUI.Desktop/DesktopPlatform.cs`

```csharp
DesktopPlatform(string title = "ApexUI App", int width = 900, int height = 600)
DesktopPlatform WithIcon(string path)   // .svg / .ico / raster; call before Run()
DesktopPlatform WithResizeFrameRate(float fps)   // same as UiHost.ResizeFrameRate
```

### `ApexActivity`, `ApexSceneDelegate` · `lib/ApexUI.Android/`, `lib/ApexUI.iOS/`

```csharp
abstract class ApexActivity : Activity { protected abstract void Launch(AndroidPlatform platform); }        // ConfigurationChanges = HandledChanges
abstract class ApexSceneDelegate : UIResponder { protected abstract void Launch(IosPlatform platform); }    // named in Info.plist
// Launch creates the UiHost and calls Run, which returns at once. SaveFileAsync and PickFolderAsync return null on both.
```

---

### `DrawContext` · `lib/ApexUI/Core/DrawContext.cs`

```csharp
DrawContext(SKCanvas canvas, Theme theme, float pixelScale, FontCache? fonts = null)
// IDisposable: owns reusable paints, a path, blur filters, and the font cache unless one is passed in.
SKCanvas Canvas   { get; }
Theme    Theme    { get; }
string   FontFamily { get; }   // Theme.FontFamily
float    PixelScale { get; }   // canvas pixels per logical unit; drawing is already scaled, use only for pixel snapping

SKFont  GetFont(float sizePx, bool bold = false)   // cached; owned by the context, never dispose
SKPaint MakePaint(SKColor color, bool antialias = true)   // new object, caller disposes
SKFont  MakeTextFont(float sizePx, bool bold = false)      // new object, caller disposes
SKPaint MakeTextPaint(SKColor color)                       // new object, caller disposes

// FontCache · lib/ApexUI/Core/FontCache.cs
SKFont Get(string family, float sizePx, bool bold = false) // cached; never dispose the result

// InputEvents · lib/ApexUI/Core/InputEvents.cs
abstract class InputEventArgs { Widget Source; bool Handled; KeyModifiers Modifiers; bool Ctrl, Shift, Alt, Super; }
abstract class PositionedEventArgs : InputEventArgs { float X, Y; float WindowX, WindowY; }
// X, Y: in the receiving widget's layout space (re-mapped while bubbling past a ChildTransform).
// WindowX, WindowY: logical window coordinates (open overlays with these).
sealed class PointerEventArgs : PositionedEventArgs { PointerButton Button; int ClickCount; PointerKind Kind; }   // Mouse | Touch
sealed class WheelEventArgs   : PositionedEventArgs { float DeltaX, DeltaY; }   // notches; +DeltaY = up
sealed class KeyEventArgs       { Key Key; bool IsRepeat; }
sealed class TextInputEventArgs { string Text; }
enum PointerButton { None, Left, Right, Middle }
enum Key { A..Z, D0..D9, F1..F12, Enter, Escape, Left, Right, ... }   // physical keys
[Flags] enum KeyModifiers { None, Shift, Control, Alt, Super }
```

---

### `Transform2D` · `lib/ApexUI/Core/Transform2D.cs`

```csharp
readonly record struct Transform2D(float OffsetX, float OffsetY, float Scale)   // p → p × Scale + Offset; Scale > 0
static Transform2D Identity
static Transform2D Translation(float x, float y)
bool IsIdentity
(float X, float Y) Apply(float x, float y);  (float X, float Y) Invert(float x, float y);  Rect Apply(Rect r)
```

---

### `LinearPanel`, `Row`, `Column`, `Spacer` · `lib/ApexUI/Layout/`

```csharp
enum Orientation { Horizontal, Vertical }
abstract class LinearPanel : Widget { Orientation Orientation { get; }  float Spacing; Func<Theme, float>? SpacingSource; }
// Spacing: SpacingSource(theme), else DefaultSpacing(Theme), until set
// Children get their desired length along the line and the full thickness across it; leftover length goes
// to children with Grow > 0 in proportion. Subclasses: Row, Column, RadioGroup<T>, Tabs' bar.
// float StackBelow: a horizontal panel offered less width than this stacks its children (0 = never)
Row(params Widget[] children)    Row Add(Widget)    Row WithSpacing(float)    Row WithStackBelow(float width)
Column(params Widget[] children) Column Add(Widget) Column WithSpacing(float)
Spacer(float grow = 1f)          // empty, not hit-testable, Grow = grow
```

---

### `Rect` · `lib/ApexUI/Core/Rect.cs`

```csharp
readonly record struct Rect(float X, float Y, float Width, float Height)
static Rect Rect.Zero
float Right, Bottom, CenterX, CenterY
bool  Contains(float px, float py)   // half-open: right and bottom edges are outside
Rect  Deflate(Thickness t)
Rect  Translate(float dx, float dy)
Rect  WithSize(float w, float h)
SKRect ToSKRect()
```

---

### `Size` · `lib/ApexUI/Core/Size.cs`

```csharp
readonly record struct Size(float Width, float Height)
static Size Size.Zero, Size.Infinite
```

---

### `Thickness` · `lib/ApexUI/Core/Thickness.cs`

```csharp
readonly record struct Thickness(float Left, float Top, float Right, float Bottom)
Thickness(float uniform)
Thickness(float horizontal, float vertical)
static Thickness Thickness.Zero
float Horizontal, Vertical
```

---

### `Theme` · `lib/ApexUI/Core/Theme.cs`

```csharp
sealed record Theme   // immutable; make variants with `with`
static Theme Theme.Light, Theme.Dark

// SKColor (* = derived from another token unless set)
Background, Surface, SurfaceHover, SurfacePressed
OnSurface, OnSurfaceMuted
Primary, PrimaryHover, OnPrimary, PrimaryHoverGhost*
Success, Warning, Danger
Border, BorderSubtle*
Scrim, Shadow (+ float ShadowBlur, ShadowOffsetY)
FocusRing* (+ float FocusRingWidth), Selection*, Knob
ScrollbarTrack*, ScrollbarThumb*, ScrollbarThumbActive* (+ float ScrollbarSize, ScrollbarMinThumb)

string FontFamily   // default Theme.SystemFontFamily: the phone's font on Android and iOS, else "Segoe UI"
Theme  WithTouchSizes()   // larger controls and text for fingers; new control sizes need an entry here
float  FontSizeSmall, FontSizeBody, FontSizeSubheading, FontSizeHeading, FontSizeTitle, LineHeight (multiplier)
float  FontSize(TextRole role)   // enum TextRole { Body, Small, Subheading, Heading, Title }; Label.Role
                                 // Label.FontSizeSource (Func<Theme, float>) wins over FontSize and Role
float  KeyHintFontSize*; SKColor KeyHintText*, KeyHintBorder*   // KeyHint: FontSizeSmall, OnSurfaceMuted, Border
float  CornerRadiusSmall, CornerRadiusControl, CornerRadiusPopup, CornerRadiusDialog
float  SpacingXs, SpacingSm, SpacingMd, SpacingLg
Thickness ButtonPadding, InputPadding, MenuItemPadding, PopupPadding, TooltipPadding, DialogPadding, TabPadding,
          IconButtonPadding, SegmentPadding, SectionHeaderPadding
float  CheckboxSize, RadioSize, ToggleWidth, ToggleHeight, SliderThumbSize, SliderTrackHeight, ProgressBarHeight, TabBarSize,
       IconSize, SplitterSize, SwatchSize, ColorAreaSize, ColorStripHeight, DirectionPickerSize
SKColor SphereLit*, SphereShade*   // DirectionPicker: Knob, OnSurfaceMuted at 45% brightness
```

### `ThemeRegistry`, `BuiltInThemes` · `lib/ApexUI/Core/`

```csharp
ThemeRegistry(bool includeBuiltIns = true)
IReadOnlyList<string> Names; string DefaultName   // first registered
void  Register(string name, Theme light, Theme dark)   // replacing keeps the position
void  Remove(string name)
Theme Get(string name, bool dark)                      // unknown name → first theme

static class BuiltInThemes   // names Default, Contrast, Forest, Desert, Space; palettes ContrastLight, ForestDark, ...
```

---

### `SKColorExtensions` · `lib/ApexUI/Extensions/SKColorExtensions.cs`

```csharp
static SKColor SKColor.FromHex(string hex)   // "#RRGGBB" or "#RRGGBBAA"
bool    color.IsTransparent
SKColor color.WithAlpha(float alpha)         // 0..1
```

---

### `DrawContext` shapes · `lib/ApexUI/Core/DrawContext.Shapes.cs`

```csharp
void FillRect(Rect r, SKColor color)
void FillRoundRect(Rect r, float radius, SKColor color)
void FillCheckerboard(Rect r, float cell, SKColor light, SKColor dark)
void StrokeRoundRect(Rect r, float radius, SKColor color, float thickness = 1f)  // inset stroke
void FillCircle(float cx, float cy, float radius, SKColor color)
void StrokeCircle(float cx, float cy, float radius, SKColor color, float thickness = 1f)  // inset stroke
void FillOval(Rect r, SKColor color)
void DrawLine(float x0, float y0, float x1, float y1, SKColor color, float thickness = 1f, SKStrokeCap cap = Round)
void FillTriangle(float x0, float y0, float x1, float y1, float x2, float y2, SKColor color)
void StrokeTriangle(...)
void DrawShadow(Rect r, float cornerRadius, float blur, SKColor color)
void DrawChevron(float cx, float cy, float size, bool pointUp, SKColor color, float thickness = 1.5f)
void DrawCheckmark(float cx, float cy, float size, SKColor color, float thickness = 2f)
void DrawCross(float cx, float cy, float size, SKColor color, float thickness = 2f)
```

### `DrawContext` paths · `lib/ApexUI/Core/DrawContext.Paths.cs`

```csharp
void FillPath(SKPath path, SKColor color)
void StrokePath(SKPath path, SKColor color, float thickness = 1f, SKStrokeCap cap = Butt, SKStrokeJoin join = Miter)   // 0 = hairline
void StrokeDashedPath(SKPath path, SKColor color, float thickness, float dash, float gap)   // canvas units; in a Viewport divide by Zoom
```

### `DrawContext` text · `lib/ApexUI/Core/DrawContext.Text.cs`

```csharp
void  DrawText(string text, Rect bounds, SKColor color, float sizePx, bool bold = false, SKTextAlign align = Left)   // glyphs kept while drawn every frame
void  DrawText(SKTextBlob? blob, Rect bounds, SKColor color, float sizePx, bool bold = false)   // left-aligned; no allocation, cache the blob
float MeasureText(string text, float sizePx, bool bold = false)
float MeasureText(ReadOnlySpan<char> text, float sizePx, bool bold = false)  // no substring needed
```

### `DrawContext` images · `lib/ApexUI/Core/DrawContext.Images.cs`

```csharp
void DrawImage(SKImage image, Rect dest)
void DrawImage(SKImage image, SKRect src, Rect dest)
void DrawPicture(SKPicture picture, Rect dest, float naturalW, float naturalH)
```

### `DrawContext` clip · `lib/ApexUI/Core/DrawContext.Clip.cs`

```csharp
ClipScope PushClip(Rect r)              // rectangular clip
ClipScope PushClip(Rect r, float radius) // rounded-rect clip
// ClipScope is IDisposable — use with `using` to auto-restore canvas state
```

### `Dialog` · `lib/ApexUI/Widgets/Dialog.cs`

```csharp
Dialog(string title, Widget content)   // modal; Show(host), Close(), IsOpen, event Closed
Dialog AddButton(text, action, variant = Secondary) / AddPrimaryButton(text, action) / AddCancelButton(text, action)
Widget? InitialFocus   // focused on Show; default: the primary button
// Enter runs the primary button, Escape the cancel button (or Close) — also when nothing in the dialog has focus.
static Dialog Alert(title, message, btnText = "OK", onClose = null)
static Dialog Confirm(title, message, onConfirm = null, onCancel = null, confirmText = "OK", cancelText = "Cancel")
```

### `Checkbox` · `lib/ApexUI/Widgets/Checkbox.cs`

```csharp
Checkbox(bool isChecked = false, string label = "", Action<bool>? onChanged = null)
bool     IsChecked  { get; set; }
string   Label      { get; set; }
event Action<bool>? CheckedChanged

Checkbox WithLabel(string label)
Checkbox WithChecked(bool value)
Checkbox OnChange(Action<bool> action)   // CheckedChanged += action
Checkbox Bind(Bindable<bool> source)
```

### Change events

Widgets report state changes through `event`s, never public delegate fields, so handlers, `Bind` and the
widget's own wiring all run. Each fires when the value changes, whether from the user or from code.
Fluent methods (`OnChange`, `OnPress`, `WithSubmit`) subscribe with `+=`; constructor callbacks do the same.

| Widget | Event |
|---|---|
| `Button` | `Pressed` |
| `Checkbox`, `Toggle` | `CheckedChanged(bool)` |
| `Slider`, `NumberInput` | `ValueChanged(float)` |
| `TextInput` | `ValueChanged(string)`, `Submitted(string)` (Enter) |
| `Dropdown<T>`, `RadioGroup<T>`, `ToggleGroup<T>` | `SelectionChanged(T?)` |
| `IconButton` | `Pressed` |
| `SplitPanel` | `SplitSizeChanged(float)`, `CollapsedChanged(bool)` |
| `Section` | `ExpandedChanged(bool)` |
| `Tabs` | `SelectionChanged(int)` |
| `Dialog`, `Overlay` | `Closed` |

### `Viewport` · `lib/ApexUI/Widgets/Viewport.cs`

```csharp
// Pan and zoom camera. A content point c appears at ViewRect origin + Pan + c × Zoom. Fills the space it is given.
Viewport(Widget? content = null)   // children: natural size at the content origin, moved by ChildTransform
protected virtual void DrawContent(DrawContext ctx)   // content space; stroke width 0 = one device pixel at any zoom
float PanX, PanY, Zoom;  Rect ViewRect;  Transform2D ViewTransform;  bool IsPanning
float MinZoom = 0.1, MaxZoom = 10, WheelZoomStep = 1.15
bool  TouchPans = true                       // one finger pans; false leaves it to the content. Two fingers always pan and zoom
PointerButtons PanButtons = Middle | Right   // [Flags] None, Left, Right, Middle
CursorShape PanCursor = Move                 // while a drag pans; Cursor comes back after
void SetView(float panX, float panY, float zoom);  void PanBy(float dx, float dy)
void ZoomAt(float viewX, float viewY, float factor);  void ZoomAtCenter(float factor)
void Fit(Rect content, float padding)   // refits on resize until the view is changed another way
(float X, float Y) ContentToView(float x, float y);  (float X, float Y) ViewToContent(float x, float y)   // view = layout space
event Action? ViewChanged
Viewport WithZoomRange(float min, float max);  Viewport WithPanButtons(PointerButtons)
```

### `Icon`, `IconButton` · `lib/ApexUI/Widgets/`

```csharp
Icon(string pathData, IconStyle style = Fill)   // SVG path data in a ViewBox × ViewBox square; parsed on first draw, released on detach
string PathData; IconStyle Style (Fill | Stroke); float ViewBox = 24; float StrokeWidth = 2 (view-box units)
float Size                        // theme IconSize until set
SKColor? Color; Func<Theme, SKColor>? ColorSource   // default OnSurface (OnSurfaceMuted when disabled)
IconButton(Icon icon, Action? onPressed = null) / IconButton(string pathData, Action? onPressed = null)
event Action? Pressed;  IconButton OnPress(Action)   // ghost look, IconButtonPadding; wrap in Tooltip to name it
bool IsSelected   // latched tool look (Primary fill); MenuButton has the same
```

### `ButtonGroup`, `KeyHint` · `lib/ApexUI/Widgets/`

```csharp
ButtonGroup(params Widget[] children) / ButtonGroup(Orientation, params Widget[] children)   // one rounded background (Background, BorderSubtle outline)
Func<Theme, SKColor>? OutlineSource;  ButtonGroup Add(Widget) / WithChildrenCentered()
KeyHint(string key = "", string text = "", KeyHintKind kind = Key)   // chip + text in KeyHintFontSize; Mouse = capsule chip
string Key, Text; KeyHintKind Kind; bool IsHighlighted (render only); void Set(key, text, kind, highlighted)
```

### `ToggleGroup<T>` · `lib/ApexUI/Widgets/ToggleGroup.cs`

```csharp
// Segmented control (a LinearPanel): exactly one option selected; SelectionChanged fires once per change.
ToggleGroup<T>(Orientation orientation = Horizontal)
ToggleGroup<T> AddOption(T value, string text)
ToggleGroup<T> AddOption(T value, Icon icon, string? tooltip = null)
T? SelectedValue;  event Action<T?>? SelectionChanged
ToggleGroup<T> WithSelected(T) / OnChange(Action<T?>) / Bind(Bindable<T>)
```

### `SplitPanel` · `lib/ApexUI/Layout/SplitPanel.cs`

```csharp
SplitPanel(Widget first, Widget second, Orientation orientation = Horizontal)   // draggable divider between them
SplitSide FixedSide = First      // that pane is SplitSize long and keeps it on resize; the other takes the rest
float SplitSize = 240            // clamped to MinSplitSize..MaxSplitSize; a small panel shrinks the pane, not the value
float MinSplitSize, MaxSplitSize, MinOtherSize
bool  Collapsible = true, IsCollapsed   // double-click the divider, or drag below MinSplitSize / 2
float ActualSplitSize;  bool IsDragging
event Action<float>? SplitSizeChanged;  event Action<bool>? CollapsedChanged
SplitPanel WithSplitSize / WithFixedSide / WithSplitRange(min, max) / WithMinOtherSize
```

### `Section` · `lib/ApexUI/Widgets/Section.cs`

```csharp
Section(string title, Widget content, bool expanded = true)   // header toggles on click, Space or Enter
string Title;  Widget Content;  bool IsExpanded;  event Action<bool>? ExpandedChanged
Section WithExpanded(bool) / OnExpandedChange(Action<bool>)
```

### `Wrap` · `lib/ApexUI/Layout/Wrap.cs`

```csharp
Wrap(params Widget[] children)
float HorizontalSpacing { get; set; }
float VerticalSpacing   { get; set; }

Wrap WithSpacing(float horizontal, float vertical)
```

### `Canvas` · `lib/ApexUI/Layout/Canvas.cs`

```csharp
// Children positioned at explicit X/Y coordinates (relative to Canvas origin).
Canvas Add(Widget child, float x, float y)                              // natural child size
Canvas Add(Widget child, float x, float y, float width, float height)  // explicit size
Canvas Move(Widget child, float x, float y)    // reposition an existing child
Canvas RemoveChild(Widget child)               // remove from canvas

// Canvas auto-sizes to the bounding box of all children unless Width/Height are set explicitly.
```

### `Grid` · `lib/ApexUI/Layout/Grid.cs`

```csharp
readonly record struct GridLength(float Value, GridUnit Unit)   // GridLength.Auto, Fixed(px), Star(factor = 1)
Grid DefineColumns(params GridLength[] columns)
Grid DefineRows(params GridLength[] rows)   // without it: one Auto row per row index any cell uses
Grid WithColumns(int count) / WithRows(int count)   // that many Star(1) tracks
Grid WithSpacing(float columnSpacing, float rowSpacing)
Grid Add(Widget child, int col = 0, int row = 0, int colSpan = 1, int rowSpan = 1)
// Auto tracks fit their largest single-span cell (spans never widen them). Star tracks share what is left;
// under an infinite constraint they size like Auto. A cell outside the defined columns gets an empty slot.
```

### `Stack`, `PaddingBox` · `lib/ApexUI/Layout/`

```csharp
Stack(params Widget[] children)          // Widget's default layout: children overlap, last on top
PaddingBox(Widget child, Thickness padding) / PaddingBox(Widget child, float all)   // = a widget with Padding set
```

---

### `ObservableList<T>` · `lib/ApexUI/Core/ObservableList.cs`

```csharp
ObservableList<T>()
ObservableList<T>(IEnumerable<T> items)

event Action? Changed   // fires after any structural change

T    this[int i]         { get }
int  Count               { get }
bool Contains(T item)
int  IndexOf(T item)

void Add(T item)
void Insert(int i, T item)
bool Remove(T item)
void RemoveAt(int i)
void Set(int i, T item)
void AddRange(IEnumerable<T> items)
void Clear()
```

### `VirtualList<T>` · `lib/ApexUI/Widgets/VirtualList.cs`

```csharp
// Only rows near the visible viewport are built and laid out; scrolling moves them with ChildTransform
// and runs layout only when it reaches rows that are not built yet.
// Row height must be uniform. Set Height (or constrain via parent) to make the list scrollable;
// if Height=NaN and available height is ∞, sizes to full content height.

VirtualList<T>()
float RowHeight  { get; set; }   // default 36

VirtualList<T> WithItems(ObservableList<T> source)   // subscribes to Changed
VirtualList<T> WithItems(IReadOnlyList<T> source)
VirtualList<T> WithTemplate(Func<T, Widget> t)
VirtualList<T> WithTemplate(Func<T, int, Widget> t)  // (item, rowIndex) → Widget
VirtualList<T> WithRowHeight(float h)
int  Count;  void Refresh()   // rebuild rows after changing a plain list; keeps the scroll position
void ScrollIntoView(int index)
// Subclasses: float ScrollOffset, RowWidth; Rect RowRect(int index); int RowIndexAt(float y)   (-1 = no row)
// An ObservableList change keeps the scroll position; WithItems starts at the top.
```

### `ListView<T>` · `lib/ApexUI/Widgets/ListView.cs`

```csharp
// VirtualList + selection, hover highlight, Up/Down/Home/End, optional drag reorder. Never moves items itself.
int  SelectedIndex;  event Action<int>? SelectionChanged   // -1 = none
bool AllowReorder;   event Action<int, int>? Reordered     // (from, to) = final index of the dragged row
bool IsDragging
ListView<T> WithReorder(bool = true) / OnSelectionChange / OnReorder   // WithItems/WithTemplate/WithRowHeight return ListView<T>
```

### `ReorderList` · `lib/ApexUI/Widgets/ReorderList.cs`

```csharp
// Items of any height: header (grip, eye, title, fold chevron, ×) over an optional body. Drag the grip (or Alt+Up/Down) to reorder.
// Never moves or removes items itself: the app changes its model and rebuilds.
int AddItem(string title, Widget? body = null, bool isOn = true, bool open = true);  void ClearItems();  int Count
string TitleOf(int); Widget? BodyOf(int); bool IsOn(int); void SetOn(int, bool) (silent); bool IsDragging
bool IsOpen(int); void SetOpen(int, bool) (silent)   // header click (outside grip and buttons), chevron, Space or Enter folds the body; no body = always open
event Action<int, int>? Reordered;  event Action<int, bool>? Toggled, OpenChanged;  event Action<int>? Removed
ReorderList OnReorder / OnToggle / OnRemove / OnOpenChange
```

### `FoldList` · `lib/ApexUI/Widgets/FoldList.cs`

```csharp
// Title with Expand all / Collapse all over rows (chevron, title, chip, summary) that fold open onto a body. Several rows open at once.
// Keeps no model: the app adds rows and rebuilds.
FoldList(string title = "");  string Title;  int Count;  int MaxVisibleRows (0 = all);  bool ShowAll   // cap: "Show all (N)" link
int AddRow(string title, Widget body, string chip = "", string summary = "", bool open = false);  void ClearRows()
bool IsOpen(int);  void SetOpen(int, bool) (silent);  string TitleOf(int);  Widget BodyOf(int);  void SetRowText(int, chip, summary)
void ExpandAll(), CollapseAll();  bool IsHiddenByCap(int);  void Reveal(int)
int HighlightedRow   // drawn as hovered, set from code (silent); -1 = none, out of range = none, ClearRows resets
event Action<int, bool>? RowToggled   // user clicks, Expand all, Collapse all (once per changed row)
event Action<int>? HoverChanged       // row under the pointer, -1 when none
FoldList OnToggle / OnHover
```

### `TreeView<T>` · `lib/ApexUI/Widgets/TreeView.cs`

```csharp
// VirtualList of hierarchical items: indent per depth (theme TreeIndent), expand arrow, multi-select, drag to move.
TreeView<T>(Func<T, IReadOnlyList<T>> childrenOf, IEqualityComparer<T>? comparer = null)   // comparer: selection and expansion
TreeView<T> WithRoots(IReadOnlyList<T>) / WithTemplate(Func<T, Widget> content) / WithRowHeight / WithReverseChildren / WithExpandByDefault / WithDrag
void Refresh()   // re-reads the items; rows rebuilt only when visible items or depths changed
bool ReverseChildren, ExpandByDefault, AllowDrag, IsDragging;  IReadOnlyList<T> VisibleItems;  int IndexOf(T);  void ScrollIntoView(T)
bool IsExpanded(T);  void SetExpanded(T, bool)
bool IsSelected(T);  void Select(T);  void SetSelection(IReadOnlyList<T>);  void ClearSelection();  void GetSelection(List<T>);  int SelectionCount
event Action? SelectionChanged
Func<IReadOnlyList<T>, TreeDrop<T>, bool>? CanDrop;  event Action<IReadOnlyList<T>, TreeDrop<T>>? Dropped
readonly record struct TreeDrop<T>(T? Parent, int Index, bool Into)   // Index in accessor order, before the items leave
```

### `MenuButton` · `lib/ApexUI/Widgets/MenuButton.cs`

```csharp
MenuButton(Widget face) / MenuButton(string text)   // ghost button + chevron; click, Space, Enter, Down open the menu below
MenuButton AddItem(label, action, enabled = true) / AddCheckItem(label, Bindable<bool>, closeOnClick = false) / AddSeparator() / AddHeader(text)
bool IsOpen;  void Open(), Close();  Widget Face
```

### `EditableLabel`, `NumberField` · `lib/ApexUI/Widgets/`

```csharp
EditableLabel(string text = "")   // double-click or BeginEdit(); Enter/blur commits, Escape cancels; blank/unchanged not committed
string Text; Label Label; bool IsEditing; event Action<string>? TextCommitted; EditableLabel OnCommit(Action<string>)

NumberField(string caption = "", float value = 0)   // drag caption: Step per px (Shift ×10); type + Enter/blur commits
float Value, Min, Max, Step; string Format = "0.##"; string Caption; bool IsScrubbing
event Action<float>? ValueChanged;   // every change
event Action<float>? EditCompleted;  // once per finished scrub or typed edit that changed the value
NumberField WithRange / WithStep / WithFormat / WithValue / OnChange / OnEditCompleted / Bind(Bindable<float>)
IReadOnlyList<string> Units; string Unit; event Action<string>? UnitChanged   // typed "50%" switches unit; unit label click cycles
Func<float, string, string, float>? ConvertUnit   // (value, from, to), used by the unit label
bool IsMixed; string MixedText = "Mixed"          // shows MixedText instead of the number; a user edit clears it
NumberField WithUnits(params string[]) / WithUnitConversion / OnUnitChange
```

### `TextArea` · `lib/ApexUI/Widgets/TextArea.cs`

```csharp
TextArea(string placeholder = "")   // multi-line; Value uses '\n'; MinLines..MaxLines tall (3, 10), scrolls past that; no wrapping
string Value, Placeholder; int MinLines, MaxLines; int CaretIndex, SelectionStart, SelectionEnd
event Action<string>? ValueChanged, EditCompleted   // EditCompleted: Ctrl+Enter or focus left, after a change
void SelectAll(); void Select(int start, int end)
TextArea WithPlaceholder / WithValue / WithLines(min, max) / OnChange / OnEditCompleted
```

### `ColorPicker`, `ColorSwatch`, `Toast` · `lib/ApexUI/Widgets/`

```csharp
ColorPicker(SKColor? color = null)   // SV square, hue and alpha strips, hex field + eyedropper, R G B A fields, swatch rows; ColorAreaSize wide
SKColor Color; bool ShowAlpha; event Action<SKColor>? ColorChanged, EditCompleted   // EditCompleted once per finished drag, typed value, swatch or pick
ColorPicker AddSwatches(string title, ObservableList<SKColor> colors)   // host-fed row, hidden while empty
void StartEyedropper(); bool IsPickingPixel   // button hidden when !host.CanPickPixels
static string ToHex(SKColor)                     // #RRGGBB, or #RRGGBBAA when not opaque
static bool   TryParseHex(string, out SKColor)   // RRGGBB or RRGGBBAA, # optional

ColorSwatch(SKColor color)   // SwatchSize square; click / Space / Enter opens a ColorPicker popup below it
SKColor Color; bool ShowAlpha = true, IsReadOnly, IsOpen; void Open(), Close(); ColorPicker Picker   // created on first use
event Action<SKColor>? ColorChanged, EditCompleted;  event Action? Opened, Closed;  WithAlpha(bool) / AsReadOnly() / OnChange / OnEditCompleted

GradientBar(params ColorStop[] stops)   // strip + stop handles: click adds, drag moves, drag off / Delete removes (≥ MinStops = 2)
readonly record struct ColorStop(float Offset, SKColor Color)   // stops keep their index whatever their offsets
IReadOnlyList<ColorStop> Stops; int SelectedIndex; ColorStop SelectedStop; void SetStops(list) (silent), SetStopColor(i, c), SetStopOffset(i, t); bool RemoveStop(i)
event Action? StopsChanged, EditCompleted; event Action<int>? SelectionChanged; static SKColor ColorAt(stops, offset)

DirectionPicker()   // sphere lit from the direction (diffuse + highlight); drag: azimuth = angle around the centre (deg, clockwise from +x), elevation = distance from the rim (0..90)
float Azimuth, Elevation; void SetDirection(az, el) (silent); (float, float) DirectionAt(x, y); const KeyStep = 5 (arrow keys)
event Action<float, float>? DirectionChanged, EditCompleted   // EditCompleted once per changing drag or key step
DirectionPicker WithDirection / OnChange / OnCommit   // tokens SphereLit*, SphereShade*, DirectionPickerSize

Toast : Overlay   // bottom center, never hit-testable; a new Show replaces the message and restarts the timer
TimeSpan Duration = 2.5 s; string Message; void Show(UiHost host, string message); void Hide()
```

### `Overlay` · `lib/ApexUI/Core/Overlay.cs`

```csharp
Widget? Content; Widget? Anchor; OverlayAnchor AnchorEdge (BelowAnchor | AboveAnchor | RightOfAnchor | LeftOfAnchor); bool MatchAnchorWidth
float PositionX, PositionY; HAlign ContentHAlign; VAlign ContentVAlign   // without an anchor
bool IsModal (backdrop Scrim); bool DismissOnClickOutside = true; event Action? Closed
bool ClickThrough   // non-modal: presses outside Content reach the widgets below; with DismissOnClickOutside they also close it
Func<Widget?, bool>? KeepOpenOnPress   // ClickThrough: true keeps it open for a press on that widget
protected virtual Rect PlacementArea(Rect contentArea)   // where Content may go; default all of UiHost.ContentArea
void Open(UiHost host) / Open(Widget anchor, OverlayAnchor edge = BelowAnchor); void Close(); void Detach()
```

### `Dropdown<T>` — live collection overloads

```csharp
Dropdown<T> WithItems(ObservableList<T> source, Func<T, string> labelOf)
Dropdown<T> WithItems(ObservableList<T> source)   // uses ToString()
```

---

## TODO

- **Animation primitives** — add a simple `Lerp`-based value animator driven by `UiHost.RequestAnimationFrame` for smooth hover/press transitions
