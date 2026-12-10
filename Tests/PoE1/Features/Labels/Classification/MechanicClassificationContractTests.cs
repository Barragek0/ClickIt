namespace ClickIt.Tests.Features.Labels.Classification
{
    public partial class MechanicClassificationContractTests
    {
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
    }
}
