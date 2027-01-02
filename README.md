<p align="center">
  <img src="src/Gallery/res/ApexIcon.svg" width="84" height="84" alt="ApexUI logo" />
</p>

<h1 align="center">ApexUI</h1>

<p align="center">
  <strong>A minimal, pure-C# UI framework for Desktop and WebAssembly.</strong><br/>
  No XAML, no markup languages, no code generators. Clone the repo and build with plain C# and SkiaSharp.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white" alt="C# 14" />
  <img src="https://img.shields.io/badge/Renderer-SkiaSharp%20%28OpenGL%20%2F%20WebGL2%29-0F766E" alt="SkiaSharp OpenGL / WebGL2" />
  <img src="https://img.shields.io/badge/License-MIT-blue" alt="MIT License" />
</p>

<p align="center">
  <img src="docs/screenshots/layout-dark.png" alt="ApexUI Workspace Panels & Inspector (Dark Theme)" width="860" />
</p>

---

## Gallery Showcase

Run `dotnet run --project src/Gallery` (Desktop) or `dotnet run --project src/Gallery.Web` (WebAssembly) to explore every widget, layout, theme, and interaction live.

| Controls (Default Light) | Graphics & Viewport (Space Dark) |
| :---: | :---: |
| <img src="docs/screenshots/controls-light.png" alt="Controls tab in Default Light theme" /> | <img src="docs/screenshots/graphics-dark.png" alt="Graphics & Viewport tab in Space Dark theme" /> |
| **Inputs & Validation (Forest Light)** | **Data Views & Trees (Default Light)** |
| <img src="docs/screenshots/inputs-light.png" alt="Inputs tab in Forest Light theme" /> | <img src="docs/screenshots/data-light.png" alt="Data tab in Default Light theme" /> |
| **Workspace Panels (Default Dark)** | **Toolbars, KeyHints & Commands (Default Dark)** |
| <img src="docs/screenshots/layout-dark.png" alt="Layout & Workspace Panels tab in Default Dark theme" /> | <img src="docs/screenshots/system-dark.png" alt="System tab in Default Dark theme" /> |

---

## Why ApexUI

Most C# UI frameworks require a project wizard, a designer, XAML files, or a black-box package you can't easily inspect. ApexUI is the opposite:

- **Zero setup:** clone, open, run. `dotnet run --project src/Gallery` is all you need.
- **Readable, hackable core:** `lib/ApexUI/` (platform-neutral), `lib/ApexUI.Desktop/` (Silk.NET + OpenGL), and `lib/ApexUI.Web/` (WebAssembly + WebGL2 / 2D Canvas).
- **Pure C#:** no XAML, no markup, no DSL, no source generators. Your UI is just C# code.
- **Built for real tools:** pan/zoom `Viewport`, collapsible `SplitPanel` workspaces, scrubbable `NumberField` with units, `ColorPicker` with eyedropper, `GradientBar`, `DirectionPicker`, `TreeView`, `ReorderList`, `FoldList`, `CommandManager`, and no redraws while idle.

---

## Quick start

```bash
git clone https://github.com/Allasstar/ApexUI.git
cd ApexUI

# Desktop Gallery (Silk.NET + OpenGL)
dotnet run --project src/Gallery

# WebAssembly Gallery (Browser + WebGL2)
dotnet run --project src/Gallery.Web
```

Or use the launcher, which also covers Android, iOS and packaging. Without arguments it opens a menu; on Windows start `dev.cmd`, on macOS double-click `dev.command`.

```bash
./dev.sh phone             # desktop Gallery in a phone-sized window
./dev.sh setup android     # install the .NET workload, Android SDK and JDK
./dev.sh android           # run on a connected device or an emulator
./dev.sh ios               # run in the iOS Simulator (macOS with Xcode)
./dev.sh package android   # .apk and .aab in publish/
./dev.sh help
```

To use ApexUI in your own app, reference the backend you need (each brings in the platform-neutral `ApexUI` core library):

```xml
<!-- Desktop -->
<ProjectReference Include="path/to/ApexUI/lib/ApexUI.Desktop/ApexUI.Desktop.csproj" />

<!-- WebAssembly -->
<ProjectReference Include="path/to/ApexUI/lib/ApexUI.Web/ApexUI.Web.csproj" />

<!-- Android (net10.0-android) and iOS (net10.0-ios) -->
<ProjectReference Include="path/to/ApexUI/lib/ApexUI.Android/ApexUI.Android.csproj" />
<ProjectReference Include="path/to/ApexUI/lib/ApexUI.iOS/ApexUI.iOS.csproj" />
```

---

## Host and platform

An app is a `UiHost` (widget tree, layout, drawing, input routing, overlays, focus, theme) running on an `IPlatform` backend (window/canvas, GPU surface, raw input, clipboard, cursor, timers, file dialogs).

```csharp
// Program.cs (Desktop)
using ApexUI.Core;
using ApexUI.Desktop;

var example  = new MyWidget();
var platform = new DesktopPlatform("My App", 900, 700)
    .WithIcon("res/icon.svg");     // .svg, .ico or raster; call before Run()

new UiHost(platform)
    .BindUiScale(example.Scale)    // Bindable<float>: 0.1 to 10
    .BindDarkMode(example.Dark)    // Bindable<bool>: true = dark
    .BindTheme(example.Preset)     // Bindable<string>: theme name from host.Themes
    .BindFontFamily(example.Font)  // Bindable<string>: overrides the theme's font family
    .Run(example);
```

Each `Bind*` method wires a `Bindable<T>` to the matching host property, so changing the bindable at runtime updates the app instantly. All methods return `this` for chaining.

Inside a widget, `Host` is the `UiHost` showing it (`null` until attached). Dialogs and overlays use it to open in the right window: `dialog.Show(Host!)`, `overlay.Open(Host!)`. `Host.Platform` exposes clipboard, cursor, timers, file dialogs, and window title.

### Phones

On Android and iOS the system starts the app, so the host is created in `Launch`:

```csharp
// Android
[Activity(MainLauncher = true, Exported = true, Theme = "@android:style/Theme.Material.Light.NoActionBar",
          ConfigurationChanges = HandledChanges, WindowSoftInputMode = SoftInput.AdjustResize)]
public class MainActivity : ApexActivity
{
    protected override void Launch(AndroidPlatform platform) => new UiHost(platform).Run(new MyWidget());
}

// iOS, named in Info.plist (see src/Gallery.iOS)
[Register("SceneDelegate")]
public class SceneDelegate : ApexSceneDelegate
{
    protected override void Launch(IosPlatform platform) => new UiHost(platform).Run(new MyWidget());
}
```

Fingers click, drag, scroll with momentum and pinch-zoom the same widgets a mouse uses; holding one still is a right click. The host keeps the app clear of the notch and system bars, scrolls the focused field above the keyboard, and uses larger controls (`TouchSizes`). `BackRequested` reports the Android Back button. Saving files and picking folders are not available on phones yet.

### Adaptive UI

```csharp
// Another layout per window width: Compact (< 600), Medium, Expanded (840+). Shared widgets keep their state.
new Adaptive(size => size == WindowClass.Compact ? BuildPhone() : BuildDesktop())

// A row that becomes a column when it gets less than 480
new Row(preview, settings).WithStackBelow(480)

// A value per width
int columns = Host!.WindowClass.Select(compact: 1, medium: 2, expanded: 4);

// Platform checks, for system features
if (AppPlatform.IsMobile) HideExportButton();
switch (AppPlatform.Kind) { case PlatformKind.Android: /* ... */ break; }
```

### Widget lifecycle

A widget is *attached* while it is in a tree shown by a `UiHost` (the root or an open overlay). Adding it calls `OnAttached(host)` on it and its descendants; removing it calls `OnDetached()`. Moving a widget within the same window does neither.

- `Bind(...)` methods subscribe through `Observe(...)`, so a detached widget is no longer referenced by its `Bindable<T>`. Re-attaching re-subscribes and syncs the latest value.
- `Image` disposes its decoded image on detach. Call `KeepOnDetach()` if you plan to remove an image and add it back later.
- `Label` caches its text as Skia text blobs while attached and frees them on detach.
- A closed overlay (dialog, dropdown menu) stays attached so it reopens with its state. `Overlay.Detach()` releases it; `Dropdown` and `Tooltip` do that automatically when removed.

---

## Building widgets

Subclass `Widget` and override the three passes:

```csharp
public class MyWidget : Widget
{
    protected override Size MeasureCore(Size available)  => new(200, 40);
    protected override void ArrangeCore(Rect finalRect)  { /* position children */ }
    protected override void DrawCore(DrawContext ctx)    { /* custom drawing */ }
}
```

The UI tree is plain C#, with no designer and no markup:

```csharp
public class CounterExample : Widget
{
    public CounterExample()
    {
        int count = 0;
        var label = new Label { Text = "Count: 0", FontSize = 32f, Bold = true };

        AddChild(new PaddingBox(
            new Column(
                label,
                new Row(
                    new Button("+").OnPress(() => label.Text = $"Count: {++count}"),
                    new Button("-").WithVariant(ButtonVariant.Secondary)
                                  .OnPress(() => label.Text = $"Count: {--count}")
                ).WithSpacing(8f)
            ).WithSpacing(16f),
            new Thickness(32f)
        ));
    }
}
```

Custom properties use `set => SetLayoutProperty(ref field, value);` when they affect size or position, or `SetRenderProperty(...)` when they only affect appearance. Both skip unchanged values and schedule a frame; an idle window renders zero frames.

---

## Input, focus & commands

Every widget shares the same event model. Subscribing adds to a widget's behavior without replacing it:

```csharp
button.Click            += e => Save();
canvas.PointerMoved     += e => Hover(e.X, e.Y);        // X/Y in the widget's layout space
panel.KeyDown           += e => { if (e.Ctrl && e.Key == Key.Z) { Undo(); e.Handled = true; } };
host.UnhandledKeyDown   += e => RunShortcut(e);         // keys no widget handled
host.UnhandledKeyUp     += e => EndHeldMode(e);         // releases no widget handled
```

- Pointer, wheel, key, text, and file-drop events **bubble** from the target widget to the root until a handler sets `e.Handled = true`.
- A press **captures** the pointer until release; `CapturePointer()` / `ReleasePointerCapture()` manage explicit drags.
- **Hover** covers the full ancestor chain (`IsHovered`, `PointerEntered`, `PointerExited`).
- **Focus**: set `Focusable = true`. Tab / Shift+Tab navigate in tree order (skipping hidden/disabled widgets and staying inside modal overlays). Focus rings appear only for keyboard focus.
- **`CommandManager`**: register named commands with cross-platform gestures (`"Mod+Shift+Z"`, `"R"`, `"Equal"`), bind them to buttons with `.WithCommand(cmd)`, and let them automatically suspend while editing text or inside a modal dialog.

---

## Widgets

### Controls & Display

| Widget | Description |
|--------|-------------|
| `Label` | Text with semantic `TextRole` (`Title`, `Heading`, `Subheading`, `Body`, `Small`), bold, wrapping, and theme-aware `ColorSource` |
| `Button` | Variants: `Primary`, `Secondary`, `Ghost`; supports `.WithCommand(cmd)` |
| `Icon` | Vector icon from SVG path data (24-unit viewBox by default), filled or stroked |
| `IconButton` | Borderless icon button with latched `IsSelected` state and command binding |
| `ButtonGroup` | Groups related buttons/controls on a single rounded surface (horizontal or vertical) |
| `ToggleGroup<T>` | Segmented single-choice control with text or icon options (horizontal or vertical) |
| `Checkbox` / `Toggle` | Boolean controls with optional labels and two-way `Bindable<bool>` binding |
| `RadioGroup<T>` | Mutually exclusive option set (vertical or horizontal) |
| `ProgressBar` | Filled progress track (`Primary`, `Success`, `Warning`, `Danger`) |
| `Separator` | 1 px horizontal or vertical divider line |
| `KeyHint` | Key/mouse badge + description, reactive to `UiHost.ModifiersChanged` |

### Inputs & Pickers

| Widget | Description |
|--------|-------------|
| `TextInput` | Single-line text with placeholder, password masking, numeric/character filters, and live validation |
| `TextArea` | Multi-line text editor with `MinLines`/`MaxLines` auto-sizing and scrolling |
| `EditableLabel` | Label that switches to an inline text field on double-click |
| `Slider` | Continuous or stepped float/int track with two-way binding |
| `NumberInput` | `[−] [input] [+]` stepper with min/max, step, and format string |
| `NumberField` | Scrubbable caption + numeric input (`Shift` ×10), unit cycling/conversion, and `IsMixed` state |
| `Dropdown<T>` | Popup selector with optional search filter (`WithSearch`), custom item previews (`WithPreview`), and live `ObservableList<T>` binding |
| `SwatchGrid<T>` | Responsive uniform grid of visual tiles/presets with keyboard navigation |
| `ResetHook` | Right-click any control, its `.For(control)` label, or a section header to reset to default |

### Data & Inspector Views

| Widget | Description |
|--------|-------------|
| `VirtualList<T>` | Virtualized scrolling list that builds only visible rows; binds to `IReadOnlyList<T>` or `ObservableList<T>` |
| `ListView<T>` | `VirtualList<T>` with selection, keyboard navigation, and drag reordering |
| `TreeView<T>` | Virtualized hierarchy with expand/collapse, multi-select, and drag-and-drop into folders |
| `ReorderList` | Variable-height inspector stack with drag grip (and `Alt+Up/Down`), visibility eye, fold chevron, and remove button |
| `FoldList` | Multi-open collapsible rows with Expand/Collapse all, row cap (`Show all`), hover tracking, and code highlighting |
| `Section` / `SubSection` | Collapsible titled inspector sections with header accent strip |
| `PropertyRow` / `PropertyStack` | Aligned label + field inspector rows |
| `IconTabRail` | Vertical icon tab strip with optional notification dots |

### Graphics & Media

| Widget | Description |
|--------|-------------|
| `Viewport` | Pan & zoom camera with custom `DrawContent` in content space, hosted interactive widgets, wheel zoom, drag pan, and `Fit` |
| `ColorSwatch` | Clickable color square (checkerboard alpha) opening a popup `ColorPicker` |
| `ColorPicker` | SV square, hue & alpha strips, hex + RGBA fields, swatch rows, and window eyedropper (`PickPixel`) |
| `GradientBar` | Multi-stop gradient editor: click to add stops, drag to move, drag off or `Delete` to remove |
| `DirectionPicker` | Interactive lit sphere for azimuth & elevation with keyboard stepping |
| `Image` | Raster (PNG/JPG) and SVG with GPU mipmap caching, `Stretch` modes, pixel-art smoothing toggle, and **9-Slice** (`Stretch` / `Tile`) |

### Navigation & Overlays

| Widget | Description |
|--------|-------------|
| `Tabs` | Tabbed container (`Top` / `Bottom` / `Left` / `Right`) with scrollable tab bar |
| `Scroll` | Scrollable container (`Vertical`, `Horizontal`, `Both`) |
| `Dialog` | Modal dialog (`Alert`, `Confirm`, or custom content & buttons) with Enter/Escape shortcuts |
| `ContextMenu` | Right-click menu with headers, check items, separators, and disabled items |
| `MenuButton` | Button + chevron opening a dropdown menu (supports text or icon face and latched `IsSelected`) |
| `Tooltip` | Hover-delay popup with configurable placement and mutable text |
| `Toast` | Non-interactive auto-hiding notification at the bottom or top edge |
| `Overlay` | Low-level floating layer for custom modal dialogs and anchored popups |

---

## Layout panels

| Panel | Description |
|-------|-------------|
| `Column` / `Row` | Vertical or horizontal line of children with `Spacing` / `SpacingSource`; `Grow > 0` shares leftover space |
| `Spacer` | Flexible empty space that pushes siblings apart |
| `Stack` | Overlapping layers; the last child is on top and each child respects its own `HAlign`/`VAlign` |
| `PaddingBox` | Convenience wrapper for adding padding/background around a child (every widget also has `Padding`) |
| `Wrap` | Flows children left to right, wrapping to a new line on overflow |
| `Grid` | Columns and rows sized `Auto`, `Fixed(px)`, or `Star(factor)`, with `colSpan`/`rowSpan` |
| `Canvas` | Explicit coordinates or anchored `RectSlot` (parent `Anchor`, child `Pivot`, per-axis `Custom`/`Fill`/`Wrap`, `Insets`) |
| `SplitPanel` | Two panes with a draggable, collapsible divider and min/max size constraints |
| `Adaptive` | Different content per window width (`WindowClass`); widgets shared between variants keep their state |

Every widget also supports `Margin`, `Padding`, `Width`/`Height`, `Min…`/`Max…`, `HAlign`/`VAlign`, and `AspectRatio`. Layout is cached per branch.

---

## Two-way binding

`Bindable<T>` connects any two controls without glue code:

```csharp
var volume = new Bindable<float>(0.5f);

new Slider().WithMin(0f).WithMax(1f).Bind(volume);
new TextInput { Width = 72f }.AsFloat().BindFloat(volume, "F2");
```

Changing either widget updates the other. Same-value writes are no-ops, so updates never loop. Widgets also expose standard events (`ValueChanged`, `CheckedChanged`, `SelectionChanged`, `Submitted`, `Pressed`, `Closed`) that work alongside bindings.

---

## Theming & UI scaling

Every `UiHost` owns a `ThemeRegistry` (`host.Themes`) with five built-in themes (each with light and dark variants):

| Name | Palette |
|------|---------|
| `BuiltInThemes.Default` | Clean blue, the framework default |
| `BuiltInThemes.Contrast` | High-contrast black/white |
| `BuiltInThemes.Forest` | Warm cream surfaces, deep green accent |
| `BuiltInThemes.Desert` | Sandy warmth, terracotta primary |
| `BuiltInThemes.Space` | Soft lavender / deep cosmic dark |

```csharp
var host = new UiHost(platform);
host.Themes.Register("Neon",
    new Theme { Background = new(10, 10, 10), Primary = new(0, 255, 153) },
    BuiltInThemes.SpaceDark with { Primary = new(0, 255, 153) });
```

`Theme` is an immutable record (`Theme.Dark with { Primary = ... }`), and all built-in widgets derive their colors, typography, radii, paddings, and control sizes from theme tokens. Layout and drawing run in logical units scaled once by `DpiScale × UiScale`, keeping text and shapes sharp on HiDPI / Retina displays and at any zoom factor (`0.1× – 10×`).

---

## Custom drawing

Override `DrawCore(DrawContext ctx)` to draw custom visuals with zero per-frame Skia allocations:

```csharp
protected override void DrawCore(DrawContext ctx)
{
    var t = ctx.Theme;
    ctx.FillRoundRect(LayoutBounds, cornerRadius: 8f, t.Surface);
    ctx.StrokeRoundRect(LayoutBounds, cornerRadius: 8f, t.Border, thickness: 1f);
    ctx.DrawText("Custom Widget", ContentBounds, t.OnSurface, t.FontSizeBody, bold: true);
}
```

`DrawContext` provides cached-paint helpers for rectangles, rounded rectangles, checkerboards, circles, ovals, lines, triangles, paths, dashed paths, shadows, chevrons, checkmarks, crosses, images, 9-slice images, SVGs, clipping (`using (ctx.PushClip(...))`), and text.

---

## Project structure

```
ApexUI.sln                ← core, desktop, web, tests
ApexUI.Mobile.sln         ← Android and iOS (need the android / ios workloads)
dev.sh, dev.cmd, dev.command ← launcher: run, build, package, test, setup
Directory.Build.props     ← shared settings (net10.0, nullable, warnings as errors)
ARCHITECTURE.md           ← internals & design notes
UPDATE.md                 ← changelog, including API breaks
docs/screenshots/         ← Gallery screenshots for README
lib/                      ← library projects only
  ApexUI/                 ← platform-neutral framework (SkiaSharp only)
    Core/                 ← Widget, UiHost, IPlatform, Theme, Bindable, DrawContext, CommandManager
    Layout/               ← Column, Row, Stack, PaddingBox, Wrap, Grid, Canvas, SplitPanel, Spacer, Adaptive
    Widgets/              ← all built-in widgets
    Extensions/           ← SKColor helpers
  ApexUI.Desktop/         ← desktop backend (Silk.NET window, OpenGL surface, native dialogs)
  ApexUI.Web/             ← WebAssembly backend (WebGL2 + 2D Canvas fallback, browser input & clipboard)
  ApexUI.Android/         ← Android backend (OpenGL ES, activity, keyboard)
  ApexUI.iOS/             ← iOS backend (Metal, scene delegate, keyboard)
src/                      ← apps and examples using ApexUI
  Gallery/                ← desktop demo app showcasing every widget
    Examples/             ← 10 pages (Counter, Controls, Inputs, Layout, Adaptive, Data, Graphics, Overlays, System, Settings)
  Gallery.Web/            ← WebAssembly demo app sharing the same Gallery examples
  Gallery.Android/        ← the same on Android
  Gallery.iOS/            ← the same on iOS
tests/ApexUI.Tests/       ← xUnit tests (560+ headless tests, no window needed)
```

---

## Testing

```bash
dotnet test
```

Layout tests call `Measure` / `Arrange` directly. Input, focus, and render-loop tests run a real `UiHost` on `TestPlatform`, sending pointer/key events, advancing timers, and verifying zero-frame idle behavior across every Gallery tab.

---

## Distribution

`./dev.sh package <target>` puts a Release build in `publish/`: `windows`, `linux`, `macos` (`.app`), `web` (static site), `android` (`.apk`, `.aab`), `ios` (`.ipa`, needs a signing certificate). The Android files are signed with the debug key; Google Play needs your own.

The desktop Gallery also includes self-contained publish profiles in `src/Gallery/Gallery.csproj`:

| Profile | Command | Output | Size |
|---------|---------|--------|------|
| **Full** (default) | `dotnet publish src/Gallery` | `src/Gallery/bin/Publish/Full/` | ~100 MB |
| **SingleFile** | `dotnet publish src/Gallery -p:BuildProfile=SingleFile` | `src/Gallery/bin/Publish/SingleFile/` | ~100 MB (one exe) |
| **MinSize** | `dotnet publish src/Gallery -p:BuildProfile=MinSize` | `src/Gallery/bin/Publish/MinSize/` | ~20–40 MB (one exe) |

---

## Tech stack

- [SkiaSharp](https://github.com/mono/SkiaSharp): 2D GPU rendering (OpenGL, OpenGL ES, WebGL2, Metal)
- [Silk.NET](https://github.com/dotnet/Silk.NET): cross-platform desktop windowing & input (GLFW)
- .NET 10 / C# 14 (Desktop, WebAssembly, Android & iOS)

## License

MIT. See [LICENSE](LICENSE).
