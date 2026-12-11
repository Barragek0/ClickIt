namespace ClickIt.Tests.Features.Labels.Selection
{
    [TestClass]
    public class ClickSettingsFactoryTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void Create_UsesHostApplicableMechanicsWithoutChangingSavedSettings()
        {
            var settings = new ClickItSettings();
            settings.ClickHeistDoors.Value = true;
            settings.ClickLabyrinthTrials.Value = true;
            settings.ClickHarvest.Value = true;
            settings.ClickSanctum.Value = true;
            settings.ClickSimulacrum.Value = true;
            settings.ClickBeyond.Value = true;
            settings.ClickFates.Value = true;
            settings.ClickBetrayal.Value = true;
            settings.ClickBlightPump.Value = true;
            settings.ClickAlvaTempleDoors.Value = true;
            settings.ClickUltimatumChoices.Value = true;
            settings.ClickUltimatumCursedCurrency.Value = true;
            settings.ClickInitialUltimatum.Value = true;
            settings.ClickAreaTransitions.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);

            ClickSettings result = factory.Create(null);

            result.ClickHeistDoors.Should().Be(!HostGame.IsPoE2);
            result.ClickLabyrinthTrials.Should().Be(!HostGame.IsPoE2);
            result.ClickHarvest.Should().Be(!HostGame.IsPoE2);
            result.ClickSanctum.Should().Be(!HostGame.IsPoE2);
            result.ClickSimulacrum.Should().Be(!HostGame.IsPoE2);
            result.ClickBeyond.Should().Be(!HostGame.IsPoE2);
            result.ClickFates.Should().Be(!HostGame.IsPoE2);
            result.ClickBetrayal.Should().Be(!HostGame.IsPoE2);
            result.ClickBlightPump.Should().Be(!HostGame.IsPoE2);
            result.ClickAlvaTempleDoors.Should().Be(!HostGame.IsPoE2);
            result.ClickOtherUltimatum.Should().Be(!HostGame.IsPoE2);
            result.ClickUltimatumCursedCurrency.Should().Be(!HostGame.IsPoE2);
            result.ClickInitialUltimatum.Should().Be(!HostGame.IsPoE2);
            result.ClickAreaTransitions.Should().BeTrue();
            settings.ClickHeistDoors.Value.Should().BeTrue();
            settings.ClickLabyrinthTrials.Value.Should().BeTrue();
            settings.ClickHarvest.Value.Should().BeTrue();
            settings.ClickSanctum.Value.Should().BeTrue();
            settings.ClickSimulacrum.Value.Should().BeTrue();
            settings.ClickBeyond.Value.Should().BeTrue();
            settings.ClickFates.Value.Should().BeTrue();
            settings.ClickUltimatumCursedCurrency.Value.Should().BeTrue();
            settings.ClickInitialUltimatum.Value.Should().BeTrue();
            settings.ClickAlvaTempleDoors.Value.Should().BeTrue();
            settings.ClickUltimatumChoices.Value.Should().BeTrue();
        }

        [TestMethod]
        public void Create_UsesSettingsValues_WhenNoLazyRestrictionApplied()
        {
            var settings = new ClickItSettings();
            var snapshotProvider = new MechanicPrioritySnapshotService();

            var factory = new ClickSettingsFactory(
                settings,
                snapshotProvider,
                _ => false,
                _ => false);

            ClickSettings result = factory.Create(null);

            result.ClickDistanceEnabled.Should().BeFalse("Search Radius is optional and disabled by default");
            result.ClickDistance.Should().Be(100);
            result.ClickLeagueChests.Should().BeTrue();
            result.ClickSettlersOre.Should().Be(!HostGame.IsPoE2 && settings.ClickSettlersOre.Value);
            result.ClickStrongboxes.Should().Be(settings.ClickStrongboxes.Value);
            result.ClickLabyrinthTrials.Should().Be(settings.ClickLabyrinthTrials.Value);
            result.ClickHeistDoors.Should().Be(settings.ClickHeistDoors.Value);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Create_UsesVisibleChestSettingsWhenLegacyLeagueChestSettingIsDisabled()
        {
            var settings = new ClickItSettings();
            settings.ClickLeagueChests.Value = false;
            settings.ClickHeistSecureLocker.Value = true;
            settings.ClickHeistSecureRepository.Value = false;
            settings.ClickLeagueChestsOther.Value = false;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);

            ClickSettings result = factory.Create(null);

            result.ClickLeagueChests.Should().BeTrue();
            result.ClickLeagueChestsOther.Should().BeFalse();
            result.EnabledLeagueChestSpecificIds.Contains(MechanicIds.HeistSecureLocker).Should().Be(!HostGame.IsPoE2);
            result.EnabledLeagueChestSpecificIds.Should().NotContain(MechanicIds.HeistSecureRepository);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void Create_UsesEnabledSearchRadiusAndConfiguredDistance()
        {
            var settings = new ClickItSettings();
            settings.ClickDistanceEnabled.Value = true;
            settings.ClickDistance.Value = 145;
            var factory = new ClickSettingsFactory(
                settings,
                new MechanicPrioritySnapshotService(),
                _ => false,
                _ => false);

            ClickSettings result = factory.Create(null);

            result.ClickDistanceEnabled.Should().BeTrue();
            result.ClickDistance.Should().Be(145);
        }

        [TestMethod]
        public void Create_DisablesLeagueChestsAndSettlers_WhenLazyRestrictionIsActive()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.ClickLeagueChests.Value = true;
            settings.ClickSettlersOre.Value = true;

            var factory = new ClickSettingsFactory(
                settings,
                new MechanicPrioritySnapshotService(),
                _ => true,
                _ => false);

            ClickSettings result = factory.Create(new List<LabelOnGround>());

            result.ClickLeagueChests.Should().BeFalse();
            result.ClickSettlersOre.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Create_UsesToggleStateWhenLazyRestrictionsAreActive()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            bool active = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(),
                _ => true, _ => false, isClickHotkeyActive: () => active);

            factory.Create(null).ClickLeagueChests.Should().BeTrue();
            active = false;
            factory.Create(null).ClickLeagueChests.Should().BeFalse();
        }

        [TestMethod]
        public void Create_KeepsSettlersEnabled_WhenHotkeyHeld_DuringLazyRestriction()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.ClickSettlersOre.Value = true;

            var factory = new ClickSettingsFactory(
                settings,
                new MechanicPrioritySnapshotService(),
                _ => true,
                _ => true);

            ClickSettings result = factory.Create(null);

            result.ClickSettlersOre.Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void Create_ReflectsLiveLazySettingsHotkeyAndChestToggles()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.ClickLeagueChestsOther.Value = true;
            settings.ClickSettlersOre.Value = true;
            settings.ClickHeistSecureLocker.Value = true;
            bool restricted = true;
            bool hotkeyHeld = false;
            IReadOnlyList<LabelOnGround>? observedLabels = null;
            Keys observedHotkey = Keys.None;
            var factory = new ClickSettingsFactory(
                settings,
                new MechanicPrioritySnapshotService(),
                labels => { observedLabels = labels; return restricted; },
                key => { observedHotkey = key; return hotkeyHeld; });

            List<LabelOnGround> labels = [];
            ClickSettings restrictedResult = factory.Create(labels);
            observedLabels.Should().BeSameAs(labels);
            observedHotkey.Should().Be(settings.ClickLabelKeyBinding);
            restrictedResult.ClickLeagueChests.Should().BeFalse();
            restrictedResult.ClickSettlersOre.Should().BeFalse();
            restrictedResult.EnabledLeagueChestSpecificIds.Should().BeEmpty();

            hotkeyHeld = true;
            ClickSettings overrideResult = factory.Create(null);
            overrideResult.ClickLeagueChests.Should().BeTrue();
            overrideResult.ClickSettlersOre.Should().Be(!HostGame.IsPoE2);
            overrideResult.EnabledLeagueChestSpecificIds.Contains(MechanicIds.HeistSecureLocker).Should().Be(!HostGame.IsPoE2);

            settings.ClickHeistSecureLocker.Value = false;
            hotkeyHeld = false;
            restricted = false;
            ClickSettings refreshedResult = factory.Create(null);
            refreshedResult.ClickLeagueChests.Should().BeTrue();
            refreshedResult.EnabledLeagueChestSpecificIds.Should().NotContain(MechanicIds.HeistSecureLocker);
            observedLabels.Should().BeNull();
        }

        [TestMethod]
        public void BuildEnabledLeagueChestSpecificIds_ReflectsSpecificSettings()
        {
            var settings = new ClickItSettings();
            settings.ClickLeagueChests.Value = true;
            settings.ClickMirageGoldenDjinnCache.Value = true;
            settings.ClickMirageSilverDjinnCache.Value = false;
            settings.ClickHeistSecureLocker.Value = true;
            settings.ClickHeistSecureRepository.Value = true;
            settings.ClickHeistHazards.Value = true;
            settings.ClickLegionChest.Value = true;

            IReadOnlySet<string> enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, leagueChestsEnabled: true);

            enabled.Should().Contain(MechanicIds.MirageGoldenDjinnCache);
            enabled.Should().Contain(MechanicIds.HeistSecureLocker);
            enabled.Should().Contain(MechanicIds.HeistSecureRepository);
            enabled.Should().Contain(MechanicIds.HeistHazards);
            enabled.Should().Contain(MechanicIds.LegionChest);
            enabled.Should().NotContain(MechanicIds.MirageSilverDjinnCache);
        }

        [TestMethod]
        [TestCategory("Settings")]
        [TestCategory("Parity")]
        public void BuildEnabledLeagueChestSpecificIds_TracksEverySpecificTableRow()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries().Where(entry =>
                (entry.GroupId == "league-chests" && entry.Id != MechanicIds.LeagueChests)
                || entry.Id is MechanicIds.HeistSecureLocker or MechanicIds.HeistSecureRepository or MechanicIds.HeistHazards).ToArray();
            entries.Should().HaveCount(45);
            foreach (var entry in entries)
                entry.Node.Value = false;

            foreach (var entry in entries)
            {
                entry.Node.Value = true;
                ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true).Should().BeEquivalentTo(new[] { entry.Id });
                entry.Node.Value = false;
            }
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true).Should().BeEmpty();

            settings.ClickAbyssChests.Value = true;
            settings.ClickBreachHands.Value = true;
            settings.ClickExpeditionChests.Value = true;
            settings.ClickSekhemasCaches.Value = true;
            settings.ClickVaalBeaconChests.Value = true;
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false).Should().BeEmpty();
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true).Should().BeEquivalentTo(new[] { MechanicIds.AbyssChests, MechanicIds.VaalBeaconChests });
        }

        [TestMethod]
        public void Create_SpecDefaults_DisabledByDefaultMechanicsStayOff_EnabledByDefaultStayOn()
        {
            // Spec 20.3: basic chests, area transitions, labyrinth trials, altar clicks, and ultimatum initial/choices are DISABLED by default; strongboxes, items, essences, shrines, and the ultimatum take-reward button are ENABLED by default.
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(
                settings,
                new MechanicPrioritySnapshotService(),
                _ => false,
                _ => false);

            ClickSettings result = factory.Create(null);

            result.ClickBasicChests.Should().BeFalse("basic chests are disabled by default (spec 14/20)");
            result.ClickAreaTransitions.Should().BeFalse("area transitions are disabled by default (spec 14/20)");
            result.ClickLabyrinthTrials.Should().BeFalse("labyrinth trials are disabled by default (spec 14/20)");
            result.ClickEater.Should().BeFalse("eater altar clicks are disabled by default (spec 22/20)");
            result.ClickExarch.Should().BeFalse("exarch altar clicks are disabled by default (spec 22/20)");
            result.ClickInitialUltimatum.Should().BeFalse("initial ultimatum clicks are disabled by default (spec 23/20)");
            result.ClickOtherUltimatum.Should().BeFalse("ultimatum choice-panel clicks are disabled by default (spec 23/20)");
            result.ClickUltimatumCursedCurrency.Should().Be(!HostGame.IsPoE2);
            result.ClickStrongboxes.Should().BeTrue("strongbox clicks are enabled by default (spec 14)");
            result.ClickItems.Should().BeTrue("ground item pickup is enabled by default (spec 14)");
            result.ClickEssences.Should().BeTrue("essence clicks are enabled by default (spec 14)");

            settings.ClickShrines.Value.Should().BeTrue("shrine clicks are enabled by default (spec 14)");
            settings.ClickUltimatumTakeRewardButton.Value.Should().BeTrue("the ultimatum take-reward button is enabled by default (spec 23)");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void Create_UsesUltimatumCursedCurrencySetting()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            var factory = new ClickSettingsFactory(
                settings,
                new MechanicPrioritySnapshotService(),
                _ => false,
                _ => false);

            factory.Create(null).ClickUltimatumCursedCurrency.Should().Be(!HostGame.IsPoE2);
        }
    }
}
