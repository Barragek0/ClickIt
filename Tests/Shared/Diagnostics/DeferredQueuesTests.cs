namespace ClickIt.Tests.Shared.Diagnostics
{
    [TestClass]
    public class DeferredQueuesTests
    {
        [TestMethod]
        public void DeferredDrawQueue_EnqueueLines_PreservesTheQueueLimitAndPendingCount()
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueText("older item", new Vector2(1, 2), Color.White, 12);
            var line = new ScreenLine(new NumericsVector2(1, 2), new NumericsVector2(3, 4));
            var lines = new ScreenLine[8192];
            Array.Fill(lines, line);

            queue.EnqueueLines(lines, 2, Color.Red);

            queue.GetPendingCount().Should().Be(4097);
            queue.GetPendingTextSnapshot().Should().OnlyContain(text => text == string.Empty);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_GetPendingFrameSnapshot()
        {
            var q = new DeferredDrawQueue();
            var rect = new RectangleF(0, 0, 10, 10);
            var color = Color.Red;

            q.EnqueueFrame(rect, color, 2);
            var snapshot = q.GetPendingFrameSnapshot();
            snapshot.Should().HaveCount(1);
            snapshot[0].Rectangle.Should().Be(rect);
            snapshot[0].Thickness.Should().Be(2);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_Multiple_OrderPreserved()
        {
            var q = new DeferredDrawQueue();

            var rect1 = new RectangleF(0, 0, 1, 1);
            var rect2 = new RectangleF(10, 10, 1, 1);
            var rect3 = new RectangleF(20, 20, 2, 2);

            q.EnqueueFrame(rect1, Color.Red, 1);
            q.EnqueueFrame(rect2, Color.Green, 2);
            q.EnqueueFrame(rect3, Color.Blue, 3);

            var snapshot = q.GetPendingFrameSnapshot();
            snapshot.Should().HaveCount(3);
            snapshot[0].Rectangle.Should().Be(rect1);
            snapshot[1].Rectangle.Should().Be(rect2);
            snapshot[2].Rectangle.Should().Be(rect3);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DeferredDrawQueue_FrameSnapshotIncludesAllItemsAndIsIndependentOfLaterChanges()
        {
            var queue = new DeferredDrawQueue();
            var rect = new RectangleF(5, 6, 7, 8);
            queue.EnqueueText("first", new Vector2(1, 2), Color.White, 12);
            queue.EnqueueFrame(rect, Color.Red, 3);

            var snapshot = queue.GetPendingFrameSnapshot();
            queue.ClearPending();
            queue.EnqueueFrame(new RectangleF(10, 11, 12, 13), Color.Blue, 1);

            snapshot.Should().HaveCount(2);
            snapshot[0].Rectangle.Should().Be(default(RectangleF));
            snapshot[1].Should().Be((rect, Color.Red, 3));
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_DoesNotDuplicateConsecutiveIdenticalFrames()
        {
            var queue = new DeferredDrawQueue();
            var rect = new RectangleF(5, 6, 7, 8);

            queue.EnqueueFrame(rect, Color.Blue, 2);
            queue.EnqueueFrame(rect, Color.Blue, 2);

            queue.GetPendingFrameSnapshot().Should().ContainSingle();
            queue.GetPendingCount().Should().Be(1);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_IgnoresInvalidFrameInput()
        {
            var queue = new DeferredDrawQueue();

            queue.EnqueueFrame(new RectangleF(0, 0, 0, 10), Color.White, 1);
            queue.EnqueueFrame(new RectangleF(float.NaN, 0, 10, 10), Color.White, 1);
            queue.EnqueueFrame(new RectangleF(0, 0, 10, 10), Color.White, 0);

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
            queue.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueText_FlushWithNullGraphics_DoesNotThrow()
        {
            var q = new DeferredDrawQueue();
            q.EnqueueText("hello", new Vector2(5, 5), Color.White, 12);

            q.Flush(null!);
            true.Should().BeTrue();
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueText_AddsTextEntry_ToInternalList()
        {
            var q = new DeferredDrawQueue();

            q.GetPendingTextSnapshot().Should().BeEmpty();

            q.EnqueueText("hello", new Vector2(1, 2), Color.White, 12, FontAlign.Left);

            q.GetPendingTextSnapshot().Should().ContainSingle().Which.Should().Be("hello");
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(1f, 1, false)]
        [DataRow(2f, 2, true)]
        public void ScaledLabelText_PreservesOutlineScaleAndAlignment(float scale, int outline, bool centered)
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueScaledText("2 c", new RectangleF(20, 40, 0, 12), Color.Lime, scale,
                outline: outline, centerHorizontally: centered);

            var item = queue.SnapshotPendingItems().Should().ContainSingle().Which;
            item.Kind.Should().Be(DeferredDrawKind.ScaledLabelText);
            item.TextScale.Should().Be(scale);
            item.Thickness.Should().Be(outline);
            item.Align.Should().Be(centered ? FontAlign.Center : FontAlign.Left);
            queue.GetPendingTextSnapshot().Should().Equal("2 c");
            queue.GetPendingTextAndFrameCounts().Text.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MapRouteStepKeepsTheLinkBlastAndCenteredPlacementNumberTogether()
        {
            var queue = new DeferredDrawQueue();
            var previous = new NumericsVector2(80, 180);
            var grid = new NumericsVector2(100, 200);
            queue.EnqueueMapRouteStep(previous, grid, 34.75f, Color.Lime, "3");
            var item = queue.SnapshotPendingItems().Should().ContainSingle().Which;
            item.Kind.Should().Be(DeferredDrawKind.MapRouteStep);
            item.A.Should().Be(previous);
            item.B.Should().Be(grid);
            item.Radius.Should().Be(34.75f);
            item.Color.Should().Be(Color.Lime);
            item.Align.Should().Be(FontAlign.Center | FontAlign.VerticalCenter);
            queue.GetPendingTextSnapshot().Should().Equal("3");
            queue.GetPendingTextAndFrameCounts().Text.Should().Be(1);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(46f, false, 366f)]
        [DataRow(46f, true, 343f)]
        [DataRow(92f, true, 320f)]
        public void ScaledLabelText_CentersUsingTheMeasuredWidth(float width, bool centered, float expectedX)
        {
            var position = DeferredDrawQueue.GetScaledTextPosition(new RectangleF(366f, 120f, 0f, 24f),
                new NumericsVector2(width, 18f), centered);

            position.Should().Be(new NumericsVector2(expectedX, 121f));
        }

        [TestMethod]
        public void RightAlignedPriceBox_UsesLabelHeightAndFitsMeasuredText()
        {
            var label = new RectangleF(20, 40, 150, 31);

            var shortPrice = DeferredDrawQueue.GetRightAlignedTextBox(label, new NumericsVector2(24, 18));
            var longPrice = DeferredDrawQueue.GetRightAlignedTextBox(label, new NumericsVector2(54, 18));

            shortPrice.Should().Be(new RectangleF(142, 40, 28, 31));
            longPrice.Should().Be(new RectangleF(112, 40, 58, 31));
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, 40f)]
        [DataRow(true, 32f)]
        public void CenteredTextBox_UsesTextWidthAndKeepsItsAnchor(bool centerVertically, float expectedTop)
        {
            var box = DeferredDrawQueue.GetCenteredTextBox(new NumericsVector2(100, 40), new NumericsVector2(30, 12), centerVertically);
            box.Left.Should().Be(83f);
            box.Top.Should().Be(expectedTop);
            box.Width.Should().Be(34f);
            box.Height.Should().Be(16f);
        }

        [TestMethod]
        public void PriceOverlaySidePanelsHideOnlyIntersectingPriceSegments()
        {
            RectangleF left = new(0, 0, 300, 800);
            RectangleF right = new(700, 0, 300, 800);
            var panels = new PriceOverlayOcclusion(false, left, right);

            panels.Covers(new RectangleF(290, 100, 22, 14)).Should().BeTrue();
            panels.Covers(new RectangleF(680, 100, 22, 14)).Should().BeTrue();
            panels.Covers(new RectangleF(320, 100, 50, 14)).Should().BeFalse();
            RectangleF label = new(310, 100, 40, 14);
            panels.Covers(DeferredDrawQueue.GetRightAlignedTextBox(label, new NumericsVector2(60, 14))).Should().BeTrue();
            panels.Covers(new RectangleF(301, 100, 50, 14), padding: 2).Should().BeTrue();
            (panels with { RightPanel = default }).Covers(new RectangleF(700, 100, 22, 14)).Should().BeFalse();
            (panels with { HideAll = true }).Covers(new RectangleF(320, 100, 50, 14)).Should().BeTrue();
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueText_IgnoresEmptyText()
        {
            var queue = new DeferredDrawQueue();

            queue.EnqueueText(string.Empty, new Vector2(1, 2), Color.White, 12);

            queue.GetPendingTextSnapshot().Should().BeEmpty();
            queue.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_GetPendingCount_TracksEnqueueAndFlush()
        {
            var q = new DeferredDrawQueue();
            q.GetPendingCount().Should().Be(0);

            q.EnqueueText("a", new Vector2(1, 2), Color.White, 12);
            q.EnqueueText("b", new Vector2(2, 3), Color.White, 12);
            q.GetPendingCount().Should().Be(2);

            q.Flush(null!);
            q.GetPendingCount().Should().Be(2);

            var gfx = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            q.Flush(gfx);
            q.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_FlushWithNullGraphics_DoesNotThrow()
        {
            var q = new DeferredDrawQueue();
            q.EnqueueFrame(new RectangleF(1, 2, 3, 4), Color.Blue, 1);
            q.Flush(null!);
            true.Should().BeTrue();
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_GetPendingCount_TracksEnqueueAndFlush()
        {
            var q = new DeferredDrawQueue();
            q.GetPendingCount().Should().Be(0);

            q.EnqueueFrame(new RectangleF(1, 2, 3, 4), Color.Blue, 1);
            q.EnqueueFrame(new RectangleF(5, 6, 7, 8), Color.Blue, 1);
            q.GetPendingCount().Should().Be(2);

            q.Flush(null!);
            q.GetPendingCount().Should().Be(2);

            var gfx = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            q.Flush(gfx);
            q.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueText_Load_PendingCountStaysAccurate_AcrossFlushes()
        {
            var q = new DeferredDrawQueue();

            for (int i = 0; i < 1000; i++)
                q.EnqueueText($"item-{i}", new Vector2(i, i + 1), Color.White, 12);


            q.GetPendingCount().Should().Be(1000);

            q.Flush(null!);
            q.GetPendingCount().Should().Be(1000);

            var gfx = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            q.Flush(gfx);
            q.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_Load_PendingCountStaysAccurate_AcrossFlushes()
        {
            var q = new DeferredDrawQueue();

            for (int i = 0; i < 1000; i++)
                q.EnqueueFrame(new RectangleF(i, i + 1, 10, 10), Color.Blue, 1);


            q.GetPendingCount().Should().Be(1000);

            q.Flush(null!);
            q.GetPendingCount().Should().Be(1000);

            var gfx = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            q.Flush(gfx);
            q.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredQueues_Flush_WithUninitializedGraphics_DoesNotThrow_AndClearsItems()
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueFrame(new RectangleF(1, 2, 3, 4), Color.Blue, 1);
            queue.EnqueueText("a", new Vector2(1, 2), Color.Red, 10);

            var gfxType = typeof(Graphics);
            var gfx = (Graphics)RuntimeHelpers.GetUninitializedObject(gfxType);

            queue.Flush(gfx);

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
            queue.GetPendingTextSnapshot().Should().BeEmpty();
        }

        [TestMethod]
        public void DeferredDrawQueue_ClearPending_ResetsBufferedEntries()
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueText("a", new Vector2(1, 1), Color.White, 12);
            queue.EnqueueText("b", new Vector2(2, 2), Color.White, 12);
            queue.EnqueueFrame(new RectangleF(0, 0, 10, 10), Color.White, 1);
            queue.GetPendingCount().Should().Be(3);

            queue.ClearPending();

            queue.GetPendingCount().Should().Be(0);
            queue.GetPendingTextSnapshot().Should().BeEmpty();
            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        [TestMethod]
        public void DeferredDrawQueue_HardCap_DropsOlderEntries_WhenBufferGrowsTooLarge()
        {
            var queue = new DeferredDrawQueue();
            for (int i = 0; i < 12000; i++)
                queue.EnqueueText($"line-{i}", new Vector2(i, i), Color.White, 12);


            queue.GetPendingCount().Should().BeLessOrEqualTo(8192);
            var snapshot = queue.GetPendingTextSnapshot();
            snapshot.Should().NotBeEmpty();
            snapshot[^1].Should().Be("line-11999");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DeferredDrawQueue_OutlinedText_UsesOneBufferedTextItemWithoutABackdrop()
        {
            var queue = new DeferredDrawQueue();

            queue.EnqueueOutlinedText("12", new Vector2(50, 25), Color.White, 16, FontAlign.Center, outline: 2);
            var items = (List<DeferredDrawItem>)RuntimeMemberAccessor.GetRequiredMemberValue(queue, "_items")!;

            DeferredDrawItem item = items.Should().ContainSingle().Which;
            item.Kind.Should().Be(DeferredDrawKind.Text);
            item.Text.Should().Be("12");
            item.Thickness.Should().Be(2);
            item.Shadow.Should().BeFalse();
        }

        [TestMethod]
        public void DeferredDrawQueue_GetPendingTextSnapshot_StartIndexSlicesBufferedEntries()
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueText("line-0", new Vector2(0, 0), Color.White, 12);
            queue.EnqueueText("line-1", new Vector2(1, 1), Color.White, 12);
            queue.EnqueueText("line-2", new Vector2(2, 2), Color.White, 12);

            string[] snapshot = queue.GetPendingTextSnapshot(startIndex: 1);

            snapshot.Should().Equal("line-1", "line-2");
        }

        [TestMethod]
        public void DeferredDrawQueue_GetPendingTextSnapshot_ReturnsEmpty_WhenStartIndexReachesBufferedCount()
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueText("line-0", new Vector2(0, 0), Color.White, 12);
            queue.EnqueueText("line-1", new Vector2(1, 1), Color.White, 12);

            string[] snapshot = queue.GetPendingTextSnapshot(startIndex: 2);

            snapshot.Should().BeEmpty();
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueText_SwallowsInternalBufferFailures()
        {
            var queue = new DeferredDrawQueue();
            typeof(DeferredDrawQueue)
                .GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(queue, null);

            Action act = () => queue.EnqueueText("line-0", new Vector2(0, 0), Color.White, 12);

            act.Should().NotThrow();
            queue.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_HardCap_DropsOlderEntries_WhenBufferGrowsTooLarge()
        {
            var queue = new DeferredDrawQueue();
            for (int i = 0; i < 12000; i++)
                queue.EnqueueFrame(new RectangleF(i, i, 10, 10), Color.White, 1);


            queue.GetPendingCount().Should().BeLessOrEqualTo(8192);
            var snapshot = queue.GetPendingFrameSnapshot();
            snapshot.Should().NotBeEmpty();
            snapshot[^1].Rectangle.X.Should().Be(11999);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_SwallowsInternalBufferFailures()
        {
            var queue = new DeferredDrawQueue();
            typeof(DeferredDrawQueue)
                .GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(queue, null);

            Action act = () => queue.EnqueueFrame(new RectangleF(0, 0, 10, 10), Color.White, 1);

            act.Should().NotThrow();
            queue.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_Flush_ReturnsImmediately_WhenGraphicsProvidedButNothingQueued()
        {
            var queue = new DeferredDrawQueue();
            var graphics = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));

            Action act = () => queue.Flush(graphics);

            act.Should().NotThrow();
            queue.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_Flush_AttributesElapsedPerSection()
        {
            var queue = new DeferredDrawQueue();
            queue.CurrentSection = RenderSection.BlightOverlay;
            queue.EnqueueLine(new NumericsVector2(1, 2), new NumericsVector2(3, 4), 2, Color.Red);
            queue.EnqueueText("lane", new Vector2(5, 6), Color.White, 0, FontAlign.Left);
            queue.CurrentSection = RenderSection.AltarOverlay;
            queue.EnqueueLine(new NumericsVector2(7, 8), new NumericsVector2(9, 10), 2, Color.Blue);

            var reported = new List<(RenderSection Section, double Ms)>();
            var graphics = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            queue.Flush(graphics, (section, ms) => reported.Add((section, ms)));

            reported.Should().Contain(entry => entry.Section == RenderSection.BlightOverlay);
            reported.Should().Contain(entry => entry.Section == RenderSection.AltarOverlay);
            reported.Should().NotContain(entry => entry.Section == RenderSection.Unknown);
        }

        [TestMethod]
        public void DeferredDrawQueue_Flush_WithoutSectionCallback_DoesNotAllocateSectionBuckets()
        {
            var queue = new DeferredDrawQueue();
            queue.EnqueueLine(new NumericsVector2(1, 2), new NumericsVector2(3, 4), 2, Color.Red);

            var graphics = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            Action act = () => queue.Flush(graphics);

            act.Should().NotThrow();
            queue.GetPendingCount().Should().Be(0);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueText_Flush_AttributesElapsedPerSection()
        {
            var queue = new DeferredDrawQueue();
            queue.CurrentSection = RenderSection.AltarOverlay;
            queue.EnqueueText("lane", new Vector2(1, 2), Color.White, 12);
            queue.CurrentSection = RenderSection.BlightOverlay;
            queue.EnqueueText("plot", new Vector2(3, 4), Color.White, 12);

            var reported = new List<(RenderSection Section, double Ms)>();
            var graphics = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            queue.Flush(graphics, (section, ms) => reported.Add((section, ms)));

            reported.Should().Contain(entry => entry.Section == RenderSection.AltarOverlay);
            reported.Should().Contain(entry => entry.Section == RenderSection.BlightOverlay);
        }

        [TestMethod]
        public void DeferredDrawQueue_EnqueueFrame_Flush_AttributesElapsedPerSection()
        {
            var queue = new DeferredDrawQueue();
            queue.CurrentSection = RenderSection.AltarOverlay;
            queue.EnqueueFrame(new RectangleF(1, 2, 3, 4), Color.Blue, 1);
            queue.CurrentSection = RenderSection.StrongboxOverlay;
            queue.EnqueueFrame(new RectangleF(5, 6, 7, 8), Color.Blue, 1);

            var reported = new List<(RenderSection Section, double Ms)>();
            var graphics = (Graphics)RuntimeHelpers.GetUninitializedObject(typeof(Graphics));
            queue.Flush(graphics, (section, ms) => reported.Add((section, ms)));

            reported.Should().Contain(entry => entry.Section == RenderSection.AltarOverlay);
            reported.Should().Contain(entry => entry.Section == RenderSection.StrongboxOverlay);
        }
    }
}
