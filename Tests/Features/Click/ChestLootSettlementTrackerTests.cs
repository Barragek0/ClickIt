namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class ChestLootSettlementTrackerTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void PendingLockedDelveChestWithoutCompletion_CancelsRetry()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState { PendingOpenConfirmationActive = true, PendingOpenMechanicId = MechanicIds.LeagueChests, PendingOpenItemAddress = 42 };
            Entity chest = EntityProbeFactory.Create(path: "Metadata/Chests/DelveChests/DelveChestGenericTrinkets", address: 42, type: EntityType.Chest);
            EntityProbeFactory.WithComponent<Chest>(chest, new LockedChestProbe { IsLocked = true });
            LabelOnGround label = new LabelProbe { ItemOnGround = chest };
            var tracker = CreateTracker(settings, state);

            tracker.TryHandlePendingChestOpenConfirmation(default, [label]).Should().BeFalse();
            state.PendingOpenConfirmationActive.Should().BeFalse();
        }
        [TestMethod]
        public void StartPostChestLootSettlementWatch_SeedsWatcherState_AndTiming()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;

            var state = new ChestLootSettlementState();
            var tracker = CreateTracker(settings, state);

            tracker.StartPostChestLootSettlementWatch(MechanicIds.BasicChests);

            state.IsWatcherActive.Should().BeTrue();
            state.InitialDelayUntilTimestampMs.Should().BeGreaterThan(0);
            state.NextPollTimestampMs.Should().Be(state.InitialDelayUntilTimestampMs);
            state.LastNewItemTimestampMs.Should().Be(state.InitialDelayUntilTimestampMs);
            state.PollIntervalMs.Should().Be(settings.PauseAfterOpeningBasicChestsPollIntervalMs.Value);
            state.QuietWindowMs.Should().Be(settings.PauseAfterOpeningBasicChestsQuietWindowMs.Value);
            state.KnownGroundItemAddresses.Should().BeEmpty();
        }

        [TestMethod]
        public void StartPostChestLootSettlementWatch_DoesNothing_WhenMechanicIsNotConfiguredToWait()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = false;

            var state = new ChestLootSettlementState();
            var tracker = CreateTracker(settings, state);

            tracker.StartPostChestLootSettlementWatch(MechanicIds.BasicChests);

            state.IsWatcherActive.Should().BeFalse();
            state.InitialDelayUntilTimestampMs.Should().Be(0);
            state.NextPollTimestampMs.Should().Be(0);
        }

        [TestMethod]
        public void MarkPendingChestOpenConfirmation_SetsPendingState_ForConfiguredBasicChestEvenWithoutLabel()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;

            var state = new ChestLootSettlementState();
            var tracker = CreateTracker(settings, state);

            tracker.MarkPendingChestOpenConfirmation(MechanicIds.BasicChests, chestLabel: null);

            state.PendingOpenConfirmationActive.Should().BeTrue();
            state.PendingOpenMechanicId.Should().Be(MechanicIds.BasicChests);
            state.PendingOpenItemAddress.Should().Be(0);
            state.PendingOpenLabelAddress.Should().Be(0);
            state.SourceGridValid.Should().BeFalse();
        }

        [TestMethod]
        public void ClearPendingChestOpenConfirmation_ResetsPendingState()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.BasicChests,
                PendingOpenItemAddress = 11,
                PendingOpenLabelAddress = 22
            };
            var tracker = CreateTracker(settings, state);

            tracker.ClearPendingChestOpenConfirmation();

            state.PendingOpenConfirmationActive.Should().BeFalse();
            state.PendingOpenMechanicId.Should().BeNull();
            state.PendingOpenItemAddress.Should().Be(0);
            state.PendingOpenLabelAddress.Should().Be(0);
        }

        [TestMethod]
        public void IsPostChestLootSettlementBlocking_ReturnsTrue_DuringInitialDelay()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                InitialDelayUntilTimestampMs = 300,
                NextPollTimestampMs = 300,
                LastNewItemTimestampMs = 300,
                PollIntervalMs = 50,
                QuietWindowMs = 100
            };
            var tracker = CreateTracker(settings, state);

            bool blocking = tracker.IsPostChestLootSettlementBlocking(now: 200, out string reason);

            blocking.Should().BeTrue();
            reason.Should().Be("waiting 100ms before monitoring chest drops");
            state.IsWatcherActive.Should().BeTrue();
        }

        [TestMethod]
        public void IsPostChestLootSettlementBlocking_ClearsWatcher_WhenQuietWindowHasElapsed()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                InitialDelayUntilTimestampMs = 100,
                NextPollTimestampMs = 100,
                LastNewItemTimestampMs = 200,
                PollIntervalMs = 50,
                QuietWindowMs = 100,
                SourceGridValid = true,
                SourceGrid = new Vector2(4f, 5f)
            };
            state.KnownGroundItemAddresses.Add(77);
            var tracker = CreateTracker(settings, state, snapshotProvider: static () => new HashSet<long>());

            bool blocking = tracker.IsPostChestLootSettlementBlocking(now: 400, out string reason);

            blocking.Should().BeFalse();
            reason.Should().BeEmpty();
            state.IsWatcherActive.Should().BeFalse();
            state.KnownGroundItemAddresses.Should().BeEmpty();
            state.SourceGridValid.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldAllowMechanicInteractionDuringPostChestLootSettlement_ReturnsFalse_WhenBypassSettingDisabled()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = false;

            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                SourceGridValid = true,
                SourceGrid = new Vector2(5f, 5f)
            };
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement("league-chests", entity: null, out string decision);

            allowed.Should().BeFalse();
            decision.Should().Be("setting-disabled");
        }

        [TestMethod]
        public void ShouldAllowMechanicInteractionDuringPostChestLootSettlement_ReturnsFalse_WhenSourceGridUnavailable()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = true;

            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                SourceGridValid = false
            };
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement("league-chests", entity: null, out string decision);

            allowed.Should().BeFalse();
            decision.Should().Be("source-grid-unavailable");
        }

        [TestMethod]
        public void ShouldAllowMechanicInteractionDuringPostChestLootSettlement_ReturnsFalse_WhenMechanicIsIneligible()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = true;

            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                SourceGridValid = true,
                SourceGrid = new Vector2(5f, 5f)
            };
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(null, entity: null, out string decision);

            allowed.Should().BeFalse();
            decision.Should().Be("mechanic-not-eligible");
        }

        [TestMethod]
        public void ShouldAllowMechanicInteractionDuringPostChestLootSettlement_ReturnsFalse_WhenCandidateGridUnavailable()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = true;

            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                SourceGridValid = true,
                SourceGrid = new Vector2(5f, 5f)
            };
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(
                MechanicIds.LeagueChests,
                hasCandidateGrid: false,
                entityGridPos: default,
                out string decision);

            allowed.Should().BeFalse();
            decision.Should().Be("candidate-grid-unavailable");
        }

        [TestMethod]
        public void ShouldAllowMechanicInteractionDuringPostChestLootSettlement_ReturnsFalse_WhenWatcherInactive()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = true;
            var state = new ChestLootSettlementState();
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement("league-chests", entity: null, out string decision);

            allowed.Should().BeFalse();
            decision.Should().Be("watcher-inactive");
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(MechanicIds.LeagueChests, true)]
        [DataRow(MechanicIds.Items, true)]
        [DataRow(MechanicIds.DelveCrawler, false)]
        [DataRow(MechanicIds.IceCavesFossil, false)]
        public void NearbySettlementBypass_AllowsLootAndChestsButBlocksFallbackTargets(string mechanicId, bool expected)
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = true;
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance.Value = 10;

            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                SourceGridValid = true,
                SourceGrid = new Vector2(0f, 0f)
            };
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(
                mechanicId,
                hasCandidateGrid: true,
                entityGridPos: new Vector2(6f, 8f),
                out string decision);

            allowed.Should().Be(expected);
            if (expected)
                decision.Should().Contain("allowed").And.Contain("dist:10.0");
            else
                decision.Should().Be("mechanic-not-eligible");
        }

        [TestMethod]
        public void ShouldAllowMechanicInteractionDuringPostChestLootSettlement_ReturnsFalse_WhenCandidateGridIsOutOfDistance_ThroughBoundedSeam()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle.Value = true;
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance.Value = 10;

            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                SourceGridValid = true,
                SourceGrid = new Vector2(0f, 0f)
            };
            var tracker = CreateTracker(settings, state);

            bool allowed = tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(
                MechanicIds.LeagueChests,
                hasCandidateGrid: true,
                entityGridPos: new Vector2(9f, 12f),
                out string decision);

            allowed.Should().BeFalse();
            decision.Should().Contain("blocked");
            decision.Should().Contain("dist:15.0");
        }

        [TestMethod]
        public void TryHandlePendingChestOpenConfirmation_DoesNotReclick_WhenBlightTransitionSuppressionActive()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;

            var state = new ChestLootSettlementState();
            Entity stickyItem = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(stickyItem);

            var tracker = CreateTracker(settings, state, shouldSuppressBlightChestClick: static (_, _) => true);
            tracker.MarkPendingChestOpenConfirmation(MechanicIds.LeagueChests, label);

            bool handled = tracker.TryHandlePendingChestOpenConfirmation(default, new[] { label });

            handled.Should().BeFalse("a transitioning blight cyst must not be re-clicked by the chest reclick path");
        }

        [TestMethod]
        public void TryHandlePendingChestOpenConfirmation_StillReclicks_WhenNotBlightSuppressed()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;

            var state = new ChestLootSettlementState();
            Entity stickyItem = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(stickyItem);

            var tracker = CreateTracker(settings, state);
            tracker.MarkPendingChestOpenConfirmation(MechanicIds.LeagueChests, label);

            bool handled = tracker.TryHandlePendingChestOpenConfirmation(default, new[] { label });

            handled.Should().BeTrue("a non-blight pending chest still gets the reclick retry");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumSettlement_WaitsForLateDropsAndResetsOnAreaChange()
        {
            var settings = new ClickItSettings();
            settings.ClickSimulacrum.Value.Should().BeTrue();
            settings.WaitForSimulacrumDropsToSettle.Value.Should().BeTrue();
            settings.SimulacrumInitialDelayMs.Value.Should().Be(500);
            settings.SimulacrumPollIntervalMs.Value.Should().Be(100);
            settings.SimulacrumQuietWindowMs.Value.Should().Be(1000);
            var starter = new LabelProbe
            {
                ItemOnGround = EntityProbeFactory.Create(address: 42,
                    path: "Metadata/Terrain/Leagues/Affliction/Act4_DeliriumTown/Objects/AfflictionatorAct4")
            };
            List<LabelOnGround> labels = [];
            int areaRevision = 0;
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(), new GroundLabelEntityAddressProvider(() => labels),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetSimulacrumLabels: () => labels, GetAreaRevision: () => areaRevision,
                HasSeenSimulacrumStarter: static () => true));

            tracker.ObserveSimulacrumRound(1000);
            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 43, type: EntityType.WorldItem) });
            tracker.ObserveSimulacrumRound(1100);
            labels.Clear();
            labels.Add(starter);
            tracker.ObserveSimulacrumRound(1200);
            tracker.CanStartSimulacrumRound(starter, 1200).Should().BeFalse();
            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 44, type: EntityType.WorldItem) });
            tracker.ObserveSimulacrumRound(1300);
            tracker.ObserveSimulacrumRound(2200);
            tracker.CanStartSimulacrumRound(starter, 2200).Should().BeFalse();
            tracker.ObserveSimulacrumRound(2300);
            tracker.CanStartSimulacrumRound(starter, 2300).Should().BeTrue();
            areaRevision++;
            tracker.CanStartSimulacrumRound(starter, 2300).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumSettlement_UsesVisibleDropsWhenAllLabelsAreUnavailable()
        {
            var settings = new ClickItSettings();
            var starter = new LabelProbe
            {
                ItemOnGround = EntityProbeFactory.Create(address: 42,
                    path: "Metadata/Terrain/Leagues/Affliction/Act4_DeliriumTown/Objects/AfflictionatorAct4")
            };
            List<LabelOnGround>? visible = null;
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(),
                new GroundLabelEntityAddressProvider(static () => null, () => visible),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetSimulacrumLabels: () => [starter]));

            tracker.ObserveSimulacrumRound(1000);
            tracker.CanStartSimulacrumRound(starter, 1000, out string reason).Should().BeFalse();
            reason.Should().Contain("first Simulacrum drop observation");

            visible = [starter];
            tracker.ObserveSimulacrumRound(1100);
            tracker.CanStartSimulacrumRound(starter, 1100).Should().BeTrue("no new loot was observed");
            visible.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 43, type: EntityType.WorldItem) });
            tracker.ObserveSimulacrumRound(1200);
            tracker.CanStartSimulacrumRound(starter, 1200).Should().BeFalse();
            visible.RemoveAt(1);
            tracker.ObserveSimulacrumRound(2100);
            tracker.CanStartSimulacrumRound(starter, 2100).Should().BeFalse();
            tracker.ObserveSimulacrumRound(2200);
            tracker.CanStartSimulacrumRound(starter, 2200).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumSettlement_FinalCheckRejectsDropsBetweenPollsAndItemsPickedUpBetweenPolls()
        {
            var settings = new ClickItSettings();
            var starter = new LabelProbe
            {
                ItemOnGround = EntityProbeFactory.Create(address: 42,
                    path: "Metadata/Terrain/Leagues/Affliction/Act4_DeliriumTown/Objects/AfflictionatorAct4")
            };
            List<LabelOnGround> labels = [starter];
            long lastDropEvent = 0;
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(), new GroundLabelEntityAddressProvider(() => labels),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetSimulacrumLabels: () => labels, GetLastSimulacrumDropAt: () => lastDropEvent));

            tracker.ObserveSimulacrumRound(1000);
            tracker.CanApproachSimulacrum(1000, out _).Should().BeTrue();
            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 43, type: EntityType.WorldItem) });
            tracker.CanStartSimulacrumRound(starter, 1050, out _, refreshDrops: true).Should().BeFalse();
            tracker.CanApproachSimulacrum(1050, out _).Should().BeFalse();
            labels.RemoveAt(1);
            tracker.ObserveSimulacrumRound(2050);
            tracker.CanStartSimulacrumRound(starter, 2050, out _, refreshDrops: true).Should().BeTrue();

            lastDropEvent = 2075;
            tracker.CanStartSimulacrumRound(starter, 2080, out _, refreshDrops: true).Should().BeFalse();
            tracker.CanApproachSimulacrum(2080, out _).Should().BeFalse();
        }

        private static ChestLootSettlementTracker CreateTracker(
            ClickItSettings settings,
            ChestLootSettlementState state,
            Func<IReadOnlySet<long>>? snapshotProvider = null,
            Func<LabelOnGround, string?, bool>? shouldSuppressBlightChestClick = null)
        {
            _ = snapshotProvider;
            return new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                Settings: settings,
                State: state,
                GroundLabelEntityAddresses: new GroundLabelEntityAddressProvider(static () => null),
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(),
                LabelInteraction: ClickTestServiceFactory.CreateLabelInteractionService(),
                ShouldSuppressBlightChestClick: shouldSuppressBlightChestClick));
        }
    }
}
