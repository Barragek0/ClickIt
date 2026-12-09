namespace ClickIt.Tests.UI
{
    [TestClass]
    public class MechanicsTableVisibilityTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void ResetVisibleMechanics_LeavesHiddenSettingsUnchanged()
        {
            var settings = new ClickItSettings();
            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();
            MechanicToggleTableEntry hidden = entries.Single(entry => entry.Id == MechanicIds.Blight);
            MechanicToggleTableEntry visible = entries.Single(entry => entry.Id == MechanicIds.Items);
            hidden.Node.Value = !hidden.DefaultEnabled;
            visible.Node.Value = !visible.DefaultEnabled;
            var renderer = new MechanicsTablePanelRenderer(settings, null!);

            typeof(MechanicsTablePanelRenderer).GetMethod("ResetMechanicsTableDefaults", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(renderer, null);

            hidden.Node.Value.Should().Be(!hidden.DefaultEnabled);
            visible.Node.Value.Should().Be(visible.DefaultEnabled);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ResetVisiblePriorities_PreservesHiddenOrderAndOptions()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureMechanicPrioritiesInitialized(settings);
            settings.MechanicPriorityIgnoreDistanceIds.Add(MechanicIds.Blight);
            settings.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Blight] = 137;
            settings.MechanicPriorityIgnoreDistanceIds.Add(MechanicIds.Items);
            settings.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Items] = 137;
            settings.MechanicPriorityOrder.Reverse();
            int hiddenIndex = settings.MechanicPriorityOrder.IndexOf(MechanicIds.Blight);

            MechanicSettingsVisibility.ResetVisiblePriorities(settings);

            settings.MechanicPriorityOrder[hiddenIndex].Should().Be(MechanicIds.Blight);
            settings.MechanicPriorityIgnoreDistanceIds.Should().Contain(MechanicIds.Blight).And.NotContain(MechanicIds.Items);
            settings.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Blight].Should().Be(137);
            settings.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Items].Should().Be(ClickItSettings.MechanicIgnoreDistanceWithinDefault);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ResetVisibleItemsAndStrongboxes_PreservesHiddenSelections()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Remove("divination-cards");
            settings.ItemTypeBlacklistIds.Add("divination-cards");
            settings.ItemTypeWhitelistIds.Remove("currency");
            settings.ItemTypeBlacklistIds.Add("currency");
            settings.StrongboxClickIds.Remove("diviner");
            settings.StrongboxDontClickIds.Add("diviner");
            settings.StrongboxClickIds.Remove("regular");
            settings.StrongboxDontClickIds.Add("regular");

            MechanicSettingsVisibility.ResetVisibleItemCategories(settings);
            MechanicSettingsVisibility.ResetVisibleStrongboxTypes(settings);

            settings.ItemTypeBlacklistIds.Should().Contain("divination-cards").And.NotContain("currency");
            settings.ItemTypeWhitelistIds.Should().Contain("currency").And.NotContain("divination-cards");
            settings.StrongboxDontClickIds.Should().Contain("diviner").And.NotContain("regular");
            settings.StrongboxClickIds.Should().Contain("regular").And.NotContain("diviner");
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Items/SoulCores/RuneFire")]
        [DataRow("Metadata/Items/SoulCores/RuneSpecial25")]
        [DataRow("Metadata/Items/SoulCores/RuneColdGreater")]
        [DataRow("Metadata/Items/SoulCores/EmergentVigour")]
        [DataRow("Metadata/Items/SoulCores/CarvedCunning")]
        [DataRow("Metadata/Items/SoulCores/AugmentAnoint")]
        [DataRow("Metadata/Items/Maps/MapKeyTier14")]
        [DataRow("Metadata/Items/TowerAugment/RitualAugment")]
        [DataRow("Metadata/Items/MapFragments/CurrencyWildwoodFragment")]
        [DataRow("Metadata/Items/Currency/AbyssalBenchTicketWeaponHigh")]
        [DataRow("Metadata/Items/Expedition/Expedition2Logbook")]
        [DataRow("Metadata/Items/Expedition/Expedition2LogbookSpecial")]
        [DataRow("Metadata/Items/Currency/CurrencyCorrupt")]
        [DataRow("Metadata/Items/Brequel/FruitCurrency")]
        [DataRow("Metadata/Items/Ultimatum/UltimatumKeyNew")]
        [DataRow("Metadata/Items/Sanctum/SanctumKey")]
        public void CapturedAndPublishedPoE2Items_MatchTheirDefaultClickFilters(string path)
        {
            var settings = new ClickItSettings();
            IReadOnlyList<string> click = settings.GetItemTypeWhitelistMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetItemTypeBlacklistMetadataIdentifiers();

            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void NewCategories_InheritExistingParentSelectionsWithoutRemovingSavedIds()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistIds = ["flasks"];
            settings.ItemTypeBlacklistIds = ["maps", "currency"];

            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);

            settings.ItemTypeBlacklistIds.Should().Contain(["maps", "waystones", "currency", "essences", "catalysts", "liquid-emotions"]);
            settings.ItemTypeWhitelistIds.Should().Contain(["flasks", "charms"]);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void SeparateCurrencyAndCharmCategories_DoNotOverrideOneAnother()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Remove("currency");
            settings.ItemTypeBlacklistIds.Add("currency");
            settings.ItemTypeBlacklistIds.Remove("charms");
            settings.ItemTypeWhitelistIds.Add("charms");

            IReadOnlyList<string> click = settings.GetItemTypeWhitelistMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetItemTypeBlacklistMetadataIdentifiers();
            foreach (string path in new[] { "Metadata/Items/Currency/CurrencyEssenceLife", "Metadata/Items/Currency/CurrencyJewelleryQualityLife", "Metadata/Items/Flasks/FourCharm1" })
            {
                MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue(path);
                MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse(path);
            }
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Currency/CurrencyModValues", string.Empty, dontClick).Should().BeTrue();

            var policy = new WorldItemMetadataPolicy();
            var clickSettings = new ClickSettings { ItemTypeWhitelistMetadata = click, ItemTypeBlacklistMetadata = dontClick };
            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Currency/CurrencyJewelleryQualityLife", null!, null, null, static (_, _) => true).Should().BeTrue();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Currency/CurrencyModValues", null!, null, null, static (_, _) => true).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("Metadata/Items/Currency/CurrencyPerfectEssenceDefences")]
        [DataRow("Metadata/Items/Currency/CurrencyPerfectEssenceLife")]
        [DataRow("Metadata/Items/Currency/CurrencyGreaterEssenceDefences")]
        [DataRow("Metadata/Items/Currency/CurrencyEssenceDefences")]
        [DataRow("Metadata/Items/Currency/CurrencyLesserEssenceDefences")]
        [TestCategory("Regression")]
        public void EssenceFilter_OverridesGeneralCurrencyInBothDirections(string essencePath)
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Add("currency");
            settings.ItemTypeBlacklistIds.Remove("currency");
            settings.ItemTypeWhitelistIds.Remove("essences");
            settings.ItemTypeBlacklistIds.Add("essences");
            var policy = new WorldItemMetadataPolicy();
            var clickSettings = new ClickSettings
            {
                ItemTypeWhitelistMetadata = settings.GetItemTypeWhitelistMetadataIdentifiers(),
                ItemTypeBlacklistMetadata = settings.GetItemTypeBlacklistMetadataIdentifiers()
            };

            policy.ShouldAllowWorldItemByMetadata(clickSettings, essencePath, null!, null, null, static (_, _) => true).Should().BeFalse();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Currency/CurrencyModValues", null!, null, null, static (_, _) => true).Should().BeTrue();

            settings.ItemTypeWhitelistIds.Remove("currency");
            settings.ItemTypeBlacklistIds.Add("currency");
            settings.ItemTypeBlacklistIds.Remove("essences");
            settings.ItemTypeWhitelistIds.Add("essences");
            clickSettings.ItemTypeWhitelistMetadata = settings.GetItemTypeWhitelistMetadataIdentifiers();
            clickSettings.ItemTypeBlacklistMetadata = settings.GetItemTypeBlacklistMetadataIdentifiers();

            policy.ShouldAllowWorldItemByMetadata(clickSettings, essencePath, null!, null, null, static (_, _) => true).Should().BeTrue();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Currency/CurrencyModValues", null!, null, null, static (_, _) => true).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionSagasAndLogbooks_FollowTheirOwnCategories()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Remove("omens");
            settings.ItemTypeBlacklistIds.Add("omens");
            settings.ItemTypeBlacklistIds.Remove("expedition-logbooks");
            settings.ItemTypeWhitelistIds.Add("expedition-logbooks");
            var clickSettings = new ClickSettings
            {
                ItemTypeWhitelistMetadata = settings.GetItemTypeWhitelistMetadataIdentifiers(),
                ItemTypeBlacklistMetadata = settings.GetItemTypeBlacklistMetadataIdentifiers()
            };
            var policy = new WorldItemMetadataPolicy();

            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Expedition/Expedition2Logbook", null!, null, null, static (_, _) => true).Should().BeTrue();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Expedition/Expedition2LogbookSpecial", null!, null, null, static (_, _) => true).Should().BeFalse();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, "Metadata/Items/Expedition/Expedition2LogbookMedved", null!, null, null, static (_, _) => true).Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("regular", "Strongbox")]
        [DataRow("armourer", "Armourer's Strongbox")]
        [DataRow("blacksmith", "Blacksmith's Strongbox")]
        [DataRow("cartographer", "Cartographer's Strongbox")]
        [DataRow("jeweller", "Jeweller's Strongbox")]
        [DataRow("large", "Large Strongbox")]
        [DataRow("ornate", "Ornate Strongbox")]
        [DataRow("arcane", "Arcane Strongbox")]
        [DataRow("researcher", "Researcher's Strongbox")]
        [DataRow("solidified-corruption", "Solidified Corruption")]
        [DataRow("abyssal-trove", "Abyssal Trove Strongbox")]
        [DataRow("abyssal-coffer", "Abyssal Coffer Strongbox")]
        [DataRow("abyssal-arsenal", "Abyssal Arsenal Strongbox")]
        [DataRow("abyssal-armoury", "Abyssal Armoury Strongbox")]
        [DataRow("abyssal-cache", "Abyssal Cache Strongbox")]
        public void PoE2Strongboxes_UseIndependentNamedFilters(string id, string name)
        {
            var settings = new ClickItSettings();
            settings.StrongboxClickIds = [id];
            settings.StrongboxDontClickIds = [id == "regular" ? "large" : "regular"];
            var click = settings.GetStrongboxClickMetadataIdentifiers();
            var dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/Strongbox/Unknown", name, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/Strongbox/Unknown", name, dontClick).Should().BeFalse();
            MechanicSettingsVisibility.IsStrongboxTypeVisible(id, true).Should().BeTrue();
            MechanicClassifier.IsStrongboxIdentity("Metadata/Chests/Unknown", name).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings("Metadata/Chests/Unknown", name, click, dontClick, false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings("Metadata/Chests/Unknown", name, dontClick, click, false).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void PoE2Strongboxes_RequireAnExactNameAndReadablePath()
        {
            MechanicClassifier.IsStrongboxIdentity("", "Large Strongbox").Should().BeFalse();
            MechanicClassifier.IsStrongboxIdentity("Metadata/Chests/Unknown", "Large Abyssal Trove").Should().BeFalse();
            MechanicClassifier.IsStrongboxIdentity("Metadata/Chests/Unknown", "Unrelated Strongbox Name").Should().BeFalse();
            MechanicClassifier.IsStrongboxIdentity("Metadata/Items/Unknown", "Large Strongbox").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2StrongboxTable_ContainsDocumentedTypesAndExcludesPoE1OnlyEntries()
        {
            string[] visible = ClickItSettings.StrongboxTableEntries
                .Where(entry => MechanicSettingsVisibility.IsStrongboxTypeVisible(entry.Id, true))
                .Select(entry => entry.Id).ToArray();
            visible.Should().BeEquivalentTo(["regular", "armourer", "blacksmith", "cartographer", "jeweller", "large", "ornate",
                "arcane", "researcher", "solidified-corruption", "abyssal-trove", "abyssal-coffer", "abyssal-arsenal",
                "abyssal-armoury", "abyssal-cache", "unique-strongbox"]);
            ClickItSettings.StrongboxTableEntries.Where(entry => !entry.IsAvailable(true))
                .Should().OnlyContain(entry => !visible.Contains(entry.Id));
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Chests/StrongBoxes/LargeStrongboxHigh")]
        [DataRow("Metadata/Chests/StrongBoxes/LargeStrongboxHigh")]
        public void LargeStrongbox_UsesItsObservedPoE2MetadataWithoutMatchingRegular(string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large"], StrongboxDontClickIds = ["regular"] };
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();

            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("StrongBoxes/ResearchStrongboxHigh")]
        [DataRow("Metadata/Chests/StrongBoxes/ResearchStrongboxHigh")]
        public void ResearcherStrongbox_UsesObservedPathEvenWhenRenderNameIsUnavailable(string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["researcher"], StrongboxDontClickIds = ["regular"] };
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();

            MechanicClassifier.IsStrongboxIdentity(path, string.Empty).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, dontClick, click, false).Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("regular", "StrongboxHigh")]
        [DataRow("armourer", "ArmourerStrongboxHigh")]
        [DataRow("blacksmith", "BlacksmithStrongboxHigh")]
        [DataRow("cartographer", "CartographerStrongboxHigh")]
        [DataRow("jeweller", "JewellerStrongboxHigh")]
        [DataRow("ornate", "OrnateStrongboxHigh")]
        [DataRow("arcane", "ArcaneStrongboxHigh")]
        [DataRow("solidified-corruption", "SolidifiedCorruptionStrongboxHigh")]
        [DataRow("abyssal-trove", "AbyssalTroveStrongboxHigh")]
        [DataRow("abyssal-coffer", "AbyssalCofferStrongboxHigh")]
        [DataRow("abyssal-arsenal", "AbyssalArsenalStrongboxHigh")]
        [DataRow("abyssal-armoury", "AbyssalArmouryStrongboxHigh")]
        [DataRow("abyssal-cache", "AbyssalCacheStrongboxHigh")]
        public void InferredPoE2StrongboxPathCandidates_AreIndependent(string id, string pathSuffix)
        {
            string path = "Metadata/Chests/StrongBoxes/" + pathSuffix;
            var settings = new ClickItSettings { StrongboxClickIds = [id], StrongboxDontClickIds = [id == "regular" ? "large" : "regular"] };
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();

            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Abyssal Trove", MechanicIds.AbyssChests)]
        [DataRow("Large Abyssal Coffer", MechanicIds.AbyssChests)]
        [DataRow("Abyssal Arsenal", MechanicIds.AbyssChests)]
        [DataRow("Abyssal Armoury", MechanicIds.AbyssChests)]
        [DataRow("Large Abyssal Cache", MechanicIds.AbyssChests)]
        [DataRow("Clasped Hand", MechanicIds.BreachHands)]
        [DataRow("Breachlord's Clasped Hand", MechanicIds.BreachHands)]
        [DataRow("Grasping Coffers", MechanicIds.BreachGraspingCoffers)]
        [DataRow("Excavated Chest", MechanicIds.ExpeditionChests)]
        [DataRow("Arohongui's Hoard", MechanicIds.ExpeditionChests)]
        [DataRow("Verisium Geode", MechanicIds.ExpeditionChests)]
        [DataRow("Bronze Mysterious Cache", MechanicIds.SekhemasCaches)]
        [DataRow("Bronze Cache", MechanicIds.SekhemasCaches)]
        [DataRow("Silver Cache", MechanicIds.SekhemasCaches)]
        [DataRow("Golden Cache", MechanicIds.SekhemasCaches)]
        [DataRow("Golden Grand Spectrum Cache", MechanicIds.SekhemasCaches)]
        [DataRow("Superior Silver Royal Cache", MechanicIds.SekhemasCaches)]
        [DataRow("Prime Gold Cartographer's Cache", MechanicIds.SekhemasCaches)]
        public void PoE2LeagueChests_RespectTheirOwnSettingEvenWhenBasicAndOtherAreEnabled(string name, string id)
        {
            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { id };
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, "", name).Should().Be(id);
            enabled.Clear();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, "", name).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, true, enabled, EntityType.Chest, "", name).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2ChestRules_RespectSpecificPathsAndDoNotGuessMissingNames()
        {
            const string breachPath = "Metadata/Chests/Breach/BreachBoxChest02";
            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MechanicIds.BreachGraspingCoffers };
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, breachPath, "Chest")
                .Should().Be(MechanicIds.BreachGraspingCoffers);
            enabled.Clear();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, breachPath, "Chest")
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, "Metadata/Chests/Unknown", "")
                .Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2ChestSettings_AreVisibleAndIncludedInSnapshot()
        {
            var settings = new ClickItSettings();
            var ids = new[] { MechanicIds.AbyssChests, MechanicIds.BreachHands, MechanicIds.ExpeditionChests, MechanicIds.SekhemasCaches };
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, includePoE1Only: false);
            enabled.Should().NotContain(MechanicIds.HeistSecureLocker)
                .And.NotContain(MechanicIds.MirageGoldenDjinnCache)
                .And.NotContain(MechanicIds.BlightCyst)
                .And.NotContain(MechanicIds.LegionChest)
                .And.NotContain(MechanicIds.SynthesisSynthesisedStash)
                .And.NotContain(MechanicIds.AllflameCursedTreasure)
                .And.NotContain(MechanicIds.DelveCurrency);
            foreach (string id in ids)
            {
                var entry = settings.GetMechanicTableEntries().Single(x => x.Id == id);
                MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
                MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
                enabled.Should().Contain(id);
            }
            settings.ClickAbyssChests.Value = false;
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, includePoE1Only: false).Should().NotContain(MechanicIds.AbyssChests);
        }

        [DataTestMethod]
        [DataRow("Large Chest")]
        [DataRow("Submerged Chest")]
        [DataRow("Tangled Chest")]
        [DataRow("Basket")]
        [TestCategory("Regression")]
        public void PoE2OrdinaryContainers_AreBasicChests(string name)
            => MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, "", name).Should().Be(MechanicIds.BasicChests);

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Items/QuestItems/SoulCores/RuneBlankQuest", "runes")]
        [DataRow("Metadata/Items/QuestItems/Sanctum/SanctumKeyQuest", "sanctum-research")]
        [DataRow("Metadata/Items/QuestItems/UltimatumKeyQuest", "inscribed-ultimatums")]
        [DataRow("Metadata/Items/QuestItems/Gallows/Incursion/AtziriBossVaultKey", "vault-keys")]
        [DataRow("Metadata/Items/Currency/CastawayExplosive", "currency")]
        public void QuestItems_DoNotInheritOtherItemCategories(string path, string otherCategory)
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Add(otherCategory);
            settings.ItemTypeBlacklistIds.Remove(otherCategory);
            settings.ItemTypeWhitelistIds.Remove("quest-items");
            settings.ItemTypeBlacklistIds.Add("quest-items");
            var clickSettings = new ClickSettings
            {
                ItemTypeWhitelistMetadata = settings.GetItemTypeWhitelistMetadataIdentifiers(),
                ItemTypeBlacklistMetadata = settings.GetItemTypeBlacklistMetadataIdentifiers()
            };
            var policy = new WorldItemMetadataPolicy();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, path, null!, null, null, static (_, _) => true).Should().BeFalse();

            settings.ItemTypeWhitelistIds.Remove(otherCategory);
            settings.ItemTypeBlacklistIds.Add(otherCategory);
            settings.ItemTypeBlacklistIds.Remove("quest-items");
            settings.ItemTypeWhitelistIds.Add("quest-items");
            clickSettings.ItemTypeWhitelistMetadata = settings.GetItemTypeWhitelistMetadataIdentifiers();
            clickSettings.ItemTypeBlacklistMetadata = settings.GetItemTypeBlacklistMetadataIdentifiers();
            policy.ShouldAllowWorldItemByMetadata(clickSettings, path, null!, null, null, static (_, _) => true).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2EssenceSelection_SeparatesTiersAndRetainsSavedPoE1Names()
        {
            var settings = new ClickItSettings();
            settings.EssenceDontCorruptNames.UnionWith(settings.EssenceCorruptNames);
            settings.EssenceCorruptNames.Clear();
            settings.EssenceCorruptNames.Add("Essence of Flames");
            settings.EssenceDontCorruptNames.Remove("Essence of Flames");
            settings.EssenceCorruptNames.Add("Screaming Essence of Misery");

            EssenceService.IsSelectedForCorruption(settings, new ElementAdapterStub("Essence of Flames")).Should().BeTrue();
            EssenceService.IsSelectedForCorruption(settings, new ElementAdapterStub("Greater Essence of Flames")).Should().BeFalse();
            EssenceService.IsSelectedForCorruption(settings, new ElementAdapterStub("Lesser Essence of Flames")).Should().BeFalse();
            EssenceService.IsSelectedForCorruption(settings, new ElementAdapterStub("Perfect Essence of Flames")).Should().BeFalse();
            settings.EssenceCorruptNames.Should().Contain("Screaming Essence of Misery");
            settings.GetCorruptEssenceNames().Should().NotContain("Screaming Essence of Misery");
            EssenceService.IsBlockedBySafeguard(settings, new ElementAdapterStub("Essence of the Abyss")).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ResetPoE2Essences_PreservesHiddenPoE1Selections()
        {
            var settings = new ClickItSettings();
            settings.EssenceCorruptNames.Add("Screaming Essence of Misery");
            settings.EssenceCorruptNames.Add("Greater Essence of Flames");
            settings.EssenceDontCorruptNames.Remove("Greater Essence of Flames");
            SettingsDefaultsService.ResetEssenceCorruptionDefaults(settings);
            settings.EssenceCorruptNames.Should().Contain("Screaming Essence of Misery").And.Contain("Greater Essence of Flames");
            settings.EssenceDontCorruptNames.Should().NotContain("Greater Essence of Flames");
            EssenceService.HasCorruptionSelection(settings).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EssenceDefaults_MigrateOldUnchangedListsAndPreserveCustomSelections()
        {
            var oldSettings = new ClickItSettings
            {
                PoE2EssenceDefaultsVersion = 0,
                EssenceCorruptNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                EssenceDontCorruptNames = new HashSet<string>(ClickItSettings.PoE2EssenceAllNames, StringComparer.OrdinalIgnoreCase)
            };
            string oldJson = JsonConvert.SerializeObject(oldSettings);
            var migrated = JsonConvert.DeserializeObject<ClickItSettings>(oldJson)!;
            migrated.EssenceCorruptNames.Should().Contain("Greater Essence of Battle");
            migrated.EssenceDontCorruptNames.Should().Contain("Perfect Essence of Battle");
            migrated.EssenceDontCorruptNames.Should().Contain("Lesser Essence of Battle");
            migrated.PoE2EssenceDefaultsVersion.Should().Be(1);
            migrated.EssenceDontCorruptNames.UnionWith(migrated.EssenceCorruptNames);
            migrated.EssenceCorruptNames.Clear();
            var deliberatelyDisabled = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(migrated))!;
            deliberatelyDisabled.EssenceCorruptNames.Should().BeEmpty();

            oldSettings.EssenceDontCorruptNames.Remove("Greater Essence of Ruin");
            oldSettings.EssenceCorruptNames.Add("Greater Essence of Ruin");
            var customized = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(oldSettings))!;
            customized.EssenceCorruptNames.Should().ContainSingle().Which.Should().Be("Greater Essence of Ruin");
            customized.EssenceDontCorruptNames.Should().Contain("Greater Essence of Battle");
            customized.PoE2EssenceDefaultsVersion.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LesserEssences_RemainLootButAreNotCorruptionChoices()
        {
            ClickItSettings.PoE2EssenceTableNames.Should().NotContain(name => name.StartsWith("Lesser ", StringComparison.OrdinalIgnoreCase));
            var settings = new ClickItSettings();
            IReadOnlyList<string> click = settings.GetItemTypeWhitelistMetadataIdentifiers();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Currency/CurrencyLesserEssenceLife", string.Empty, click).Should().BeTrue();
            var root = new ElementAdapterStub("Essence encounter");
            root.AddChild(new ElementAdapterStub("Greater Essence of Battle"));
            root.AddChild(new ElementAdapterStub("Lesser Essence of Battle"));
            EssenceService.IsSelectedForCorruption(settings, root).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AbyssRewardChests_AndAbyssStrongboxesStaySeparate()
        {
            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MechanicIds.AbyssChests };
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/Abyss/Example", "Abyssal Trove").Should().Be(MechanicIds.AbyssChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/StrongBoxes/Example", "Abyssal Trove Strongbox").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ProtectedEssences_VetoCorruptionOfMixedEncounter()
        {
            var settings = new ClickItSettings();
            var root = new ElementAdapterStub("Essence encounter");
            root.AddChild(new ElementAdapterStub("Greater Essence of Battle"));
            root.AddChild(new ElementAdapterStub("Perfect Essence of Battle"));
            EssenceService.IsSelectedForCorruption(settings, root).Should().BeFalse();
            settings.CorruptAllEssences.Value = true;
            EssenceService.IsSelectedForCorruption(settings, root).Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("Metadata/Items/Currency/CurrencyVerisiumMetal1")]
        [DataRow("Metadata/Items/Currency/CurrencyVerisiumAlloy1")]
        [DataRow("Metadata/Items/Currency/CurrencyArcaneFluxFire")]
        [DataRow("Metadata/Items/Currency/CurrencyRerollRemnant")]
        [TestCategory("Regression")]
        public void ExpeditionMaterials_RespectTheirFilterIndependentlyOfCurrency(string path)
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Add("currency");
            settings.ItemTypeBlacklistIds.Remove("currency");
            settings.ItemTypeWhitelistIds.Remove("expedition-materials");
            settings.ItemTypeBlacklistIds.Add("expedition-materials");
            var clickSettings = new ClickSettings
            {
                ItemTypeWhitelistMetadata = settings.GetItemTypeWhitelistMetadataIdentifiers(),
                ItemTypeBlacklistMetadata = settings.GetItemTypeBlacklistMetadataIdentifiers()
            };
            new WorldItemMetadataPolicy().ShouldAllowWorldItemByMetadata(clickSettings, path, null!, null, null, static (_, _) => true).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2Subtypes_UseGameSpecificPathsWithoutDiscardingHiddenChoices()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistSubtypeIds["wombgifts"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ancient-wombgift" };
            settings.ItemTypeBlacklistSubtypeIds["flasks"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "life" };

            ClickItSettings.TryGetSubtypeDefinitions("wombgifts", out var wombgifts).Should().BeTrue();
            wombgifts.Select(x => x.Id).Should().Contain("ornate-wombgift").And.NotContain("ancient-wombgift");
            IReadOnlyList<string> click = settings.GetItemTypeWhitelistMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetItemTypeBlacklistMetadataIdentifiers();

            settings.ItemTypeWhitelistSubtypeIds["wombgifts"].Should().Contain("ancient-wombgift");
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Brequel/FruitAmulet", string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Flasks/FourFlaskLife1", string.Empty, dontClick).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Flasks/FourFlaskMana1", string.Empty, click).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2SubtypeVisibility_ExcludesUnavailableTypesWithoutDiscardingSavedChoices()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeBlacklistSubtypeIds["weapons"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "one-hand-axes", "one-hand-maces" };
            settings.ItemTypeBlacklistSubtypeIds["jewels"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "abyss-jewels", "regular-jewels" };
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            ClickItSettings.TryGetSubtypeDefinitions("weapons", out var weapons).Should().BeTrue();
            weapons.Select(type => type.Id).Should().Contain("talisman-weapons").And.NotContain("one-hand-axes").And.NotContain("flails");
            ClickItSettings.TryGetSubtypeDefinitions("jewels", out var jewels).Should().BeTrue();
            jewels.Select(type => type.Id).Should().NotContain("abyss-jewels").And.NotContain("cluster-jewels");
            settings.ItemTypeBlacklistSubtypeIds["weapons"].Should().Contain("one-hand-axes");
            settings.ItemTypeBlacklistSubtypeIds["jewels"].Should().Contain("abyss-jewels");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TalismanWeaponSubtype_SeparatesDruidWeaponsFromIdolsAndOtherWeapons()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            ClickItSettings.TryGetSubtypeDefinitions("weapons", out var weaponTypes).Should().BeTrue();
            settings.ItemTypeBlacklistSubtypeIds["weapons"] = new HashSet<string>(
                weaponTypes.Where(type => type.Id != "talisman-weapons").Select(type => type.Id), StringComparer.OrdinalIgnoreCase);
            var click = settings.GetItemTypeWhitelistMetadataIdentifiers();
            var dontClick = settings.GetItemTypeBlacklistMetadataIdentifiers();
            const string talisman = "Metadata/Items/Weapons/TwoHandWeapons/Talismans/Talisman1";
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(talisman, string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(talisman, string.Empty, dontClick).Should().BeFalse();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff1", string.Empty, dontClick).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/SoulCores/Talisman1", string.Empty, click).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2SubtypeSelections_SeparateWombgiftsAndQuarterstaves()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistSubtypeIds["wombgifts"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ornate-wombgift" };
            settings.ItemTypeBlacklistSubtypeIds["weapons"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "staves" };

            IReadOnlyList<string> click = settings.GetItemTypeWhitelistMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetItemTypeBlacklistMetadataIdentifiers();

            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Brequel/FruitAmulet", string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Brequel/FruitCurrency", string.Empty, dontClick).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Weapons/TwoHandWeapons/Staves/FourStaff5", string.Empty, dontClick).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff1", string.Empty, click).Should().BeTrue();
        }
    }
}
