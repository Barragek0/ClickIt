namespace ClickIt.Tests.Features.Mechanics
{
    [TestClass]
    public class InteractionMechanicRuleCatalogTests
    {
        private static readonly LabelOnGround DummyLabel =
            (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, "Metadata/" + Constants.Brequel, MechanicIds.BreachNodes)]
        [DataRow(false, "Metadata/NoMatchingMechanic", null)]
        public void TryResolve_BreachAndNoMatchingRule(bool enabled, string path, string? expected)
        {
            ClickSettings settings = new() { ClickBreach = enabled };
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy())
                .Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, "Metadata/Terrain/Leagues/Delve/Objects/DelveNodeNoEncounter", null)]
        [DataRow(true, "Metadata/Terrain/Leagues/Delve/Objects/DelveNodeNoEncounter", MechanicIds.DelveCrawler)]
        [DataRow(false, "Metadata/Terrain/Leagues/Delve/Objects/DelveNode", null)]
        [DataRow(true, "Metadata/Terrain/Leagues/Delve/Objects/DelveNode", MechanicIds.DelveCrawler)]
        [DataRow(true, "Metadata/Terrain/Leagues/Delve/Objects/DelveNodeOther", MechanicIds.DelveCrawler)]
        [DataRow(true, "Metadata/Terrain/Leagues/Delve/Objects/EncounterSpawners/WaterSpawnerEffect", null)]
        public void TryResolve_CrawlerUsesItsOwnToggleAndPathMarker(bool enabled, string path, string? expected)
        {
            ClickSettings settings = new() { ClickDelveCrawler = enabled };
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy())
                .Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, false, false)]
        [DataRow(false, true, true)]
        [DataRow(true, false, false)]
        [DataRow(true, true, true)]
        public void TryResolve_BetrayalChoicesAndCorpseSculpturesUseSeparateSettings(bool betrayal, bool sculpture, bool expected)
        {
            ClickSettings settings = new() { ClickBetrayal = betrayal, ClickBetrayalCorpseSculpture = sculpture };
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Terrain/Leagues/Betrayal/BetrayalCorpseSculpture",
                DummyLabel, null, CreateInventoryInteractionPolicy()).Should().Be(expected ? MechanicIds.Betrayal : null);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Terrain/BetrayalMakeChoice/Some",
                DummyLabel, null, CreateInventoryInteractionPolicy()).Should().Be(betrayal ? MechanicIds.Betrayal : null);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow("Metadata/Terrain/Leagues/BeyondDemons/BeyondInitiator", false, false, null)]
        [DataRow("Metadata/Terrain/Leagues/BeyondDemons/BeyondInitiator", true, false, MechanicIds.Beyond)]
        [DataRow("Metadata/Terrain/Leagues/Sentinel/SentinelRandomEncounter", false, false, null)]
        [DataRow("Metadata/Terrain/Leagues/Sentinel/SentinelRandomEncounter", false, true, MechanicIds.Sentinel)]
        public void TryResolve_LeagueMechanicsFollowTheirOwnToggles(string path, bool beyond, bool sentinel, string? expected)
        {
            ClickSettings settings = new() { ClickBeyond = beyond, ClickSentinel = sentinel };
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy())
                .Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, "Metadata/Terrain/Leagues/Augury/Objects/AuguryCardObject", null)]
        [DataRow(true, "Metadata/Terrain/Leagues/Augury/Objects/AuguryCardObject", MechanicIds.Fates)]
        [DataRow(false, "Metadata/Terrain/Leagues/Augury/Objects/AuguryBoss", null)]
        [DataRow(true, "Metadata/Terrain/Leagues/Augury/Objects/AuguryBoss", MechanicIds.FatesBoss)]
        public void TryResolve_FatesFollowsItsToggle(bool clickFates, string path, string? expected)
        {
            ClickSettings settings = new() { ClickFates = clickFates };
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy())
                .Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, null)]
        [DataRow(true, MechanicIds.VaalBeacon)]
        public void TryResolve_VaalBeaconFollowsItsOwnSetting(bool enabled, string? expected)
        {
            ClickSettings settings = new() { ClickVaalBeacon = enabled };
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Terrain/LeagueIncursionNew/IncursionPedestalEncounter",
                DummyLabel, null, CreateInventoryInteractionPolicy()).Should().Be(expected);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Terrain/LeagueIncursion/EncounterChest",
                DummyLabel, null, CreateInventoryInteractionPolicy()).Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, null)]
        [DataRow(true, MechanicIds.Memories)]
        public void TryResolve_MemoriesFollowsItsToggle(bool clickMemories, string? expected)
        {
            ClickSettings settings = new() { ClickMemories = clickMemories };
            InteractionMechanicRuleCatalog.TryResolve(settings,
                "Metadata/Terrain/Leagues/MapAtlasMemory/Objects/BeginMemoryLine",
                DummyLabel, null, CreateInventoryInteractionPolicy()).Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, false, false)]
        [DataRow(false, true, true)]
        [DataRow(true, false, false)]
        [DataRow(true, true, true)]
        public void TryResolve_HarvestBossSeedUsesItsOwnSetting(bool harvest, bool bossSeeds, bool expected)
        {
            ClickSettings settings = new() { ClickHarvest = harvest, HarvestBossSeeds = bossSeeds };
            string? result = InteractionMechanicRuleCatalog.TryResolve(settings,
                "Metadata/Terrain/Leagues/Harvest/Objects/BossSeed", DummyLabel, null, CreateInventoryInteractionPolicy());

            result.Should().Be(expected ? MechanicIds.Harvest : null);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree",
                DummyLabel, null, CreateInventoryInteractionPolicy()).Should().Be(harvest ? MechanicIds.Harvest : null);
        }

        [DataTestMethod]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree", MechanicIds.Harvest)]
        [DataRow("Metadata/Terrain/BetrayalMakeChoice/Some", MechanicIds.Betrayal)]
        [DataRow("Metadata/Terrain/BlightPump/Some", MechanicIds.Blight)]
        [DataRow("Metadata/Terrain/Delve/Objects/Encounter/Node", MechanicIds.DelveEncounterInitiators)]
        [DataRow("Metadata/Chests/DelveChests/TangledFossilChest", MechanicIds.DelveEncounterInitiators)]
        public void TryResolve_ReturnsExpectedMechanic_ForEnabledPathRules(string path, string expectedMechanicId)
        {
            ClickSettings settings = new()
            {
                ClickHarvest = true,
                ClickBetrayal = true,
                ClickBlight = true,
                ClickBlightPump = true,
                ClickDelveSpawners = true
            };

            string? mechanicId = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                path,
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy());

            mechanicId.Should().Be(expectedMechanicId);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TangledFossil_UsesInitiatorSettingAndNeverFallsBackToChest()
        {
            const string path = "Metadata/Chests/DelveChests/TangledFossilChest";
            ClickSettings settings = new() { ClickDelveSpawners = false };
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy()).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true,
                new HashSet<string> { MechanicIds.DelveFossil }, EntityType.Chest, path, "Tangled Fossilised Remains").Should().BeNull();
            settings.ClickDelveSpawners = true;
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy())
                .Should().Be(MechanicIds.DelveEncounterInitiators);
        }

        [TestMethod]
        public void TryResolve_PrioritizesHarvest_WhenMultipleRulesMatch()
        {
            ClickSettings settings = new()
            {
                ClickHarvest = true,
                ClickSulphite = true
            };

            string? mechanicId = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                "Metadata/Harvest/Objects/HarvestEncounterTree/DelveMineral",
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy());

            mechanicId.Should().Be(MechanicIds.Harvest);
        }

        [TestMethod]
        public void TryResolve_RespectsStrongboxMetadataToggleBeforeDependencyDelegate()
        {
            LabelOnGround label = CreateStrongboxLabel(new StrongboxItemProbe
            {
                ChestComponent = new ChestProbe { IsLocked = false },
                Rarity = MonsterRarity.White,
                RenderName = "Arcanist's Strongbox"
            });

            ClickSettings disabledSettings = new()
            {
                ClickStrongboxes = true,
                StrongboxClickMetadata = []
            };

            string? disabledResult = InteractionMechanicRuleCatalog.TryResolve(
                disabledSettings,
                "Metadata/StrongBoxes/Strongbox",
                label,
                gameController: null,
                CreateInventoryInteractionPolicy());

            disabledResult.Should().BeNull();

            ClickSettings enabledSettings = new()
            {
                ClickStrongboxes = true,
                StrongboxClickMetadata = ["StrongBoxes/Strongbox"]
            };

            string? enabledResult = InteractionMechanicRuleCatalog.TryResolve(
                enabledSettings,
                "Metadata/StrongBoxes/Strongbox",
                label,
                gameController: null,
                CreateInventoryInteractionPolicy());

            enabledResult.Should().Be(MechanicIds.Strongboxes);
        }

        [TestMethod]
        public void TryResolve_StrongboxClickListWorksInEitherColumn()
        {
            ClickSettings settings = new()
            {
                ClickStrongboxes = false,
                StrongboxClickMetadata = ["StrongBoxes/Strongbox"]
            };
            LabelOnGround label = CreateStrongboxLabel(new StrongboxItemProbe
            {
                ChestComponent = new ChestProbe { IsLocked = false },
                Rarity = MonsterRarity.White,
                RenderName = "Arcanist's Strongbox"
            });

            string? result = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                "Metadata/StrongBoxes/Strongbox",
                label,
                gameController: null,
                CreateInventoryInteractionPolicy());

            result.Should().Be(MechanicIds.Strongboxes);
        }

        [TestMethod]
        public void TryResolve_RequiresClosedDoorDependency_ForAlvaTempleDoorRule()
        {
            ClickSettings settings = new()
            {
                ClickAlvaTempleDoors = true
            };

            string path = $"Metadata/{Constants.ClosedDoorPast}/SomeDoor";

            string? blockedResult = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                path,
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy(allowClosedDoorPast: false));

            blockedResult.Should().BeNull();

            string? allowedResult = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                path,
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy(allowClosedDoorPast: true));

            allowedResult.Should().Be(MechanicIds.AlvaTempleDoors);
        }

        [TestMethod]
        public void TryResolve_RequiresBlightPumpToggle_ForBlightPumpRule()
        {
            const string pumpPath = "Metadata/Terrain/Leagues/Blight/Objects/BlightPump";

            ClickSettings pumpDisabled = new()
            {
                ClickBlight = true,
                ClickBlightPump = false
            };

            string? disabledResult = InteractionMechanicRuleCatalog.TryResolve(
                pumpDisabled,
                pumpPath,
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy());

            disabledResult.Should().BeNull();

            ClickSettings pumpEnabled = new()
            {
                ClickBlight = false,
                ClickBlightPump = true
            };

            string? enabledResult = InteractionMechanicRuleCatalog.TryResolve(
                pumpEnabled,
                pumpPath,
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy());

            enabledResult.Should().Be(MechanicIds.Blight);
        }

        private static InventoryInteractionPolicy CreateInventoryInteractionPolicy(bool allowClosedDoorPast = false)
            => InteractionRuleTestFactory.CreateInventoryInteractionPolicy(allowClosedDoorPast);

        private static LabelOnGround CreateStrongboxLabel(object item)
            => new LabelProbe { ItemOnGround = item };
    }
}
