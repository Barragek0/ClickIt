namespace ClickIt.Tests.Features.Strongboxes
{
    [TestClass]
    public class StrongboxOverlayTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void RefreshPolicy_UsesShortNonzeroInterval()
        {
            var policy = new StrongboxOverlay().RefreshPolicy;
            policy.Mode.Should().Be(OverlayRefreshMode.Throttled);
            policy.IntervalMs.Should().Be(6);
        }

        private static string LargeStrongboxPath => HostGame.IsPoE2
            ? "Metadata/Chests/StrongBoxes/LargeStrongboxHigh"
            : "Metadata/Chests/StrongBoxes/Large";

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("cartographer", "Metadata/Chests/StrongBoxes/Cartographer")]
        [DataRow("cartographer", "Metadata/Chests/StrongBoxes/CartographerLowMaps")]
        [DataRow("cartographer", "Metadata/Chests/StrongBoxes/CartographerMidMaps")]
        [DataRow("cartographer", "Metadata/Chests/StrongBoxes/CartographerHighMaps")]
        [DataRow("cartographer", "Metadata/Chests/StrongBoxes/CartographerEndMaps")]
        [DataRow("large", "Metadata/Chests/StrongBoxes/LargeHardMode")]
        [DataRow("regular", "Metadata/Chests/StrongBoxes/StrongboxHardMode")]
        [DataRow("vaal-vessel", "Metadata/Chests/StrongBoxes/VaalEmpoweredChest")]
        public void PoE1Catalog_RecognizesDocumentedStrongboxVariants(string id, string path)
        {
            var entry = ClickItSettings.StrongboxTableEntriesById[id];
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, entry.MetadataIdentifiers).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RenderFromLabels_RecognizesTheSelectedHostStrongbox()
        {
            bool poe2 = HostGame.IsPoE2;
            var settings = new ClickItSettings { StrongboxClickIds = [poe2 ? "large" : "arcanist"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);
            LabelOnGround label = CreateStrongboxLabel(poe2 ? LargeStrongboxPath : "Metadata/Chests/StrongBoxes/Arcanist",
                new RectangleF(50f, 60f, 100f, 40f), poe2 ? "Large Strongbox" : "Arcanist's Strongbox");

            overlay.Refresh(CreateRefreshContext(settings, [label], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().ContainSingle();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RenderFromLabels_ExcludesExpeditionStrongbox()
        {
            bool poe2 = HostGame.IsPoE2;
            var settings = new ClickItSettings { StrongboxClickIds = [poe2 ? "large" : "arcanist"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);
            string path = poe2 ? LargeStrongboxPath : "Metadata/Chests/StrongBoxes/Arcanist";
            LabelOnGround label = CreateStrongboxLabel(path + "/Expedition",
                new RectangleF(50f, 60f, 100f, 40f), poe2 ? "Large Strongbox" : "Arcanist's Strongbox");

            overlay.Refresh(CreateRefreshContext(settings, [label], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Chests/StrongBoxes/ArcanistExpedition", false)]
        [DataRow("Metadata/Chests/StrongBoxes/Arcanist/expedition", false)]
        [DataRow("Metadata/Chests/StrongBoxes/ArcanistExpeditionExtra", true)]
        [DataRow("Metadata/Chests/StrongBoxes/Arcanist", true)]
        public void ExpeditionSuffixOverridesUniqueStrongboxSetting(string path, bool expected)
        {
            StrongboxOverlay.IsStrongboxClickableBySettings(path, "Strongbox", ["special:strongbox-unique"], [], true)
                .Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RenderFromLabels_UsesKnownPathWhenRenderNameIsUnavailable()
        {
            bool poe2 = HostGame.IsPoE2;
            var settings = new ClickItSettings { StrongboxClickIds = [poe2 ? "researcher" : "arcanist"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);
            LabelOnGround label = CreateStrongboxLabel(poe2 ? "Metadata/Chests/StrongBoxes/ResearchStrongboxHigh" : "Metadata/Chests/StrongBoxes/Arcanist",
                new RectangleF(50f, 60f, 100f, 40f), string.Empty);

            overlay.Refresh(CreateRefreshContext(settings, [label], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().ContainSingle();
        }

        [TestMethod]
        public void ContainsStrongboxUniqueIdentifier_ReturnsTrue_WhenSpecialIdentifierExists()
        {
            bool contains = StrongboxOverlay.ContainsStrongboxUniqueIdentifier(
                ["metadata/a", "special:strongbox-unique", "metadata/b"]);

            contains.Should().BeTrue();
            StrongboxOverlay.ContainsStrongboxUniqueIdentifier(["SPECIAL:STRONGBOX-UNIQUE"]).Should().BeTrue();
        }

        [TestMethod]
        public void ContainsStrongboxUniqueIdentifier_ReturnsFalse_WhenMissingOrEmpty()
        {
            StrongboxOverlay.ContainsStrongboxUniqueIdentifier([]).Should().BeFalse();
            StrongboxOverlay.ContainsStrongboxUniqueIdentifier(["metadata/a", "metadata/b"]).Should().BeFalse();
            StrongboxOverlay.ContainsStrongboxUniqueIdentifier(null).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ContainsStrongboxUniqueIdentifier_RespectsIndexedListShrinkingDuringRead()
        {
            StrongboxOverlay.ContainsStrongboxUniqueIdentifier(new ShrinkingMetadataList()).Should().BeFalse();
            MethodInfo method = typeof(MechanicClassifier).GetMethod("ContainsStrongboxUniqueIdentifier", BindingFlags.Static | BindingFlags.NonPublic)!;
            ((bool)method.Invoke(null, [new ShrinkingMetadataList()])!).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ContainsStrongboxUniqueIdentifier_RespectsIndexedListGrowingDuringRead()
        {
            StrongboxOverlay.ContainsStrongboxUniqueIdentifier(new GrowingMetadataList()).Should().BeTrue();
            MethodInfo method = typeof(MechanicClassifier).GetMethod("ContainsStrongboxUniqueIdentifier", BindingFlags.Static | BindingFlags.NonPublic)!;
            ((bool)method.Invoke(null, [new GrowingMetadataList()])!).Should().BeTrue();
        }

        private sealed class GrowingMetadataList : IReadOnlyList<string>
        {
            private bool _read;
            public int Count => _read ? 2 : 1;
            public string this[int index]
            {
                get
                {
                    _read = true;
                    return index == 0 ? "metadata/other" : "special:strongbox-unique";
                }
            }

            public IEnumerator<string> GetEnumerator() => throw new InvalidOperationException("The list uses indexed reads.");
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private sealed class ShrinkingMetadataList : IReadOnlyList<string>
        {
            private bool _read;
            public int Count => _read ? 1 : 2;
            public string this[int index]
            {
                get
                {
                    if (index != 0) throw new InvalidOperationException("The list has shrunk.");
                    _read = true;
                    return "metadata/other";
                }
            }

            public IEnumerator<string> GetEnumerator() => throw new InvalidOperationException("The list uses indexed reads.");
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnknownRarity_WithUniqueExcluded_UsesHostPolicy()
        {
            StrongboxOverlay.IsStrongboxClickableBySettings("Metadata/Chests/StrongBoxes/Arcanist", "Arcanist's Strongbox",
                ["Metadata/Chests/StrongBoxes/Arcanist"], ["special:strongbox-unique"], null)
                .Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        public void IsStrongboxClickableBySettings_UniqueStrongbox_RespectsUniqueIdentifierLists()
        {
            string path = "Metadata/Chests/StrongBoxes/Arcanist";
            string name = "Arcanist's Strongbox";

            bool clickable = StrongboxOverlay.IsStrongboxClickableBySettings(
                path,
                name,
                new List<string> { "special:strongbox-unique" },
                new List<string>(),
                true);

            bool blocked = StrongboxOverlay.IsStrongboxClickableBySettings(
                path,
                name,
                new List<string> { "special:strongbox-unique" },
                new List<string> { "special:strongbox-unique" },
                true);

            clickable.Should().BeTrue();
            blocked.Should().BeFalse();
        }

        [TestMethod]
        public void IsStrongboxClickableBySettings_NonUnique_UsesDontClickPrecedence()
        {
            string path = "Metadata/Chests/StrongBoxes/Arcanist";
            string name = "Arcanist's Strongbox";

            bool clickable = StrongboxOverlay.IsStrongboxClickableBySettings(
                path,
                name,
                new List<string> { "StrongBoxes/Arcanist" },
                new List<string>(),
                false);

            bool blocked = StrongboxOverlay.IsStrongboxClickableBySettings(
                path,
                name,
                new List<string> { "StrongBoxes/Arcanist" },
                new List<string> { "StrongBoxes/Arcanist" },
                false);

            clickable.Should().BeTrue();
            blocked.Should().BeFalse();
        }

        [TestMethod]
        public void IsStrongboxClickableBySettings_ReturnsFalse_WhenPathOrClickMetadataIsMissing()
        {
            StrongboxOverlay.IsStrongboxClickableBySettings(
                string.Empty,
                "Arcanist's Strongbox",
                ["StrongBoxes/Arcanist"],
                [],
                false).Should().BeFalse();

            StrongboxOverlay.IsStrongboxClickableBySettings(
                "Metadata/Chests/StrongBoxes/Arcanist",
                "Arcanist's Strongbox",
                [],
                [],
                false).Should().BeFalse();
        }

        [TestMethod]
        public void HasMatchingSnapshot_ReturnsExpected_ForNullAndEquivalentSets()
        {
            InvokeHasMatchingSnapshot(currentIds: null, snapshot: null).Should().BeTrue();
            InvokeHasMatchingSnapshot(currentIds: ["arcanist"], snapshot: null).Should().BeFalse();
            InvokeHasMatchingSnapshot(currentIds: ["arcanist", "artisan"], snapshot: ["artisan", "arcanist"]).Should().BeTrue();
            InvokeHasMatchingSnapshot(currentIds: ["arcanist"], snapshot: ["artisan"]).Should().BeFalse();
        }

        [TestMethod]
        public void EnsureStrongboxMetadataCache_RefreshesCachedMetadata_WhenSettingsChange()
        {
            var settings = new ClickItSettings
            {
                StrongboxClickIds = ["large"],
                StrongboxDontClickIds = [HostGame.IsPoE2 ? "researcher" : "ornate"]
            };
            var overlay = new StrongboxOverlay();

            InvokeEnsureStrongboxMetadataCache(overlay, settings);

            IReadOnlyList<string> initialClickMetadata = GetCachedMetadata(overlay, "_cachedClickMetadata");
            IReadOnlyList<string> initialDontClickMetadata = GetCachedMetadata(overlay, "_cachedDontClickMetadata");

            initialClickMetadata.Should().Contain(metadata => metadata.Contains("Large", StringComparison.OrdinalIgnoreCase));
            initialDontClickMetadata.Should().Contain(metadata => metadata.Contains(HostGame.IsPoE2 ? "Research" : "Ornate", StringComparison.OrdinalIgnoreCase));

            settings.StrongboxClickIds = [HostGame.IsPoE2 ? "researcher" : "ornate"];
            settings.StrongboxDontClickIds = ["large"];

            InvokeEnsureStrongboxMetadataCache(overlay, settings);

            IReadOnlyList<string> updatedClickMetadata = GetCachedMetadata(overlay, "_cachedClickMetadata");
            IReadOnlyList<string> updatedDontClickMetadata = GetCachedMetadata(overlay, "_cachedDontClickMetadata");

            updatedClickMetadata.Should().Contain(metadata => metadata.Contains(HostGame.IsPoE2 ? "Research" : "Ornate", StringComparison.OrdinalIgnoreCase));
            updatedClickMetadata.Should().NotContain(metadata => metadata.Contains("Large", StringComparison.OrdinalIgnoreCase));
            updatedDontClickMetadata.Should().Contain(metadata => metadata.Contains("Large", StringComparison.OrdinalIgnoreCase));
            updatedDontClickMetadata.Should().NotContain(metadata => metadata.Contains(HostGame.IsPoE2 ? "Research" : "Ornate", StringComparison.OrdinalIgnoreCase));
        }

        [TestMethod]
        public void RenderFromLabels_EnqueuesFrame_ForOnScreenClickableStrongbox()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            overlay.Refresh(CreateRefreshContext(settings, [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50f, 60f, 100f, 40f))], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().ContainSingle();
        }

        [TestMethod]
        public void RenderFromLabels_SkipsStrongboxFullyOffScreen()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            overlay.Refresh(CreateRefreshContext(settings, [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(9000f, 9000f, 100f, 40f))], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        [TestMethod]
        public void RenderFromLabels_SkipsOnScreenNonStrongboxLabel()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            overlay.Refresh(CreateRefreshContext(settings, [CreateStrongboxLabel("Metadata/Items/Currency/Orb", new RectangleF(50f, 60f, 100f, 40f))], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        [TestMethod]
        public void Refresh_RescansLabels_WhenLabelSetChanges()
        {
            // Refresh runs every frame; the expensive scan re-runs only when the label snapshot or render state changes (the label-ref guard short-circuits unchanged calls).
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            overlay.Refresh(CreateRefreshContext(settings, [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50f, 60f, 100f, 40f))], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));
            queue.GetPendingFrameSnapshot().Should().ContainSingle();

            // A later refresh with a new label set picks it up immediately.
            queue.ClearPending();
            overlay.Refresh(CreateRefreshContext(settings, [], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));
            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        [TestMethod]
        public void Refresh_DoesNotRescan_WhenLabelSnapshotUnchanged()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            IReadOnlyList<LabelOnGround> labels = [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50f, 60f, 100f, 40f))];
            overlay.Refresh(CreateRefreshContext(settings, labels, window));

            GetPrivateField<IReadOnlyList<LabelOnGround>>(overlay, "_lastScannedLabels").Should().BeSameAs(labels);

            // Same snapshot instance again — the guard short-circuits (the cached reference stays).
            overlay.Refresh(CreateRefreshContext(settings, labels, window));
            GetPrivateField<IReadOnlyList<LabelOnGround>>(overlay, "_lastScannedLabels").Should().BeSameAs(labels);
        }

        [TestMethod]
        public void Refresh_SkipsDisabledOverlayAndResumesWhenEnabled()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var overlay = new StrongboxOverlay();
            var queue = new DeferredDrawQueue();
            RectangleF window = new(100f, 100f, 1280f, 720f);
            IReadOnlyList<LabelOnGround> labels = [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50f, 60f, 100f, 40f))];
            settings.ShowStrongboxFrames.Value = false;

            overlay.IsEnabled(settings).Should().BeFalse();
            overlay.Refresh(CreateRefreshContext(settings, labels, window));
            GetPrivateField<IReadOnlyList<LabelOnGround>>(overlay, "_lastScannedLabels").Should().BeNull();

            settings.ShowStrongboxFrames.Value = true;
            overlay.Refresh(CreateRefreshContext(settings, labels, window));
            overlay.Draw(CreateDrawContext(settings, window, queue));
            queue.GetPendingFrameSnapshot().Should().ContainSingle();
            GetPrivateField<IReadOnlyList<LabelOnGround>>(overlay, "_lastScannedLabels").Should().BeSameAs(labels);

            settings.ShowStrongboxFrames.Value = false;
            queue.ClearPending();
            overlay.Refresh(CreateRefreshContext(settings, labels, window));
            overlay.Draw(CreateDrawContext(settings, window, queue));
            GetPrivateField<IReadOnlyList<LabelOnGround>>(overlay, "_lastScannedLabels").Should().BeNull();
            queue.GetPendingFrameSnapshot().Should().BeEmpty();
            settings.StrongboxClickIds.Should().Contain("large");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Refresh_PublishesNewSnapshotOnlyWhenLockStateChanges()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var overlay = new StrongboxOverlay();
            var chest = (StrongboxChestProbe)RuntimeHelpers.GetUninitializedObject(typeof(StrongboxChestProbe));
            IReadOnlyList<LabelOnGround> labels = [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50, 60, 100, 40), chest: chest)];
            RectangleF window = new(100, 100, 1280, 720);
            overlay.Refresh(CreateRefreshContext(settings, labels, window));
            object holder = typeof(StrongboxOverlay).GetField("_snapshot", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(overlay)!;
            PropertyInfo current = holder.GetType().GetProperty("Current")!;
            var original = (System.Collections.IList)current.GetValue(holder)!;
            original.Count.Should().Be(1);

            overlay.Refresh(CreateRefreshContext(settings, labels, window));
            current.GetValue(holder).Should().BeSameAs(original);
            chest.IsLocked = true;
            overlay.Refresh(CreateRefreshContext(settings, labels, window));

            var updated = (System.Collections.IList)current.GetValue(holder)!;
            updated.Should().NotBeSameAs(original);
            PropertyInfo locked = original[0]!.GetType().GetProperty("IsLocked")!;
            ((bool)locked.GetValue(original[0])!).Should().BeFalse();
            ((bool)locked.GetValue(updated[0])!).Should().BeTrue();
        }

        [TestMethod]
        public void Refresh_Rescans_WhenRenderStateChanges()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            IReadOnlyList<LabelOnGround> first = [CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50f, 60f, 100f, 40f))];
            overlay.Refresh(CreateRefreshContext(settings, first, window));

            // Changing the click filter replaces the cached metadata -> different render state.
            settings.StrongboxClickIds = ["ornate"];
            IReadOnlyList<LabelOnGround> second = [CreateStrongboxLabel(HostGame.IsPoE2 ? "Metadata/Chests/StrongBoxes/OrnateStrongboxHigh" : "Metadata/Chests/StrongBoxes/Ornate", new RectangleF(50f, 60f, 100f, 40f))];
            overlay.Refresh(CreateRefreshContext(settings, second, window));

            GetPrivateField<IReadOnlyList<LabelOnGround>>(overlay, "_lastScannedLabels").Should().BeSameAs(second);
        }

        [TestMethod]
        public void Draw_GreenUnopenedBox_HugsChild0Frame()
        {
            // Unopened (green) boxes hug the label's Child[0] text frame — the base label element is bigger before the strongbox opens, so the box must be drawn around the child.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            StrongboxProbeElement label = new(new RectangleF(50f, 60f, 100f, 40f))
            {
                Child0 = new StrongboxProbeElement(new RectangleF(55f, 65f, 30f, 20f)),
            };
            LabelOnGround sb = CreateStrongboxLabel(LargeStrongboxPath, label.GetClientRect(), labelElement: label);

            overlay.Refresh(CreateRefreshContext(settings, [sb], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            var frames = queue.GetPendingFrameSnapshot();
            frames.Should().ContainSingle();
            frames[0].Rectangle.X.Should().Be(55f);
            frames[0].Rectangle.Y.Should().Be(65f);
            frames[0].Rectangle.Width.Should().Be(30f);
        }

        [TestMethod]
        public void Draw_GreenUnopenedBox_FallsBackToLabelRect_WhenNoChild()
        {
            // Unopened (green) with no readable child frame falls back to the label element rect.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            LabelOnGround sb = CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(50f, 60f, 100f, 40f));

            overlay.Refresh(CreateRefreshContext(settings, [sb], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            var frames = queue.GetPendingFrameSnapshot();
            frames.Should().ContainSingle();
            frames[0].Rectangle.X.Should().Be(50f);
            frames[0].Rectangle.Y.Should().Be(60f);
            frames[0].Rectangle.Width.Should().Be(100f);
        }

        [TestMethod]
        public void Draw_RedOpenedBox_UsesLabelElementRect()
        {
            // Regression: opened (red) boxes must use the label element rect — the same geometry the click pipeline uses — not the Child[0] frame, which is rebuilt and sits at a wrong offset once the strongbox opens (caused red boxes in incorrect places).
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            StrongboxProbeElement label = new(new RectangleF(50f, 60f, 100f, 40f))
            {
                Child0 = new StrongboxProbeElement(new RectangleF(55f, 65f, 30f, 20f)),
            };
            Chest chest = (StrongboxChestProbe)RuntimeHelpers.GetUninitializedObject(typeof(StrongboxChestProbe));
            ((StrongboxChestProbe)chest).IsLocked = true;
            LabelOnGround sb = CreateStrongboxLabel(LargeStrongboxPath, label.GetClientRect(), labelElement: label, chest: chest);

            overlay.Refresh(CreateRefreshContext(settings, [sb], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            var frames = queue.GetPendingFrameSnapshot();
            frames.Should().ContainSingle();
            frames[0].Rectangle.X.Should().Be(50f);
            frames[0].Rectangle.Y.Should().Be(60f);
            frames[0].Rectangle.Width.Should().Be(100f);
        }

        [TestMethod]
        public void Draw_RendersStrongbox_ThatWasOffScreenAtScanTime()
        {
            // Regression: the scan must cache strongboxes by label identity, not on-screen state. A strongbox that was off-screen when the snapshot was built renders the moment any part of its label is on screen at draw time — no rescan required.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            // Off-screen at refresh time (label rect far outside the window)…
            StrongboxProbeLabel probe = (StrongboxProbeLabel)CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(9000f, 9000f, 100f, 40f));
            IReadOnlyList<LabelOnGround> labels = [probe];
            overlay.Refresh(CreateRefreshContext(settings, labels, window));

            // …but the label element is now on screen at draw time: the frame must render without another refresh (the cached entry projects the live label rect per frame).
            probe.Label = new StrongboxProbeElement(new RectangleF(50f, 60f, 100f, 40f));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            var frames = queue.GetPendingFrameSnapshot();
            frames.Should().ContainSingle();
            frames[0].Rectangle.X.Should().Be(50f);
            frames[0].Rectangle.Y.Should().Be(60f);
            frames[0].Rectangle.Width.Should().Be(100f);
        }

        [TestMethod]
        public void Draw_GreenBox_FallsBackToLabelRect_WhenChildIsNearOrigin()
        {
            // Regression: a label entering/leaving the screen edge reports its Child[0] local rect near the window's top-left corner while the parent label is elsewhere. The box must not flash at the corner; it falls back to the positioned parent label rect.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            StrongboxProbeElement label = new(new RectangleF(50f, 60f, 100f, 40f))
            {
                Child0 = new StrongboxProbeElement(new RectangleF(5f, 5f, 30f, 20f)),
            };
            LabelOnGround sb = CreateStrongboxLabel(LargeStrongboxPath, label.GetClientRect(), labelElement: label);

            overlay.Refresh(CreateRefreshContext(settings, [sb], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            var frames = queue.GetPendingFrameSnapshot();
            frames.Should().ContainSingle();
            frames[0].Rectangle.X.Should().Be(50f);
            frames[0].Rectangle.Y.Should().Be(60f);
        }

        [TestMethod]
        public void Draw_GreenBox_FallsBackToLabelRect_WhenChildIsOutsideLabel()
        {
            // Regression: a mid-layout child can report a rect far from its parent label (not near the origin). The box must not render at the wrong position; it falls back to the label.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            StrongboxProbeElement label = new(new RectangleF(50f, 60f, 100f, 40f))
            {
                Child0 = new StrongboxProbeElement(new RectangleF(400f, 300f, 30f, 20f)),
            };
            LabelOnGround sb = CreateStrongboxLabel(LargeStrongboxPath, label.GetClientRect(), labelElement: label);

            overlay.Refresh(CreateRefreshContext(settings, [sb], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            var frames = queue.GetPendingFrameSnapshot();
            frames.Should().ContainSingle();
            frames[0].Rectangle.X.Should().Be(50f);
            frames[0].Rectangle.Y.Should().Be(60f);
        }

        [TestMethod]
        public void Draw_SkipsStrongbox_WhenLabelRectIsAtOrigin()
        {
            // A rebuilt label element (strongbox opening) briefly reports an origin rect; no frame is drawn rather than flashing at the window's top-left.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            LabelOnGround sb = CreateStrongboxLabel(LargeStrongboxPath, new RectangleF(0f, 0f, 100f, 40f));

            overlay.Refresh(CreateRefreshContext(settings, [sb], window));
            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        [TestMethod]
        public void Draw_BeforeFirstRefresh_DoesNotThrow()
        {
            // Regression: the snapshot must start empty (not null) so the first frame after plugin load — before the refresh coroutine's first iteration — cannot NRE while iterating.
            var settings = new ClickItSettings { StrongboxClickIds = ["large"] };
            var queue = new DeferredDrawQueue();
            var overlay = new StrongboxOverlay();
            RectangleF window = new(100f, 100f, 1280f, 720f);

            overlay.Draw(CreateDrawContext(settings, window, queue));

            queue.GetPendingFrameSnapshot().Should().BeEmpty();
        }

        private static OverlayRefreshContext CreateRefreshContext(ClickItSettings settings, IReadOnlyList<LabelOnGround>? labels, RectangleF window)
            => new(GameController: null, Labels: labels, WindowArea: window, Settings: settings);

        private static OverlayRenderContext CreateDrawContext(ClickItSettings settings, RectangleF window, DeferredDrawQueue queue)
            => new(settings, GameController: null, Graphics: null, WindowArea: window, Labels: null, queue);

        private static LabelOnGround CreateStrongboxLabel(string path, RectangleF rect, string? renderName = null, StrongboxProbeElement? labelElement = null, Chest? chest = null)
        {
            renderName ??= path.Contains("/Large", StringComparison.OrdinalIgnoreCase) ? "Large Strongbox" : "Strongbox";
            Entity item = EntityProbeFactory.Create(path: path, renderName: renderName);
            ((EntityProbe)item).Rarity = MonsterRarity.White;
            if (chest != null)
                EntityProbeFactory.WithComponent<Chest>(item, chest);
            StrongboxProbeLabel label = (StrongboxProbeLabel)RuntimeHelpers.GetUninitializedObject(typeof(StrongboxProbeLabel));
            label.ItemOnGround = item;
            label.Label = labelElement ?? new StrongboxProbeElement(rect);
            return label;
        }

        public sealed class StrongboxProbeLabel : LabelOnGround
        {
            public new Entity? ItemOnGround { get; set; }

            public new Element? Label { get; set; }
        }

        public sealed class StrongboxProbeElement(RectangleF clientRect) : Element
        {
            public new bool IsValid { get; set; } = true;

            public Element? Child0 { get; set; }

            public override RectangleF GetClientRect() => clientRect;

            public new object? GetChildAtIndex(int index) => index == 0 ? Child0 : null;
        }

        // Chest-derived probe so DynamicAccess.GetComponent<Chest>() resolves it; the `new` IsLocked hides the base memory-read getter (read through DynamicAccess, like the classifier).
        public sealed class StrongboxChestProbe : Chest
        {
            public new bool IsLocked { get; set; }
        }

        private static bool InvokeHasMatchingSnapshot(HashSet<string>? currentIds, HashSet<string>? snapshot)
        {
            MethodInfo method = typeof(StrongboxOverlay).GetMethod("HasMatchingSnapshot", BindingFlags.Static | BindingFlags.NonPublic)!;
            method.Should().NotBeNull();
            return (bool)method.Invoke(null, [currentIds, snapshot])!;
        }

        private static void InvokeEnsureStrongboxMetadataCache(StrongboxOverlay overlay, ClickItSettings settings)
        {
            MethodInfo method = typeof(StrongboxOverlay).GetMethod("EnsureStrongboxMetadataCache", BindingFlags.Instance | BindingFlags.NonPublic)!;
            method.Should().NotBeNull();
            method.Invoke(overlay, [settings]);
        }

        private static IReadOnlyList<string> GetCachedMetadata(StrongboxOverlay overlay, string fieldName)
            => (IReadOnlyList<string>)typeof(StrongboxOverlay)
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(overlay)!;

        private static T GetPrivateField<T>(StrongboxOverlay overlay, string fieldName)
            => (T)typeof(StrongboxOverlay)
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(overlay)!;
    }
}
