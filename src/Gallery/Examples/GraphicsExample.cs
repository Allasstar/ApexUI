namespace ApexUI.Gallery.Examples;

/// Demonstrates graphics & creative-tool widgets: Viewport (pan/zoom + hairline grid + hosted widgets),
/// CurveGraph (interactive 2D Bezier spline editor), NodeGraph (pan/zoom visual node graph),
/// ColorSwatch, ColorPicker (with eyedropper and swatch rows),
/// GradientBar, DirectionPicker, and Image (raster, SVG, pixel art, 9-slice, and system file drop).
public class GraphicsExample : Widget
{
    private static readonly Rect ViewportContentArea = new(0f, 0f, 260f, 300f);

    public GraphicsExample()
    {
        // ── File drop target ──────────────────────────────────────────────────
        var dropped    = Image.FromBitmap(CreatePixelBitmap()).WithSize(160, 120);
        var dropStatus = new Label
        {
            Text        = "Drop image files anywhere on this tab",
            Role        = TextRole.Small,
            ColorSource = t => t.OnSurfaceMuted,
        };
        FilesDropped += e =>
        {
            dropStatus.Text = $"{e.Paths.Count} file(s): {string.Join(", ", e.Paths.Select(Path.GetFileName))}";
            foreach (var path in e.Paths)
            {
                using var bitmap = SKBitmap.Decode(path);
                if (bitmap is null) continue;
                dropped.SetBitmap(bitmap);
                break;
            }
            e.Handled = true;
        };

        AddChild(new PaddingBox(
            new Column(

                // ── Viewport ──────────────────────────────────────────────────
                new Label { Text = "Viewport — Pan & Zoom Canvas", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildViewportSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Ruler ─────────────────────────────────────────────────────
                new Label { Text = "Ruler — Synced Coordinate Strips & Drag-Out", Bold = true, Role = TextRole.Heading, WordWrap = true },
                MakeCard(BuildRulerSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── CurveGraph ────────────────────────────────────────────────
                new Label { Text = "CurveGraph — Easing & Keyframe Splines", Bold = true, Role = TextRole.Heading, WordWrap = true },
                MakeCard(BuildCurveGraphSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── NodeGraph ─────────────────────────────────────────────────
                new Label { Text = "NodeGraph — Interactive Node & Wire Canvas", Bold = true, Role = TextRole.Heading, WordWrap = true },
                MakeCard(BuildNodeGraphSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── ColorSwatch & ColorPicker ─────────────────────────────────
                new Label { Text = "ColorSwatch & ColorPicker", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildColorSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── GradientBar ───────────────────────────────────────────────
                new Label { Text = "GradientBar", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildGradientSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── DirectionPicker ───────────────────────────────────────────
                new Label { Text = "DirectionPicker", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildDirectionSection()),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Images, 9-Slice & File Drop ───────────────────────────────
                new Label { Text = "Images, 9-Slice & File Drop", Bold = true, Role = TextRole.Heading },
                MakeCard(BuildImageSection(dropped, dropStatus))

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    // ── Viewport ──────────────────────────────────────────────────────────────

    private static Widget BuildViewportSection()
    {
        var zoomLabel = new Label { Text = "Zoom 100%", VAlign = VAlign.Center };
        var clicks    = new Label { Text = "Button clicks: 0", VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted };
        int count     = 0;

        var button = new Button("Click me, zoomed");
        button.Pressed += () => clicks.Text = $"Button clicks: {++count}";

        var content = new Canvas()
            .Add(MakeTile("A", new SKColor(0x33, 0x6B, 0xE6)), 0, 0, 120, 120)
            .Add(MakeTile("B", new SKColor(0x4C, 0xAF, 0x50)), 140, 0, 120, 120)
            .Add(MakeTile("C", new SKColor(0xF4, 0x43, 0x36)), 0, 140, 120, 120)
            .Add(button, 140, 180)
            .Add(new Label { Text = "Wheel zooms around pointer; drag pans.", Role = TextRole.Small }, 0, 280);

        var view = new GridView(content)
        {
            Height           = 340f,
            BackgroundSource = t => t.Background,
            CornerRadius     = 8f,
            PanButtons       = PointerButtons.Left | PointerButtons.Middle | PointerButtons.Right,
        }.WithZoomRange(0.25f, 8f);
        view.ViewChanged += () => zoomLabel.Text = $"Zoom {view.Zoom * 100f:0}%";
        view.Fit(ViewportContentArea, 16f);

        return new Column(
            new Label
            {
                Text     = "Hairline grid drawn in content space stays 1 device pixel wide at any zoom. Hosted widgets redraw via transform without re-layout and still receive clicks.",
                WordWrap = true,
            },
            new Wrap(
                new Button("Zoom out", () => view.ZoomAtCenter(1f / 1.25f)).WithVariant(ButtonVariant.Secondary),
                new Button("Zoom in",  () => view.ZoomAtCenter(1.25f)).WithVariant(ButtonVariant.Secondary),
                new Button("Fit",      () => view.Fit(ViewportContentArea, 16f)),
                zoomLabel,
                clicks
            ).WithSpacing(10f, 8f),
            view
        ).WithSpacing(10f);
    }

    private static Widget MakeTile(string text, SKColor color)
        => new Label
        {
            Text         = text,
            FontSize     = 40f,
            Bold         = true,
            Color        = SKColors.White,
            Background   = color,
            CornerRadius = 8f,
            Padding      = new Thickness(44f, 32f),
        };

    private sealed class GridView(Widget content) : Viewport(content)
    {
        private const float Step   = 20f;
        private const float Extent = 1000f;

        private SKPath? _frame;

        protected override void DrawContent(DrawContext ctx)
        {
            var color = ctx.Theme.BorderSubtle;
            for (float v = -Extent; v <= Extent; v += Step)
            {
                ctx.DrawLine(v, -Extent, v, Extent, color, 0f, SKStrokeCap.Butt);
                ctx.DrawLine(-Extent, v, Extent, v, color, 0f, SKStrokeCap.Butt);
            }

            _frame ??= MakeFrame();
            ctx.StrokeDashedPath(_frame, ctx.Theme.Primary, 0f, 6f / Zoom, 4f / Zoom);
        }

        protected override void OnDetached()
        {
            _frame?.Dispose();
            _frame = null;
        }

        private static SKPath MakeFrame()
        {
            using var builder = new SKPathBuilder();
            builder.AddRect(new SKRect(
                ViewportContentArea.X - 8f, ViewportContentArea.Y - 8f,
                ViewportContentArea.Right + 8f, ViewportContentArea.Bottom + 8f));
            return builder.Detach();
        }
    }

    // ── CurveGraph ────────────────────────────────────────────────────────────

    private static Widget BuildCurveGraphSection()
    {
        var pointsA = new List<CurvePoint>
        {
            new(0f, 10f, CurveInterpolation.EaseInOut, 0.42f, 0f, 0.58f, 1f),
            new(20f, 85f, CurveInterpolation.CubicBezier, 0.25f, 0.9f, 0.75f, 0.1f),
            new(45f, 35f, CurveInterpolation.Back, 0.34f, 1.56f, 0.64f, 1f),
            new(60f, 95f, CurveInterpolation.Linear),
        };
        var pointsB = new List<CurvePoint>
        {
            new(0f, 60f, CurveInterpolation.Bounce),
            new(30f, 15f, CurveInterpolation.Hold),
            new(50f, 70f, CurveInterpolation.Linear),
        };

        var series = new List<CurveSeries>
        {
            new() { Id = 1, Label = "Position X", Color = new SKColor(0x60, 0xA5, 0xFA), Points = pointsA },
            new() { Id = 2, Label = "Scale Y", Color = new SKColor(0x34, 0xD3, 0x99), Points = pointsB },
        };

        var status = new Label
        {
            Text = "Select a point to show tangent handles. Drag points or handles, click presets, wheel to zoom, right/middle-drag to pan.",
            Role = TextRole.Small,
            ColorSource = t => t.OnSurfaceMuted,
            WordWrap = true,
        };

        var graph = new CurveGraph
        {
            Height = 240f,
            MinTime = 0f,
            MaxTime = 60f,
        };
        graph.SetSeries(series);
        graph.FitView();
        graph.SelectPoint(new CurvePointId(1, 0));

        List<CurvePoint>? PointsFor(int seriesId) => seriesId == 1 ? pointsA : seriesId == 2 ? pointsB : null;

        graph.PointsMoved += moves =>
        {
            foreach (CurvePointMove m in moves)
            {
                List<CurvePoint>? list = PointsFor(m.SeriesId);
                if (list is null || m.PointIndex < 0 || m.PointIndex >= list.Count) continue;
                list[m.PointIndex] = list[m.PointIndex] with { Time = m.ToTime, Value = m.ToValue };
                list.Sort((a, b) => a.Time.CompareTo(b.Time));
            }

            graph.SetSeries(series);
            status.Text = $"Moved {moves.Count} point(s)";
        };

        graph.TangentChanged += change =>
        {
            List<CurvePoint>? list = PointsFor(change.SeriesId);
            if (list is null || change.LeftPointIndex < 0 || change.LeftPointIndex + 1 >= list.Count) return;
            list[change.LeftPointIndex] = list[change.LeftPointIndex] with
            {
                Interpolation = CurveInterpolation.CubicBezier,
                HandleOutX = change.HandleOutX,
                HandleOutY = change.HandleOutY,
            };
            list[change.LeftPointIndex + 1] = list[change.LeftPointIndex + 1] with
            {
                HandleInX = change.HandleInX,
                HandleInY = change.HandleInY,
            };
            graph.SetSeries(series);
            status.Text = $"Tangent ({change.HandleOutX:0.00}, {change.HandleOutY:0.00}) -> ({change.HandleInX:0.00}, {change.HandleInY:0.00})";
        };

        graph.PresetSelected += interp =>
        {
            (float outX, float outY, float inX, float inY) = CurvePoint.PresetHandles(interp);
            foreach (CurvePointId id in graph.SelectedPoints)
            {
                List<CurvePoint>? list = PointsFor(id.SeriesId);
                if (list is null || id.PointIndex < 0 || id.PointIndex >= list.Count) continue;
                list[id.PointIndex] = list[id.PointIndex] with
                {
                    Interpolation = interp,
                    HandleOutX = outX,
                    HandleOutY = outY,
                };
                if (id.PointIndex + 1 < list.Count)
                {
                    list[id.PointIndex + 1] = list[id.PointIndex + 1] with { HandleInX = inX, HandleInY = inY };
                }
            }

            graph.SetSeries(series);
            status.Text = $"Applied preset: {interp}";
        };

        graph.PointAddRequested += (seriesId, time, value) =>
        {
            List<CurvePoint>? list = PointsFor(seriesId);
            if (list is null) return;
            list.Add(new CurvePoint(time, value, CurveInterpolation.EaseInOut));
            list.Sort((a, b) => a.Time.CompareTo(b.Time));
            graph.SetSeries(series);
            status.Text = $"Added point at t={time:0.#}, v={value:0.#}";
        };

        graph.DeleteSelectedRequested += () =>
        {
            var bySeries = new Dictionary<int, List<int>>();
            foreach (CurvePointId id in graph.SelectedPoints)
            {
                if (!bySeries.TryGetValue(id.SeriesId, out List<int>? idx)) bySeries[id.SeriesId] = idx = [];
                idx.Add(id.PointIndex);
            }

            foreach ((int sid, List<int> indices) in bySeries)
            {
                List<CurvePoint>? list = PointsFor(sid);
                if (list is null) continue;
                indices.Sort();
                for (int i = indices.Count - 1; i >= 0; i--)
                {
                    if (list.Count <= 2) break;
                    list.RemoveAt(indices[i]);
                }
            }

            graph.ClearSelection();
            graph.SetSeries(series);
            status.Text = "Deleted selected point(s)";
        };

        return new Column(
            status,
            graph
        ).WithSpacing(8f);
    }

    // ── NodeGraph ─────────────────────────────────────────────────────────────

    private static Widget BuildNodeGraphSection()
    {
        var scalarColor = new SKColor(0x60, 0xA5, 0xFA);
        var vecColor = new SKColor(0xA7, 0x8B, 0xFA);
        var colorSocket = new SKColor(0xFB, 0xBF, 0x24);
        var streamColor = new SKColor(0x34, 0xD3, 0x99);

        var nodes = new List<GraphNodeView>
        {
            new()
            {
                Id = 1,
                Title = "Coordinates",
                HeaderColor = new SKColor(0x2B, 0x5B, 0x84),
                X = 24f,
                Y = 44f,
                Width = 152f,
                Outputs =
                [
                    new("uv", "UV", GraphPortDirection.Output, vecColor, "vec2", GraphPortShape.Diamond),
                    new("t", "Time", GraphPortDirection.Output, scalarColor, "float"),
                ],
            },
            new()
            {
                Id = 2,
                Title = "Pattern",
                HeaderColor = new SKColor(0x2E, 0x6B, 0x53),
                X = 224f,
                Y = 30f,
                Width = 164f,
                Inputs =
                [
                    new("uv", "UV", GraphPortDirection.Input, vecColor, "vec2", GraphPortShape.Diamond),
                    new("scale", "Scale", GraphPortDirection.Input, scalarColor, "float", IsPinned: true),
                ],
                Outputs =
                [
                    new("val", "Value", GraphPortDirection.Output, scalarColor, "float"),
                ],
            },
            new()
            {
                Id = 3,
                Title = "Palette Ramp",
                HeaderColor = new SKColor(0x7C, 0x52, 0x22),
                X = 436f,
                Y = 30f,
                Width = 168f,
                BodyHeight = 20f,
                Inputs =
                [
                    new("fac", "Factor", GraphPortDirection.Input, scalarColor, "float"),
                ],
                Outputs =
                [
                    new("col", "Color", GraphPortDirection.Output, colorSocket, "color", GraphPortShape.Square),
                ],
            },
            new()
            {
                Id = 4,
                Title = "Output",
                HeaderColor = new SKColor(0x7A, 0x2E, 0x3A),
                X = 650f,
                Y = 48f,
                Width = 148f,
                Inputs =
                [
                    new("col", "Color", GraphPortDirection.Input, colorSocket, "color", GraphPortShape.Square),
                    new("alpha", "Alpha", GraphPortDirection.Input, streamColor, "float"),
                ],
            },
        };

        var links = new List<GraphLinkView>
        {
            new(1, 1, "uv", 2, "uv"),
            new(2, 2, "val", 3, "fac"),
            new(3, 3, "col", 4, "col"),
        };
        int nextLinkId = 4;

        var frames = new List<GraphFrameView>
        {
            new()
            {
                Id = 1,
                Title = "Generator",
                X = 8f,
                Y = 4f,
                Width = 398f,
                Height = 162f,
                Color = new SKColor(0x38, 0x98, 0xEC),
            },
        };

        var status = new Label
        {
            Text = "Drag nodes, drag sockets to connect, Alt+drag to cut wires, wheel to zoom, right/middle-drag to pan, F to fit.",
            Role = TextRole.Small,
            ColorSource = t => t.OnSurfaceMuted,
            WordWrap = true,
        };

        var graph = new NodeGraph
        {
            Height = 240f,
            DrawNodeBody = (ctx, node, body) =>
            {
                if (node.Id != 3) return;
                ctx.FillRoundRect(body, 4f, new SKColor(0x3B, 0x82, 0xF6));
                var rightHalf = new Rect(body.X + body.Width * 0.5f, body.Y, body.Width * 0.5f, body.Height);
                ctx.FillRoundRect(rightHalf, 4f, new SKColor(0xF5, 0x9E, 0x0B));
                ctx.StrokeRoundRect(body, 4f, ctx.Theme.BorderSubtle, 1f);
            },
        };
        graph.SetGraph(nodes, links, frames);

        graph.NodesMoved += moves =>
        {
            status.Text = $"Moved {moves.Count} node(s)";
        };

        graph.LinkRequested += req =>
        {
            for (int i = links.Count - 1; i >= 0; i--)
            {
                if (links[i].ToNodeId == req.ToNodeId && links[i].ToPort == req.ToPort)
                    links.RemoveAt(i);
            }

            links.Add(new GraphLinkView(nextLinkId++, req.FromNodeId, req.FromPort, req.ToNodeId, req.ToPort));
            graph.SetGraph(nodes, links, frames);
            status.Text = $"Connected {req.FromNodeId}.{req.FromPort} -> {req.ToNodeId}.{req.ToPort}";
        };

        graph.LinksCutRequested += cutIds =>
        {
            var cut = new HashSet<int>(cutIds);
            links.RemoveAll(l => cut.Contains(l.Id));
            graph.SetGraph(nodes, links, frames);
            status.Text = $"Cut {cut.Count} link(s)";
        };

        graph.DeleteSelectedRequested += () =>
        {
            if (graph.SelectedLinkId is { } lid)
            {
                links.RemoveAll(l => l.Id == lid);
                graph.ClearSelection();
                graph.SetGraph(nodes, links, frames);
                status.Text = $"Deleted link #{lid}";
            }
        };

        var fitBtn = new Button("Fit All", () => graph.FitAll());
        var snapToggle = new Checkbox(isChecked: false, label: "Snap");
        snapToggle.CheckedChanged += v => graph.SnapToGrid = v;

        return new Column(
            new Row(fitBtn, snapToggle).WithSpacing(8f),
            status,
            graph
        ).WithSpacing(8f);
    }

    // ── ColorSwatch & ColorPicker ─────────────────────────────────────────────

    private static Widget BuildColorSection()
    {
        var preview = new Stack { Width = 96f, Height = 44f, Background = SKColor.FromHex("#5B9CFF"), CornerRadius = 6f };
        var hex     = new Label { Text = ColorPicker.ToHex(preview.Background), VAlign = VAlign.Center };

        var recent  = new ObservableList<SKColor>();
        var palette = new ObservableList<SKColor>([
            SKColor.FromHex("#5B9CFF"), SKColor.FromHex("#FF6B5B"), SKColor.FromHex("#4CC38A"),
            SKColor.FromHex("#F5B83D"), SKColor.FromHex("#B07CFF"), SKColor.FromHex("#2EC4C980"),
        ]);

        var fill = new ColorSwatch(preview.Background)
            .OnChange(c =>
            {
                preview.Background = c;
                hex.Text = ColorPicker.ToHex(c);
                preview.Invalidate();
            });
        fill.Picker.AddSwatches("Palette", palette);

        var opaque   = new ColorSwatch(SKColor.FromHex("#FF6B5B")).WithAlpha(false);
        var readOnly = new ColorSwatch(SKColor.FromHex("#3DDC8480")).AsReadOnly();

        var inline = new ColorPicker(SKColor.FromHex("#FFC14D"))
            .AddSwatches("Recent", recent)
            .AddSwatches("Palette", palette);
        var inlineHex = new Label { Text = ColorPicker.ToHex(inline.Color), VAlign = VAlign.Top };
        inline.ColorChanged += c => inlineHex.Text = ColorPicker.ToHex(c);
        inline.EditCompleted += c =>
        {
            recent.Remove(c);
            recent.Insert(0, c);
            if (recent.Count > 8) recent.RemoveAt(recent.Count - 1);
        };

        return new Column(
            new Label { Text = "Click a swatch to open its popup picker. Transparent colors render over a checkerboard.", WordWrap = true },
            new Wrap(
                Captioned("Fill", fill),
                Captioned("No alpha", opaque),
                Captioned("Read only", readOnly),
                preview,
                hex
            ).WithSpacing(16f, 8f),
            new Separator { Margin = new Thickness(0, 4f) },
            new Label { Text = "Inline ColorPicker — try the eyedropper (click anywhere in the window; Escape cancels). Finished edits populate Recent:", WordWrap = true },
            new Wrap(inline, inlineHex).WithSpacing(16f, 8f)
        ).WithSpacing(10f);

        static Widget Captioned(string caption, Widget swatch)
        {
            swatch.VAlign = VAlign.Center;
            return new Row(swatch, new Label { Text = caption, VAlign = VAlign.Center }).WithSpacing(8f);
        }
    }

    // ── GradientBar ───────────────────────────────────────────────────────────

    private static Widget BuildGradientSection()
    {
        var gradient   = new GradientBar(new ColorStop(0f, SKColor.FromHex("#5B9CFF")), new ColorStop(1f, SKColor.FromHex("#FF6B5B00")));
        var stopPicker = new ColorPicker(gradient.SelectedStop.Color);
        var stopLabel  = new Label { Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

        void ShowStop() => stopLabel.Text = $"Stop {gradient.SelectedIndex + 1} of {gradient.Stops.Count} at {gradient.SelectedStop.Offset:0.00}";
        gradient.OnSelectionChange(_ => { stopPicker.Color = gradient.SelectedStop.Color; ShowStop(); });
        gradient.OnChange(ShowStop);
        stopPicker.ColorChanged += c => gradient.SetStopColor(gradient.SelectedIndex, c);
        ShowStop();

        return new Column(
            new Label { Text = "Click the strip to add a stop, drag handles to move them, drag off or press Delete to remove (min 2). The picker edits the selected stop.", WordWrap = true },
            gradient,
            stopLabel,
            stopPicker
        ).WithSpacing(10f);
    }

    // ── DirectionPicker ───────────────────────────────────────────────────────

    private static Widget BuildDirectionSection()
    {
        var directionLabel = new Label { Text = "Azimuth 225°, elevation 45°" };
        var committedLabel = new Label { Text = "Committed: none yet", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var largeDirection = new DirectionPicker { Width = 112f }.WithDirection(225f, 45f);
        var direction = new DirectionPicker()
            .WithDirection(225f, 45f)
            .OnChange((az, el) =>
            {
                directionLabel.Text = $"Azimuth {az:0}°, elevation {el:0}°";
                largeDirection.SetDirection(az, el);
            })
            .OnCommit((az, el) => committedLabel.Text = $"Committed: {az:0}°, {el:0}°");

        return new Column(
            new Label { Text = "Drag on the sphere: angle around centre is azimuth, distance from rim is elevation. Arrow keys step by 5°.", WordWrap = true },
            new Wrap(direction, new Column(directionLabel, committedLabel) { Spacing = 4f, VAlign = VAlign.Center }, largeDirection).WithSpacing(16f, 8f),
            new Label { Text = "Elevation comparison (80°, 45°, 10° from upper-left):", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted },
            new Row(
                new DirectionPicker().WithDirection(225f, 80f),
                new DirectionPicker().WithDirection(225f, 45f),
                new DirectionPicker().WithDirection(225f, 10f)
            ).WithSpacing(16f)
        ).WithSpacing(10f);
    }

    // ── Images, 9-Slice & File Drop ───────────────────────────────────────────

    private static Widget BuildImageSection(Image dropped, Label dropStatus)
    {
        var rasterImage = Image.FromBitmap(CreateGradientBitmap()).WithSize(240, 150);
        var svgImage    = Image.FromSvgString(SvgSource).WithSize(240, 150);
        var pixelImage  = Image.FromBitmap(CreatePixelBitmap()).WithSize(96, 96).WithSmoothing(false);

        var stretchStatus = new Label { Text = "Stretch: Uniform", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

        var nineSliceFill = NineSliceFill.Stretch;
        float nineSliceInset = 12f;
        float nineSliceScale = 1f;
        var nineSliceImage = Image.FromBitmap(CreateNineSliceFrameBitmap())
            .WithSize(260, 84)
            .WithNineSlice(nineSliceInset, nineSliceFill, nineSliceScale);
        var nineSliceStatus = new Label { WordWrap = true, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        void SyncNineSlice()
        {
            nineSliceImage.NineSlice = new NineSlice(nineSliceInset, nineSliceFill, nineSliceScale);
            nineSliceStatus.Text = $"Box: {nineSliceImage.Width:0}×{nineSliceImage.Height:0}  |  Inset: {nineSliceInset:0} px  |  Scale: {nineSliceScale:0.0}×  |  Fill: {nineSliceFill}";
        }
        SyncNineSlice();

        return new Column(
            new Wrap(
                new Column(new Label { Text = "Raster Bitmap", Role = TextRole.Small, Bold = true }, rasterImage).WithSpacing(6f),
                new Column(new Label { Text = "Vector SVG", Role = TextRole.Small, Bold = true }, svgImage).WithSpacing(6f),
                new Column(
                    new Label { Text = "8×8 Pixel Art", Role = TextRole.Small, Bold = true },
                    pixelImage,
                    new Toggle(false, "Smoothing").OnChange(v => pixelImage.Smoothing = v)
                ).WithSpacing(6f)
            ).WithSpacing(20f, 12f),
            new Wrap(
                new Toggle(true, "Show images").OnChange(v =>
                {
                    rasterImage.IsVisible = v;
                    svgImage.IsVisible    = v;
                }),
                new Toggle(false, "Fill stretch").OnChange(v =>
                {
                    var stretch         = v ? ImageStretch.Fill : ImageStretch.Uniform;
                    rasterImage.Stretch = stretch;
                    svgImage.Stretch    = stretch;
                    stretchStatus.Text  = $"Stretch: {stretch}";
                }),
                stretchStatus
            ).WithSpacing(16f, 8f),
            new Separator { Margin = new Thickness(0, 4f) },
            new Label { Text = "9-Slice Image", Bold = true },
            nineSliceImage,
            nineSliceStatus,
            new Wrap(
                new ToggleGroup<NineSliceFill>()
                    .AddOption(NineSliceFill.Stretch, "Stretch")
                    .AddOption(NineSliceFill.Tile, "Tile")
                    .WithSelected(NineSliceFill.Stretch)
                    .OnChange(v => { nineSliceFill = v; SyncNineSlice(); }),
                new Row(new Label { Text = "W:", Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 20f, Max = 420f, Value = 260f, Width = 100f }.OnChange(v => { nineSliceImage.Width = v; SyncNineSlice(); })).WithSpacing(4f),
                new Row(new Label { Text = "H:", Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 20f, Max = 180f, Value = 84f, Width = 90f }.OnChange(v => { nineSliceImage.Height = v; SyncNineSlice(); })).WithSpacing(4f),
                new Row(new Label { Text = "Inset:", Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 2f, Max = 16f, Value = 12f, Width = 80f }.OnChange(v => { nineSliceInset = v; SyncNineSlice(); })).WithSpacing(4f),
                new Row(new Label { Text = "Scale:", Role = TextRole.Small, VAlign = VAlign.Center }, new Slider { Min = 0.5f, Max = 2.5f, Value = 1f, Width = 80f }.OnChange(v => { nineSliceScale = v; SyncNineSlice(); })).WithSpacing(4f)
            ).WithSpacing(10f, 8f),
            new Separator { Margin = new Thickness(0, 4f) },
            new Label { Text = "Dropped Files", Bold = true },
            dropStatus,
            dropped
        ).WithSpacing(10f);
    }

    private static SKBitmap CreateNineSliceFrameBitmap()
    {
        const int S = 36, R = 10;
        var bmp = new SKBitmap(S, S);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        using var fill   = new SKPaint { Color = new SKColor(0x31, 0x32, 0x44), IsAntialias = true };
        using var border = new SKPaint { Color = new SKColor(0x89, 0xB4, 0xFA), Style = SKPaintStyle.Stroke, StrokeWidth = 3f, IsAntialias = true };
        using var dot    = new SKPaint { Color = new SKColor(0x58, 0x5B, 0x70), IsAntialias = true };
        canvas.DrawRoundRect(new SKRect(2, 2, S - 2, S - 2), R, R, fill);
        canvas.DrawRoundRect(new SKRect(2, 2, S - 2, S - 2), R, R, border);
        canvas.DrawCircle(S * 0.5f, S * 0.5f, 3f, dot);
        return bmp;
    }

    private static SKBitmap CreatePixelBitmap()
    {
        var bmp = new SKBitmap(8, 8);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                bool on = (x + y) % 3 == 0 || x == y;
                bmp.SetPixel(x, y, on ? new SKColor(0x89, 0xB4, 0xFA) : new SKColor(0x1E, 0x1E, 0x2E));
            }
        }
        return bmp;
    }

    private static SKBitmap CreateGradientBitmap()
    {
        const int W = 240, H = 150;
        var bmp = new SKBitmap(W, H);
        using var canvas = new SKCanvas(bmp);

        using (var p = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W, H),
                [new SKColor(0x89, 0xB4, 0xFA), new SKColor(0xA6, 0xE3, 0xA1)],
                SKShaderTileMode.Clamp),
            IsAntialias = true
        })
            canvas.DrawRect(new SKRect(0, 0, W, H), p);

        using (var p = new SKPaint { Color = new SKColor(0xFF, 0xFF, 0xFF, 0x50), IsAntialias = true })
        {
            canvas.DrawCircle(W * 0.28f, H * 0.40f, 38f, p);
            canvas.DrawCircle(W * 0.75f, H * 0.65f, 46f, p);
        }

        using var font      = new SKFont(SKTypeface.Default, 15f);
        using var textPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText("Raster", W * 0.5f, H * 0.5f - 8f, SKTextAlign.Center, font, textPaint);
        canvas.DrawText("Bitmap", W * 0.5f, H * 0.5f + 12f, SKTextAlign.Center, font, textPaint);

        return bmp;
    }

    private const string SvgSource = """
        <svg xmlns="http://www.w3.org/2000/svg" width="240" height="150" viewBox="0 0 240 150">
          <defs>
            <linearGradient id="g" x1="0" y1="0" x2="1" y2="1" gradientUnits="objectBoundingBox">
              <stop offset="0%"   stop-color="#F38BA8"/>
              <stop offset="100%" stop-color="#CBA6F7"/>
            </linearGradient>
          </defs>
          <rect width="240" height="150" fill="url(#g)"/>
          <circle cx="72"  cy="60"  r="38" fill="white" opacity="0.25"/>
          <circle cx="180" cy="98"  r="46" fill="white" opacity="0.20"/>
          <text x="120" y="70" text-anchor="middle" fill="white" font-size="15" font-family="Segoe UI">Vector</text>
          <text x="120" y="92" text-anchor="middle" fill="white" font-size="15" font-family="Segoe UI">SVG</text>
        </svg>
        """;

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };

    // ── Ruler ─────────────────────────────────────────────────────────────────

    private static Widget BuildRulerSection()
    {
        var status = new Label
        {
            Text = "Pan or zoom the viewport to sync both rulers. Drag out from either ruler strip to place a guide.",
            Role = TextRole.Small,
            ColorSource = t => t.OnSurfaceMuted,
            WordWrap = true,
        };

        var topRuler = new Ruler(Orientation.Horizontal) { Grow = 1f };
        // A vertical ruler takes all the height it is offered, here the rest of the page.
        var leftRuler = new Ruler(Orientation.Vertical) { Height = 200f };
        var view = new RulerDemoViewport
        {
            Grow = 1f,
            Height = 200f,
            BackgroundSource = t => t.Background,
            PanButtons = PointerButtons.Left | PointerButtons.Middle | PointerButtons.Right,
        };
        view.WithZoomRange(0.25f, 8f);
        view.Fit(new Rect(0f, 0f, 300f, 160f), 20f);
        topRuler.SetHighlightRange(40f, 220f);
        leftRuler.SetHighlightRange(20f, 140f);

        void SyncRulers()
        {
            topRuler.SyncView(view.PanX, view.Zoom);
            leftRuler.SyncView(view.PanY, view.Zoom);
        }

        view.ViewChanged += SyncRulers;
        view.PointerMoved += e =>
        {
            var (cx, cy) = view.ViewToContent(e.X, e.Y);
            topRuler.CursorPosition = cx;
            leftRuler.CursorPosition = cy;
        };
        view.PointerExited += _ =>
        {
            topRuler.CursorPosition = null;
            leftRuler.CursorPosition = null;
        };
        SyncRulers();

        topRuler.DragOutMoved += e =>
        {
            var (lx, ly) = view.PointFromWindow(e.WindowX, e.WindowY);
            var (_, cy) = view.ViewToContent(lx, ly);
            status.Text = e.IsInsideRuler ? "Drag down into the canvas to place a horizontal guide" : $"Placing horizontal guide at Y = {cy:0.#}";
        };
        topRuler.DragOutCompleted += e =>
        {
            var (lx, ly) = view.PointFromWindow(e.WindowX, e.WindowY);
            var (_, cy) = view.ViewToContent(lx, ly);
            if (!e.IsInsideRuler && view.LayoutBounds.Contains(lx, ly))
            {
                view.HorizontalGuides.Add(cy);
                view.Invalidate();
                status.Text = $"Placed horizontal guide at Y = {cy:0.#}";
            }
        };
        leftRuler.DragOutMoved += e =>
        {
            var (lx, ly) = view.PointFromWindow(e.WindowX, e.WindowY);
            var (cx, _) = view.ViewToContent(lx, ly);
            status.Text = e.IsInsideRuler ? "Drag right into the canvas to place a vertical guide" : $"Placing vertical guide at X = {cx:0.#}";
        };
        leftRuler.DragOutCompleted += e =>
        {
            var (lx, ly) = view.PointFromWindow(e.WindowX, e.WindowY);
            var (cx, _) = view.ViewToContent(lx, ly);
            if (!e.IsInsideRuler && view.LayoutBounds.Contains(lx, ly))
            {
                view.VerticalGuides.Add(cx);
                view.Invalidate();
                status.Text = $"Placed vertical guide at X = {cx:0.#}";
            }
        };

        var unitToggle = new ToggleGroup<string>()
            .AddOption("px", "px")
            .AddOption("%", "%")
            .WithSelected("px")
            .OnChange(u =>
            {
                if (u == "%")
                {
                    topRuler.SetUnitTransform(100f / 300f, 0f, "%");
                    leftRuler.SetUnitTransform(100f / 160f, 0f, "%");
                }
                else
                {
                    topRuler.SetUnitTransform(1f, 0f, "");
                    leftRuler.SetUnitTransform(1f, 0f, "");
                }
            });

        var corner = new Label
        {
            Text = "0,0",
            Role = TextRole.Small,
            FontSize = 9f,
            TextAlign = SKTextAlign.Center,
            Width = Ruler.DefaultThickness,
            Height = Ruler.DefaultThickness,
            BackgroundSource = t => t.Surface,
            ColorSource = t => t.OnSurfaceMuted,
        };

        var frame = new Column(
            new Row(corner, topRuler),
            new Row(leftRuler, view) { Grow = 1f }
        );

        return new Column(
            status,
            new Row(
                unitToggle,
                new Button("Clear guides", () =>
                {
                    view.HorizontalGuides.Clear();
                    view.VerticalGuides.Clear();
                    view.Invalidate();
                    status.Text = "Cleared guides";
                }).WithVariant(ButtonVariant.Secondary)
            ).WithSpacing(10f),
            frame
        ).WithSpacing(10f);
    }

    private sealed class RulerDemoViewport : Viewport
    {
        public List<float> HorizontalGuides { get; } = [80f];
        public List<float> VerticalGuides { get; } = [150f];

        protected override void DrawContent(DrawContext ctx)
        {
            ctx.FillRoundRect(new Rect(40f, 20f, 180f, 120f), 6f, ctx.Theme.Primary.WithAlpha(0.18f));
            ctx.StrokeRoundRect(new Rect(40f, 20f, 180f, 120f), 6f, ctx.Theme.Primary, 1.5f / Zoom);
            SKColor guideColor = new(0x06, 0xB6, 0xD4);
            foreach (float y in HorizontalGuides)
                ctx.DrawLine(-10_000f, y, 10_000f, y, guideColor, 0f, SKStrokeCap.Butt);
            foreach (float x in VerticalGuides)
                ctx.DrawLine(x, -10_000f, x, 10_000f, guideColor, 0f, SKStrokeCap.Butt);
        }
    }
}
