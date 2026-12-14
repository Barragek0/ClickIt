namespace ClickIt.Shared.Rendering
{
    internal readonly record struct ScreenLine(NumVector2 Start, NumVector2 End);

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
        Image = 9
    }

    internal readonly record struct DeferredDrawItem(
        DeferredDrawKind Kind,
        RectangleF Rect,
        NumVector2 A,
        NumVector2 B,
        System.Numerics.Vector3 Center,
        float Radius,
        int Thickness,
        Color Color,
        int Segments,
        bool Filled,
        string Text,
        FontAlign Align,
        int Size,
        bool Shadow,
        RenderSection Section = RenderSection.Unknown);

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
        private static readonly NumVector2[] TextOutlineOffsets =
        [
            new(-1, 0), new(1, 0), new(0, -1), new(0, 1),
            new(-0.707f, -0.707f), new(-0.707f, 0.707f), new(0.707f, -0.707f), new(0.707f, 0.707f)
        ];
        private readonly Lock _queueLock = new();
        private List<DeferredDrawItem> _items = [];
        private List<DeferredDrawItem> _spare = [];
        private readonly NumVector2[]?[] _polyBuffers = new NumVector2[MaxPolySegments + 1][];
        private readonly NumVector2[]?[] _unitPolygons = new NumVector2[MaxPolySegments + 1][];
        private readonly double[] _flushSectionMs = new double[15];
        private int _pendingCount;

        // Ambient render section set by the overlay host around each overlay's Draw, so flushed items can be attributed back to the feature that enqueued them. Render-thread only.
        internal RenderSection CurrentSection { get; set; } = RenderSection.Unknown;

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

        public void EnqueueLine(NumVector2 start, NumVector2 end, int thickness, Color color)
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

        public void EnqueueLineOnLargeMap(NumVector2 start, NumVector2 end, int thickness, Color color)
            => Add(new DeferredDrawItem(DeferredDrawKind.LineOnLargeMap, default, start, end, default, 0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueLineInWorld(NumVector2 start, NumVector2 end, int thickness, Color color)
            => Add(new DeferredDrawItem(DeferredDrawKind.LineInWorld, default, start, end, default, 0, thickness, color, 0, false, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueCircleOnLargeMap(NumVector2 center, bool filled, float radius, Color color, int thickness)
            => Add(new DeferredDrawItem(DeferredDrawKind.CircleOnLargeMap, default, default, default, new System.Numerics.Vector3(center.X, center.Y, 0f), radius, thickness, color, 0, filled, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueCircleInWorld(System.Numerics.Vector3 center, float radius, Color color, int thickness, int segments, bool filled)
            => Add(new DeferredDrawItem(DeferredDrawKind.CircleInWorld, default, default, default, center, radius, thickness, color, segments, filled, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueFilledScreenDisc(NumVector2 center, float radius, Color color, int segments)
            => Add(new DeferredDrawItem(DeferredDrawKind.FilledScreenDisc, default, default, default, new System.Numerics.Vector3(center.X, center.Y, 0f), radius, 0, color, segments, false, string.Empty, FontAlign.Left, 0, false));

        public void EnqueueText(string text, Vector2 position, Color color, int size, FontAlign align = FontAlign.Left, bool shadow = false)
            => EnqueueTextCore(text, position, color, size, align, shadow, outline: 0);

        internal void EnqueueOutlinedText(string text, Vector2 position, Color color, int size, FontAlign align, int outline)
            => EnqueueTextCore(text, position, color, size, align, shadow: false, outline);

        private void EnqueueTextCore(string text, Vector2 position, Color color, int size, FontAlign align, bool shadow, int outline)
        {
            if (string.IsNullOrEmpty(text))
                return;

            Add(new DeferredDrawItem(DeferredDrawKind.Text, default, default, default, new System.Numerics.Vector3(position.X, position.Y, 0f), 0, outline, color, 0, false, text, align, size, shadow));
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
                            graphics.DrawCircleOnMap(new NumVector2(item.Center.X, item.Center.Y), item.Filled, item.Radius, item.Color, item.Thickness, VisibleSubMap.Large);
                            break;
                        case DeferredDrawKind.CircleInWorld:
                            graphics.DrawCircleInWorld(item.Center, item.Radius, item.Color, item.Thickness, item.Segments, item.Filled);
                            break;
                        case DeferredDrawKind.FilledCircleOnLargeMap:
                            graphics.DrawFilledCircleOnMap(new NumVector2(item.Center.X, item.Center.Y), item.Filled, item.Radius, item.Color, item.Segments, VisibleSubMap.Large);
                            break;
                        case DeferredDrawKind.FilledScreenDisc:
                            DrawFilledScreenDisc(graphics, new NumVector2(item.Center.X, item.Center.Y), item.Radius, item.Color, item.Segments);
                            break;
                        case DeferredDrawKind.Text:
                            var textPosition = new NumVector2(item.Center.X, item.Center.Y);
                            if (item.Thickness > 0)
                            {
                                for (int offset = 0; offset < TextOutlineOffsets.Length; offset++)
                                    graphics.DrawText(item.Text, textPosition + TextOutlineOffsets[offset] * item.Thickness, Color.Black, item.Align);
                            }
                            if (item.Shadow)
                                graphics.DrawText(item.Text, textPosition + NumVector2.One, Color.Black, item.Align);
                            graphics.DrawText(item.Text, textPosition, item.Color, item.Align);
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

        private void DrawFilledScreenDisc(Graphics graphics, NumVector2 center, float radius, Color color, int segments)
        {
            int count = SystemMath.Min(SystemMath.Max(segments, 3), MaxPolySegments);
            NumVector2[] unit = _unitPolygons[count] ??= CreateUnitPolygon(count);
            NumVector2[] buffer = _polyBuffers[count] ??= new NumVector2[count + 1];
            for (int i = 0; i <= count; i++)
                buffer[i] = center + unit[i] * radius;
            graphics.DrawConvexPolyFilled(buffer, color);
        }

        private static NumVector2[] CreateUnitPolygon(int count)
        {
            var vertices = new NumVector2[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float a = MathF.PI * 2f * i / count;
                vertices[i] = new NumVector2(MathF.Cos(a), MathF.Sin(a));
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
                    if (item.Kind == DeferredDrawKind.Text)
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
            {
                (RectangleF Rectangle, Color Color, int Thickness)[] result = new (RectangleF, Color, int)[_items.Count];
                for (int i = 0; i < _items.Count; i++)
                    result[i] = (_items[i].Rect, _items[i].Color, _items[i].Thickness);
                return result;
            }
        }
    }
}
