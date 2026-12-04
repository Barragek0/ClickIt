namespace ClickIt.Tests.Features.Labels.Classification
{
    [TestClass]
    public class MechanicClassificationContractTests
    {
        private static readonly LabelOnGround DummyLabel =
            (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree", "ClickHarvest", MechanicIds.Harvest)]
        [DataRow("Metadata/Terrain/DelveMineral/Node", "ClickSulphite", MechanicIds.DelveSulphiteVeins)]
        [DataRow("Metadata/Terrain/DELIRIUMTOWN/objects/RoundStarter", "ClickSimulacrum", MechanicIds.Simulacrum)]
        [DataRow("Metadata/Terrain/Sanctum/Door", "ClickSanctum", MechanicIds.Sanctum)]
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
        [DataRow("Metadata/Terrain/Sanctum/Door", MechanicIds.Sanctum)]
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
        [DataRow("Metadata/Chests/Blight/BlightChestObject", "Blight Cyst", MechanicIds.BlightCyst)]
        [DataRow("Metadata/Chests/LegionChests/Warhoard", "Legion Chest", MechanicIds.LegionChest)]
        [DataRow("Metadata/Chests/Breach/BreachBoxChest02", "Grasping Coffers", MechanicIds.BreachGraspingCoffers)]
        [DataRow("Metadata/Chests/DelveChests/Resonator", "Resonator Stash", MechanicIds.DelveResonatorStash)]
        [DataRow("Metadata/Chests/DelveChests/FossilisedRemains", "Fossilised Remains", MechanicIds.DelveFossil)]
        [DataRow("Metadata/Chests/delvechests/DelveChestGenericRandomEssence", "Essence Chest", MechanicIds.DelveEssence)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestSpecialArmour", "Special Armour", MechanicIds.DelveSpecialArmour)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestSpecialWeapon", "Special Weapon", MechanicIds.DelveSpecialWeapon)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestSpecialTrinket", "Special Trinket", MechanicIds.DelveSpecialTrinket)]
        [DataRow("Metadata/Chests/DelveChests/DynamiteCurrency", "Currency", MechanicIds.DelveCurrency)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestCurrencyMaps", "Currency Maps", MechanicIds.DelveCurrency)]
        [DataRow("Metadata/Chests/DelveChest/UnknownCurrency", "Currency", MechanicIds.DelveCurrency)]
        [DataRow("Metadata/Chests/DelveChest/UnknownResonator", "Resonator", MechanicIds.DelveResonatorStash)]
        [DataRow("Metadata/Chests/DelveChests/SomeMapChest", "Maps", MechanicIds.DelveMaps)]
        [DataRow("Metadata/Chests/DelveChests/SuppliesFlares", "Flare Cache", MechanicIds.DelveFlareChests)]
        [DataRow("Metadata/Chests/DelveChests/SuppliesDynamite", "Dynamite Cache", MechanicIds.DelveDynamiteChests)]
        [DataRow("Metadata/Chests/SynthesisChests/SynthesisChest", "Synthesised Stash", MechanicIds.SynthesisSynthesisedStash)]
        [DataRow("Metadata/LeagueDeepwater/CursedTreasure/Chest", "Cursed Treasure", MechanicIds.AllflameCursedTreasure)]
        [DataRow("Metadata/LeagueDeepwater/BrinerotStores/Chest", "Brinerot Plunder", MechanicIds.AllflameBrinerotPlunder)]
        [DataRow("Metadata/LeagueDeepwater/GiantCoralChest", "Coral Nest", MechanicIds.AllflameCoralNest)]
        [DataRow("Metadata/Heist/Objects/Level/Hazards/Strength_SmashMarker", "Strength Smash Marker", MechanicIds.HeistHazards)]
        [DataRow("Metadata/Chests/LeagueHeist/MilitaryChests/HeistChestPathMilitary", "Secure Repository", MechanicIds.HeistSecureRepository)]
        [DataRow("Metadata/Chests/LeagueHeist/AgilityChests/HeistChestPathAgility", "Secure Locker", MechanicIds.HeistSecureLocker)]
        public void ChestRules_ResolveSpecificMechanicIds_WhenSpecificRulesAreEnabled(string path, string renderName, string expectedMechanicId)
        {
            HashSet<string> enabledSpecificIds =
            [
                MechanicIds.MirageGoldenDjinnCache,
                MechanicIds.MirageSilverDjinnCache,
                MechanicIds.MirageBronzeDjinnCache,
                MechanicIds.HeistSecureLocker,
                MechanicIds.HeistSecureRepository,
                MechanicIds.HeistHazards,
                MechanicIds.BlightCyst,
                MechanicIds.LegionChest,
                MechanicIds.BreachGraspingCoffers,
                MechanicIds.DelveResonatorStash,
                MechanicIds.DelveFossil,
                MechanicIds.DelveEssence,
                MechanicIds.DelveMaps,
                MechanicIds.DelveFlareChests,
                MechanicIds.DelveDynamiteChests,
                MechanicIds.DelveSpecialArmour,
                MechanicIds.DelveSpecialWeapon,
                MechanicIds.DelveSpecialTrinket,
                MechanicIds.DelveCurrency,
                MechanicIds.SynthesisSynthesisedStash,
                MechanicIds.AllflameCursedTreasure,
                MechanicIds.AllflameBrinerotPlunder,
                MechanicIds.AllflameCoralNest
            ];

            EntityType type = string.Equals(expectedMechanicId, MechanicIds.HeistHazards, StringComparison.OrdinalIgnoreCase)
                ? EntityType.Monster
                : EntityType.Chest;

            string? mechanicId = MechanicClassifier.GetChestMechanicIdFromConfiguredRules(
                clickBasicChests: false,
                clickLeagueChests: true,
                clickLeagueChestsOther: false,
                enabledSpecificLeagueChestIds: enabledSpecificIds,
                type: type,
                path: path,
                renderName: renderName);

            mechanicId.Should().Be(expectedMechanicId);
        }

        [DataTestMethod]
        [DataRow("Metadata/Chests/DelveChests/Resonator", "Resonator Stash", MechanicIds.DelveResonatorStash)]
        [DataRow("Metadata/Chests/DelveChests/FossilisedRemains", "Fossilised Remains", MechanicIds.DelveFossil)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestGenericRandomEssence", "Essence Chest", MechanicIds.DelveEssence)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestSpecialArmour", "Special Armour", MechanicIds.DelveSpecialArmour)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestSpecialWeapon", "Special Weapon", MechanicIds.DelveSpecialWeapon)]
        [DataRow("Metadata/Chests/DelveChests/DelveChestSpecialTrinket", "Special Trinket", MechanicIds.DelveSpecialTrinket)]
        [DataRow("Metadata/Chests/DelveChests/DynamiteCurrency", "Currency", MechanicIds.DelveCurrency)]
        [DataRow("Metadata/Chests/DelveChest/UnknownCurrency", "Currency", MechanicIds.DelveCurrency)]
        [DataRow("Metadata/Chests/DelveChest/UnknownResonator", "Resonator", MechanicIds.DelveResonatorStash)]
        [DataRow("Metadata/Chests/DelveChests/SomeMapChest", "Maps", MechanicIds.DelveMaps)]
        [DataRow("Metadata/Chests/DelveChests/SuppliesFlares", "Flare Cache", MechanicIds.DelveFlareChests)]
        [DataRow("Metadata/Chests/DelveChests/SuppliesDynamite", "Dynamite Cache", MechanicIds.DelveDynamiteChests)]
        public void DelveChestSpecificToggle_DoesNotFallBackToOther(string path, string name, string id)
        {
            var settings = new ClickItSettings();
            settings.ClickDelveSealedLockbox.Value = true;
            settings.ClickDelveSpecialWeapon.Value = true;
            settings.ClickDelveMaps.Value = true;
            settings.ClickDelveFallbackJewellery.Value = true;
            settings.ClickDelveFallbackArmour.Value = true;
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest, path, name).Should().Be(id);
            settings.ClickDelveResonatorStash.Value = false;
            settings.ClickDelveFossil.Value = false;
            settings.ClickDelveEssence.Value = false;
            settings.ClickDelveMaps.Value = false;
            settings.ClickDelveFlareChests.Value = false;
            settings.ClickDelveDynamiteChests.Value = false;
            settings.ClickDelveSealedLockbox.Value = false;
            settings.ClickDelveSpecialArmour.Value = false;
            settings.ClickDelveSpecialWeapon.Value = false;
            settings.ClickDelveSpecialTrinket.Value = false;
            settings.ClickDelveCurrency.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest, path, name).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, true, enabled, EntityType.Chest, path, name).Should().BeNull();
        }
        [DataTestMethod]
        [DataRow("Metadata/Chests/DelveChests/UnknownTrinket", MechanicIds.DelveFallbackJewellery)]
        [DataRow("Metadata/Chests/DelveChests/UnknownArmour", MechanicIds.DelveFallbackArmour)]
        [DataRow("Metadata/Chests/DelveChest/UnknownWeapon", MechanicIds.DelveFallbackWeapons)]
        public void DelveFallbacks_RespectSettingsAndSpecificRules(string path, string fallbackId)
        {
            var settings = new ClickItSettings();
            settings.ClickDelveSealedLockbox.Value = true;
            settings.ClickDelveSpecialWeapon.Value = true;
            settings.ClickDelveFallbackJewellery.Value = true;
            settings.ClickDelveFallbackArmour.Value = true;
            settings.ClickDelveFallbackWeapons.Value = true;
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest, path, "Reward").Should().Be(fallbackId);
            settings.ClickDelveSpecialTrinket.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/DelveChests/DelveChestSpecialTrinket", "Reward").Should().BeNull();
            settings.ClickDelveSpecialWeapon.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/DelveChests/DelveChestSpecialWeapon", "Reward").Should().BeNull();
            settings.ClickDelveFallbackJewellery.Value = false;
            settings.ClickDelveFallbackArmour.Value = false;
            settings.ClickDelveFallbackWeapons.Value = false;
            settings.ClickDelveFallbackCurrency.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest, path, "Reward").Should().BeNull();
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
