namespace ClickIt.Tests.Shared.Game
{
    // The shared EntityEventHub is a static singleton, so this class resets it and must not run in parallel with any other hub consumer.
    [TestClass]
    [DoNotParallelize]
    public class EntityEventHubTests
    {
        // Reset the static singleton so each test starts with empty categories and no subscription.
        [TestInitialize]
        public void ResetHub()
            => EntityEventHub.Instance.Dispose();

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundLabelIdentity_PreservesStreamOutAndInvalidatesReuseOrUnknownAdds()
        {
            var hub = new EntityEventHub();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            MethodInfo added = typeof(EntityEventHub).GetMethod("InvalidateGroundLabelOnAdd", flags)!;
            MethodInfo removed = typeof(EntityEventHub).GetMethod("InvalidateGroundLabelOnRemoval", flags)!;
            long initial = hub.GroundItemRevision;

            var untrackedObservation = hub.BeginGroundLabelObservation(42);
            for (long id = 100; id < 20_100; id++)
                added.Invoke(hub, [id]);
            hub.GetGroundLabelGeneration(20_099).Should().BeNull();
            hub.GroundItemRevision.Should().Be(initial);
            hub.TryTrackGroundLabel(untrackedObservation, out _).Should().BeFalse();

            var observed = hub.BeginGroundLabelObservation(42);
            hub.TryTrackGroundLabel(observed, out long generation).Should().BeTrue();
            var trackedObservation = hub.BeginGroundLabelObservation(42);
            removed.Invoke(hub, [7L]);
            hub.GroundItemRevision.Should().Be(initial);
            removed.Invoke(hub, [42L]);
            hub.GroundItemRevision.Should().Be(initial + 1);
            hub.GetGroundLabelGeneration(42).Should().Be(generation);
            hub.TryTrackGroundLabel(trackedObservation, out _).Should().BeTrue();

            added.Invoke(hub, [42L]);
            hub.GetGroundLabelGeneration(42).Should().BeGreaterThan(generation);
            hub.TryTrackGroundLabel(trackedObservation, out _).Should().BeFalse();

            var beforeUnknown = hub.BeginGroundLabelObservation(42);
            added.Invoke(hub, [0L]);
            hub.GetGroundLabelGeneration(42).Should().BeGreaterThan(beforeUnknown.Generation!.Value);
            hub.TryTrackGroundLabel(beforeUnknown, out _).Should().BeFalse();

            var beforeAreaChange = hub.BeginGroundLabelObservation(42);
            hub.Dispose();
            hub.GetGroundLabelGeneration(42).Should().BeNull();
            hub.TryTrackGroundLabel(beforeAreaChange, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(200f, true, false)]
        [DataRow(200.1f, true, true)]
        [DataRow(100f, false, true)]
        public void EssenceOpening_UsesDistanceFromEssenceToLiveFossil(float distance, bool fossilValid, bool expected)
        {
            Entity essence = EntityProbeFactory.Create(path: "Metadata/Monsters/Essence", gridX: 30);
            Entity fossil = EntityProbeFactory.Create(
                path: "Metadata/Terrain/Leagues/Delve/Objects/EncounterControlObjects/IceCavesFossil",
                isValid: fossilValid, distancePlayer: 500, gridX: 30 + distance);
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(fossil);
            var service = ClickTestServiceFactory.CreateLabelInteractionService(
                gameController: controller, executeInteraction: _ => true);
            var label = new LabelProbe { ItemOnGround = essence };

            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.Essences).Should().Be(HostGame.IsPoE2 || expected);
            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.BasicChests).Should().BeTrue();
        }

        [TestMethod]
        public void Reseed_ClassifiesBlightPathway_IntoBlightOnly()
        {
            Entity pathway = EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Blight/Objects/BlightPathway");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(pathway);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.Blight.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
            EntityEventHub.Instance.SettlersOre.Count.Should().Be(0);
            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EnsureSubscribed_RetriesAreaHookWhenAreaBecomesAvailable()
        {
            EntityEventHub hub = EntityEventHub.Instance;
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/DarkShrine");
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shrine);
            hub.EnsureSubscribed(controller);

            Type areaType = RuntimeMemberAccessor.ResolveRequiredMemberType(controller, nameof(GameController.Area));
            object area = RuntimeHelpers.GetUninitializedObject(areaType);
            RuntimeMemberAccessor.SetRequiredMember(controller, nameof(GameController.Area), area);
            int initialRevision = hub.AreaRevision;
            hub.EnsureSubscribed(controller);
            hub.EnsureSubscribed(controller);
            hub.AreaRevision.Should().Be(initialRevision + 1);
            hub.Shrines.Snapshot().Should().ContainSingle().Which.Should().BeSameAs(shrine);

            FieldInfo eventField = areaType.GetField("OnAreaChange", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var handler = (Delegate?)eventField.GetValue(area);
            handler.Should().NotBeNull();
            handler!.GetInvocationList().Should().ContainSingle();
            int oldRevision = hub.AreaRevision;
            handler.DynamicInvoke([null]);
            hub.AreaRevision.Should().Be(oldRevision + 1);

            hub.Dispose();
            eventField.GetValue(area).Should().BeNull();
        }

        [TestMethod]
        [DataRow("DelveNode", 1)]
        [DataRow("DelveNodeNoEncounter", 0)]
        public void Reseed_RetainsOnlyTheExactDelveEncounterNode(string name, int expected)
        {
            Entity node = EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Delve/Objects/" + name);
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(node);

            EntityEventHub.Instance.EnsureSubscribed(controller);

            EntityEventHub.Instance.DelveEncounterNodes.Count.Should().Be(HostGame.IsPoE2 ? 0 : expected);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IceCaveFossils_AreTrackedOnlyForPoE1_OnSeedAndEntityAdded()
        {
            Entity fossil = EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Delve/Objects/EncounterControlObjects/IceCavesFossil");
            var hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(fossil));
            hub.IceCaveFossils.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);

            InvokeEntityCallback("OnEntityRemoved", fossil);
            hub.IceCaveFossils.Count.Should().Be(0);
            InvokeEntityCallback("OnEntityAdded", fossil);
            hub.IceCaveFossils.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionRemnants_AreTrackedOnlyForPoE2AndRemovedWithTheirEntity()
        {
            Entity remnant = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/Expedition2/Expedition2Encounter");
            var hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(remnant));
            hub.ExpeditionRemnants.Count.Should().Be(HostGame.IsPoE2 ? 1 : 0);
            InvokeEntityCallback("OnEntityRemoved", remnant);
            hub.ExpeditionRemnants.Count.Should().Be(0);
            InvokeEntityCallback("OnEntityAdded", remnant);
            hub.ExpeditionRemnants.Count.Should().Be(HostGame.IsPoE2 ? 1 : 0);
            hub.Dispose();
            hub.ExpeditionRemnants.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionRemnantRevisionIgnoresOtherEntitiesButTracksRemnantChanges()
        {
            if (!HostGame.IsPoE2)
                return;

            Entity remnant = EntityProbeFactory.Create(path: EntityEventHub.ExpeditionRemnantPath);
            Entity drop = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/WorldItem");
            RuntimeMemberAccessor.SetRequiredMember(remnant, "_id", 101L);
            RuntimeMemberAccessor.SetRequiredMember(drop, "_id", 102L);
            var hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities());
            long before = hub.ExpeditionRemnantRevision;

            InvokeEntityCallback("OnEntityAdded", drop);
            InvokeEntityCallback("OnEntityRemoved", drop);
            hub.ExpeditionRemnantRevision.Should().Be(before);

            InvokeEntityCallback("OnEntityAdded", remnant);
            InvokeEntityCallback("OnEntityAdded", remnant);
            hub.ExpeditionRemnantRevision.Should().Be(before + 1);
            InvokeEntityCallback("OnEntityRemoved", remnant);
            hub.ExpeditionRemnantRevision.Should().Be(before + 2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionIndicators_AreTrackedOnlyForPoE2AndRemovedWithTheirEntity()
        {
            Entity indicator = EntityProbeFactory.Create(path: EntityEventHub.ExpeditionPlacementIndicatorPath);
            var hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(indicator));
            hub.ExpeditionIndicators.Count.Should().Be(HostGame.IsPoE2 ? 1 : 0);
            InvokeEntityCallback("OnEntityRemoved", indicator);
            hub.ExpeditionIndicators.Count.Should().Be(0);
            InvokeEntityCallback("OnEntityAdded", indicator);
            hub.ExpeditionIndicators.Count.Should().Be(HostGame.IsPoE2 ? 1 : 0);
            hub.Dispose();
            hub.ExpeditionIndicators.Count.Should().Be(0);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(EntityEventHub.ExpeditionDetonatorPath, false)]
        [DataRow("Metadata/MiscellaneousObjects/Expedition/ExpeditionMarker", true)]
        public void ExpeditionSiteEvidenceIsTrackedOnlyForPoE2AndRemovedWithItsEntity(string path, bool isMarker)
        {
            Entity entity = EntityProbeFactory.Create(path: path);
            var hub = EntityEventHub.Instance;
            var tracked = isMarker ? hub.ExpeditionMarkers : hub.ExpeditionDetonators;
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(entity));
            tracked.Count.Should().Be(HostGame.IsPoE2 ? 1 : 0);
            InvokeEntityCallback("OnEntityRemoved", entity);
            tracked.Count.Should().Be(0);
            InvokeEntityCallback("OnEntityAdded", entity);
            tracked.Count.Should().Be(HostGame.IsPoE2 ? 1 : 0);
            hub.Dispose();
            tracked.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SpentDetonatorsStayOutOfTheCacheUntilTheAreaChanges()
        {
            if (!HostGame.IsPoE2)
                return;

            Entity spent = EntityProbeFactory.Create(path: EntityEventHub.ExpeditionDetonatorPath);
            Entity next = EntityProbeFactory.Create(path: EntityEventHub.ExpeditionDetonatorPath);
            RuntimeMemberAccessor.SetRequiredMember(spent, "_id", 42L);
            RuntimeMemberAccessor.SetRequiredMember(next, "_id", 43L);
            var hub = EntityEventHub.Instance;
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(spent, next);
            hub.EnsureSubscribed(controller);
            int area = hub.AreaRevision;
            hub.ExpeditionDetonators.Snapshot().Should().HaveCount(2).And.Contain(spent).And.Contain(next);

            hub.ForgetExpeditionDetonator(area - 1, spent.Id);
            hub.ExpeditionDetonators.Snapshot().Should().Contain(spent);
            hub.ForgetExpeditionDetonator(area, spent.Id);
            InvokeEntityCallback("OnEntityAdded", spent);
            hub.ExpeditionDetonators.Snapshot().Should().ContainSingle().Which.Should().BeSameAs(next);

            hub.Dispose();
            hub.EnsureSubscribed(controller);
            hub.ExpeditionDetonators.Snapshot().Should().HaveCount(2).And.Contain(spent).And.Contain(next);
        }

        [TestMethod]
        public void Reseed_ClassifiesAltar_IntoOffscreenStructuresOnly()
        {
            Entity altar = EntityProbeFactory.Create(path: "Metadata/Terrain/CleansingFireAltar");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(altar);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(1);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        public void Reseed_ClassifiesDarkShrine_IntoShrinesAndOffscreenStructures()
        {
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/DarkShrine");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shrine);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.Shrines.Count.Should().Be(1);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(1);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        public void Reseed_ClassifiesShroudedShrine_IntoShrinesAndOffscreenStructures()
        {
            // Current-league shrines (Shrouded Shrine) carry the Shrine component but their path has no "DarkShrine" marker; the hub must retain them as shrines and offscreen structures.
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/ShroudedShrine");
            EntityProbeFactory.WithComponent<Shrine>(shrine, (Shrine)RuntimeHelpers.GetUninitializedObject(typeof(Shrine)));
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shrine);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.Shrines.Count.Should().Be(1);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(1);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        public void Reseed_ShrineHintedPath_WithoutShrineComponent_IsNotClassified()
        {
            // A monster whose path merely mentions "Shrine" (e.g. Shrine Daemon) has no Shrine component and must not be retained as a shrine or offscreen structure.
            Entity daemon = EntityProbeFactory.Create(path: "Metadata/Monsters/ShrineDaemon");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(daemon);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        public void Reseed_ClassifiesRitualBlocker_IntoRitualBlockers()
        {
            Entity blocker = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/RitualBlocker");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(blocker);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(1);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
        }

        [TestMethod]
        public void Reseed_ClassifiesSettlersOre_IntoSettlersOre()
        {
            Entity ore = EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Settlers/Node/Objects/NodeTypes/PetrifiedWood");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(ore);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.SettlersOre.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Reseed_ClassifiesUltimatumCursedCurrency_AndRemovalDropsIt()
        {
            Entity currency = EntityProbeFactory.Create(
                path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos");
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(currency);

            EntityEventHub.Instance.EnsureSubscribed(controller);

            var currencies = EntityEventHub.Instance.UltimatumCursedCurrency.Snapshot();
            if (HostGame.IsPoE2)
                currencies.Should().BeEmpty();
            else
                currencies.Should().ContainSingle().Which.Should().BeSameAs(currency);
            InvokeEntityCallback("OnEntityRemoved", currency);
            EntityEventHub.Instance.UltimatumCursedCurrency.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Scenario")]
        public void Reseed_ClassifiesFlameLinkTargets_IntoTheirSeparateSharedViews()
        {
            Entity mercenary = EntityProbeFactory.Create(path: "Metadata/Monsters/Mercenaries/MercenaryRanger2Allied");
            Entity hostileMercenary = EntityProbeFactory.Create(path: "Metadata/Monsters/Mercenaries/MercenaryRanger2");
            Entity animateGuardian = EntityProbeFactory.Create(path: "Metadata/Monsters/AnimatedItem/AnimatedArmour");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(mercenary, hostileMercenary, animateGuardian);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            if (HostGame.IsPoE2)
            {
                EntityEventHub.Instance.Mercenaries.Count.Should().Be(0);
                EntityEventHub.Instance.AnimateGuardians.Count.Should().Be(0);
            }
            else
            {
                EntityEventHub.Instance.Mercenaries.Snapshot().Should().ContainSingle().Which.Should().BeSameAs(mercenary);
                EntityEventHub.Instance.AnimateGuardians.Snapshot().Should().ContainSingle().Which.Should().BeSameAs(animateGuardian);
            }
        }

        [TestMethod]
        [TestCategory("Scenario")]
        public void Reseed_ClassifiesSpectres_IntoSpectres()
        {
            Entity spectre = EntityProbeFactory.Create(path: "Metadata/LeagueAzmeri/SpecialCorpses/CorpseWraith");
            Entity unrelated = EntityProbeFactory.Create(path: "Metadata/Monsters/Test");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(spectre, unrelated);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            var spectres = EntityEventHub.Instance.Spectres.Snapshot();
            if (HostGame.IsPoE2)
                spectres.Should().BeEmpty();
            else
                spectres.Should().ContainSingle().Which.Should().BeSameAs(spectre);
            EntityEventHub.Instance.AnimateGuardians.Count.Should().Be(0);
            EntityEventHub.Instance.Mercenaries.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EntityRemoved_DropsSpectres_SoRemovedSummonsAreNotRetained()
        {
            // Before the fix OnEntityRemoved never touched _spectres, so a removed summon stayed retained for the whole map. Probes share the unreadable-id fallback (0), so this isolates the spectre category.
            Entity spectre = EntityProbeFactory.Create(path: "Metadata/LeagueAzmeri/SpecialCorpses/CorpseWraith");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(spectre);

            EntityEventHub.Instance.EnsureSubscribed(gc);
            EntityEventHub.Instance.Spectres.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);

            InvokeEntityCallback("OnEntityRemoved", spectre);

            EntityEventHub.Instance.Spectres.Count.Should().Be(0, "a removed spectre must not stay retained");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Dispose_IgnoresAnEntityAddedCallbackAlreadyQueuedByHost()
        {
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/DarkShrine");
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shrine);
            EntityEventHub.Instance.EnsureSubscribed(controller);
            EntityEventHub.Instance.Shrines.Count.Should().Be(1);

            EntityEventHub.Instance.Dispose();
            InvokeEntityCallback("OnEntityAdded", shrine);

            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AreaChange_DiscardsClassificationFromAnEarlierReseed()
        {
            var hub = EntityEventHub.Instance;
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/DarkShrine");
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shrine));
            int previousRevision = (int)RuntimeMemberAccessor.GetRequiredMemberValue(hub, "_areaRevision")!;
            hub.Shrines.Count.Should().Be(1);

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(EntityEventHub).GetMethod("OnAreaChanged", flags)!.Invoke(hub, [null]);
            typeof(EntityEventHub).GetMethod("Classify", flags)!.Invoke(hub, [shrine, previousRevision, false]);

            hub.Shrines.Count.Should().Be(0);
            InvokeEntityCallback("OnEntityAdded", shrine);
            hub.Shrines.Count.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumDropSignal_SurvivesReseedAndClearsOnAreaChange()
        {
            var hub = EntityEventHub.Instance;
            Entity starter = EntityProbeFactory.Create(
                path: HostGame.IsPoE2 ? "Metadata/Terrain/Gallows/Objects/DeliriumnatorVariant" : "Metadata/Terrain/Leagues/Affliction/Act4_DeliriumTown/Objects/AfflictionatorAct4");
            Entity drop = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/WorldItem", type: EntityType.WorldItem);
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(starter, drop));
            hub.HasSeenSimulacrumStarter.Should().BeTrue();
            hub.LastSimulacrumDropAt.Should().Be(0);

            InvokeEntityCallback("OnEntityAdded", drop);
            long seenAt = hub.LastSimulacrumDropAt;
            seenAt.Should().BeGreaterThan(0);
            hub.Reseed();
            hub.LastSimulacrumDropAt.Should().Be(seenAt);
            typeof(EntityEventHub).GetMethod("OnAreaChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(hub, [null]);
            hub.LastSimulacrumDropAt.Should().Be(0);
            hub.HasSeenSimulacrumStarter.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LostShipment_IsTrackedOnlyForPoE1_OnSeedAndEntityAdded()
        {
            Entity shipment = EntityProbeFactory.Create(path: "Metadata/Objects/LostShipmentCrate");
            var hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shipment));
            hub.LostShipment.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);

            InvokeEntityCallback("OnEntityRemoved", shipment);
            hub.LostShipment.Count.Should().Be(0);
            InvokeEntityCallback("OnEntityAdded", shipment);
            hub.LostShipment.Count.Should().Be(HostGame.IsPoE2 ? 0 : 1);
        }

        private static void InvokeEntityCallback(string methodName, Entity entity)
        {
            MethodInfo callback = typeof(EntityEventHub).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)!;
            callback.Invoke(EntityEventHub.Instance, [entity]);
        }

        [TestMethod]
        public void Reseed_IgnoresUnrelatedEntities()
        {
            Entity monster = EntityProbeFactory.Create(path: "Metadata/Monsters/Test");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(monster);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
            EntityEventHub.Instance.SettlersOre.Count.Should().Be(0);
            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
        }

        [TestMethod]
        public void Reseed_AccumulatesCost_TakePendingCostReturnsAndResets()
        {
            Entity pathway = EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Blight/Objects/BlightPathway");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(pathway);

            EntityEventHub.Instance.EnsureSubscribed(gc);

            (long Bytes, double Ms) pending = EntityEventHub.Instance.TakePendingCost();
            pending.Bytes.Should().BeGreaterThanOrEqualTo(0, "the reseed's entity-path work is accumulated");
            pending.Ms.Should().BeGreaterThanOrEqualTo(0);

            EntityEventHub.Instance.TakePendingCost().Should().Be((0L, 0d), "a second poll returns the reset accumulator");
        }

        [TestMethod]
        public void Dispose_ClearsAllCategories()
        {
            Entity shrine = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/DarkShrine");
            GameController gc = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(shrine);

            EntityEventHub.Instance.EnsureSubscribed(gc);
            EntityEventHub.Instance.Shrines.Count.Should().Be(1);

            EntityEventHub.Instance.Dispose();

            EntityEventHub.Instance.Shrines.Count.Should().Be(0);
            EntityEventHub.Instance.OffscreenStructures.Count.Should().Be(0);
            EntityEventHub.Instance.Blight.Count.Should().Be(0);
            EntityEventHub.Instance.RitualBlockers.Count.Should().Be(0);
            EntityEventHub.Instance.SettlersOre.Count.Should().Be(0);
        }
    }
}
