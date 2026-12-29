namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class ChestLootSettlementTrackerTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ChestSettlement_IgnoresNewRemnantLabelsButTracksNewWorldItems()
        {
            if (!HostGame.IsPoE2)
                return;
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;
            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                InitialDelayUntilTimestampMs = 100,
                NextPollTimestampMs = 100,
                LastNewItemTimestampMs = 100,
                PollIntervalMs = 50,
                QuietWindowMs = 300
            };
            state.KnownGroundItemAddresses.Add(0x111);
            List<LabelOnGround> labels =
            [
                new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 0x111, type: EntityType.WorldItem) },
                new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 0x222, type: EntityType.Monster, path: "Metadata/Terrain/Expedition2/Remnant") }
            ];
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => labels));

            tracker.IsPostChestLootSettlementBlocking(200, out _).Should().BeTrue();
            state.LastNewItemTimestampMs.Should().Be(100);
            state.KnownGroundItemAddresses.Should().BeEquivalentTo([0x111L]);

            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 0x333, type: EntityType.WorldItem) });
            tracker.IsPostChestLootSettlementBlocking(250, out _).Should().BeTrue();
            state.LastNewItemTimestampMs.Should().Be(250);
            state.KnownGroundItemAddresses.Should().BeEquivalentTo([0x111L, 0x333L]);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChestSettlement_PoE1RetainsExistingLabelTracking()
        {
            if (HostGame.IsPoE2)
                return;
            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                InitialDelayUntilTimestampMs = 100,
                NextPollTimestampMs = 100,
                LastNewItemTimestampMs = 100,
                PollIntervalMs = 50,
                QuietWindowMs = 300
            };
            List<LabelOnGround> labels = [new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 0x222, type: EntityType.Monster) }];
            var tracker = CreateTracker(new ClickItSettings(), state, addressProvider: new GroundLabelEntityAddressProvider(() => labels));

            tracker.IsPostChestLootSettlementBlocking(200, out _).Should().BeTrue();
            state.KnownGroundItemAddresses.Should().Contain(0x222);
            state.LastNewItemTimestampMs.Should().Be(200);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void PendingConfirmation_HandlesStaleCachedLabelWithoutUnboundedRetry(bool unreadable)
        {
            var settings = new ClickItSettings();
            var item = EntityProbeFactory.Create(path: "Metadata/Chests/Test", address: 42, type: EntityType.Chest);
            var label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20), item, 0x2001);
            var port = new ChestMechanicPort(MechanicIds.BasicChests);
            var interaction = ClickTestServiceFactory.CreateLabelInteractionService(labelInteractionPort: port,
                executeInteraction: request => request.CanDispatchClick?.Invoke() != false,
                isLabelVisibleFresh: _ => false);
            interaction.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.BasicChests).Should().BeTrue();
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.BasicChests,
                PendingOpenOriginalMechanicId = MechanicIds.BasicChests,
                PendingOpenItemAddress = 42,
                PendingOpenStartedAtMs = Environment.TickCount64 - (unreadable ? 2500 : 0)
            };
            var provider = new GroundLabelEntityAddressProvider(() => [], () => unreadable ? null : []);
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, state, provider, ClickTestDebugPublisherFactory.Create(), interaction));

            bool handled = tracker.TryHandlePendingChestOpenConfirmation(Vector2.Zero, [label]);
            state.PendingOpenConfirmationActive.Should().BeFalse();
            state.IsWatcherActive.Should().Be(!unreadable);
            handled.Should().Be(!unreadable);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PendingConfirmation_UsesManualRetryWithoutAutomaticClick()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState();
            Entity item = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            var tracker = CreateTracker(settings, state, labelInteractionPort: new ChestMechanicPort(MechanicIds.LeagueChests));
            tracker.MarkPendingChestOpenConfirmation(MechanicIds.LeagueChests, label);
            int retries = 0;

            tracker.TryHandlePendingChestOpenConfirmation(default, [label], (pending, mechanic) =>
            {
                pending.Should().BeSameAs(label);
                mechanic.Should().Be(MechanicIds.LeagueChests);
                retries++;
                return false;
            }).Should().BeTrue();
            retries.Should().Be(1);
            state.PendingOpenConfirmationActive.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BackgroundConfirmationDoesNotRetryAndTracksDropsUntilQuiet()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;
            var state = new ChestLootSettlementState();
            Entity item = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            List<LabelOnGround> labels = [label];
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => labels, () => labels),
                labelInteractionPort: new ChestMechanicPort(MechanicIds.LeagueChests));
            tracker.MarkPendingChestOpenConfirmation(MechanicIds.LeagueChests, label);
            int retries = 0;

            tracker.TryHandlePendingChestOpenConfirmation(default, labels, (_, _) => { retries++; return true; }, observeOnly: true);
            retries.Should().Be(0);
            state.PendingOpenConfirmationActive.Should().BeTrue();

            labels.Clear();
            tracker.TryHandlePendingChestOpenConfirmation(default, labels, observeOnly: true).Should().BeTrue();
            state.IsWatcherActive.Should().BeTrue();
            long firstPoll = state.InitialDelayUntilTimestampMs;
            tracker.IsPostChestLootSettlementBlocking(firstPoll, out _).Should().BeTrue();
            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 0x200, type: EntityType.WorldItem) });
            long dropPoll = firstPoll + state.PollIntervalMs;
            tracker.IsPostChestLootSettlementBlocking(dropPoll, out _).Should().BeTrue();
            state.LastNewItemTimestampMs.Should().Be(dropPoll);
            tracker.IsPostChestLootSettlementBlocking(dropPoll + state.QuietWindowMs - 1, out _).Should().BeTrue();
            tracker.IsPostChestLootSettlementBlocking(dropPoll + state.QuietWindowMs, out _).Should().BeFalse();
            state.IsWatcherActive.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChestSettlementDoesNotCarryAcrossAreas()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState();
            int area = 1;
            var tracker = new ChestLootSettlementTracker(new(settings, state, new(() => []),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetAreaRevision: () => area));
            tracker.StartPostChestLootSettlementWatch(MechanicIds.BasicChests);
            state.IsWatcherActive.Should().BeTrue();
            area++;
            tracker.IsPostChestLootSettlementBlocking(Environment.TickCount64, out _).Should().BeFalse();
            state.IsWatcherActive.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PendingExpeditionChestLetsNormalRankingRunWhileStillWaitingForOpenConfirmation()
        {
            if (!HostGame.IsPoE2)
                return;

            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;
            var state = new ChestLootSettlementState();
            const string id = MechanicIds.ExpeditionCurrencyChests;
            Entity item = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100,
                path: "Metadata/Chests/LeaguesExpedition/Currency1Logbook");
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            var tracker = CreateTracker(settings, state, labelInteractionPort: new ChestMechanicPort(id));
            tracker.MarkPendingChestOpenConfirmation(id, label);

            tracker.TryHandlePendingChestOpenConfirmation(default, [label]).Should().BeFalse();
            state.PendingOpenConfirmationActive.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow(MechanicIds.BasicChests, "Metadata/Chests/MuddyChest2")]
        [DataRow(MechanicIds.BreachGraspingCoffers, "Metadata/Chests/Breach/BreachBoxChest02")]
        [TestCategory("Regression")]
        public void PendingConfirmation_OpenedChestStartsLootWatchWhileLabelIsStillVisible(string mechanic, string path)
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;
            var state = new ChestLootSettlementState();
            Entity item = EntityProbeFactory.Create(path: path, address: 0x100, type: EntityType.Chest);
            var chest = new OffscreenTraversalTargetResolverTests.TraversalChestProbe();
            EntityProbeFactory.WithComponent<Chest>(item, chest);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            IList<LabelOnGround> labels = [label];
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => labels, () => labels),
                labelInteractionPort: new ChestMechanicPort(mechanic));
            tracker.MarkPendingChestOpenConfirmation(mechanic, label);
            chest.IsOpened = true;
            int retries = 0;

            tracker.TryHandlePendingChestOpenConfirmation(default, [label], (_, _) => { retries++; return true; }).Should().BeTrue();

            retries.Should().Be(0);
            state.PendingOpenConfirmationActive.Should().BeFalse();
            state.IsWatcherActive.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PendingRetry_CancelsWhenOriginalMechanicIsNoLongerEligible()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState();
            Entity item = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            var tracker = CreateTracker(settings, state, labelInteractionPort: new ChestMechanicPort(null));
            tracker.MarkPendingChestOpenConfirmation(MechanicIds.LeagueChests, label);

            bool handled = tracker.TryHandlePendingChestOpenConfirmation(default, [label]);

            handled.Should().BeFalse();
            state.PendingOpenConfirmationActive.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PendingConfirmation_ChecksRawLabelsBeforeTrustingEmptyCachedListOnPoE2()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.BasicChests,
                PendingOpenItemAddress = 42,
                PendingOpenStartedAtMs = Environment.TickCount64
            };
            var rawLabels = new List<LabelOnGround> { new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 42) } };
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => rawLabels));

            tracker.TryHandlePendingChestOpenConfirmation(default, []).Should().BeTrue();
            state.PendingOpenConfirmationActive.Should().BeTrue();
            state.IsWatcherActive.Should().BeFalse();
            rawLabels.Clear();
            tracker.TryHandlePendingChestOpenConfirmation(default, []).Should().BeTrue();
            state.PendingOpenConfirmationActive.Should().BeFalse();
            state.IsWatcherActive.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PendingConfirmation_UsesVisibleHostListWhenChestIsNoLongerVisible()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.BasicChests,
                PendingOpenItemAddress = 42,
                PendingOpenStartedAtMs = Environment.TickCount64
            };
            var all = new List<LabelOnGround> { new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 42) } };
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => all, () => []));

            tracker.TryHandlePendingChestOpenConfirmation(default, []).Should().BeTrue();
            state.IsWatcherActive.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnreadableUnrelatedLabel_DoesNotPreventChestConfirmationOrLootObservation()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.BasicChests,
                PendingOpenItemAddress = 42,
                PendingOpenStartedAtMs = Environment.TickCount64
            };
            var labels = new List<LabelOnGround>
            {
                new LabelProbe(),
                new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 42) }
            };
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => labels));

            tracker.TryHandlePendingChestOpenConfirmation(default, []).Should().BeTrue();
            state.PendingOpenConfirmationActive.Should().BeTrue();
            state.IsWatcherActive.Should().BeFalse();

            labels.RemoveAt(1);
            tracker.TryHandlePendingChestOpenConfirmation(default, []).Should().BeTrue();
            state.IsWatcherActive.Should().BeTrue();
            state.UnreadableSampleSinceTimestampMs.Should().Be(0);

            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 99, type: EntityType.WorldItem) });
            long now = state.InitialDelayUntilTimestampMs + 1;
            tracker.IsPostChestLootSettlementBlocking(now, out _).Should().BeTrue();
            state.KnownGroundItemAddresses.Should().Contain(99);
            state.LastNewItemTimestampMs.Should().Be(now);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PendingConfirmation_WaitsForUnavailableLabelsOnPoE2()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.BasicChests,
                PendingOpenItemAddress = 42,
                PendingOpenStartedAtMs = Environment.TickCount64
            };
            var tracker = CreateTracker(settings, state);

            tracker.TryHandlePendingChestOpenConfirmation(default, null).Should().BeTrue();
            state.PendingOpenConfirmationActive.Should().BeTrue();
            state.IsWatcherActive.Should().BeFalse();
            tracker.TryHandlePendingChestOpenConfirmation(default, []).Should().BeTrue();
            state.PendingOpenConfirmationActive.Should().BeFalse();
            state.IsWatcherActive.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnavailableSamples_WaitForRecoveryThenRestartQuietWindowOnPoE2()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState { IsWatcherActive = true, NextPollTimestampMs = 100, LastNewItemTimestampMs = 100, PollIntervalMs = 100, QuietWindowMs = 100 };
            List<LabelOnGround>? labels = null;
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => labels));

            tracker.IsPostChestLootSettlementBlocking(200, out string reason).Should().BeTrue();
            reason.Should().Contain("readable");
            labels = [];
            tracker.IsPostChestLootSettlementBlocking(300, out _).Should().BeTrue();
            state.LastNewItemTimestampMs.Should().Be(300);
            tracker.IsPostChestLootSettlementBlocking(400, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnavailableSamples_StopWaitingAfterBoundedIntervalOnPoE2()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState { IsWatcherActive = true, NextPollTimestampMs = 100, LastNewItemTimestampMs = 100, PollIntervalMs = 100, QuietWindowMs = 100 };
            var tracker = CreateTracker(settings, state, addressProvider: new GroundLabelEntityAddressProvider(() => null));

            tracker.IsPostChestLootSettlementBlocking(200, out _).Should().BeTrue();
            tracker.IsPostChestLootSettlementBlocking(2200, out _).Should().BeFalse();
            state.IsWatcherActive.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void QuietWindow_ResamplesBeforeFinishing()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState
            {
                IsWatcherActive = true,
                InitialDelayUntilTimestampMs = 100,
                NextPollTimestampMs = 600,
                LastNewItemTimestampMs = 100,
                PollIntervalMs = 500,
                QuietWindowMs = 100
            };
            var labels = new List<LabelOnGround> { new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 41, type: EntityType.WorldItem) } };
            var provider = new GroundLabelEntityAddressProvider(() => labels);
            provider.Collect().Should().Contain(41);
            labels[0] = new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 42, type: EntityType.WorldItem) };
            var tracker = CreateTracker(settings, state, addressProvider: provider);

            bool blocked = tracker.IsPostChestLootSettlementBlocking(200, out _);

            blocked.Should().BeTrue();
            state.IsWatcherActive.Should().BeTrue();
            state.KnownGroundItemAddresses.Should().Contain(42);
            state.LastNewItemTimestampMs.Should().Be(200);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DisabledWait_CancelsPendingConfirmation()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = false;
            var state = new ChestLootSettlementState { PendingOpenConfirmationActive = true, PendingOpenMechanicId = MechanicIds.BasicChests };
            var tracker = CreateTracker(settings, state);

            bool handled = tracker.TryHandlePendingChestOpenConfirmation(default, []);

            handled.Should().BeFalse();
            state.PendingOpenConfirmationActive.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DisabledWait_CancelsActiveWatch()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = false;
            var state = new ChestLootSettlementState { IsWatcherActive = true, InitialDelayUntilTimestampMs = 300 };
            var tracker = CreateTracker(settings, state);

            bool blocked = tracker.IsPostChestLootSettlementBlocking(200, out _);

            blocked.Should().BeFalse();
            state.IsWatcherActive.Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void ConfirmedOpening_RemovesCachedChestWithOrWithoutLootWait(bool waitForLoot)
        {
            const string path = "Metadata/Chests/Conquerors/SuppliesChestCampaign";
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = waitForLoot;
            var state = new ChestLootSettlementState
            {
                PendingOpenConfirmationActive = true,
                PendingOpenMechanicId = MechanicIds.LeagueChests,
                PendingOpenItemId = 7557,
                PendingOpenItemAddress = 42,
                PendingOpenAreaRevision = 3,
                PendingOpenStartedAtMs = Environment.TickCount64
            };
            var cache = new GroundLabelSnapshotCache();
            cache.Observe(3, new(7557, new NumericsVector2(735, 1546), path, "", null, 12, 13, "Supplies",
                LabelMechanicId: MechanicIds.ConquerorsChests, EntityAddress: 42));
            var chest = new OffscreenTraversalTargetResolverTests.TraversalChestProbe();
            Entity item = EntityProbeFactory.Create(path: path, address: 42, type: EntityType.Chest);
            EntityProbeFactory.WithComponent<Chest>(item, chest);
            var label = new LabelProbe { ItemOnGround = item };
            var tracker = new ChestLootSettlementTracker(new(settings, state, new(() => [label]),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(
                    labelInteractionPort: new ChestMechanicPort(MechanicIds.LeagueChests)),
                GetAreaRevision: () => 3, ForgetOpenedChest: cache.RemoveMechanic));

            int retries = 0;
            tracker.TryHandlePendingChestOpenConfirmation(default, [label], (_, _) => { retries++; return true; })
                .Should().Be(waitForLoot);
            retries.Should().Be(waitForLoot ? 1 : 0);
            cache.TryGetByItemId(3, 7557, out _).Should().BeTrue();
            long revision = cache.Revision(3);

            state.SourceGridValid = true;
            state.SourceGrid = new Vector2(5, 6);
            tracker.CancelPostChestLootSettlementState(preservePendingConfirmation: true);
            state.PendingOpenConfirmationActive.Should().BeTrue();
            state.SourceGridValid.Should().BeTrue();
            state.SourceGrid.Should().Be(new Vector2(5, 6));

            chest.IsOpened = true;
            tracker.TryHandlePendingChestOpenConfirmation(default, [label]).Should().Be(waitForLoot);
            state.IsWatcherActive.Should().Be(waitForLoot);
            cache.TryGetByItemId(3, 7557, out _).Should().BeFalse();
            cache.Revision(3).Should().BeGreaterThan(revision);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(MechanicIds.AbyssChests)]
        [DataRow(MechanicIds.ExpeditionChests)]
        [DataRow(MechanicIds.SekhemasCaches)]
        [DataRow(MechanicIds.ConquerorsChests)]
        [DataRow(MechanicIds.ConquerorsSmallChests)]
        [DataRow(MechanicIds.ConquerorsTreasuryChests)]
        [DataRow(MechanicIds.SanctumBasicChests)]
        [DataRow(MechanicIds.UltimatumWaveRewardChest)]
        [DataRow(MechanicIds.ConquerorsSpoilsChests)]
        [DataRow(MechanicIds.ConquerorsGoldCoffers)]
        [DataRow(MechanicIds.VaalBeaconChests)]
        public void MarkPending_PoE2LeagueChestUsesSharedSettlement(string mechanicId)
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;
            var state = new ChestLootSettlementState();
            Entity item = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 0x100);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            var tracker = CreateTracker(settings, state);

            tracker.MarkPendingChestOpenConfirmation(mechanicId, label);

            state.PendingOpenConfirmationActive.Should().Be(HostGame.IsPoE2);
            if (HostGame.IsPoE2)
            {
                state.PendingOpenMechanicId.Should().Be(MechanicIds.LeagueChests);
                state.PendingOpenOriginalMechanicId.Should().Be(mechanicId);
            }
        }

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
        public void MarkPendingChestOpenConfirmation_RejectsMissingIdentity()
        {
            var settings = new ClickItSettings();
            settings.PauseAfterOpeningBasicChests.Value = true;

            var state = new ChestLootSettlementState();
            var tracker = CreateTracker(settings, state);

            tracker.MarkPendingChestOpenConfirmation(MechanicIds.BasicChests, chestLabel: null);

            state.PendingOpenConfirmationActive.Should().BeFalse();
            state.PendingOpenMechanicId.Should().BeNull();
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
        [TestCategory("Regression")]
        public void NearbySettlementBypass_DefaultDistanceAllowsUpToSeventy()
        {
            var settings = new ClickItSettings();
            var state = new ChestLootSettlementState { IsWatcherActive = true, SourceGridValid = true, SourceGrid = new Vector2(0, 0) };
            var tracker = CreateTracker(settings, state);

            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance.Value.Should().Be(70);
            tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(
                MechanicIds.LeagueChests, true, new Vector2(70, 0), out _).Should().BeTrue();
            tracker.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(
                MechanicIds.LeagueChests, true, new Vector2(71, 0), out _).Should().BeFalse();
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

            var tracker = CreateTracker(settings, state, labelInteractionPort: new ChestMechanicPort(MechanicIds.LeagueChests));
            tracker.MarkPendingChestOpenConfirmation(MechanicIds.LeagueChests, label);

            bool handled = tracker.TryHandlePendingChestOpenConfirmation(default, new[] { label });

            handled.Should().BeTrue("a non-blight pending chest still gets the reclick retry");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumSettlement_UsesIndependentInitialAndQuietDelays()
        {

            var settings = new ClickItSettings();
            settings.SimulacrumEscalationChoice.Value = 0;
            settings.SimulacrumInitialDelayMs.Value = 500;
            settings.SimulacrumQuietWindowMs.Value = 100;
            List<LabelOnGround> labels = [];
            int areaRevision = 0;
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(), new GroundLabelEntityAddressProvider(() => labels),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetAreaRevision: () => areaRevision, HasSeenSimulacrumStarter: static () => true));

            tracker.ObserveSimulacrumRound(1000);
            tracker.ObserveSimulacrumRound(1499);
            tracker.CanApproachSimulacrum(1499, out _).Should().BeFalse();
            tracker.ObserveSimulacrumRound(1500);
            tracker.CanApproachSimulacrum(1500, out _).Should().BeTrue();
            labels.Add(new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 43, type: EntityType.WorldItem) });
            tracker.ObserveSimulacrumRound(1600);
            tracker.CanApproachSimulacrum(1699, out _).Should().BeFalse();
            tracker.ObserveSimulacrumRound(1700);
            tracker.CanApproachSimulacrum(1700, out _).Should().BeTrue();
            areaRevision++;
            tracker.ObserveSimulacrumRound(1800);
            tracker.CanApproachSimulacrum(1800, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumEscalation_BlocksNextRoundUntilChoicesDisappear()
        {
            if (!HostGame.IsPoE2)
                return;
            var settings = new ClickItSettings();
            settings.SimulacrumEscalationChoice.Value.Should().Be(2);
            settings.WaitForSimulacrumDropsToSettle.Value = false;
            List<LabelOnGround> labels = [new LabelProbe { ItemOnGround = EntityProbeFactory.Create(path: "Metadata/Objects/SimulacrumEscalationShardElite", address: 43) }];
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(), new GroundLabelEntityAddressProvider(() => labels),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetSimulacrumLabels: () => labels));
            tracker.CanApproachSimulacrum(1000, out _).Should().BeFalse();
            settings.SimulacrumEscalationChoice.Value = 0;
            tracker.CanApproachSimulacrum(1000, out _).Should().BeTrue();
            settings.SimulacrumEscalationChoice.Value = 2;
            labels.Clear();
            tracker.CanApproachSimulacrum(1000, out _).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumEscalation_OnlyIgnoresClickedChoiceAfterItLeavesScreen()
        {
            if (!HostGame.IsPoE2)
                return;
            var settings = new ClickItSettings();
            settings.WaitForSimulacrumDropsToSettle.Value = false;
            Entity item = EntityProbeFactory.Create(path: "Metadata/Objects/SimulacrumEscalationShardElite", address: 43);
            LabelOnGround label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20), item, 0x2001);
            List<LabelOnGround> labels = [label];
            int areaRevision = 1;
            bool onScreen = true;
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(), new GroundLabelEntityAddressProvider(() => labels),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetSimulacrumLabels: () => labels, GetAreaRevision: () => areaRevision,
                IsEscalationLabelOnScreen: _ => onScreen));

            tracker.RecordSimulacrumChoice(label.Address, 43, areaRevision);
            tracker.IsCompletedSimulacrumChoice(label).Should().BeFalse();
            tracker.CanApproachSimulacrum(1000, out _).Should().BeFalse("a sent click is not confirmation");
            onScreen = false;
            tracker.ObserveSimulacrumRound(1001);
            onScreen = true;
            tracker.IsCompletedSimulacrumChoice(label).Should().BeTrue("the background observer runs after the click key is released");
            tracker.CanApproachSimulacrum(1001, out _).Should().BeTrue("the clicked choice has left the screen");
            tracker.IsCompletedSimulacrumChoice(label).Should().BeTrue("a confirmed choice stays completed if its stale label returns on screen");
            LabelOnGround next = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/Objects/SimulacrumEscalationShardElite", address: 44), 0x2002);
            labels.Add(next);
            tracker.CanApproachSimulacrum(1002, out _).Should().BeFalse("a later choice has not been clicked");
            labels.Remove(next);
            areaRevision++;
            tracker.IsCompletedSimulacrumChoice(label).Should().BeFalse();
            tracker.CanApproachSimulacrum(1003, out _).Should().BeFalse("choices are cleared on area changes");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumEscalation_ObservesRemovalAfterInputStops()
        {
            if (!HostGame.IsPoE2)
                return;
            var settings = new ClickItSettings();
            settings.WaitForSimulacrumDropsToSettle.Value = false;
            LabelOnGround label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/Objects/SimulacrumEscalationShardElite", address: 43), 0x2001);
            List<LabelOnGround> labels = [label];
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(), new GroundLabelEntityAddressProvider(() => labels),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                GetSimulacrumLabels: () => labels, IsEscalationLabelOnScreen: _ => true));
            tracker.RecordSimulacrumChoice(label.Address, 43, 0);
            labels.Clear();
            tracker.ObserveSimulacrumRound(1000);
            labels.Add(label);
            tracker.IsCompletedSimulacrumChoice(label).Should().BeTrue();
            tracker.CanApproachSimulacrum(1001, out _).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumSettlement_ConcurrentObservationRejectsDispatchWithoutBlocking()
        {

            var settings = new ClickItSettings();
            settings.SimulacrumEscalationChoice.Value = 0;
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            List<LabelOnGround> labels = [];
            var tracker = new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                settings, new ChestLootSettlementState(),
                new GroundLabelEntityAddressProvider(() => { entered.Set(); release.Wait(TimeSpan.FromSeconds(5)); return labels; }),
                ClickTestDebugPublisherFactory.Create(), ClickTestServiceFactory.CreateLabelInteractionService(),
                HasSeenSimulacrumStarter: static () => true));

            tracker.ObserveSimulacrumRound(500);
            Task observation = Task.Run(() => tracker.ObserveSimulacrumRound(1000));
            try
            {
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                tracker.CanApproachSimulacrum(1000, out string reason, refreshDrops: true).Should().BeFalse();
                reason.Should().Contain("observation");
                tracker.ObserveSimulacrumRound(1001);
            }
            finally
            {
                release.Set();
                observation.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
            }
            tracker.CanApproachSimulacrum(1001, out _).Should().BeTrue();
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

            tracker.ObserveSimulacrumRound(500);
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

            tracker.ObserveSimulacrumRound(500);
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

            tracker.ObserveSimulacrumRound(500);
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

        private sealed class ChestMechanicPort(string? mechanicId) : ILabelInteractionPort
        {
            public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? labels, int startIndex, int maxCount) => default;
            public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? labels, int startIndex, int maxCount) { }
            public string? GetMechanicIdForLabel(LabelOnGround? label) => mechanicId;
            public bool ShouldCorruptEssence(LabelOnGround label) => false;
        }

        private static ChestLootSettlementTracker CreateTracker(
            ClickItSettings settings,
            ChestLootSettlementState state,
            Func<IReadOnlySet<long>>? snapshotProvider = null,
            Func<LabelOnGround, string?, bool>? shouldSuppressBlightChestClick = null,
            GroundLabelEntityAddressProvider? addressProvider = null,
            ILabelInteractionPort? labelInteractionPort = null)
        {
            _ = snapshotProvider;
            return new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                Settings: settings,
                State: state,
                GroundLabelEntityAddresses: addressProvider ?? new GroundLabelEntityAddressProvider(static () => []),
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(),
                LabelInteraction: ClickTestServiceFactory.CreateLabelInteractionService(labelInteractionPort: labelInteractionPort),
                ShouldSuppressBlightChestClick: shouldSuppressBlightChestClick));
        }
    }
}
