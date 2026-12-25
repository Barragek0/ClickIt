namespace ClickIt.Shared.Rendering
{
    internal readonly record struct ScreenLine(NumericsVector2 Start, NumericsVector2 End);

    internal enum DeferredDrawKind
    {
        Frame = 0,
        Line = 1,
        LineOnLargeMap = 2,
        LineInWorld = 3,
        CircleOnLargeMap = 4,
        CircleInWorld = 5,
        FilledCircleOnLargeMap = 6,
        FilledScreenDisc = 7,
        Text = 8,
        Image = 9,
        RightAlignedTextBox = 10,
        ScaledLabelText = 11,
        MapPriceText = 13,
        MapRouteStep = 14
    }

    internal readonly record struct DeferredDrawItem(
        DeferredDrawKind Kind,
        RectangleF Rect,
        NumericsVector2 A,
        NumericsVector2 B,
        NumericsVector3 Center,
        float Radius,
        int Thickness,
        Color Color,
        int Segments,
        bool Filled,
        string Text,
        FontAlign Align,
        int Size,
        bool Shadow,
        RenderSection Section = RenderSection.Unknown,
        float TextScale = 1f,
        bool Glow = false,
        bool ClipAgainstPriceWindows = false);

    /// <summary>
    /// Unified deferred draw queue: frames, lines, circles, filled discs and text, including
    /// world-space and large-map variants. Overlays enqueue on the render thread; the host flushes
    /// once per frame. Double-buffered spare-list swap (zero steady-state allocation), 8192 cap
    /// with half-shed, and consecutive-duplicate suppression for frames. Filled discs generate
    /// their polygon points into a preallocated buffer at flush time (zero per-frame allocation).
    /// </summary>
    public sealed class DeferredDrawQueue
    {
        private const int MaxBufferedItems = 8192;
        private const int MaxPolySegments = 64;
        private const float TextBoxPadding = 2f;
        private const float TextBoxOpticalOffsetY = -2f;
        private static readonly NumericsVector2[] TextOutlineOffsets =
        [
            new(-1, 0), new(1, 0), new(0, -1), new(0, 1),
            new(-0.707f, -0.707f), new(-0.707f, 0.707f), new(0.707f, -0.707f), new(0.707f, 0.707f)
        ];
        private readonly Lock _queueLock = new();
        private List<DeferredDrawItem> _items = [];
        private List<DeferredDrawItem> _spare = [];
        private readonly NumericsVector2[]?[] _polyBuffers = new NumericsVector2[MaxPolySegments + 1][];
        private readonly NumericsVector2[]?[] _unitPolygons = new NumericsVector2[MaxPolySegments + 1][];
        private readonly double[] _flushSectionMs = new double[15];
        private int _pendingCount;

        // Ambient render section set by the overlay host around each overlay's Draw, so flushed items can be attributed back to the feature that enqueued them. Render-thread only.
        internal RenderSection CurrentSection { get; set; } = RenderSection.Unknown;
        internal PriceOverlayOcclusion? PriceOcclusion { get; set; }

        private static bool IsValidRect(RectangleF rectangle)
        {
            return rectangle.Width > 0 && rectangle.Height > 0
                && !float.IsNaN(rectangle.X) && !float.IsNaN(rectangle.Y)
                && !float.IsInfinity(rectangle.X) && !float.IsInfinity(rectangle.Y);
        }

        private static bool IsSameFrame(DeferredDrawItem left, DeferredDrawItem right)
        {
            return left.Kind == DeferredDrawKind.Frame
                && left.Thickness == right.Thickness
                && left.Color.Equals(right.Color)
                && left.Rect.Equals(right.Rect);
        }

        private void Add(DeferredDrawItem item)
        {
            item = item with { Section = CurrentSection };

            // Silently ignore errors to prevent logging during render
            try
            {
                lock (_queueLock)
                {
                    ShedIfFull();
                    if (_items.Count > 0 && IsSameFrame(_items[^1], item))
                        return;

                    _items.Add(item);
                    _pendingCount = _items.Count;
                }
            }
            catch
            {
            }
        }

        private void ShedIfFull()
        {
            if (_items.Count >= MaxBufferedItems)
                _items.RemoveRange(0, _items.Count / 2);
        }

        public void EnqueueFrame(RectangleF rectangle, Color color, int thickness)
        {
            if (thickness <= 0 || !IsValidRect(rectangle))
                return;

            Add(new DeferredDrawItem(DeferredDrawKind.Frame, rectangle, default, default, default, 0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false));
        }

        public void EnqueueLine(NumericsVector2 start, NumericsVector2 end, int thickness, Color color)
            => Add(new DeferredDrawItem(DeferredDrawKind.Line, default, start, end, default, 0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false));

        internal void EnqueueLines(ReadOnlySpan<ScreenLine> lines, int thickness, Color color)
        {
            if (lines.IsEmpty)
                return;

            try
            {
                lock (_queueLock)
                {
                    foreach (ScreenLine line in lines)
                    {
                        ShedIfFull();
                        _items.Add(new DeferredDrawItem(DeferredDrawKind.Line, default, line.Start, line.End, default,
                            0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false, CurrentSection));
                    }

                    _pendingCount = _items.Count;
                }
            }
            catch
            {
                // Match the single-item enqueue path's error handling on the render thread.
            }
        }

        internal void EnqueueImage(string textureName, RectangleF rect)
        {
            if (IsValidRect(rect))
                Add(new DeferredDrawItem(DeferredDrawKind.Image, rect, default, default, default, 0, 0,
                    Color.White, 0, false, textureName, FontAlign.Left, 0, false));
        }

        public void EnqueueLineOnLargeMap(NumericsVector2 start, NumericsVector2 end, int thickness, Color color)
            => Add(new DeferredDrawItem(DeferredDrawKind.LineOnLargeMap, default, start, end, default, 0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueLineInWorld(NumericsVector2 start, NumericsVector2 end, int thickness, Color color)
            => Add(new DeferredDrawItem(DeferredDrawKind.LineInWorld, default, start, end, default, 0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueCircleOnLargeMap(NumericsVector2 center, bool filled, float radius, Color color, int thickness)
            => Add(new DeferredDrawItem(DeferredDrawKind.CircleOnLargeMap, default, default, default, new NumericsVector3(center.X, center.Y, 0f), radius, thickness, color, 0, filled, string.Empty, FontAlign.Left, 0, false));

        internal void EnqueueMapRouteStep(NumericsVector2 previous, NumericsVector2 grid, float radius, Color color, string label)
            => Add(new DeferredDrawItem(DeferredDrawKind.MapRouteStep, default, previous, grid, default, radius,
                0, color, 20, false, label, FontAlign.Center | FontAlign.VerticalCenter, 0, false));

        public void EnqueueCircleInWorld(NumericsVector3 center, float radius, Color color, int thickness, int segments, bool filled)
            => Add(new DeferredDrawItem(DeferredDrawKind.CircleInWorld, default, default, default, center, radius, thickness, color, segments, filled, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueFilledScreenDisc(NumericsVector2 center, float radius, Color color, int segments)
            => Add(new DeferredDrawItem(DeferredDrawKind.FilledScreenDisc, default, default, default, new NumericsVector3(center.X, center.Y, 0f), radius, 0, color, segments, false, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueText(string text, Vector2 position, Color color, int size, FontAlign align = FontAlign.Left, bool shadow = false)
            => EnqueueTextCore(text, position, color, size, align, shadow, outline: 0);

        internal void EnqueueOutlinedText(string text, Vector2 position, Color color, int size, FontAlign align, int outline)
            => EnqueueTextCore(text, position, color, size, align, shadow: false, outline);

        internal void EnqueueScaledText(string text, RectangleF bounds, Color color, float textScale, int outline = 0,
            bool centerHorizontally = false, bool clipAgainstPriceWindows = false)
        {
            if (string.IsNullOrEmpty(text) || !float.IsFinite(textScale) || textScale <= 0f)
                return;

            Add(new DeferredDrawItem(DeferredDrawKind.ScaledLabelText, bounds, default, default, default,
                0, outline, color, 0, false, text, centerHorizontally ? FontAlign.Center : FontAlign.Left,
                0, false, TextScale: textScale, ClipAgainstPriceWindows: clipAgainstPriceWindows));
        }

        private void EnqueueTextCore(string text, Vector2 position, Color color, int size, FontAlign align, bool shadow, int outline)
        {
            if (string.IsNullOrEmpty(text))
                return;

            Add(new DeferredDrawItem(DeferredDrawKind.Text, default, default, default, new NumericsVector3(position.X, position.Y, 0f),
                0, outline, color, 0, false, text, align, size, shadow));
        }

        internal void EnqueueRightAlignedTextBox(string text, RectangleF label, Color color, float textScale, bool glow = false, bool clipAgainstPriceWindows = false)
        {
            if (string.IsNullOrEmpty(text) || !float.IsFinite(textScale) || textScale <= 0f)
                return;

            Add(new DeferredDrawItem(DeferredDrawKind.RightAlignedTextBox, label, default, default, default,
                0, 0, color, 0, false, text, FontAlign.Left, 0, false, TextScale: textScale, Glow: glow, ClipAgainstPriceWindows: clipAgainstPriceWindows));
        }

        internal void EnqueueCenteredTextBox(string text, Vector2 position, Color color, float textScale, bool glow = false, bool clipAgainstPriceWindows = false)
        {
            if (string.IsNullOrEmpty(text) || !float.IsFinite(textScale) || textScale <= 0f)
                return;
            Add(new DeferredDrawItem(DeferredDrawKind.RightAlignedTextBox, new RectangleF(position.X, position.Y, 0f, 0f),
                default, default, default, 0, 0, color, 0, false, text, FontAlign.Center, 0, false, TextScale: textScale, Glow: glow, ClipAgainstPriceWindows: clipAgainstPriceWindows));
        }

        internal void EnqueueMapPriceText(string text, NumericsVector2 grid, Color color, bool glow = false)
        {
            if (string.IsNullOrEmpty(text) || !float.IsFinite(grid.X) || !float.IsFinite(grid.Y))
                return;
            Add(new DeferredDrawItem(DeferredDrawKind.MapPriceText, default, grid, default, default,
                0, 0, color, 0, false, text, FontAlign.Center, 0, false, Glow: glow, ClipAgainstPriceWindows: true));
        }

        public void Flush(Graphics graphics, Action<RenderSection, double>? recordSectionFlush = null)
        {
            if (graphics == null) return;

            lock (_queueLock)
            {
                if (_items.Count == 0)
                    return;

                (_items, _spare) = (_spare, _items);
                _items.Clear();
                _pendingCount = 0;
            }

            // Per-section flush accumulation reuses render-thread-only storage.
            double[] sectionMs = _flushSectionMs;
            Array.Clear(sectionMs, 0, sectionMs.Length);

            for (int i = 0; i < _spare.Count; i++)
            {
                DeferredDrawItem item = _spare[i];
                long start = recordSectionFlush == null ? 0 : Stopwatch.GetTimestamp();
                try
                {
                    switch (item.Kind)
                    {
                        case DeferredDrawKind.Frame:
                            graphics.DrawFrame(item.Rect, item.Color, item.Thickness);
                            break;
                        case DeferredDrawKind.Line:
                            graphics.DrawLine(item.A, item.B, item.Thickness, item.Color);
                            break;
                        case DeferredDrawKind.Image:
                            graphics.DrawImage(item.Text, item.Rect);
                            break;
                        case DeferredDrawKind.LineOnLargeMap:
                            graphics.DrawLineOnMap(item.A, item.B, item.Thickness, item.Color, VisibleSubMap.Large);
                            break;
                        case DeferredDrawKind.LineInWorld:
                            graphics.DrawLineInWorld(item.A, item.B, item.Thickness, item.Color);
                            break;
                        case DeferredDrawKind.CircleOnLargeMap:
                            graphics.DrawCircleOnMap(new NumericsVector2(item.Center.X, item.Center.Y), item.Filled, item.Radius, item.Color, item.Thickness, VisibleSubMap.Large);
                            break;
                        case DeferredDrawKind.MapRouteStep:
                            DrawMapRouteStep(graphics, item);
                            break;
                        case DeferredDrawKind.CircleInWorld:
                            graphics.DrawCircleInWorld(item.Center, item.Radius, item.Color, item.Thickness, item.Segments, item.Filled);
                            break;
                        case DeferredDrawKind.FilledCircleOnLargeMap:
                            graphics.DrawFilledCircleOnMap(new NumericsVector2(item.Center.X, item.Center.Y), item.Filled, item.Radius, item.Color, item.Segments, VisibleSubMap.Large);
                            break;
                        case DeferredDrawKind.FilledScreenDisc:
                            DrawFilledScreenDisc(graphics, new NumericsVector2(item.Center.X, item.Center.Y), item.Radius, item.Color, item.Segments);
                            break;
                        case DeferredDrawKind.Text:
                            DrawTextItem(graphics, item);
                            break;
                        case DeferredDrawKind.ScaledLabelText:
                            DrawScaledLabelText(graphics, item);
                            break;
                        case DeferredDrawKind.MapPriceText:
                            DrawMapPriceText(graphics, item);
                            break;
                        case DeferredDrawKind.RightAlignedTextBox:
                            DrawRightAlignedTextBox(graphics, item);
                            break;
                    }
                }
                catch
                {
                    // Intentionally empty - logging here causes recursive issues
                }

                if (recordSectionFlush != null)
                {
                    int sectionIndex = (int)item.Section;
                    if (sectionIndex >= 0 && sectionIndex < sectionMs.Length)
                        sectionMs[sectionIndex] += GetElapsedMs(start);
                }
            }

            if (recordSectionFlush != null)
            {
                for (int s = 0; s < sectionMs.Length; s++)
                {
                    if (sectionMs[s] > 0)
                        recordSectionFlush((RenderSection)s, sectionMs[s]);
                }
            }

            _spare.Clear();
        }

        private static void DrawTextItem(Graphics graphics, in DeferredDrawItem item)
            => DrawStyledText(graphics, new NumericsVector2(item.Center.X, item.Center.Y), item, item.Align);

        private static void DrawStyledText(Graphics graphics, NumericsVector2 position, in DeferredDrawItem item, FontAlign align)
        {
            if (item.Thickness > 0)
            {
                Color outline = HostColor.Rgba(0, 0, 0, item.Color.A);
                foreach (NumericsVector2 offset in TextOutlineOffsets)
                    graphics.DrawText(item.Text, position + offset * item.Thickness, outline, align);
            }
            if (item.Shadow)
                graphics.DrawText(item.Text, position + NumericsVector2.One, Color.Black, align);
            graphics.DrawText(item.Text, position, item.Color, align);
        }

        private void DrawScaledLabelText(Graphics graphics, in DeferredDrawItem item)
        {
            using var scale = graphics.SetTextScale(item.TextScale);
            bool centered = item.Align == FontAlign.Center;
            NumericsVector2 size = centered || item.Rect.Height > 0f ? graphics.MeasureText(item.Text) : default;
            NumericsVector2 position = GetScaledTextPosition(item.Rect, size, centered);
            RectangleF bounds = new(position.X, position.Y, size.X, size.Y);
            if (!IsPriceCovered(item, bounds, item.Thickness))
                DrawStyledText(graphics, position, item, FontAlign.Left);
        }

        internal static NumericsVector2 GetScaledTextPosition(RectangleF bounds, NumericsVector2 size, bool centered)
        {
            float x = centered ? bounds.Left - size.X / 2f : bounds.Left;
            float y = bounds.Height > 0f
                ? bounds.Top + (bounds.Height - size.Y) / 2f + TextBoxOpticalOffsetY : bounds.Top;
            // Keep moving scaled labels on whole-pixel origins.
            return new(MathF.Round(x), MathF.Round(y));
        }

        private void DrawRightAlignedTextBox(Graphics graphics, in DeferredDrawItem item)
        {
            using var scale = graphics.SetTextScale(item.TextScale);
            NumericsVector2 size = graphics.MeasureText(item.Text);
            bool centered = (item.Align & FontAlign.Center) != 0;
            RectangleF box = centered
                ? GetCenteredTextBox(new NumericsVector2(item.Rect.X, item.Rect.Y), size, (item.Align & FontAlign.VerticalCenter) != 0)
                : GetRightAlignedTextBox(item.Rect, size);
            // The visible glyphs sit slightly low inside the host font's measured line box.
            Vector2 position = new(box.Left + TextBoxPadding, box.Top + (box.Height - size.Y) / 2f + TextBoxOpticalOffsetY);
            if (IsPriceCovered(item, box, item.Glow ? 1 : 0) || IsPriceCovered(item, new RectangleF(position.X, position.Y, size.X, size.Y)))
                return;
            graphics.DrawBox(new Vector2(box.Left, box.Top), new Vector2(box.Right, box.Bottom), Color.Black);
            if (item.Glow)
                graphics.DrawFrame(box, centered ? Color.Gold : HostColor.Rgba(255, 255, 112), 1);
            graphics.DrawText(item.Text, position, item.Color, FontAlign.Left);
        }

        private bool IsPriceCovered(in DeferredDrawItem item, RectangleF bounds, int padding = 0)
            => item.ClipAgainstPriceWindows && PriceOcclusion?.Covers(bounds, padding) == true;

        internal static RectangleF GetRightAlignedTextBox(RectangleF label, NumericsVector2 textSize)
        {
            float width = textSize.X + 2f * TextBoxPadding;
            return new(label.Right - width, label.Top, width, label.Height > 0f ? label.Height : textSize.Y);
        }

        internal static RectangleF GetCenteredTextBox(NumericsVector2 position, NumericsVector2 textSize, bool centerVertically = false)
        {
            float width = textSize.X + 2f * TextBoxPadding;
            float height = textSize.Y + 2f * TextBoxPadding;
            return new(MathF.Round(position.X - width / 2f), MathF.Round(position.Y - (centerVertically ? height / 2f : 0f)), width, height);
        }

        private void DrawMapPriceText(Graphics graphics, in DeferredDrawItem item)
        {
            if (!HostGame.IsPoE2)
                return;

            NumericsVector2 position = graphics.GridToMap(item.A, item.A);
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || position == NumericsVector2.Zero)
                return;
            using var clip = graphics.MapSurfaceClip();
            DrawRightAlignedTextBox(graphics, item with { Rect = new RectangleF(position.X, position.Y + 12f, 0f, 0f) });
        }

        private void DrawMapRouteStep(Graphics graphics, in DeferredDrawItem item)
        {
            using var clip = graphics.MapSurfaceClip();
            graphics.DrawLineOnMap(item.A, item.B, 2f, item.Color);
            graphics.DrawCircleOnMap(item.B, false, item.Radius, item.Color, 1f, item.Segments);
            NumericsVector2 center = graphics.GridToMap(item.B, item.B);
            if (float.IsFinite(center.X) && float.IsFinite(center.Y) && center != NumericsVector2.Zero)
                DrawRightAlignedTextBox(graphics, item with { Rect = new RectangleF(center.X, center.Y, 0f, 0f) });
        }

        private void DrawFilledScreenDisc(Graphics graphics, NumericsVector2 center, float radius, Color color, int segments)
        {
            int count = SystemMath.Min(SystemMath.Max(segments, 3), MaxPolySegments);
            NumericsVector2[] unit = _unitPolygons[count] ??= CreateUnitPolygon(count);
            NumericsVector2[] buffer = _polyBuffers[count] ??= new NumericsVector2[count + 1];
            for (int i = 0; i <= count; i++)
                buffer[i] = center + unit[i] * radius;
            graphics.DrawConvexPolyFilled(buffer, color);
        }

        private static NumericsVector2[] CreateUnitPolygon(int count)
        {
            var vertices = new NumericsVector2[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float a = MathF.PI * 2f * i / count;
                vertices[i] = new NumericsVector2(MathF.Cos(a), MathF.Sin(a));
            }

            return vertices;
        }

        private static double GetElapsedMs(long startTimestamp)
            => StopwatchMath.ElapsedMs(startTimestamp);

        public int GetPendingCount()
        {
            return Volatile.Read(ref _pendingCount);
        }

        internal DeferredDrawItem[] SnapshotPendingItems()
        {
            lock (_queueLock)
                return _items.ToArray();
        }

        internal void EnqueueCachedItems(ReadOnlySpan<DeferredDrawItem> items)
        {
            lock (_queueLock)
            {
                foreach (DeferredDrawItem item in items)
                {
                    ShedIfFull();
                    _items.Add(item with { Section = CurrentSection });
                }
                _pendingCount = _items.Count;
            }
        }

        internal (int Text, int Frames) GetPendingTextAndFrameCounts()
        {
            lock (_queueLock)
            {
                int text = 0;
                int frames = 0;
                foreach (DeferredDrawItem item in _items)
                {
                    if (item.Kind is DeferredDrawKind.Text or DeferredDrawKind.ScaledLabelText or DeferredDrawKind.RightAlignedTextBox
                        or DeferredDrawKind.MapPriceText or DeferredDrawKind.MapRouteStep)
                        text++;
                    else if (item.Kind == DeferredDrawKind.Frame)
                        frames++;
                }
                return (text, frames);
            }
        }

        public void ClearPending()
        {
            lock (_queueLock)
            {
                _items.Clear();
                _spare.Clear();
                _pendingCount = 0;
            }
        }

        public string[] GetPendingTextSnapshot(int startIndex = 0)
        {
            lock (_queueLock)
            {
                if (_items.Count == 0)
                    return [];

                int from = SystemMath.Clamp(startIndex, 0, _items.Count);
                int count = _items.Count - from;
                if (count <= 0)
                    return [];

                string[] result = new string[count];
                for (int i = 0; i < count; i++)
                    result[i] = _items[from + i].Text;

                return result;
            }
        }

        internal (RectangleF Rectangle, Color Color, int Thickness)[] GetPendingFrameSnapshot()
        {
            lock (_queueLock)
                return _items.AsValueEnumerable().Select(static item => (item.Rect, item.Color, item.Thickness)).ToArray();
        }
    }
}
