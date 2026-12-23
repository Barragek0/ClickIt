namespace ClickIt.Tests.Features.Click
{
    using global::ClickIt.Features.Pricing;

    [TestClass]
    public class OffscreenTraversalTargetResolverTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void TraversalValidity_RejectsInvalidEntityWhenWalkingIsDisabled()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = false;
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider());
            var item = (EntityProbe)EntityProbeFactory.Create(
                path: "Metadata/MiscellaneousObjects/WorldItem", address: 42, isValid: false);

            resolver.IsTraversalEntityValid(item).Should().BeFalse();
            item.IsValid = true;
            resolver.IsTraversalEntityValid(item).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CurrencyTraversal_PrefersTrackedOffscreenObjectAndRechecksState()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            var currency = (EntityProbe)EntityProbeFactory.Create(
                path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos",
                address: 42, distancePlayer: 100f);
            GameController source = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(currency);
            var controller = (ManualCursorLabelSelectorTests.FakeGameControllerShim)RuntimeHelpers.GetUninitializedObject(
                typeof(ManualCursorLabelSelectorTests.FakeGameControllerShim));
            RuntimeMemberAccessor.SetRequiredMember(controller, nameof(GameController.Window), RuntimeMemberAccessor.GetRequiredMemberValue(source, nameof(GameController.Window)));
            RuntimeMemberAccessor.SetRequiredMember(controller, nameof(GameController.EntityListWrapper), RuntimeMemberAccessor.GetRequiredMemberValue(source, nameof(GameController.EntityListWrapper)));
            var camera = new ManualCursorLabelSelectorTests.FakeCameraShim
            {
                Projection = new ManualCursorLabelSelectorTests.FakeProjectedPoint { X = 2000f, Y = 1000f }
            };
            controller.Game = new ManualCursorLabelSelectorTests.FakeGameShim
            {
                IngameState = new ManualCursorLabelSelectorTests.FakeIngameStateShim
                {
                    Camera = camera
                }
            };
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider(), controller,
                static (_, _) => true);
            try
            {
                if (HostGame.IsPoE2)
                {
                    resolver.ResolveCursedCurrencyWalkTarget().Should().BeNull();
                    return;
                }
                resolver.ResolveCursedCurrencyWalkTarget().Should().BeSameAs(currency);
                (resolver.ResolveCursedCurrencyWalkTarget(new HashSet<long> { 42 }) == null).Should().BeTrue();
                resolver.ResolveCursedCurrencyWalkTarget(new HashSet<long> { 43 }).Should().BeSameAs(currency);
                var second = (EntityProbe)EntityProbeFactory.Create(
                    path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/Other", address: 43, distancePlayer: 150f);
                var tracked = (Dictionary<long, Entity>)RuntimeMemberAccessor.GetRequiredMemberValue(EntityEventHub.Instance, "_ultimatumCursedCurrency")!;
                tracked[43] = second;
                resolver.ResolveCursedCurrencyWalkTarget(new HashSet<long> { 42 }).Should().BeSameAs(second);
                tracked.Remove(43);
                currency.IsOpened = true;
                resolver.ResolveCursedCurrencyWalkTarget().Should().BeNull();
                currency.IsOpened = false;
                settings.ClickUltimatumCursedCurrency.Value = false;
                resolver.ResolveCursedCurrencyWalkTarget().Should().BeNull();
            }
            finally
            {
                EntityEventHub.Instance.Dispose();
            }
        }
        [TestMethod]
        [TestCategory("Regression")]
        public void CursedCurrencyWalkEligibility_RechecksLiveSettingAndEntityState()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider());
            var target = (EntityProbe)EntityProbeFactory.Create(
                path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos",
                address: 42, distancePlayer: 100f);

            resolver.IsEligibleCursedCurrencyWalkTarget(target).Should().Be(!HostGame.IsPoE2);
            settings.ClickUltimatumCursedCurrency.Value = false;
            resolver.IsEligibleCursedCurrencyWalkTarget(target).Should().BeFalse();
            settings.ClickUltimatumCursedCurrency.Value = true;
            target.IsOpened = true;
            resolver.IsEligibleCursedCurrencyWalkTarget(target).Should().BeFalse();
            target.IsOpened = false;
            target.IsTargetable = false;
            resolver.IsEligibleCursedCurrencyWalkTarget(target).Should().BeFalse();
            target.IsTargetable = true;
            target.IsHidden = true;
            resolver.IsEligibleCursedCurrencyWalkTarget(target).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void CachedAzuriteController_RechecksSettingBeforeReuse()
        {
            var settings = new ClickItSettings();
            settings.ClickAzuriteVeins.Value = true;
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider());
            Entity target = EntityProbeFactory.Create(
                path: "Metadata/Terrain/Leagues/Delve/Objects/EncounterControlObjects/AzuriteEncounterController",
                address: 42, isTargetable: true);
            RuntimeMemberAccessor.SetRequiredMember(resolver, "_cachedWalkTarget", target);
            RuntimeMemberAccessor.SetRequiredMember(resolver, "_cachedWalkTargetAtMs", Environment.TickCount64);

            if (HostGame.IsPoE2)
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeNull();
            else
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeSameAs(target);
            settings.ClickAzuriteVeins.Value = false;
            resolver.ResolveNearestOffscreenWalkTarget().Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, false, true)]
        [DataRow(false, true, false)]
        [DataRow(false, false, false)]
        public void CachedAzuriteController_UsesAzuriteVeinSetting(bool azurite, bool initiators, bool expected)
        {
            var settings = new ClickItSettings();
            settings.ClickAzuriteVeins.Value = azurite;
            settings.ClickDelveSpawners.Value = initiators;
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider());
            Entity target = EntityProbeFactory.Create(
                path: "Metadata/Terrain/Leagues/Delve/Objects/EncounterControlObjects/AzuriteEncounterController",
                address: 42, isTargetable: true);
            RuntimeMemberAccessor.SetRequiredMember(resolver, "_cachedWalkTarget", target);
            RuntimeMemberAccessor.SetRequiredMember(resolver, "_cachedWalkTargetAtMs", Environment.TickCount64);

            (resolver.ResolveNearestOffscreenWalkTarget() == target).Should().Be(expected && !HostGame.IsPoE2);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(0, true)]
        [DataRow(1, false)]
        [DataRow(-1, false)]
        [DataRow(null, false)]
        public void DelveAzuriteShard_RequiresStationaryMagneticComponent(int? force, bool expected)
        {
            const string path = "Metadata/Terrain/Leagues/Delve/Objects/DelveAzuriteShard";
            Entity shard = EntityProbeFactory.Create(path: path, isTargetable: true);
            if (force.HasValue)
                EntityProbeFactory.WithComponent<Magnetic>(shard, new MagneticProbe { Force = force.Value });

            MechanicClassifier.CanClickGroundAzurite(shard).Should().Be(expected);
            OffscreenPathingMath.IsEligibleDelveTraversalTarget(shard, path).Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, true)]
        [DataRow(false, false)]
        public void DelveAzuriteTraversal_RequiresTargetableEntity(bool targetable, bool expected)
        {
            const string path = "Metadata/Terrain/Leagues/Delve/Objects/EncounterControlObjects/AzuriteEncounterController";
            Entity target = EntityProbeFactory.Create(path: path, address: 42, isTargetable: targetable);
            OffscreenPathingMath.IsEligibleDelveTraversalTarget(target, path).Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void OtherTraversalTargets_DoNotGainDelveTargetabilityRequirement()
        {
            Entity target = EntityProbeFactory.Create(path: "Metadata/AreaTransition/Test", isTargetable: false);
            OffscreenPathingMath.IsEligibleDelveTraversalTarget(target, "Metadata/AreaTransition/Test").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnlabelledDelveChest_CanBeApproachedOnScreenOnlyWhileUnopenedAndTargetable()
        {
            const string path = "Metadata/Chests/DelveChests/FossilTest";
            Entity target = EntityProbeFactory.Create(path: path, address: 42, type: EntityType.Chest);
            var chest = new TraversalChestProbe();
            EntityProbeFactory.WithComponent<Chest>(target, chest);

            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(target, path, []).Should().BeTrue();
            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(target, path, null).Should().BeFalse();
            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(target, "Metadata/Terrain/Leagues/Delve/Objects/EncounterSpawners/WaterSpawnerEffect", []).Should().BeFalse();
            chest.IsOpened = true;
            MechanicClassifier.IsUnopenedTargetableChest(target).Should().BeFalse();
            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(target, path, []).Should().BeFalse();
            chest.IsOpened = false;
            ((EntityProbe)target).IsTargetable = false;
            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(target, path, []).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnlabelledDelveChest_WithVisibleLabel_IsNotApproachedAsUnlabelled()
        {
            const string path = "Metadata/Chests/DelveChests/FossilTest";
            Entity target = EntityProbeFactory.Create(path: path, address: 42, type: EntityType.Chest);
            EntityProbeFactory.WithComponent<Chest>(target, new TraversalChestProbe());
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(target);

            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(target, path, [label]).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CachedChestRequiresReadableUnopenedState()
        {
            const string path = "Metadata/Chests/Conquerors/SuppliesChestCampaign";
            var snapshot = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(5, 10), path, "", null,
                101, 102, "Supplies", LabelMechanicId: MechanicIds.ConquerorsChests);
            Entity target = EntityProbeFactory.Create(path: path, type: EntityType.Chest, isValid: false);
            OffscreenTraversalTargetResolver.CanApproachCachedMechanicChest(snapshot, target).Should().BeFalse();

            var chest = new TraversalChestProbe();
            EntityProbeFactory.WithComponent<Chest>(target, chest);
            OffscreenTraversalTargetResolver.CanApproachCachedMechanicChest(snapshot, target).Should().BeTrue();

            chest.IsOpened = true;
            OffscreenTraversalTargetResolver.CanApproachCachedMechanicChest(snapshot, target).Should().BeFalse();
        }

        public sealed class TraversalChestProbe : Chest
        {
            public new bool IsOpened { get; set; }
        }

        [TestMethod]
        [TestCategory("Parity")]
        [DataRow("Chests/DelveChests/TangledFossil", true, true)]
        [DataRow("Chests/DelveChests/TangledFossil", false, false)]
        [DataRow("Terrain/Leagues/Delve/Objects/DelveAzuriteShard", true, false)]
        [DataRow("Terrain/Leagues/Delve/Objects/EncounterSpawners/WaterSpawnerEffect", true, false)]
        [DataRow("Terrain/Leagues/Delve/Objects/DelveNode", true, false)]
        public void UnlabelledOnscreenApproach_UsesTheExactDelveAllowlist(string metadata, bool targetable, bool expected)
        {
            string path = "Metadata/" + metadata;
            Entity entity = EntityProbeFactory.Create(path: path, address: 42, isTargetable: targetable);

            OffscreenTraversalTargetResolver.CanApproachUnlabelledDelveTarget(entity, path, []).Should().Be(expected);
        }

        [TestMethod]
        public void ResolveNearestOffscreenWalkTarget_ReturnsNull_AndDoesNotRefreshPriorities_WhenNoCandidateSourcesExist()
        {
            var settings = new ClickItSettings();
            var snapshotProvider = new CountingMechanicPrioritySnapshotProvider();
            var resolver = CreateResolver(settings, snapshotProvider);

            Entity? result = resolver.ResolveNearestOffscreenWalkTarget();

            result.Should().BeNull();
            snapshotProvider.RefreshCalls.Should().Be(0);
        }

        [TestMethod]
        public void ResolveNearestOffscreenWalkTarget_ReturnsNull_WhenShrinesEnabledButEntityGraphIsUnavailable()
        {
            var settings = new ClickItSettings();
            settings.ClickShrines.Value = true;
            var snapshotProvider = new CountingMechanicPrioritySnapshotProvider();
            var resolver = CreateResolver(settings, snapshotProvider);

            Entity? result = resolver.ResolveNearestOffscreenWalkTarget();

            result.Should().BeNull();
            snapshotProvider.RefreshCalls.Should().Be(0);
        }

        [TestMethod]
        public void ResolveNearestOffscreenWalkTarget_ReturnsNull_WhenAreaTransitionsEnabledButEntityGraphIsUnavailable()
        {
            var settings = new ClickItSettings();
            settings.ClickAreaTransitions.Value = true;
            var snapshotProvider = new CountingMechanicPrioritySnapshotProvider();
            var resolver = CreateResolver(settings, snapshotProvider);

            Entity? result = resolver.ResolveNearestOffscreenWalkTarget();

            result.Should().BeNull();
            snapshotProvider.RefreshCalls.Should().Be(0);
        }

        [TestMethod]
        public void ResolveNearestOffscreenWalkTarget_ReturnsNull_WhenEldritchAltarsEnabledButEntityGraphIsUnavailable()
        {
            var settings = new ClickItSettings();
            settings.ClickExarchAltars.Value = true;
            var snapshotProvider = new CountingMechanicPrioritySnapshotProvider();
            var resolver = CreateResolver(settings, snapshotProvider);

            Entity? result = resolver.ResolveNearestOffscreenWalkTarget();

            result.Should().BeNull();
            snapshotProvider.RefreshCalls.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CachedLabelTarget_CandidateCheckUsesSharedListAndRejectsMissingLabel()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            int reads = 0;
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider(),
                getVisibleLabels: () => { reads++; return []; });
            var target = new OffscreenTraversalTargetResolver.CachedLabelTarget(new LabelProbe(), default, 0, EntityEventHub.Instance.AreaRevision);

            resolver.IsCachedLabelTargetEligible(target, requireCurrentList: false).Should().BeFalse();
            reads.Should().Be(1);
            resolver.IsCachedLabelTargetEligible(target).Should().BeFalse();
            reads.Should().Be(1);
        }

#if CLICKIT_POE2
        [TestMethod]
        [TestCategory("Regression")]
        public void RetainedItemVisibility_UsesCurrentLabelByItemIdAndPreservesStreamedOutItems()
        {
            IList<LabelOnGround>? allLabels =
            [
                new GroundVisibilityProbe { ItemEntityId = 2756 },
                new GroundVisibilityProbe { ItemEntityId = 2757, IsVisibleLocal = true }
            ];
            var provider = new VisibleLabelSnapshotProvider(new TimeCache<List<LabelOnGround>>(() => [], 50),
                getAllLabels: () => allLabels);
            provider.HasHiddenLabel(2756, 1).Should().BeTrue();
            provider.HasHiddenLabel(2757, 1).Should().BeFalse();
            provider.HasHiddenLabel(2763, 1).Should().BeFalse();

            allLabels =
            [
                new GroundVisibilityProbe { ItemEntityId = 2756 },
                new GroundVisibilityProbe { ItemEntityId = 2756, IsVisible = true }
            ];
            provider.HasHiddenLabel(2756, 2).Should().BeFalse();
            allLabels = null;
            provider.HasHiddenLabel(2756, 3).Should().BeFalse();
        }

        public sealed class GroundVisibilityProbe : LabelOnGround
        {
            public new uint ItemEntityId { get; init; }
            public new bool IsVisibleLocal { get; init; }
            public new bool IsVisible { get; init; }
        }
#endif

        [TestMethod]
        [TestCategory("Regression")]
        public void RetainedGroundTarget_RejectsMissingPresenceWithoutReadingVisibleLabels()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            int reads = 0;
            var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider(),
                getVisibleLabels: () => { reads++; return new LabelOnGround[10000]; });
            var item = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/Test", "Test", false, 100, 200, "Test");
            var target = new OffscreenTraversalTargetResolver.CachedLabelTarget(null, item, -1, EntityEventHub.Instance.AreaRevision);

            resolver.IsCachedLabelTargetEligible(target, requireCurrentList: false).Should().BeFalse();
            resolver.IsCachedLabelTargetEligible(target).Should().BeFalse();
            reads.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DoNotParallelize]
        public void CachedGroundApproach_HandsOffOnFirstReadableLiveTickAfterMissingTarget()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickShrines.Value = false;
            settings.ClickUltimatumCursedCurrency.Value = false;
            const string path = "Metadata/MiscellaneousObjects/WorldItem";
            Entity live = EntityProbeFactory.Create(path: path, type: EntityType.WorldItem, address: 500,
                distancePlayer: 150, gridX: 12, gridY: 13);
            var staleLabel = new LabelProbe();
            var currentLabel = new LabelProbe { ItemOnGround = live };
            var address = typeof(RemoteMemoryObject).GetProperty(nameof(RemoteMemoryObject.Address))!;
            address.SetValue(staleLabel, 100L);
            address.SetValue(currentLabel, 100L);
            IList<LabelOnGround> visible = [];
            var port = new HandoffLabelInteractionPort(currentLabel);
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities();
            EntityEventHub hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(controller);
            try
            {
                var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider(), controller,
                    getVisibleLabels: () => visible, cachedLabels: [staleLabel], labelInteractionPort: port);
                var item = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                    "Metadata/Items/Currency/Test", "Test", false, 100, 200, "Test");
                RuntimeMemberAccessor.SetRequiredMember(resolver, "_lastGroundItemApproach", (item, hub.AreaRevision, Environment.TickCount64));

                resolver.ResolveNearestOffscreenWalkTarget(out var missing).Should().BeNull();
                missing.Should().BeNull();

                visible = [currentLabel];
                RuntimeMemberAccessor.SetRequiredMember(resolver, "_nextExtraVisibleLabelScanMs", long.MaxValue);
                ReferenceEquals(resolver.ResolveNearestOffscreenWalkTarget(out var copied), live).Should().BeTrue();
                copied.Should().BeNull();
                ReferenceEquals(resolver.ResolveNearestOffscreenWalkTarget(), live).Should().BeTrue();
            }
            finally
            {
                hub.Dispose();
            }
        }

        private sealed class HandoffLabelInteractionPort(LabelOnGround current) : ILabelInteractionPort
        {
            public bool IsEligible { get; set; } = true;
            public PricingEligibilityVersion PricingEligibilityVersion { get; set; }
            public long GroundLabelCacheRevision { get; set; }

            public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
                => default;

            public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount) { }

            public string? GetMechanicIdForLabel(LabelOnGround? label) => IsEligible && ReferenceEquals(label, current) ? MechanicIds.Items : null;

            public bool ShouldCorruptEssence(LabelOnGround label) => false;
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DoNotParallelize]
        public void PricingRevisionRefreshesACachedOffscreenMissImmediately()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickShrines.Value = false;
            settings.ClickUltimatumCursedCurrency.Value = false;
            Entity live = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/WorldItem", type: EntityType.WorldItem,
                address: 500, distancePlayer: 150, gridX: 12, gridY: 13);
            var label = new LabelProbe { ItemOnGround = live };
            typeof(RemoteMemoryObject).GetProperty(nameof(RemoteMemoryObject.Address))!.SetValue(label, 100L);
            var preferences = new PricingPreferences { Pickup = new() { Enabled = true } };
            var port = new HandoffLabelInteractionPort(label) { IsEligible = false, PricingEligibilityVersion = new(preferences, 1) };
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities();
            EntityEventHub hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(controller);
            try
            {
                var resolver = CreateResolver(settings, new CountingMechanicPrioritySnapshotProvider(), controller,
                    getVisibleLabels: () => [label], cachedLabels: [label], labelInteractionPort: port);
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeNull();

                // Keep the existing miss inside the cache window independent of test-runner timing.
                RuntimeMemberAccessor.SetRequiredMember(resolver, "_cachedWalkTargetAtMs", long.MaxValue);
                port.IsEligible = true;
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeNull();
                port.PricingEligibilityVersion = new(preferences, 2);
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeSameAs(live);

                port.IsEligible = false;
                port.GroundLabelCacheRevision++;
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeNull();
                RuntimeMemberAccessor.SetRequiredMember(resolver, "_cachedWalkTargetAtMs", long.MaxValue);
                port.IsEligible = true;
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeNull();
                port.GroundLabelCacheRevision++;
                resolver.ResolveNearestOffscreenWalkTarget().Should().BeSameAs(live);
            }
            finally
            {
                hub.Dispose();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RetainedGroundTarget_ExclusionChangesRestartEvenWhenHashesCollide()
        {
            HashSet<long> previous = [1, 2];
            HashSet<long> same = [2, 1];
            HashSet<long> collision = [4, 7];
            OffscreenTraversalTargetResolver.RetainedSweepExclusionsMatch(previous, same).Should().BeTrue();
            OffscreenTraversalTargetResolver.RetainedSweepExclusionsMatch(previous, collision).Should().BeFalse();
            OffscreenTraversalTargetResolver.RetainedSweepExclusionsMatch(null, new HashSet<long>()).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void RetainedGroundTarget_SweepContinuesPastFirstBatchAndSkipsExcludedEntries()
        {
            var first = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/Test", "Test", false, 1, 200, "Test");
            var items = Enumerable.Range(1, 130).Select(id => first with { ItemId = id, LabelAddress = id }).ToArray();
            HashSet<long> excluded = [1];
            int index = 0;
            int checkedCandidates = 0;
            var found = new List<long>();
            while (OffscreenTraversalTargetResolver.TryTakeRetainedSweepCandidate(items, items.Length, ref index,
                excluded, ref checkedCandidates, out var item))
                found.Add(item.ItemId);

            checkedCandidates.Should().Be(64);
            index.Should().Be(65);
            found.Should().Equal(Enumerable.Range(2, 64).Select(id => (long)id));
            checkedCandidates = 0;
            while (OffscreenTraversalTargetResolver.TryTakeRetainedSweepCandidate(items, items.Length, ref index,
                excluded, ref checkedCandidates, out var item))
                found.Add(item.ItemId);
            checkedCandidates.Should().Be(64);
            checkedCandidates = 0;
            OffscreenTraversalTargetResolver.TryTakeRetainedSweepCandidate(items, items.Length, ref index,
                excluded, ref checkedCandidates, out var last).Should().BeTrue();
            last.ItemId.Should().Be(130);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void RetainedGroundTarget_PreparesTenThousandCachedItemsUsingRetainedIndex()
        {
            var first = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(1, 0),
                "Metadata/Items/Currency/Test", "Test", false, 1, 200, "Test");
            var items = Enumerable.Range(1, 10_000)
                .Select(id => first with { ItemId = id, LabelAddress = id, Grid = new NumericsVector2(id, 0) }).ToArray();
            var ranks = new OffscreenTraversalTargetResolver.RetainedTargetRank[items.Length];
            Entity retained = EntityProbeFactory.Create();
            Dictionary<uint, Entity> invalid = new() { [9_999] = retained, [65] = retained };

            int count = OffscreenTraversalTargetResolver.PrepareRetainedSweepCandidates(items, ranks,
                items.Length, invalid, NumericsVector2.Zero, new(new Dictionary<string, int>(), new HashSet<string>(), new Dictionary<string, int>(), 0));

            count.Should().Be(2);
            items.Take(count).Select(item => item.ItemId).Should().Equal(65, 9_999);
            ranks.Take(count).Select(rank => rank.Distance).Should().Equal(65f, 9_999f);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RetainedLabelTargets_UseNormalPriorityAndKeepFallbacksLast()
        {
            var item = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(100, 0),
                "Metadata/Items/Currency/Test", "Test", false, 1, 200, "Test");
            GroundLabelSnapshotCache.Snapshot[] items =
            [
                item,
                item with { ItemId = 2, LabelMechanicId = MechanicIds.Shrines, Grid = new NumericsVector2(110, 0) },
                item with { ItemId = 3, LabelMechanicId = MechanicIds.DelveCrawler, Grid = new NumericsVector2(1, 0) }
            ];
            Entity retained = EntityProbeFactory.Create();
            Dictionary<uint, Entity> invalid = new() { [1] = retained, [2] = retained, [3] = retained };
            var ranks = new OffscreenTraversalTargetResolver.RetainedTargetRank[items.Length];
            var context = new MechanicPriorityContext(
                new Dictionary<string, int> { [MechanicIds.Shrines] = 0, [MechanicIds.Items] = 1 },
                new HashSet<string>(), new Dictionary<string, int>(), 100);

            int count = OffscreenTraversalTargetResolver.PrepareRetainedSweepCandidates(items, ranks, items.Length,
                invalid, NumericsVector2.Zero, context);

            count.Should().Be(3);
            items.Select(candidate => candidate.ItemId).Should().Equal(2, 1, 3);
        }

        private static OffscreenTraversalTargetResolver CreateResolver(ClickItSettings settings, CountingMechanicPrioritySnapshotProvider snapshotProvider, GameController? controller = null, Func<Vector2, string, bool>? isClickable = null, Func<IList<LabelOnGround>?>? getVisibleLabels = null,
            List<LabelOnGround>? cachedLabels = null, ILabelInteractionPort? labelInteractionPort = null)
        {
            GameController gameController = controller ?? ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(new RectangleF(100f, 200f, 1280f, 720f));
            var runtimeState = new ClickRuntimeState();
            var pathfindingLabelSuppression = new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState));

            return new OffscreenTraversalTargetResolver(new OffscreenTraversalTargetResolverDependencies(
                Settings: settings,
                GameController: gameController,
                MechanicPriorityContextProvider: new MechanicPriorityContextProvider(settings, snapshotProvider),
                LabelInteraction: ClickTestServiceFactory.CreateLabelInteractionService(gameController: gameController),
                LabelInteractionPort: labelInteractionPort ?? ClickTestServiceFactory.CreateNoOpLabelInteractionPort(),
                VisibleLabelSnapshots: new VisibleLabelSnapshotProvider(new TimeCache<List<LabelOnGround>>(() => cachedLabels ?? [], 50), getVisibleLabels),
                IsClickableInEitherSpace: isClickable ?? (static (_, _) => false),
                PathfindingLabelSuppression: pathfindingLabelSuppression));
        }

        [TestMethod]
        public void IsOffscreenWalkableStructure_True_ForEldritchAltarPaths()
        {
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/Terrain/CleansingFireAltar"))
                .Should().BeTrue();
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/Terrain/TangleAltar"))
                .Should().BeTrue();
        }

        [TestMethod]
        public void IsOffscreenWalkableStructure_True_ForAreaTransitionPathsAndType()
        {
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/AreaTransition/Zone"))
                .Should().BeTrue();
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/LabyrinthTrial/Portal"))
                .Should().BeTrue();
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/TrialPortal", type: EntityType.AreaTransition))
                .Should().BeTrue();
        }

        [TestMethod]
        public void IsOffscreenWalkableStructure_ExcludesDelveSpawnerEffects()
        {
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(
                EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Delve/Objects/EncounterSpawners/WaterSpawnerEffect"))
                .Should().BeFalse();
        }

        [TestMethod]
        public void IsOffscreenWalkableStructure_True_ForShrinePaths()
        {
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/DarkShrine/Shrine"))
                .Should().BeTrue();
        }

        [TestMethod]
        public void IsOffscreenWalkableStructure_True_ForComponentShrineWithoutDarkShrinePath()
        {
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/ShroudedShrine");
            EntityProbeFactory.WithComponent<Shrine>(shrine, (Shrine)RuntimeHelpers.GetUninitializedObject(typeof(Shrine)));
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(shrine).Should().BeTrue();
        }

        [TestMethod]
        public void IsOffscreenWalkableStructure_False_ForUnrelatedEntities()
        {
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/Monsters/LeagueBlight/BlightTowerFlameRank3@83"))
                .Should().BeFalse();
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: ""))
                .Should().BeFalse();
            OffscreenTraversalTargetResolver.IsOffscreenWalkableStructure(EntityProbeFactory.Create(path: "Metadata/Monsters/Test", type: EntityType.Monster))
                .Should().BeFalse();
        }

        private sealed class CountingMechanicPrioritySnapshotProvider : IMechanicPrioritySnapshotProvider
        {
            public int RefreshCalls { get; private set; }

            public MechanicPrioritySnapshot Snapshot { get; private set; } = new(
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));

            public MechanicPrioritySnapshot Refresh(
                IReadOnlyList<string> mechanicPriorities,
                IReadOnlyCollection<string> ignoreDistanceIds,
                IReadOnlyDictionary<string, int> ignoreDistanceWithinByMechanicId)
            {
                RefreshCalls++;
                Snapshot = new MechanicPrioritySnapshot(
                    mechanicPriorities.Select((mechanicId, index) => new KeyValuePair<string, int>(mechanicId, index))
                        .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase),
                    new HashSet<string>(ignoreDistanceIds, StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, int>(ignoreDistanceWithinByMechanicId, StringComparer.OrdinalIgnoreCase));
                return Snapshot;
            }
        }
    }
}
