namespace ClickIt.Tests.Features.Labels.Classification
{
    [TestClass]
    public partial class MechanicClassificationContractTests
    {
        private static readonly LabelOnGround DummyLabel =
            (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Monsters/BeyondDemons/BeyondInitiator", MechanicIds.Beyond)]
        public void UnsupportedHostMechanics_AreNotSelectedFromSavedSettings(string path, string mechanicId)
        {
            var settings = new ClickItSettings();
            settings.ClickSimulacrum.Value = true;
            settings.ClickBeyond.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);

            string? selected = InteractionMechanicRuleCatalog.TryResolve(
                factory.Create(null), path, DummyLabel, null, CreateInventoryInteractionPolicy());

            selected.Should().Be(HostGame.IsPoE2 ? null : mechanicId);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/DELIRIUMTOWN/objects/RoundStarter")]
        [DataRow("Metadata/Terrain/Gallows/objects/DELIRIUMNATORVariant")]
        public void SimulacrumStarter_UsesItsSetting(string path)
        {
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            settings.ClickSimulacrum.Value = true;
            InteractionMechanicRuleCatalog.TryResolve(factory.Create(null), path, DummyLabel, null, policy).Should().Be(MechanicIds.Simulacrum);
            settings.ClickSimulacrum.Value = false;
            InteractionMechanicRuleCatalog.TryResolve(factory.Create(null), path, DummyLabel, null, policy).Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("SimulacrumEscalationShardBoss", 1)]
        [DataRow("SimulacrumEscalationShardElite", 2)]
        [DataRow("SimulacrumEscalationShardMods", 3)]
        public void SimulacrumEscalation_OnlyMatchesSelectedChoice(string path, int choice)
        {
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            settings.SimulacrumEscalationChoice.Value = choice;
            InteractionMechanicRuleCatalog.TryResolve(factory.Create(null), path, DummyLabel, null, policy)
                .Should().Be(HostGame.IsPoE2 ? MechanicIds.SimulacrumEscalation : null);
            settings.SimulacrumEscalationChoice.Value = 0;
            InteractionMechanicRuleCatalog.TryResolve(factory.Create(null), path, DummyLabel, null, policy).Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        public void SimulacrumEndMirror_IsIndependentOfEscalationAndRoundStarter(int choice)
        {
            const string path = "Metadata/Terrain/DeliriumTown/Objects/SimulacrumEndMirror";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Monster);
            MechanicIds.IsSimulacrumPath(path).Should().BeFalse("the end mirror is not a round starter");
            settings.SimulacrumEscalationChoice.Value = choice;
            foreach (bool starter in new[] { true, false })
            {
                settings.ClickSimulacrum.Value = starter;
                foreach (bool enabled in new[] { true, false })
                {
                    settings.ClickSimulacrumEndMirror.Value = enabled;
                    ClickSettings snapshot = factory.Create(null);
                    string? expected = HostGame.IsPoE2 && enabled ? MechanicIds.SimulacrumEndMirror : null;
                    InteractionMechanicRuleCatalog.TryResolve(snapshot, path, DummyLabel, null, policy).Should().Be(expected);
                    MechanicClassifier.GetClickableMechanicId(DummyLabel, entity, snapshot, null, null!, policy).Should().Be(expected);
                    settings.SimulacrumEscalationChoice.Value.Should().Be(choice);
                }
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsCorpse_UsesSubmenuSettingOnPoE2RegardlessOfParentRow()
        {
            const string path = "Metadata/Terrain/Conquerors/ItemContainers/DeadBody";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ConquerorsCorpse);
            entry.Node.Value.Should().BeTrue();
            entry.DefaultEnabled.Should().BeTrue();
            settings.ClickConquerorsCorpse.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().Be(HostGame.IsPoE2);
            foreach (bool parentEnabled in new[] { false, true })
            {
                settings.ClickConquerors.Value = parentEnabled;
                foreach (bool corpseEnabled in new[] { false, true })
                {
                    settings.ClickConquerorsCorpse.Value = corpseEnabled;
                    ClickSettings snapshot = factory.Create(null);
                    snapshot.ClickConquerorsCorpse.Should().Be(HostGame.IsPoE2 && corpseEnabled);
                    InteractionMechanicRuleCatalog.TryResolve(snapshot, path.ToLowerInvariant(), DummyLabel, null, policy)
                        .Should().Be(HostGame.IsPoE2 && corpseEnabled ? MechanicIds.Conquerors : null);
                    InteractionMechanicRuleCatalog.TryResolve(snapshot, "Metadata/Conquerors/ItemContainers/Other", DummyLabel, null, policy)
                        .Should().BeNull();
                }
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsWarProvisions_UsesIndependentSettingOnPoE2RegardlessOfParentRow()
        {
            const string path = "Metadata/Terrain/Conquerors/ItemContainers/PickOne";
            const string corpsePath = "Metadata/Terrain/Conquerors/ItemContainers/DeadBody";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            settings.ClickConquerorsWarProvisions.Value.Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().Be(HostGame.IsPoE2);
            foreach (bool parentEnabled in new[] { false, true })
            {
                settings.ClickConquerors.Value = parentEnabled;
                foreach (bool provisionsEnabled in new[] { false, true })
                {
                    settings.ClickConquerorsWarProvisions.Value = provisionsEnabled;
                    settings.ClickConquerorsCorpse.Value = !provisionsEnabled;
                    ClickSettings snapshot = factory.Create(null);
                    snapshot.ClickConquerorsWarProvisions.Should().Be(HostGame.IsPoE2 && provisionsEnabled);
                    InteractionMechanicRuleCatalog.TryResolve(snapshot, path.ToLowerInvariant(), DummyLabel, null, policy)
                        .Should().Be(HostGame.IsPoE2 && provisionsEnabled ? MechanicIds.Conquerors : null);
                    InteractionMechanicRuleCatalog.TryResolve(snapshot, corpsePath, DummyLabel, null, policy)
                        .Should().Be(HostGame.IsPoE2 && !provisionsEnabled ? MechanicIds.Conquerors : null);
                    InteractionMechanicRuleCatalog.TryResolve(snapshot, "Metadata/Conquerors/ItemContainers/Other", DummyLabel, null, policy)
                        .Should().BeNull();
                }
            }
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/Gallows/Leagues/Sanctum/Objects/Rewards/SanctumMinorWaterFountain")]
        [DataRow("Metadata/Objects/SanctumMapDevice")]
        public void SanctumInteractions_BothHostsMatchConfirmedPathsAndRespectSetting(string path)
        {
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.Sanctum);
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeTrue();
            settings.ClickSanctum.Value = true;
            InteractionMechanicRuleCatalog.TryResolve(factory.Create(null), path.ToLowerInvariant(), DummyLabel, null, policy)
                .Should().Be(MechanicIds.Sanctum);
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            settings.ClickSanctum.Value = false;
            InteractionMechanicRuleCatalog.TryResolve(factory.Create(null), path, DummyLabel, null, policy).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SanctumGenericRule_MatchesOtherSanctumPathsAndReservesPoE2Levers()
        {
            var settings = new ClickSettings { ClickSanctum = true };
            var policy = CreateInventoryInteractionPolicy();
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Sanctum/Other", DummyLabel, null, policy)
                .Should().Be(MechanicIds.Sanctum);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Sanctum/Lever", DummyLabel, null, policy)
                .Should().Be(HostGame.IsPoE2 ? null : MechanicIds.Sanctum);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SanctumLever_UsesGenericLeverSettingOnlyOnPoE2()
        {
            const string path = "Metadata/Terrain/Sanctum/Objects/Lever";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var policy = CreateInventoryInteractionPolicy();
            settings.ClickSanctum.Value = true;
            settings.ClickLevers.Value = true;
            ClickSettings snapshot = factory.Create(null);
            InteractionMechanicRuleCatalog.TryResolve(snapshot, path.ToLowerInvariant(), DummyLabel, null, policy)
                .Should().Be(HostGame.IsPoE2 ? MechanicIds.Levers : MechanicIds.Sanctum);
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().Be(HostGame.IsPoE2);
            settings.ClickLevers.Value = false;
            snapshot = factory.Create(null);
            InteractionMechanicRuleCatalog.TryResolve(snapshot, path, DummyLabel, null, policy)
                .Should().Be(HostGame.IsPoE2 ? null : MechanicIds.Sanctum);
            MechanicClassifier.IsSanctumLeverPath("Metadata/Sanctum/Objects/Other").Should().BeFalse();
            MechanicClassifier.IsSanctumLeverPath("Metadata/Other/Lever").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree", "ClickHarvest", MechanicIds.Harvest)]
        [DataRow("Metadata/Terrain/DelveMineral/Node", "ClickSulphite", MechanicIds.DelveSulphiteVeins)]
        [DataRow("Metadata/Terrain/DELIRIUMTOWN/objects/RoundStarter", "ClickSimulacrum", MechanicIds.Simulacrum)]
        [DataRow("Metadata/Objects/SanctumMapDevice", "ClickSanctum", MechanicIds.Sanctum)]
        [DataRow("Metadata/Terrain/BetrayalMakeChoice/Some", "ClickBetrayal", MechanicIds.Betrayal)]
        [DataRow("Metadata/Terrain/BlightPump/Core", "ClickBlightPump", MechanicIds.Blight)]
        [DataRow("Metadata/Terrain/LegionInitiator/Pillar", "ClickLegionPillars", MechanicIds.LegionPillars)]
        [DataRow("Metadata/Terrain/AzuriteEncounterController/Node", "ClickAzurite", MechanicIds.DelveAzuriteVeins)]
        [DataRow("Metadata/Leagues/Ultimatum/Objects/UltimatumChallengeInteractable", "ClickInitialUltimatum", MechanicIds.UltimatumInitialOverlay)]
        [DataRow("Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltimatumCursedCurrencyChaos", "ClickUltimatumCursedCurrency", MechanicIds.UltimatumCursedCurrency)]
        [DataRow("Metadata/Terrain/Delve/Objects/Encounter/Node", "ClickDelveSpawners", MechanicIds.DelveEncounterInitiators)]
        [DataRow("Metadata/Terrain/CraftingUnlocks/Something", "ClickCrafting", MechanicIds.CraftingRecipes)]
        [DataRow("Metadata/Terrain/Brequel/Some", "ClickBreach", MechanicIds.BreachNodes)]
        public void InteractionRuleCatalog_RequiresEachMechanicSetting(string path, string settingName, string expected)
        {
            if (HostGame.IsPoE2 && expected == MechanicIds.UltimatumInitialOverlay)
                path = "Metadata/Terrain/Objects/UltimatumSelector";
            object settings = new ClickSettings();
            var property = typeof(ClickSettings).GetProperty(settingName)!;
            var policy = CreateInventoryInteractionPolicy(allowClosedDoorPast: false);

            InteractionMechanicRuleCatalog.TryResolve((ClickSettings)settings, path, DummyLabel, null, policy).Should().BeNull();
            property.SetValue(settings, true);
            InteractionMechanicRuleCatalog.TryResolve((ClickSettings)settings, path, DummyLabel, null, policy).Should().Be(expected);
            property.SetValue(settings, false);
            InteractionMechanicRuleCatalog.TryResolve((ClickSettings)settings, path, DummyLabel, null, policy).Should().BeNull();
        }

        [DataTestMethod]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree", MechanicIds.Harvest)]
        [DataRow("Metadata/Terrain/DelveMineral/Node", MechanicIds.DelveSulphiteVeins)]
        [DataRow("Metadata/Objects/SanctumMapDevice", MechanicIds.Sanctum)]
        [DataRow("Metadata/Terrain/BetrayalMakeChoice/Some", MechanicIds.Betrayal)]
        [DataRow("Metadata/Terrain/BlightPump/Core", MechanicIds.Blight)]
        [DataRow("Metadata/Terrain/LegionInitiator/Pillar", MechanicIds.LegionPillars)]
        [DataRow("Metadata/Terrain/AzuriteEncounterController/Node", MechanicIds.DelveAzuriteVeins)]
        [DataRow("Metadata/Leagues/Ultimatum/Objects/UltimatumChallengeInteractable", MechanicIds.UltimatumInitialOverlay)]
        [DataRow("Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltimatumCursedCurrencyChaos", MechanicIds.UltimatumCursedCurrency)]
        [DataRow("Metadata/Terrain/Delve/Objects/Encounter/Node", MechanicIds.DelveEncounterInitiators)]
        [DataRow("Metadata/Terrain/CraftingUnlocks/Something", MechanicIds.CraftingRecipes)]
        [DataRow("Metadata/Terrain/Brequel/Some", MechanicIds.BreachNodes)]
        public void InteractionRuleCatalog_ResolvesExpectedMechanicIds_ForAllRuleOwnedMechanics(string path, string expectedMechanicId)
        {
            if (HostGame.IsPoE2 && expectedMechanicId == MechanicIds.UltimatumInitialOverlay)
                path = "Metadata/Terrain/Objects/UltimatumSelector";
            ClickSettings settings = CreateFullyEnabledInteractionSettings();

            string? mechanicId = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                path,
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy(allowClosedDoorPast: false));

            mechanicId.Should().Be(expectedMechanicId);
        }

        [TestMethod]
        [TestCategory("Parity")]
        [DataRow("Metadata/Terrain/Leagues/Delve/Objects/EncounterControlObjects/AzuriteEncounterController", true, MechanicIds.DelveAzuriteVeins, true)]
        [DataRow("metadata/terrain/leagues/delve/objects/encountercontrolobjects/azuriteencountercontroller", false, null, true)]
        [DataRow("Other/AzuriteEncounterController", true, MechanicIds.DelveAzuriteVeins, false)]
        [DataRow("Other/AzuriteEncounterController", false, null, false)]
        [DataRow("Metadata/Terrain/Leagues/Delve/Objects/EncounterSpawners/WaterSpawnerEffect", true, MechanicIds.DelveEncounterInitiators, false)]
        [DataRow("Metadata/Chests/delvechests/TangledFossil", true, MechanicIds.DelveEncounterInitiators, true)]
        public void DelveMetadata_PreservesLabelRuleOrderAndNarrowWalkAllowlist(string path, bool clickAzurite, string? mechanicId, bool allowWalk)
        {
            var settings = new ClickSettings { ClickAzurite = clickAzurite, ClickDelveSpawners = true };
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, CreateInventoryInteractionPolicy(false))
                .Should().Be(mechanicId);
            MechanicIds.IsDelveOffscreenWalkTargetPath(path).Should().Be(allowWalk);
        }

        [TestMethod]
        public void InteractionRuleCatalog_UsesAnIndependentToggleForGroundAzurite()
        {
            ClickSettings settings = new() { ClickAzurite = true, ClickItems = true };
            var policy = CreateInventoryInteractionPolicy(allowClosedDoorPast: false);
            const string shard = "Metadata/Terrain/Leagues/Delve/Objects/DelveAzuriteShard";
            InteractionMechanicRuleCatalog.TryResolve(settings, shard, DummyLabel, null, policy).Should().BeNull();
            MechanicClassifier.ShouldClickWorldItemCore(settings.ClickItems, EntityType.WorldItem, shard).Should().BeFalse();

            settings.ClickAzurite = false;
            settings.ClickAzuriteOnGround = true;
            InteractionMechanicRuleCatalog.TryResolve(settings, shard, DummyLabel, null, policy).Should().Be(MechanicIds.DelveAzuriteOnGround);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Delve/Objects/DelveAzuriteShard", DummyLabel, null, policy)
                .Should().Be(MechanicIds.DelveAzuriteOnGround);
            InteractionMechanicRuleCatalog.TryResolve(settings, shard + "Effect", DummyLabel, null, policy).Should().BeNull();
            InteractionMechanicRuleCatalog.TryResolve(settings, "Delve/Objects/EncounterControlObjects/AzuriteEncounterController", DummyLabel, null, policy)
                .Should().BeNull();
        }

        [TestMethod]
        public void InteractionRuleCatalog_UsesIndependentToggleForUltimatumCursedCurrency()
        {
            ClickSettings settings = new() { ClickInitialUltimatum = true };
            const string path = "Ultimatum/UltimatumCursedCurrency";
            var policy = CreateInventoryInteractionPolicy(allowClosedDoorPast: false);

            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, policy).Should().BeNull();

            settings.ClickUltimatumCursedCurrency = true;
            InteractionMechanicRuleCatalog.TryResolve(settings, path, DummyLabel, null, policy)
                .Should().Be(MechanicIds.UltimatumCursedCurrency);
            InteractionMechanicRuleCatalog.TryResolve(settings, "metadata/leagues/ultimatum/ultimatumcursedcurrency", DummyLabel, null, policy)
                .Should().Be(MechanicIds.UltimatumCursedCurrency);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Leagues/" + path, DummyLabel, null, policy)
                .Should().Be(MechanicIds.UltimatumCursedCurrency);
            InteractionMechanicRuleCatalog.TryResolve(settings, "Metadata/Leagues/Ultimatum/Objects/OtherCurrency", DummyLabel, null, policy)
                .Should().BeNull();
        }

        [TestMethod]
        public void InteractionRuleCatalog_ResolvesStrongboxes_WhenMetadataAndDependencyAllow()
        {
            ClickSettings settings = CreateFullyEnabledInteractionSettings();
            LabelOnGround label = CreateStrongboxLabel(new StrongboxItemProbe
            {
                ChestComponent = new ChestProbe { IsLocked = false },
                Rarity = MonsterRarity.White,
                RenderName = "Arcanist's Strongbox"
            });

            string? mechanicId = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                "Metadata/StrongBoxes/Strongbox",
                label,
                gameController: null,
                CreateInventoryInteractionPolicy(allowClosedDoorPast: false));

            mechanicId.Should().Be(MechanicIds.Strongboxes);
        }

        [TestMethod]
        public void InteractionRuleCatalog_ResolvesSpecificAlvaTempleDoorsMechanic()
        {
            ClickSettings settings = CreateFullyEnabledInteractionSettings();

            string? mechanicId = InteractionMechanicRuleCatalog.TryResolve(
                settings,
                $"Metadata/{Constants.ClosedDoorPast}/SomeDoor",
                DummyLabel,
                gameController: null,
                CreateInventoryInteractionPolicy(allowClosedDoorPast: true));

            mechanicId.Should().Be(MechanicIds.AlvaTempleDoors);
        }






        [DataTestMethod]
        [DataRow("Metadata/Chests/DelveChests/Flares")]
        [DataRow("Metadata/Chests/DelveChests/Dynamite")]
        [DataRow("Metadata/Chests/Other/SuppliesFlares")]
        [DataRow("Metadata/Chests/Other/SuppliesDynamite")]
        public void DelveSupplies_RequireAllPathFragments(string path)
        {
            var settings = new ClickItSettings();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "Cache").Should().BeNull();
        }

        [TestMethod]
        public void DelveCurrencyPrimary_DisabledDoesNotFallBack()
        {
            var settings = new ClickItSettings();
            settings.ClickDelveCurrency.Value = false;
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/DelveChests/DynamiteCurrency", "Reward").Should().BeNull();
        }
        private static ClickSettings CreateFullyEnabledInteractionSettings()
            => new()
            {
                ClickHarvest = true,
                ClickSulphite = true,
                ClickStrongboxes = true,
                StrongboxClickMetadata = ["StrongBoxes/Strongbox"],
                ClickSanctum = true,
                ClickBetrayal = true,
                ClickBlight = true,
                ClickBlightPump = true,
                ClickAlvaTempleDoors = true,
                ClickLegionPillars = true,
                ClickAzurite = true,
                ClickInitialUltimatum = true,
                ClickUltimatumCursedCurrency = true,
                ClickDelveSpawners = true,
                ClickCrafting = true,
                ClickBreach = true
            };

        private static InventoryInteractionPolicy CreateInventoryInteractionPolicy(bool allowClosedDoorPast = false)
            => InteractionRuleTestFactory.CreateInventoryInteractionPolicy(allowClosedDoorPast);

        private static LabelOnGround CreateStrongboxLabel(object item)
            => new LabelProbe { ItemOnGround = item };
    }
}
