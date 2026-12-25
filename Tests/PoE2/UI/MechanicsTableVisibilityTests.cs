namespace ClickIt.Tests.UI
{
    [TestClass]
    public class MechanicsTableVisibilityTests
    {
        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow("{}")]
        [DataRow("""{"RitualGoodValue":null,"RitualDeferAndBuy":null}""")]
        public void RitualPricingDefaultsSurviveOlderSavedPreferences(string json)
        {
            var preferences = Newtonsoft.Json.JsonConvert.DeserializeObject<PricingPreferences>(json)!.Normalize();
            preferences.RitualShowPriceOverlay.Should().BeTrue();
            preferences.RitualIgnoreItemsWithoutPriceData.Should().BeTrue();
            preferences.RitualDeferAllTributeToKing.Should().BeFalse();
            preferences.RitualRerollAfterProcessing.Should().BeTrue();
            preferences.RitualOfferLeftoverTribute.Should().BeTrue();
            preferences.RitualCloseFavoursAfterProcessing.Should().BeTrue();
            preferences.ShowRitualCurrencyMade.Should().BeTrue();
            preferences.RitualSkipCompletedAltarsAfterClosing.Should().BeTrue();
            preferences.RitualGoodValue.Unit.Should().Be("exalted");
            preferences.RitualGoodValue.ExaltedAmount.Should().Be(10m);
            preferences.RitualDeferAndBuy.Enabled.Should().BeTrue();
            preferences.RitualDeferAndBuy.Unit.Should().Be("exalted");
            preferences.RitualDeferAndBuy.ExaltedAmount.Should().Be(10m);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void TurningOffAutoCloseDisablesTheCurrencySummaryWithoutChangingItsSavedSetting()
        {
            var preferences = new PricingPreferences { RitualCloseFavoursAfterProcessing = false };
            preferences.RitualShowCurrencyMade.Should().BeTrue();
            preferences.ShowRitualCurrencyMade.Should().BeFalse();
            (preferences with { RitualCloseFavoursAfterProcessing = true }).ShowRitualCurrencyMade.Should().BeTrue();
            (preferences with { RitualCloseFavoursAfterProcessing = true, RitualShowCurrencyMade = false }).ShowRitualCurrencyMade.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void OfferingAllTributeCanRunWithoutDeferAndBuyAndPreservesSavedRewardChoices()
        {
            const string json = """
                {
                    "RitualDeferAllTributeToKing": true,
                    "RitualDeferAndBuy": { "Enabled": false, "Unit": "exalted", "ExaltedAmount": 7 },
                    "RitualRerollAfterProcessing": true,
                    "RitualOfferLeftoverTribute": false
                }
                """;
            var preferences = Newtonsoft.Json.JsonConvert.DeserializeObject<PricingPreferences>(json)!.Normalize();
            preferences.RitualAutomationEnabled.Should().BeTrue();
            var restored = preferences with { RitualDeferAllTributeToKing = false };
            restored.RitualAutomationEnabled.Should().BeFalse();
            restored.RitualDeferAndBuy.Enabled.Should().BeFalse();
            restored.RitualDeferAndBuy.ExaltedAmount.Should().Be(7m);
            restored.RitualRerollAfterProcessing.Should().BeTrue();
            restored.RitualOfferLeftoverTribute.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ExplicitRitualSettingsSurviveTheNewDefaults()
        {
            const string json = """
                {
                    "RitualIgnoreItemsWithoutPriceData": false,
                    "RitualOfferLeftoverTribute": false,
                    "RitualCloseFavoursAfterProcessing": false,
                    "RitualSkipCompletedAltarsAfterClosing": false,
                    "RitualGoodValue": { "Unit": "chaos", "ChaosAmount": 3 },
                    "RitualDeferAndBuy": { "Enabled": false, "Unit": "exalted", "ExaltedAmount": 7 }
                }
                """;
            var preferences = Newtonsoft.Json.JsonConvert.DeserializeObject<PricingPreferences>(json)!.Normalize();
            preferences.RitualIgnoreItemsWithoutPriceData.Should().BeFalse();
            preferences.RitualOfferLeftoverTribute.Should().BeFalse();
            preferences.RitualCloseFavoursAfterProcessing.Should().BeFalse();
            preferences.RitualSkipCompletedAltarsAfterClosing.Should().BeFalse();
            preferences.RitualGoodValue.Unit.Should().Be("chaos");
            preferences.RitualGoodValue.ChaosAmount.Should().Be(3m);
            preferences.RitualDeferAndBuy.Enabled.Should().BeFalse();
            preferences.RitualDeferAndBuy.ExaltedAmount.Should().Be(7m);
        }
        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(true, true, true, 9, false)]
        [DataRow(true, true, true, 10, true)]
        [DataRow(true, false, true, 9, true)]
        [DataRow(true, true, false, 9, true)]
        [DataRow(false, true, true, 9, false)]
        public void CompletedAltarSuppressionRequiresBothSettingsAndTheCurrentArea(
            bool clickAltars, bool closeFavours, bool skipAfterClosing, int area, bool expected)
        {
            var settings = new ClickItSettings();
            settings.ClickRitualCompleted.Value = clickAltars;
            settings.Pricing = settings.Pricing with
            {
                RitualCloseFavoursAfterProcessing = closeFavours,
                RitualSkipCompletedAltarsAfterClosing = skipAfterClosing
            };
            settings.CanClickCompletedRitualAltars(area).Should().Be(clickAltars);
            settings.TransientState.RuntimeCache.RitualFavoursClosedArea = 9;
            settings.CanClickCompletedRitualAltars(area).Should().Be(expected);
        }
        [TestMethod]
        [TestCategory("Regression")]
        public void CompletedAltarsWaitDuringTheReopenCheckEvenWhenLongTermSuppressionIsOff()
        {
            var settings = new ClickItSettings();
            settings.ClickRitualCompleted.Value = true;
            settings.Pricing = settings.Pricing with { RitualCloseFavoursAfterProcessing = true, RitualSkipCompletedAltarsAfterClosing = false };
            settings.TransientState.RuntimeCache.RitualFavoursClosedArea = 9;
            settings.TransientState.RuntimeCache.RitualFavoursReopenUntil = long.MaxValue;
            settings.CanClickCompletedRitualAltars(9).Should().BeFalse();
            settings.CanClickCompletedRitualAltars(10).Should().BeTrue();
            settings.TransientState.RuntimeCache.RitualFavoursReopenUntil = 0;
            settings.CanClickCompletedRitualAltars(9).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void BasicChestEntries_ExplainTheirRewardsAndQuestItem()
        {
            var entries = new ClickItSettings().GetMechanicTableEntries()
                .Where(entry => entry.GroupId == "basic-chests" && MechanicSettingsVisibility.IsVisible(entry, true)).ToArray();
            entries.Single(entry => entry.Id == MechanicIds.VenomCryptsVial).Tooltip.Should().Contain("Corpse-snake Venom").And.Contain("quest item");
            entries.Single(entry => entry.Id == MechanicIds.ArastasBells).Tooltip.Should().Contain("3 Exalted Orbs").And.Contain("3 Regal Orbs");
            entries.Single(entry => entry.Id == MechanicIds.JungleRuinsChests).Tooltip.Should().BeNullOrWhiteSpace();
        }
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
        [DataRow("arcanist", "Arcanist Strongbox")]
        [TestCategory("Regression")]
        public void PoE2Strongboxes_WithoutObservedMetadataAreUnavailable(string id, string name)
        {
            var settings = new ClickItSettings { StrongboxClickIds = [id] };
            MechanicSettingsVisibility.IsStrongboxTypeVisible(id, true).Should().BeFalse();
            ClickItSettings.StrongboxTableEntriesById[id].GetMetadataIdentifiers(true).Should().BeEmpty();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/StrongBoxes/Arcanist", name,
                settings.GetStrongboxClickMetadataIdentifiers()).Should().BeFalse();
            MechanicClassifier.IsStrongboxIdentity("Metadata/Chests/Unknown", name).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void PoE2Strongboxes_RequireMetadataInsteadOfName()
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
            visible.Should().BeEquivalentTo(["regular", "armourer", "blacksmith", "cartographer", "jeweller", "large", "ornate", "unique-strongbox", "arcane", "researcher", "solidified-corruption", "abyssal-trove", "abyssal-coffer", "abyssal-arsenal", "abyssal-armoury", "abyssal-cache", "campaign-act4", "campaign-act6"]);
            ClickItSettings.StrongboxTableEntries.Where(entry => !entry.IsAvailable(true))
                .Should().OnlyContain(entry => !visible.Contains(entry.Id));
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("StrongBoxes/BasicStrongbox")]
        [DataRow("Metadata/Chests/StrongBoxes/BasicStrongboxHigh")]
        public void RegularStrongbox_MatchesBasicPoE2Metadata(string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["regular"], StrongboxDontClickIds = ["arcane"] };
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path.ToLowerInvariant(), string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("StrongBoxes/CasterStrongbox", string.Empty, click).Should().BeFalse();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, dontClick, click, false).Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("StrongBoxes/ArmourerStrongboxHigh")]
        [DataRow("Metadata/Chests/StrongBoxes/ArmourerStrongboxHigh")]
        public void ArmourerStrongbox_UsesObservedPoE2Metadata(string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["armourer"] };
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, [], false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, [], click, false).Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("StrongBoxes/CasterStrongbox")]
        [DataRow("Metadata/Chests/StrongBoxes/CasterStrongboxHigh")]
        public void ArcaneStrongbox_UsesObservedPoE2Metadata(string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["arcane"], StrongboxDontClickIds = ["regular"] };
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();

            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("StrongBoxes/ResearchStrongbox", string.Empty, click).Should().BeFalse();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, dontClick, click, false).Should().BeFalse();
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
        [DataRow("abyssal-trove", "Chests/Abyss/AbyssStrongboxGeneric")]
        [DataRow("abyssal-trove", "Metadata/Chests/Abyss/AbyssStrongboxGeneric")]
        [DataRow("abyssal-coffer", "Metadata/Chests/Abyss/AbyssStrongboxCurrency")]
        [DataRow("abyssal-arsenal", "Metadata/Chests/Abyss/AbyssStrongboxWeapon")]
        [DataRow("abyssal-armoury", "Metadata/Chests/Abyss/AbyssStrongboxArmour")]
        [DataRow("abyssal-cache", "Metadata/Chests/Abyss/AbyssStrongboxJewellery")]
        public void AbyssalStrongboxes_UseTheirOwnFilter(string id, string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = [id], StrongboxDontClickIds = ["regular"] };
            var click = settings.GetStrongboxClickMetadataIdentifiers();
            var dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();

            MechanicClassifier.IsStrongboxIdentity(path, string.Empty).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path.ToLowerInvariant(), string.Empty, click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path.Replace("Chests", "Objects"), string.Empty, click).Should().BeFalse();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClick).Should().BeFalse();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, dontClick, click, false).Should().BeFalse();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, string.Empty).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2Strongboxes_MatchTierSuffixes()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["large", "researcher"] };
            var click = settings.GetStrongboxClickMetadataIdentifiers();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/StrongBoxes/LargeStrongboxLow", "Large Strongbox", click).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/StrongBoxes/ResearchStrongbox", "Researcher's Strongbox", click).Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("StrongBoxes/OrnateStrongbox")]
        [DataRow("Metadata/Chests/StrongBoxes/OrnateStrongboxLow")]
        [DataRow("Metadata/Chests/StrongBoxes/OrnateStrongboxHigh")]
        [TestCategory("Regression")]
        public void OrnateStrongbox_MatchesPrefixForClickAndOverlay(string path)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["ornate"], StrongboxDontClickIds = ["armourer"] };
            var click = settings.GetStrongboxClickMetadataIdentifiers();
            var dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, click).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, false).Should().BeTrue();
            StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, dontClick, click, false).Should().BeFalse();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/OtherStrongBoxes/OrnateStrongboxHigh", string.Empty, click).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("Abyssal Trove")]
        [DataRow("Clasped Hand")]
        [DataRow("Excavated Chest")]
        [DataRow("Vaal Chest")]
        [DataRow("Bronze Cache")]
        [TestCategory("Regression")]
        public void PoE2LeagueChests_NameWithoutMetadataDoesNotMatch(string name)
        {
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Chest, "Metadata/Chests/Unknown", name).Should().BeNull();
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
                .Should().Be(MechanicIds.BasicChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2OtherBasicChests_IsFinalFallbackWithoutOverridingSpecificChests()
        {
            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MechanicIds.ConquerorsChests };
            const string leaguePath = "Metadata/Chests/Conquerors/Supplies";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, false, enabled, EntityType.Chest, leaguePath, "")
                .Should().Be(MechanicIds.ConquerorsChests);
            enabled.Clear();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, false, enabled, EntityType.Chest, leaguePath, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, enabled, EntityType.Chest, leaguePath, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, enabled, EntityType.Chest, "Metadata/cHeStS/Unknown", "")
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Unknown", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, false, enabled, EntityType.Monster, "Metadata/Chests/Unknown", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, false, enabled, EntityType.Chest, "Metadata/OtherChests/Unknown", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, false, enabled, EntityType.Chest, "Metadata/Chests/StrongBoxes/Strongbox", "Strongbox").Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Chests/MuddyChest")]
        [DataRow("Metadata/Chests/FoundryChest")]
        public void PoE2BasicChest_UsesVisibleBasicChestSettingAndMetadata(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.BasicChests);
            entry.GroupId.Should().Be("basic-chests");
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.BasicChests, true).Should().BeTrue();
            entry.Node.Value.Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickBasicChests.Should().BeFalse();
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickBasicChests.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, "Metadata/Other/MuddyChest", "Muddy Chest").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Monster, path, "").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void OtherBasicChestRarity_ControlsOnlyFallbackAndFailsClosedWhenUnreadable()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries();
            entries.Single(x => x.Id == MechanicIds.OtherRareBasicChests).Node.Value.Should().BeTrue();
            entries.Single(x => x.Id == MechanicIds.OtherMagicBasicChests).Node.Value.Should().BeFalse();
            entries.Single(x => x.Id == MechanicIds.OtherNormalBasicChests).Node.Value.Should().BeFalse();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(MonsterRarity.Rare, true, false, false).Should().BeTrue();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(MonsterRarity.Magic, true, false, false).Should().BeFalse();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(MonsterRarity.White, true, false, false).Should().BeFalse();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(MonsterRarity.Magic, false, true, false).Should().BeTrue();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(MonsterRarity.White, false, false, true).Should().BeTrue();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(MonsterRarity.Unique, true, true, true).Should().BeFalse();
            MechanicClassifier.IsOtherBasicChestRarityEnabled(null, true, true, true).Should().BeFalse();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, "Metadata/Chests/Other", "", usePoE2ChestRarity: true, clickOtherRareBasicChests: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/BarrelSunkenCity", "", clickDrownedCityBarrels: true, usePoE2ChestRarity: true).Should().Be(MechanicIds.BasicChests);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(true)]
        [DataRow(false)]
        public void OtherBasicChestRarity_MigratesOldChoiceOnce(bool oldEnabled)
        {
            var oldSettings = new ClickItSettings();
            oldSettings.ClickBasicChests.Value = oldEnabled;
            Type container = typeof(GameController).Assembly.GetType("ExileCore2.SettingsContainer", throwOnError: true)!;
            var hostJsonSettings = (JsonSerializerSettings)container.GetField("jsonSettings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null)!;
            var document = JObject.Parse(JsonConvert.SerializeObject(oldSettings, hostJsonSettings));
            document.Remove(nameof(ClickItSettings.PoE2BasicChestRarityMigrated));
            var migrated = JsonConvert.DeserializeObject<ClickItSettings>(document.ToString(), hostJsonSettings)!;
            migrated.ClickOtherRareBasicChests.Value.Should().Be(oldEnabled);
            migrated.ClickOtherMagicBasicChests.Value.Should().Be(oldEnabled);
            migrated.ClickOtherNormalBasicChests.Value.Should().Be(oldEnabled);
            migrated.ClickOtherRareBasicChests.Value = !oldEnabled;
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(migrated, hostJsonSettings), hostJsonSettings)!;
            restored.ClickOtherRareBasicChests.Value.Should().Be(!oldEnabled);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FaridunWarCache_UsesItsOwnBasicChestSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/Caravan/DreadnoughtMarakethChestQuarryLandmark";
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries().Where(x => x.GroupId == "basic-chests" && MechanicSettingsVisibility.IsVisible(x, true)).ToArray();
            entries.Select(x => x.DisplayName).Should().Equal("Grelwood Runic Seal", "Tomb of the Consort Chest", "Cemetery of the Eternals Sarcophagus", "Ogham Farmlands Lute Box", "Manor Ramparts Body", "Mawdun Quarry Faridun War Cache", "Vastiri Outskirts Chest", "Traitor's Passage Bell Chest", "Titan Grotto Sword", "Impaled Corpse", "Effigy", "Keth Chest", "Keth Lower Chest", "Deshar Unremembered", "Deshar Corpse Chest", "Deshar Fallen Dekhara", "Spires of Deshar Sisters", "Path of Mourning Chests", "Sandswept Marsh Basket", "Jungle Ruins Chests", "Venom Crypts Sarcophagi", "Venom Crypts Vial", "Chimeral Wetlands Chests", "Drowned City Barrels", "Utzaal Idols", "Aggorat Idols", "Utzaal Chests", "Set Ablaze", "Isle of Kin Fossil", "Isle of Kin Flayed Sailer", "Isle of Kin Beast Pen", "Isle of Kin Rhoa Pen", "Kedge Bay Dead Mans Chest", "Journeys End Exploding Chests", "Whakapanu Island Petrified Pirate", "Shrike Island Corpse Nest", "Shrike Island Impaled Karui", "Heart of the Tribe Chest", "Singing Caverns Beckoning Clam", "Halls of the Dead Totem", "Arastas Bells", "Excavation Chest", "Abandoned Prison Lever", "Abandoned Prison Weapon Racks", "Oriath Harbour Chest", "Plaza of Patrons Chest", "Slums of Theopolis Chests", "Cisterns Chest", "Hallowed Tombs", "Gardens of Cecilia Maze Chests", "Fallen Estates", "High Templar Gem Chest", "High Templar Currency", "Cradle of the Nine Chests", "Procession Hall", "Noble Terraces Bell", "Square of the Saviour", "The Undercroft Chests", "Lumerius Loot", "The Beast Loot", "Rare", "Magic", "Normal");
            entries.Skip(5).Take(13).Should().OnlyContain(x => x.Subgroup == "Act 2");
            entries.Last().Subgroup.Should().BeNull();
            var entry = entries[5];
            entry.Id.Should().Be(MechanicIds.FaridunWarCache);
            entry.Tooltip.Should().Be("Always gives an Artificer's Orb.");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickFaridunWarCache.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickFaridunWarCache: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickFaridunWarCache: false)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/FoundryChests/DreadnoughtMarakethChestQuarryLandmark", "", clickFaridunWarCache: true)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, "Metadata/Chests/FoundryChests/DreadnoughtMarakethChestQuarryLandmark", "", clickFaridunWarCache: false)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Chest, "Metadata/Caravan/OtherChest", "Faridun War Cache", clickFaridunWarCache: true)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Monster, path, "", clickFaridunWarCache: true)
                .Should().BeNull();
            settings.ClickFaridunWarCache.Value = false;
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickFaridunWarCache.Should().BeFalse();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, "Metadata/Chests/MuddyChest", "", clickFaridunWarCache: false)
                .Should().Be(MechanicIds.BasicChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ImpaledCorpse_UsesItsOwnBasicChestSettingAndMetadata()
        {
            const string path = "Metadata/Chests/ImpaledGuardBodyLandmark";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ImpaledCorpse);
            entry.DisplayName.Should().Be("Impaled Corpse");
            entry.GroupId.Should().Be("basic-chests");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickImpaledCorpse.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickImpaledCorpse: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickImpaledCorpse: false)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Chest, "Metadata/Chests/ImpaledGuardBody", "Impaled Corpse", clickImpaledCorpse: true)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Monster, path, "", clickImpaledCorpse: true)
                .Should().BeNull();
            settings.ClickImpaledCorpse.Value = false;
            factory.Create(null).ClickImpaledCorpse.Should().BeFalse();
            factory.Create(null).ClickFaridunWarCache.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EffigyChest_UsesItsOwnBasicChestSettingAndMetadata()
        {
            const string path = "Metadata/Chests/EffigyRewardChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.EffigyChest);
            entry.DisplayName.Should().Be("Effigy");
            entry.GroupId.Should().Be("basic-chests");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickEffigyChest.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickEffigyChest: true, areaLevel: 50)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickEffigyChest: false, areaLevel: 50)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/Effigy", "", clickEffigyChest: true, areaLevel: 50)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, "Metadata/Chests/Effigy", "", clickEffigyChest: false, areaLevel: 50)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Chest, "Metadata/Other/Effigy", "Effigy", clickEffigyChest: true, areaLevel: 50)
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, null, EntityType.Monster, path, "", clickEffigyChest: true, areaLevel: 50)
                .Should().BeNull();
            settings.ClickEffigyChest.Value = false;
            factory.Create(null).ClickEffigyChest.Should().BeFalse();
            factory.Create(null).ClickImpaledCorpse.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow(1, true)]
        [DataRow(50, true)]
        [DataRow(51, false)]
        [DataRow(83, false)]
        [DataRow(0, false)]
        [TestCategory("Regression")]
        public void EffigyChest_UsesCampaignSettingOnlyThroughAreaLevelFifty(int areaLevel, bool campaignRule)
        {
            const string path = "Metadata/Chests/EffigyRewardChest";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path, "",
                clickEffigyChest: true, areaLevel: areaLevel).Should().Be(campaignRule ? MechanicIds.BasicChests : null);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                clickEffigyChest: false, areaLevel: areaLevel).Should().Be(campaignRule ? null : MechanicIds.BasicChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EffigyChest_UnknownAreaUsesOrdinaryChestRules()
        {
            const string path = "Metadata/Chests/Effigy";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                clickEffigyChest: false, areaLevel: null).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                clickEffigyChest: true, areaLevel: 83, usePoE2ChestRarity: true, clickOtherRareBasicChests: true).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void KethChest_RequiresAllMetadataFragmentsAndUsesItsOwnSetting()
        {
            const string path = "Metadata/Chests/Keth/BurialChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.KethChest);
            entry.DisplayName.Should().Be("Keth Chest");
            entry.Tooltip.Should().Be("Rare chest containing a magic amulet.");
            entry.GroupId.Should().Be("basic-chests");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickKethChest.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickKethChest: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickKethChest: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Keth/Burial", "", clickKethChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chest/Burial", "", clickKethChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chest/Keth", "", clickKethChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickKethChest: true).Should().BeNull();
            settings.ClickKethChest.Value = false;
            factory.Create(null).ClickKethChest.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void KethLowerChest_RequiresAllMetadataFragmentsAndUsesItsOwnSetting()
        {
            const string path = "Metadata/Chests/Keth/LowerTempleChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.KethLowerChest);
            entry.DisplayName.Should().Be("Keth Lower Chest");
            entry.Tooltip.Should().Be("Drops a level 7 spirit gem.");
            entry.GroupId.Should().Be("basic-chests");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickKethLowerChest.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickKethLowerChest: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickKethLowerChest: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Keth/LowerTemple", "", clickKethLowerChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chest/LowerTemple", "", clickKethLowerChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chest/Keth", "", clickKethLowerChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickKethLowerChest: true).Should().BeNull();
            settings.ClickKethLowerChest.Value = false;
            factory.Create(null).ClickKethLowerChest.Should().BeFalse();
            factory.Create(null).ClickKethChest.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UnrememberedChest_UsesItsOwnSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/Gallows/Act2/2_8/Objects/LandmarkSkeletonChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.UnrememberedChest);
            entry.DisplayName.Should().Be("Deshar Unremembered");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickUnrememberedChest.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickUnrememberedChest: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickUnrememberedChest: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/OtherChest", "", clickUnrememberedChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickUnrememberedChest: true).Should().BeNull();
            settings.ClickUnrememberedChest.Value = false;
            factory.Create(null).ClickUnrememberedChest.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DesharCorpseChest_UsesItsOwnSettingAndMetadata()
        {
            const string path = "Metadata/Chests/CorpseChestCampsiteVastiriOutskirts";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.DesharCorpseChest);
            entry.DisplayName.Should().Be("Deshar Corpse Chest");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickDesharCorpseChest.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickDesharCorpseChest: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickDesharCorpseChest: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/OtherChest", "", clickDesharCorpseChest: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickDesharCorpseChest: true).Should().BeNull();
            settings.ClickDesharCorpseChest.Value = false;
            factory.Create(null).ClickDesharCorpseChest.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PathOfMourningChests_UseTheirOwnSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/Gallows/Act2/2_9/Objects/TrappedChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.PathOfMourningChests);
            entry.DisplayName.Should().Be("Path of Mourning Chests");
            entry.Tooltip.Should().Be("Four rare chests and a tier 2 support gem.");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickPathOfMourningChests.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickPathOfMourningChests: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickPathOfMourningChests: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Terrain/2_8/Objects/TrappedChest", "", clickPathOfMourningChests: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickPathOfMourningChests: true).Should().BeNull();
            settings.ClickPathOfMourningChests.Value = false;
            factory.Create(null).ClickPathOfMourningChests.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SandsweptMarshBasket_UsesActThreeSubmenuAndItsOwnSetting()
        {
            const string path = "Metadata/Chests/CarverTribeWickerBasketLandmark02";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SandsweptMarshBasket);
            entry.DisplayName.Should().Be("Sandswept Marsh Basket");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickSandsweptMarshBasket.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickSandsweptMarshBasket: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickSandsweptMarshBasket: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/CarverTribeWickerBasketLandmark01", "", clickSandsweptMarshBasket: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickSandsweptMarshBasket: true).Should().BeNull();
            settings.ClickSandsweptMarshBasket.Value = false;
            factory.Create(null).ClickSandsweptMarshBasket.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void JungleRuinsChests_UseActThreeSubmenuAndTheirOwnSetting()
        {
            const string path = "Metadata/Chests/PetrosphereChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.JungleRuinsChests);
            entry.DisplayName.Should().Be("Jungle Ruins Chests");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickJungleRuinsChests.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickJungleRuinsChests: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickJungleRuinsChests: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/OtherChest", "", clickJungleRuinsChests: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickJungleRuinsChests: true).Should().BeNull();
            settings.ClickJungleRuinsChests.Value = false;
            factory.Create(null).ClickJungleRuinsChests.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void VenomCryptsSarcophagi_UseActThreeSubmenuAndTheirOwnSetting()
        {
            const string path = "Metadata/Chests/VaalSarcophagusLandmark";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.VenomCryptsSarcophagi);
            entry.DisplayName.Should().Be("Venom Crypts Sarcophagi");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickVenomCryptsSarcophagi.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickVenomCryptsSarcophagi: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickVenomCryptsSarcophagi: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/OtherSarcophagus", "", clickVenomCryptsSarcophagi: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickVenomCryptsSarcophagi: true).Should().BeNull();
            settings.ClickVenomCryptsSarcophagi.Value = false;
            factory.Create(null).ClickVenomCryptsSarcophagi.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void VenomCryptsVial_UsesActThreeSubmenuAndItsOwnSetting()
        {
            const string path = "Metadata/Chests/SnakeLadyPotionChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.VenomCryptsVial);
            entry.DisplayName.Should().Be("Venom Crypts Vial");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickVenomCryptsVial.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickVenomCryptsVial: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickVenomCryptsVial: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/OtherPotionChest", "", clickVenomCryptsVial: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickVenomCryptsVial: true).Should().BeNull();
            settings.ClickVenomCryptsVial.Value = false;
            factory.Create(null).ClickVenomCryptsVial.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChimeralWetlandsChests_RequireBothMetadataFragmentsAndUseTheirOwnSetting()
        {
            const string path = "Metadata/Terrain/Gallows/Act3/3_4/Objects/Landmark_Chest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ChimeralWetlandsChests);
            entry.DisplayName.Should().Be("Chimeral Wetlands Chests");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            factory.Create(null).ClickChimeralWetlandsChests.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickChimeralWetlandsChests: true)
                .Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickChimeralWetlandsChests: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Terrain/Act2/Objects/Landmark_Chest", "", clickChimeralWetlandsChests: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Terrain/Act3/Objects/OtherChest", "", clickChimeralWetlandsChests: true).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Monster, path, "", clickChimeralWetlandsChests: true).Should().BeNull();
            settings.ClickChimeralWetlandsChests.Value = false;
            factory.Create(null).ClickChimeralWetlandsChests.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumEntrancePedestal_UsesItsOwnEnabledSettingAndPoE2Metadata()
        {
            const string path = "Metadata/Terrain/Ultimatum/UltimatumEntrancePedestal";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.UltimatumEntrancePedestal);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.GroupId.Should().Be("ultimatum");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.UltimatumEntrancePedestal);
            settings.ClickUltimatumEntrancePedestal.Value = false;
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickUltimatumEntrancePedestal.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Ultimatum/OtherPedestal").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CorruptionTrial_UsesItsOwnEnabledSettingAndPoE2Metadata()
        {
            const string path = "Metadata/Terrain/Ultimatum/SurvivalEncounter/SurvivalEncounterTimer";
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries();
            var trial = entries.Single(entry => entry.Id == MechanicIds.UltimatumCorruptionTrial);
            var selector = entries.Single(entry => entry.Id == MechanicIds.UltimatumInitialOverlay);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entries.Where(entry => entry.GroupId == "ultimatum").Select(entry => entry.Id).Take(5)
                .Should().Equal(MechanicIds.UltimatumEntrancePedestal, MechanicIds.UltimatumCorruptionTrial, MechanicIds.UltimatumSoulCores, MechanicIds.UltimatumTrialRewards, MechanicIds.UltimatumInitialOverlay);
            trial.DefaultEnabled.Should().BeTrue();
            trial.Node.Value.Should().BeTrue();
            selector.DefaultEnabled.Should().BeTrue();
            selector.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(trial, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(trial, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.UltimatumCorruptionTrial);
            settings.ClickUltimatumCorruptionTrial.Value = false;
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickUltimatumCorruptionTrial.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Ultimatum/SurvivalEncounter/OtherTimer").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumSoulCores_UseIndependentEnabledSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/Ultimatum/SoulCoreEncounter/SoulCorePickup";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(value => value.Id == MechanicIds.UltimatumSoulCores);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.GroupId.Should().Be("ultimatum");
            entry.DisplayName.Should().Be("Pickup Soul Cores");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.UltimatumSoulCores);
            settings.ClickUltimatumSoulCores.Value = false;
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickUltimatumSoulCores.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Ultimatum/SoulCoreEncounter/OtherPickup").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumTrialRewards_UseIndependentEnabledSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/Ultimatum/Objects/UltimatumRewardChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(value => value.Id == MechanicIds.UltimatumTrialRewards);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.GroupId.Should().Be("ultimatum");
            entry.DisplayName.Should().Be("Trial Rewards");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.UltimatumTrialRewards);
            settings.ClickUltimatumTrialRewards.Value = false;
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickUltimatumTrialRewards.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Ultimatum/UltimatumTreasureRoomPedestal").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void TrialOfChaosActions_HaveExplanatoryTooltips()
        {
            var entries = new ClickItSettings().GetMechanicTableEntries();
            var ids = new[]
            {
                MechanicIds.UltimatumEntrancePedestal, MechanicIds.UltimatumCorruptionTrial,
                MechanicIds.UltimatumSoulCores, MechanicIds.UltimatumTrialRewards,
                MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumWaveRewardChest
            };

            foreach (string id in ids)
                entries.Single(entry => entry.Id == id).Tooltip.Should().NotBeNullOrWhiteSpace(id);
            entries.Single(entry => entry.Id == MechanicIds.UltimatumInitialOverlay).Tooltip.Should().Contain("Modifier Priority");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumWaveRewardChest_UsesItsOwnLeagueChestSetting()
        {
            const string path = "Metadata/Chests/Ultimatum/UltimatumWaveRewardChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(value => value.Id == MechanicIds.UltimatumWaveRewardChest);

            entry.GroupId.Should().Be("league-chests");
            entry.Subgroup.Should().Be("Trial of Chaos");
            entry.DisplayName.Should().Be("Wave Reward");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.UltimatumWaveRewardChest);

            settings.ClickUltimatumWaveRewardChest.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, path, "")
                .Should().BeNull("a disabled specific chest must not fall through to basic chests");
            settings.ClickUltimatumWaveRewardChest.Value = true;
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false)
                .Should().NotContain(MechanicIds.UltimatumWaveRewardChest);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AggoratExceptionalIdol_UsesItsOwnActThreeSetting()
        {
            const string path = "Metadata/Terrain/3_16/Objects/GoldIdol6";
            const string elegantPath = "Metadata/Terrain/3_16/Objects/GoldIdol5";
            const string exquisitePath = "Metadata/Terrain/3_16/Objects/GoldIdol4";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AggoratExceptionalIdol);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var elegantEntity = EntityProbeFactory.Create(path: elegantPath.ToLowerInvariant(), type: EntityType.Monster);
            var exquisiteEntity = EntityProbeFactory.Create(path: exquisitePath.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            factory.Create(null).ClickAggoratExceptionalIdol.Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetClickableMechanicId(label, elegantEntity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            ClickableLabelPolicy.IsValidEntityPathCore(exquisitePath).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, exquisiteEntity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickAggoratExceptionalIdol.Value = false;
            factory.Create(null).ClickAggoratExceptionalIdol.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            MechanicClassifier.GetClickableMechanicId(label, elegantEntity, factory.Create(null), null, null!, null!).Should().BeNull();
            MechanicClassifier.GetClickableMechanicId(label, exquisiteEntity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/3_16/Objects/OtherIdol").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UtzaalEncounters_UseIndependentActThreeSettings()
        {
            const string idolPath = "Metadata/Terrain/3_14/Objects/GoldIdol";
            const string gloriousPath = "Metadata/Terrain/3_14/Objects/GoldIdol3";
            const string chestPath = "Metadata/Chests/VaalStoneChestNoDisable";
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries();
            var idol = entries.Single(x => x.Id == MechanicIds.UtzaalGoldenIdol);
            var chest = entries.Single(x => x.Id == MechanicIds.UtzaalChests);
            foreach (var entry in new[] { idol, chest })
            {
                entry.GroupId.Should().Be("basic-chests");
                entry.Subgroup.Should().Be("Act 3");
                entry.Node.Value.Should().BeTrue();
                MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            }
            chest.Tooltip.Should().Contain("Rare and magic");
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: idolPath.ToLowerInvariant(), type: EntityType.Monster);
            var gloriousEntity = EntityProbeFactory.Create(path: gloriousPath.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(idolPath).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetClickableMechanicId(label, gloriousEntity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickUtzaalGoldenIdol.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, gloriousEntity, factory.Create(null), null, null!, null!).Should().BeNull();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, chestPath.ToLowerInvariant(), "", clickUtzaalChests: true).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, chestPath, "", clickUtzaalChests: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/Other", "", clickUtzaalChests: true).Should().BeNull();
            settings.ClickUtzaalGoldenIdol.Value = false;
            settings.ClickUtzaalChests.Value = false;
            factory.Create(null).ClickUtzaalChests.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UtzaalIdolMigration_PreservesDisabledChoiceAndAllowsFutureChanges()
        {
            var oldSettings = new ClickItSettings();
            oldSettings.ClickUtzaalGloriousIdol.Value = false;
            oldSettings.PoE2IdolSettingsMerged = false;
            Type container = typeof(GameController).Assembly.GetType("ExileCore2.SettingsContainer", throwOnError: true)!;
            var hostJsonSettings = (JsonSerializerSettings)container.GetField("jsonSettings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null)!;
            string json = JsonConvert.SerializeObject(oldSettings, hostJsonSettings);
            json.Should().Contain("ClickUtzaalGloriousIdol");
            var oldDocument = JObject.Parse(json);
            oldDocument.Remove(nameof(ClickItSettings.PoE2IdolSettingsMerged));
            json = oldDocument.ToString();
            var migrated = JsonConvert.DeserializeObject<ClickItSettings>(json, hostJsonSettings)!;
            migrated.ClickUtzaalGoldenIdol.Value.Should().BeFalse();
            migrated.PoE2IdolSettingsMerged.Should().BeTrue();
            migrated.ClickUtzaalGoldenIdol.Value = true;
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(migrated, hostJsonSettings), hostJsonSettings)!;
            restored.ClickUtzaalGoldenIdol.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsleOfKinRhoaPen_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/4_1_1/Objects/RhoaEncounterGate";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.IsleOfKinRhoaPen);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Tooltip.Should().BeNullOrWhiteSpace();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickIsleOfKinRhoaPen.Value = false;
            factory.Create(null).ClickIsleOfKinRhoaPen.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/4_1_2/Objects/RhoaEncounterGate").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsleOfKinBeastPen_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/4_1_1/Objects/BeastEncounterGate";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.IsleOfKinBeastPen);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Tooltip.Should().Contain("tier 4 support gem");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickIsleOfKinBeastPen.Value = false;
            factory.Create(null).ClickIsleOfKinBeastPen.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/4_1_2/Objects/BeastEncounterGate").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void JourneysEndExplodingChests_UseTheirOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/KedgeBayChests/ExplodingLandmarkChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.JourneysEndExplodingChests);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickJourneysEndExplodingChests.Value = false;
            factory.Create(null).ClickJourneysEndExplodingChests.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/KedgeBayChests/OtherChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TheUndercroftChests_UseTheirOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_12/Objects/LandmarkChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.TheUndercroftChests);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.DisplayName.Should().Be("The Undercroft Chests");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Should().BeSameAs(settings.ClickTheUndercroftChests);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_12/Objects/OtherChest").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickTheUndercroftChests.Value = false;
            settings.ClickBasicChests.Value = true;
            settings.ClickOtherRareBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PlazaOfPatronsChest_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Chests/OriathPlazaChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.PlazaOfPatronsChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.DisplayName.Should().Be("Plaza of Patrons Chest");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Should().BeSameAs(settings.ClickPlazaOfPatronsChest);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Chests/OriathPlazaOther").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickPlazaOfPatronsChest.Value = false;
            settings.ClickBasicChests.Value = true;
            settings.ClickOtherRareBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void OriathHarbourChest_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/Oriath/FaustusBoatLandmark";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.OriathHarbourChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickOriathHarbourChest.Value = false;
            factory.Create(null).ClickOriathHarbourChest.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Oriath/OtherBoat").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/5_2/Objects/LandmarkChest")]
        public void SlumsOfTheopolisChests_UseTheirOwnActFiveSetting(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SlumsOfTheopolisChests);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickSlumsOfTheopolisChests.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            MechanicClassifier.IsSlumsOfTheopolisChestPath("Metadata/Chests/CisternChestCrate07").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(1, true)]
        [DataRow(59, true)]
        [DataRow(60, false)]
        [DataRow(83, false)]
        [DataRow(0, false)]
        public void CisternCrate_UsesSlumsSettingOnlyBelowLevelSixty(int areaLevel, bool campaignRule)
        {
            const string path = "Metadata/Chests/CisternChestCrate06";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "",
                areaLevel: areaLevel, clickSlumsOfTheopolisChests: true).Should().Be(campaignRule ? MechanicIds.BasicChests : null);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                areaLevel: areaLevel, clickSlumsOfTheopolisChests: false).Should().Be(campaignRule ? null : MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                usePoE2ChestRarity: true, areaLevel: areaLevel, clickSlumsOfTheopolisChests: false).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CisternCrate_UnknownAreaUsesOrdinaryChestRules()
        {
            const string path = "Metadata/Chests/CisternChestCrate06";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                areaLevel: null, clickSlumsOfTheopolisChests: false).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                usePoE2ChestRarity: true, areaLevel: null, clickSlumsOfTheopolisChests: true).Should().BeNull();

            var settings = new ClickItSettings();
            settings.ClickSlumsOfTheopolisChests.Value = true;
            settings.ClickOtherRareBasicChests.Value = false;
            settings.ClickOtherMagicBasicChests.Value = false;
            settings.ClickOtherNormalBasicChests.Value = false;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CisternsChest_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_3_1/Objects/StolenArtLandmarkChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.CisternsChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickCisternsChest.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickCisternsChest.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_3_1/Objects/OtherChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HallowedTombs_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_8_1/Objects/AmbushLandmarkChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.HallowedTombs);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickHallowedTombs.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickHallowedTombs.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_8_1/Objects/OtherChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GardensOfCeciliaMazeChests_UseTheirOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_9/Objects/Maze_Chest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.GardensOfCeciliaMazeChests);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickGardensOfCeciliaMazeChests.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickGardensOfCeciliaMazeChests.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_9/Objects/OtherChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FallenEstates_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_10/Objects/WineCellarLandmarkChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.FallenEstates);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickFallenEstates.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickFallenEstates.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_10/Objects/OtherChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HighTemplarGemChest_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_11/Objects/GemCraftingDevice";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.HighTemplarGemChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickHighTemplarGemChest.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickHighTemplarGemChest.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_11/Objects/OtherDevice").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HighTemplarCurrency_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_11/Objects/CurrencyDisplay";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.HighTemplarCurrency);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickHighTemplarCurrency.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickHighTemplarCurrency.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_11/Objects/OtherDisplay").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/5_13/Objects/OfficeChest")]
        [DataRow("Metadata/Terrain/5_13/Objects/LibraryScrollChest")]
        public void CradleOfTheNineChests_UseTheirOwnActFiveSetting(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.CradleOfTheNineChests);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickCradleOfTheNineChests.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickCradleOfTheNineChests.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_13/Objects/OtherChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ProcessionHall_UsesItsOwnActFiveSetting()
        {
            const string path = "Metadata/Terrain/5_14/Objects/CurrencyReliquary";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ProcessionHall);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickProcessionHall.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickProcessionHall.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_14/Objects/OtherReliquary").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TheBeastLoot_UsesItsOwnActSixSetting()
        {
            const string path = "Metadata/Terrain/Four_Act6/BeastLootCache";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.TheBeastLoot);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 6");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickTheBeastLoot.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickTheBeastLoot.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SummoningCircles_UsesItsOwnEnabledSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/StoneCircle/Objects/RuneRock";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SummoningCircles);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.Node.Value.Should().BeTrue();
            entry.GroupId.Should().Be(MechanicIds.SummoningCircles);
            entry.DisplayName.Should().Be("Rocks");
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.SummoningCircles);
            settings.ClickSummoningCircles.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/StoneCircle/Objects/OtherRune").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, false, false)]
        [DataRow(false, true, false)]
        [DataRow(true, false, false)]
        [DataRow(true, true, true)]
        public void SummoningCircleRunes_RequireRocksAndTheirOwnSetting(bool rocks, bool runes, bool expected)
        {
            const string path = "Metadata/Terrain/StoneCircle/Objects/RuneRockReactivator";
            var settings = new ClickItSettings();
            settings.ClickSummoningCircles.Value = rocks;
            settings.ClickSummoningCircleRunes.Value = runes;
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SummoningCircles);
            ClickItSettings.ShouldRenderMechanicEntry(entry, false, "").Should().Be(rocks);
            ClickItSettings.ShouldRenderMechanicEntry(entry, true, "").Should().Be(!rocks);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(expected ? MechanicIds.SummoningCircles : null);
            settings.ClickSummoningCircleRunes.Value.Should().Be(runes);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StoneAltar_UsesItsSettingEvenWhenGenericLeversAreEnabled()
        {
            const string path = "Metadata/Terrain/Maps/Augury/Objects/DoorLever";
            var settings = new ClickItSettings();
            settings.ClickLevers.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.StoneAltar);
            settings.ClickStoneAltar.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [DataRow("Metadata/Terrain/MiscellaneousObjects/AtlasPointDoodad", MechanicIds.PrecursorRelay)]
        [DataRow("Metadata/Endgame/TowerCompletion", MechanicIds.PrecursorBeacon)]
        [DataRow("Metadata/MiscellaneousObjects/Endgame/AnomalyObjectMaraketh", MechanicIds.TemporalTether)]
        [DataRow("Metadata/MiscellaneousObjects/Endgame/AnomalyObjectEzomyte", MechanicIds.DraiochtHengestone)]
        [TestCategory("Regression")]
        public void MiscellaneousInteractable_UsesItsOwnSettingAndMetadata(string path, string mechanicId)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == mechanicId);
            entry.GroupId.Should().Be("miscellaneous");
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(mechanicId);
            entry.Node.Value = false;
            settings.ClickStoneAltar.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RunicSeal_UsesItsOwnSettingAndMetadata()
        {
            const string path = "Metadata/Terrain/Objects/BossChainAnchor_01";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.RunicSeal);
            settings.ClickRunicSeal.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Ballista_UsesPrisonerArenaMetadataAndItsOwnSetting()
        {
            const string path = "Metadata/Terrain/Objects/prisonerbossarenaballista";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Objects/OtherBallista").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.Ballista);
            settings.ClickBallista.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionShatterRemnants_UsesEncounterMetadataAndSetting()
        {
            const string path = "Metadata/Terrain/Expedition2/Expedition2Encounter";
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.ExpeditionShatterRemnants);
            settings.ClickExpeditionShatterRemnants.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LumeriusLoot_UsesItsOwnActSixSetting()
        {
            const string path = "Metadata/Terrain/Four_Act5/LumeriusLootCache";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.LumeriusLoot);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 6");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickLumeriusLoot.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickLumeriusLoot.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [DataTestMethod]
        [DataRow("Metadata/Terrain/5_16/Objects/LanddmarkChest")]
        [DataRow("Metadata/Terrain/5_16/Objects/LandmarkChest")]
        [TestCategory("Regression")]
        public void SquareOfTheSaviour_UsesItsOwnActFiveSetting(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SquareOfTheSaviour);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickSquareOfTheSaviour.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickSquareOfTheSaviour.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [DataTestMethod]
        [DataRow("Metadata/Terrain/5_15/Objects/BellChance")]
        [DataRow("Metadata/Terrain/5_15/Objects/BellAlchemy")]
        [DataRow("Metadata/Terrain/5_15/Objects/BellRegal")]
        [TestCategory("Regression")]
        public void NobleTerracesBell_UsesItsOwnActFiveSetting(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.NobleTerracesBell);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 5");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickNobleTerracesBell.Value = false;
            settings.ClickOtherRareBasicChests.Value = true;
            factory.Create(null).ClickNobleTerracesBell.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/5_15/Objects/OtherBell").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExcavationChest_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/PrecursorFloorChests/PrecursorLandmarkChest_02";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ExcavationChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickExcavationChest.Value = false;
            factory.Create(null).ClickExcavationChest.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/PrecursorFloorChests/PrecursorLandmarkChest_01").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/4_8b/Objects/BellRegal")]
        [DataRow("Metadata/Terrain/4_8b/Objects/BellExalted")]
        public void ArastasBells_UseTheirOwnActFourSetting(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ArastasBells);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickArastasBells.Value = false;
            factory.Create(null).ClickArastasBells.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/4_8a/Objects/BellRegal").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HallsOfTheDeadTotem_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/4_4_2/Objects/ArenaTotem";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.HallsOfTheDeadTotem);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Tooltip.Should().Contain("two permanent buffs");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickHallsOfTheDeadTotem.Value = false;
            factory.Create(null).ClickHallsOfTheDeadTotem.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/4_4_1/Objects/ArenaTotem").Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Chests/StrongBoxes/LandmarkStrongbox/4_5_1LandmarkStrongbox", "campaign-act4")]
        [DataRow("Metadata/Chests/StrongBoxes/LandmarkStrongbox/4_5_2LandmarkStrongbox", "campaign-act4")]
        [DataRow("Metadata/Chests/StrongBoxes/LandmarkStrongbox/6_6_2LandmarkStrongbox1", "campaign-act6")]
        public void CampaignStrongboxes_UseStrongboxSettingAndRespectLock(string path, string id)
        {
            var settings = new ClickItSettings();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var chest = new LockedChestProbe { IsLocked = false };
            EntityProbeFactory.WithComponent<Chest>(entity, chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            var entry = ClickItSettings.StrongboxTableEntriesById[id];
            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();
            foreach (bool? unique in new bool?[] { true, false, null })
            {
                StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, click, dontClick, unique).Should().BeTrue();
                StrongboxOverlay.IsStrongboxClickableBySettings(path, string.Empty, dontClick, click, unique).Should().BeFalse();
            }
            entry.Section.Should().Be("Campaign");
            entry.IsAvailable(false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.Strongboxes);
            chest.IsLocked = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            chest.IsLocked = false;
            settings.StrongboxClickIds.Remove(id);
            settings.StrongboxDontClickIds.Add(id);
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }
        [TestMethod]
        [TestCategory("Regression")]
        public void AbandonedPrisonWeaponRacks_UseTheirOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/PrisonWeaponReack/ArmoryLandmarkWeaponRack";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbandonedPrisonRiotArmaments);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.DisplayName.Should().Be("Abandoned Prison Weapon Racks");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickAbandonedPrisonRiotArmaments.Value = false;
            factory.Create(null).ClickAbandonedPrisonRiotArmaments.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/4_5_1/Objects/TortureLever")]
        [DataRow("Metadata/Terrain/4_5_1/Objects/PrisonLever")]
        public void AbandonedPrisonLever_UsesItsOwnEnabledActFourSetting(string path)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbandonedPrisonLever);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            settings.ClickAbandonedPrisonLever.Value = false;
            settings.ClickLevers.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            settings.ClickAbandonedPrisonLever.Value = true;
            settings.ClickLevers.Value = false;
            factory.Create(null).ClickAbandonedPrisonLever.Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.IsPoE2AdditionalLeverPath(path).Should().BeFalse();
            MechanicClassifier.IsAbandonedPrisonLeverPath("Metadata/Terrain/4_5_2/Objects/PrisonLever").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SingingCavernsBeckoningClam_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/4_3_2/Objects/SirenCaveShellChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SingingCavernsBeckoningClam);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Tooltip.Should().Contain("quest item");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickSingingCavernsBeckoningClam.Value = false;
            factory.Create(null).ClickSingingCavernsBeckoningClam.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/4_3_1/Objects/SirenCaveShellChest").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void WhakapanuPetrifiedPirate_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/IslandMap/IslandMapFragment03";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.WhakapanuPetrifiedPirate);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickWhakapanuPetrifiedPirate.Value = false;
            factory.Create(null).ClickWhakapanuPetrifiedPirate.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SpiresOfDesharSisters_UsesItsOwnActTwoSetting()
        {
            const string path = "Metadata/Terrain/2_9_2/Objects/KinarhaActivator";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SpiresOfDesharSisters);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.DisplayName.Should().Be("Spires of Deshar Sisters");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.Node.Should().BeSameAs(settings.ClickSpiresOfDesharSisters);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/2_9_2/Objects/OtherActivator").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickSpiresOfDesharSisters.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DesharFallenDekhara_UsesItsOwnActTwoSetting()
        {
            const string path = "Metadata/Chests/SpireCorpseChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.DesharFallenDekhara);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.Tooltip.Should().Be("+2 passive points.");
            entry.Node.Should().BeSameAs(settings.ClickDesharFallenDekhara);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Chests/SpireOtherChest").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickDesharFallenDekhara.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TitanGrottoSword_UsesItsOwnActTwoSetting()
        {
            const string path = "Metadata/Terrain/2_7/Objects/LandmarkSwordChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.TitanGrottoSword);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.Tooltip.Should().Be("Drops a random rune.");
            entry.Node.Should().BeSameAs(settings.ClickTitanGrottoSword);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/2_8/Objects/LandmarkSwordChest").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickTitanGrottoSword.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TraitorsPassageBellChest_UsesItsOwnActTwoSetting()
        {
            const string path = "Metadata/Chests/TraitorsPassageChestLandmark";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.TraitorsPassageBellChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.Node.Should().BeSameAs(settings.ClickTraitorsPassageBellChest);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Chests/TraitorsPassageChestOther").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickTraitorsPassageBellChest.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void VastiriOutskirtsChest_UsesItsOwnActTwoSetting()
        {
            const string path = "Metadata/Chests/BurialChamberChestLandmark_02";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.VastiriOutskirtsChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 2");
            entry.Node.Should().BeSameAs(settings.ClickVastiriOutskirtsChest);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Chests/BurialChamberChestLandmark_01").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickVastiriOutskirtsChest.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ManorRampartsBody_UsesItsOwnActOneSetting()
        {
            const string path = "Metadata/Terrain/1_14/Objects/HangingBody";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ManorRampartsBody);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 1");
            entry.Node.Should().BeSameAs(settings.ClickManorRampartsBody);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/1_13/Objects/HangingBody").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickManorRampartsBody.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void OghamFarmlandsLuteBox_UsesItsOwnActOneSetting()
        {
            const string path = "Metadata/Chests/QuestChests/Una/Lutebox";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.OghamFarmlandsLuteBox);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 1");
            entry.Node.Should().BeSameAs(settings.ClickOghamFarmlandsLuteBox);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickOghamFarmlandsLuteBox.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CemeteryOfTheEternalsSarcophagus_UsesItsOwnActOneSetting()
        {
            const string path = "Metadata/Terrain/1_7/Objects/Landmark_Chest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.CemeteryOfTheEternalsSarcophagus);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 1");
            entry.Tooltip.Should().Be("Always drops a random ring.");
            entry.Node.Should().BeSameAs(settings.ClickCemeteryOfTheEternalsSarcophagus);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/2_7/Objects/Landmark_Chest").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickCemeteryOfTheEternalsSarcophagus.Value = false;
            settings.ClickBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TombOfTheConsortChest_UsesItsOwnActOneSetting()
        {
            const string path = "Metadata/Chests/MausoleumChestTrapped";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.TombOfTheConsortChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 1");
            entry.Node.Should().BeSameAs(settings.ClickTombOfTheConsortChest);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickTombOfTheConsortChest.Value = false;
            settings.ClickBasicChests.Value = true;
            settings.ClickOtherRareBasicChests.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GrelwoodRunicSeal_UsesItsOwnActOneSetting()
        {
            const string path = "Metadata/Terrain/Act1/Objects/TreeOfSoulsNailStake";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.GrelwoodRunicSeal);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 1");
            entry.Node.Should().BeSameAs(settings.ClickGrelwoodRunicSeal);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Act1/Objects/TreeOfSoulsOther").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickGrelwoodRunicSeal.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HeartOfTheTribeChest_UsesItsOwnActFourSetting()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.HeartOfTheTribeChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            entry.DisplayName.Should().Be("Heart of the Tribe Chest");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Should().BeSameAs(settings.ClickHeartOfTheTribeChest);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore("metadata/chests/karuichest_04").Should().BeTrue();
            factory.Create(null).ClickHeartOfTheTribeChest.Should().BeTrue();
            settings.ClickHeartOfTheTribeChest.Value = false;
            factory.Create(null).ClickHeartOfTheTribeChest.Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Boundary")]
        [DataRow(52, false)]
        [DataRow(53, true)]
        [DataRow(54, false)]
        [DataRow(0, false)]
        [DataRow(null, false)]
        public void HeartOfTheTribeChest_UsesDedicatedSettingOnlyAtLevel53(int? level, bool dedicated)
        {
            const string path = "Metadata/Chests/KaruiChest_04";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "",
                areaLevel: level, clickHeartOfTheTribeChest: true).Should().Be(dedicated ? MechanicIds.BasicChests : null);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                areaLevel: level, clickHeartOfTheTribeChest: false).Should().Be(dedicated ? null : MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, path, "",
                usePoE2ChestRarity: true, areaLevel: level, clickHeartOfTheTribeChest: false).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShrikeIslandImpaledKarui_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/ShrikeIsland/ImpaledKaruiCorpse";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ShrikeIslandImpaledKarui);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.DisplayName.Should().Be("Shrike Island Impaled Karui");
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Should().BeSameAs(settings.ClickShrikeIslandImpaledKarui);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/ShrikeIsland/OtherCorpse").Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickShrikeIslandImpaledKarui.Value = false;
            settings.ClickBasicChests.Value = true;
            settings.ClickShrikeIslandCorpseNest.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShrikeIslandCorpseNest_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Chests/QuestChests/IslandMap/IslandMapFragment04";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ShrikeIslandCorpseNest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Should().BeSameAs(settings.ClickShrikeIslandCorpseNest);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Chests/QuestChests/IslandMap/IslandMapFragment4").Should().BeFalse();
            settings.ClickWhakapanuPetrifiedPirate.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickShrikeIslandCorpseNest.Value = false;
            settings.ClickWhakapanuPetrifiedPirate.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void KedgeBayDeadMansChest_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/IslandMap/IslandMapFragment02";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.KedgeBayDeadMansChest);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickKedgeBayDeadMansChest.Value = false;
            factory.Create(null).ClickKedgeBayDeadMansChest.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsleOfKinFlayedSailer_UsesItsOwnActFourSetting()
        {
            const string path = "Metadata/Terrain/IslandMap/IslandMapFragment01";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.IsleOfKinFlayedSailer);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Tooltip.Should().Contain("quest");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(MechanicIds.BasicChests);
            settings.ClickIsleOfKinFlayedSailer.Value = false;
            factory.Create(null).ClickIsleOfKinFlayedSailer.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsleOfKinFossil_UsesActFourSettingBeforeOtherChestRules()
        {
            const string path = "Metadata/Terrain/Act4/4_1_1/Objects/Landmark_Chest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.IsleOfKinFossil);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 4");
            entry.Tooltip.Should().Contain("Lesser Jeweller's Orb");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            factory.Create(null).ClickIsleOfKinFossil.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickIsleOfKinFossil: true).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", usePoE2ChestRarity: true, clickOtherRareBasicChests: true, clickIsleOfKinFossil: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Terrain/Act4/4_1_2/Objects/Landmark_Chest", "", clickIsleOfKinFossil: true).Should().BeNull();
            settings.ClickIsleOfKinFossil.Value = false;
            factory.Create(null).ClickIsleOfKinFossil.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DrownedCityBarrels_UseTheirOwnActThreeSetting()
        {
            const string path = "Metadata/Chests/BarrelSunkenCity";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.DrownedCityBarrels);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.Tooltip.Should().Contain("rare chest").And.Contain("two rare monsters");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            factory.Create(null).ClickDrownedCityBarrels.Should().BeTrue();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, path.ToLowerInvariant(), "", clickDrownedCityBarrels: true).Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, null, EntityType.Chest, path, "", clickDrownedCityBarrels: false).Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, null, EntityType.Chest, "Metadata/Chests/Other", "", clickDrownedCityBarrels: true).Should().BeNull();
            settings.ClickDrownedCityBarrels.Value = false;
            factory.Create(null).ClickDrownedCityBarrels.Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Objects/FlowingMetal_StartButton", MechanicIds.Levers)]
        [DataRow("Metadata/Objects/VaalForgeMasterSluceLever", MechanicIds.Levers)]
        [DataRow("Metadata/Terrain/4_5_2/Objects/PrisonBossDoorLever", MechanicIds.Levers)]
        [DataRow("Metadata/Terrain/UniqueReactor_02/Objects/BossPlatformLever", MechanicIds.Levers)]
        [DataRow("Metadata/Doors/BrutalistDoor", MechanicIds.Doors)]
        [DataRow("Metadata/Terrain/Objects/DoorRandom", MechanicIds.Doors)]
        [DataRow("Metadata/Terrain/Objects/ChapelDoor", MechanicIds.Doors)]
        public void NewInteractables_UseTheirGenericSettings(string path, string expected)
        {
            var settings = new ClickItSettings();
            settings.ClickLevers.Value = true;
            settings.ClickDoors.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Monster);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().Be(expected);
            settings.ClickLevers.Value = false;
            settings.ClickDoors.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SetAblaze_UsesItsOwnEnabledSettingAndPoE2Metadata()
        {
            const string path = "Metadata/Terrain/Act3/Objects/BurningManEffigy";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SetAblaze);
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path.ToLowerInvariant(), type: EntityType.Chest);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            entry.GroupId.Should().Be("basic-chests");
            entry.Subgroup.Should().Be("Act 3");
            entry.Tooltip.Should().Contain("effigy");
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.SetAblaze);
            settings.ClickSetAblaze.Value = false;
            settings.ClickBasicChests.Value = true;
            factory.Create(null).ClickSetAblaze.Should().BeFalse();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Act3/Objects/OtherEffigy").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SanctumWorldItem_StillUsesItemFilterWhenGenericSanctumIsEnabled()
        {
            var settings = new ClickSettings { ClickSanctum = true, ClickItems = true };
            var entity = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/WorldItem", type: EntityType.WorldItem);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            var policy = new BlockedSanctumWorldItemPolicy();
            MechanicClassifier.GetClickableMechanicId(label, entity, settings, null, policy,
                InteractionRuleTestFactory.CreateInventoryInteractionPolicy(false)).Should().BeNull();
            policy.FilterCalled.Should().BeTrue();
            settings.ClickSanctum.Should().BeTrue("classifying an item must not change the settings used for later labels");

            var fountain = EntityProbeFactory.Create(path: "Metadata/Terrain/Sanctum/Objects/SanctumMinorWaterFountain", type: EntityType.Monster);
            MechanicClassifier.GetClickableMechanicId(label, fountain, settings, null, policy,
                InteractionRuleTestFactory.CreateInventoryInteractionPolicy(false)).Should().Be(MechanicIds.Sanctum);
        }

        private sealed class BlockedSanctumWorldItemPolicy : IWorldItemMetadataPolicy
        {
            public bool FilterCalled { get; private set; }
            public string GetWorldItemMetadataPath(Entity item) => "Metadata/Items/Sanctum/SanctumKey";
            public string GetWorldItemBaseName(Entity item) => string.Empty;
            public bool ShouldAllowWorldItemByMetadata(ClickSettings settings, Entity item, GameController? gameController, LabelOnGround? label, Func<Entity, GameController?, bool> shouldAllowWhenInventoryFull)
                => ShouldAllowWorldItemByMetadata(settings, GetWorldItemMetadataPath(item), item, gameController, label, shouldAllowWhenInventoryFull);
            public bool ShouldAllowWorldItemByMetadata(ClickSettings settings, string metadataPath, Entity item, GameController? gameController, LabelOnGround? label, Func<Entity, GameController?, bool> shouldAllowWhenInventoryFull)
            {
                FilterCalled = true;
                return false;
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SanctumBasicChest_OverridesGenericSanctumAndIsDisabledByDefault()
        {
            const string path = "Metadata/Chests/Sanctum/SmallChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SanctumBasicChests);
            entry.DisplayName.Should().Be("Basic");
            entry.GroupId.Should().Be("league-chests");
            entry.Subgroup.Should().Be("Trial of the Sekhemas");
            entry.DefaultEnabled.Should().BeFalse();
            entry.Node.Value.Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            settings.ClickSanctum.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            Entity entity = EntityProbeFactory.Create(path: path, type: EntityType.Chest);
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            entry.Node.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.SanctumBasicChests);
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.SanctumBasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Sanctum/OtherChest", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Other/SmallChest", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Monster, path, "").Should().BeNull();
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false).Should().NotContain(MechanicIds.SanctumBasicChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsChests_RequireAllMetadataFragmentsAndEnabledSettings()
        {
            const string path = "Metadata/Chests/Conquerors/Supplies";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ConquerorsChests);
            entry.DisplayName.Should().Be("Supplies");
            entry.Subgroup.Should().Be("Conquerors");
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.ConquerorsChests);
            foreach (string incomplete in new[] { "Metadata/Conquerors/Supplies", "Metadata/Chests/Other/Supplies", "Metadata/Chests/Conquerors/Other" })
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, incomplete, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Monster, path, "").Should().BeNull();
            settings.ClickConquerorsChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false).Should().NotContain(MechanicIds.ConquerorsChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsSmallChest_UsesIndependentSettingAndRequiresAllMetadataFragments()
        {
            const string path = "Metadata/Chests/Conquerors/Small";
            const string suppliesPath = "Metadata/Chests/Conquerors/Supplies";
            const string warPath = "Metadata/Chests/Conquerors/Spoils";
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries().Where(x => x.GroupId == "league-chests" && x.Subgroup == "Conquerors").ToArray();
            entries.Select(x => x.DisplayName).Should().Equal("Supplies", "Small", "Treasury", "War", "Gold Coffers");
            var entry = entries.Single(x => x.Id == MechanicIds.ConquerorsSmallChests);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.ConquerorsSmallChests);
            foreach (string incomplete in new[] { "Metadata/Conquerors/Small", "Metadata/Chests/Other/Small", "Metadata/Chests/Conquerors/Other" })
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, incomplete, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Monster, path, "").Should().BeNull();
            settings.ClickConquerorsSmallChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, suppliesPath, "").Should().Be(MechanicIds.ConquerorsChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, warPath, "").Should().Be(MechanicIds.ConquerorsSpoilsChests);
            settings.ClickConquerorsSmallChests.Value = true;
            settings.ClickConquerorsChests.Value = false;
            settings.ClickConquerorsSpoilsChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().Be(MechanicIds.ConquerorsSmallChests);
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false).Should().NotContain(MechanicIds.ConquerorsSmallChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsTreasuryChests_UseIndependentSettingAndRequireAllMetadataFragments()
        {
            const string path = "Metadata/Chests/Conquerors/Missions";
            const string suppliesPath = "Metadata/Chests/Conquerors/Supplies";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ConquerorsTreasuryChests);
            entry.DisplayName.Should().Be("Treasury");
            entry.Subgroup.Should().Be("Conquerors");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.ConquerorsTreasuryChests);
            foreach (string incomplete in new[] { "Metadata/Conquerors/Missions", "Metadata/Chests/Other/Missions", "Metadata/Chests/Conquerors/Other" })
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, incomplete, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Monster, path, "").Should().BeNull();
            settings.ClickConquerorsTreasuryChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, suppliesPath, "").Should().Be(MechanicIds.ConquerorsChests);
            settings.ClickConquerorsTreasuryChests.Value = true;
            settings.ClickConquerorsChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().Be(MechanicIds.ConquerorsTreasuryChests);
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false).Should().NotContain(MechanicIds.ConquerorsTreasuryChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsGoldCoffers_UseIndependentPoE2SettingAndMetadata()
        {
            const string path = "Metadata/Chests/Conquerors/EndgameGoldChest";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.ConquerorsGoldCoffers);
            entry.DisplayName.Should().Be("Gold Coffers");
            entry.GroupId.Should().Be("league-chests");
            entry.Subgroup.Should().Be("Conquerors");
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();

            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.ConquerorsGoldCoffers);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Other/EndgameGoldChest", "")
                .Should().BeNull();
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false)
                .Should().NotContain(MechanicIds.ConquerorsGoldCoffers);

            entry.Node.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            enabled.Should().NotContain(MechanicIds.ConquerorsGoldCoffers);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, path, "")
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Conquerors/Supplies", "")
                .Should().Be(MechanicIds.ConquerorsChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Terrain/Sanctum/Conquerors/EndgameGoldChest", EntityType.Chest)]
        [DataRow("Metadata/MiscellaneousObjects/Conquerors/EndgameGoldChest", EntityType.MiscellaneousObjects)]
        public void ConquerorsGoldCoffers_ResolveThroughTheLiveLabelClassifier(string path, EntityType type)
        {
            var settings = new ClickItSettings();
            settings.ClickSanctum.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var entity = EntityProbeFactory.Create(path: path, type: type);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().BeTrue();
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.ConquerorsGoldCoffers);

            settings.ClickConquerorsGoldCoffers.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ConquerorsWarChests_UseIndependentSettingAndRequireAllMetadataFragments()
        {
            const string path = "Metadata/Chests/Conquerors/Spoils";
            const string suppliesPath = "Metadata/Chests/Conquerors/Supplies";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ConquerorsSpoilsChests);
            entry.DisplayName.Should().Be("War");
            entry.Subgroup.Should().Be("Conquerors");
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path.ToLowerInvariant(), "")
                .Should().Be(MechanicIds.ConquerorsSpoilsChests);
            foreach (string incomplete in new[] { "Metadata/Conquerors/Spoils", "Metadata/Chests/Other/Spoils", "Metadata/Chests/Conquerors/Other" })
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, incomplete, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Monster, path, "").Should().BeNull();
            settings.ClickConquerorsSpoilsChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, suppliesPath, "").Should().Be(MechanicIds.ConquerorsChests);
            settings.ClickConquerorsSpoilsChests.Value = true;
            settings.ClickConquerorsChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "").Should().Be(MechanicIds.ConquerorsSpoilsChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, suppliesPath, "").Should().BeNull();
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: false).Should().NotContain(MechanicIds.ConquerorsSpoilsChests);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void VaalBeaconChest_RequiresItsMetadataAndBothLeagueChestToggles()
        {
            const string path = "Metadata/Terrain/LeagueIncursion/EncounterChest";
            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MechanicIds.VaalBeaconChests };
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest,
                "Metadata/Terrain/LeagueIncursionNew/IncursionPedestalEncounter", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "")
                .Should().Be(MechanicIds.VaalBeaconChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, path, "")
                .Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Other", "Vaal Beacon Chest")
                .Should().BeNull();
            enabled.Clear();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "")
                .Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TreasuryDoor_UsesConquerorsLabelAndItsOwnSetting()
        {
            const string path = "Metadata/Terrain/Sanctum/Conquerors/TreasureDoor";
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.TreasuryDoors);
            entry.DisplayName.Should().Be("Conquerors");
            entry.GroupId.Should().Be("doors");
            entry.Node.Should().BeSameAs(settings.ClickTreasuryDoors);
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore(path.ToLowerInvariant()).Should().BeTrue();
            MechanicClassifier.IsTreasuryDoorPath("Metadata/Other/Door").Should().BeFalse();
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);
            var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            Entity entity = EntityProbeFactory.Create(path: path, type: EntityType.Monster);
            settings.ClickSanctum.Value = true;
            settings.ClickDoors.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.TreasuryDoors);
            settings.ClickTreasuryDoors.Value = false;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!).Should().BeNull();
            settings.ClickTreasuryDoors.Value = true;
            MechanicClassifier.GetClickableMechanicId(label, entity, factory.Create(null), null, null!, null!)
                .Should().Be(MechanicIds.TreasuryDoors);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssDoorSetting_IsPoE2OnlyAndMatchesBothMetadataParts()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssDoors);
            entry.GroupId.Should().Be("doors");
            entry.DisplayName.Should().Be("Abyss");
            entry.Node.Should().BeSameAs(settings.ClickAbyssDoors);
            entry.Node.Value.Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            MechanicClassifier.IsAbyssDoorPath("Metadata/Terrain/Abyss/Objects/Door01").Should().BeTrue();
            MechanicClassifier.IsAbyssDoorPath("Metadata/Terrain/Abyss/Objects/Chest").Should().BeFalse();
            MechanicClassifier.IsAbyssDoorPath("Metadata/Terrain/Other/Door01").Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Abyss/Objects/Door01").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssWeaponChest_UsesItsOwnToggleAndAllMetadataParts()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssWeaponChests);
            entry.DisplayName.Should().Be("Weapon");
            entry.Subgroup.Should().Be("Abyss");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            settings.ClickAbyssWeaponChests.Value = true;
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/WeaponChest", "Chest").Should().Be(MechanicIds.AbyssWeaponChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/Chest", "Chest").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Other/WeaponChest", "Chest").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Abyss/Weapon", "Chest").Should().BeNull();
            settings.ClickAbyssWeaponChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/WeaponChest", "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ExpeditionChestTypes_UseIndependentSettingsAndMetadata()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries().Where(x => x.Subgroup == "Expedition" && MechanicSettingsVisibility.IsVisible(x, true)).ToArray();
            entries.Select(x => x.DisplayName).Should().Equal("Better Currency", "Currency", "Unique", "Generic", "Other");
            entries.Should().OnlyContain(x => x.Node.Value);
            foreach (var entry in entries)
                entry.Node.Value = false;
            string[] paths = ["Metadata/Chests/Expedition/ChestCurrency2", "Metadata/Chests/Expedition/ChestCurrency1", "Metadata/Chests/Expedition/ChestUnique", "Metadata/Chests/Expedition/ChestGeneric", "Metadata/Chests/Expedition/LeagueFactionChest"];
            for (int i = 0; i < entries.Length; i++)
            {
                entries[i].Node.Value = true;
                var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, paths[i], "").Should().Be(entries[i].Id);
                entries[i].Node.Value = false;
                enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, paths[i], "").Should().BeNull();
            }
            settings.ClickExpeditionOtherChests.Value = true;
            var otherOnly = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            foreach (string path in paths[..^1])
                MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, otherOnly, EntityType.Chest, path, "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, otherOnly, EntityType.Chest, "Metadata/Expedition/LeagueFaction/ChestCurrency1", "").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, otherOnly, EntityType.Chest, "Metadata/Expedition/LeagueFaction/Object", "").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow("Metadata/Chests/LeaguesExpedition/Maps2Logbook")]
        [DataRow("Chests/LeaguesExpedition/Maps2Logbook")]
        [DataRow("Metadata/Chests/LeagueExpedition/Maps2Logbook")]
        [DataRow("Metadata/Chests/LeagueExpedition/Siren_ChestDriftwood")]
        [DataRow("Metadata/Chests/Expedition/Maps2Logbook")]
        [DataRow("metadata/chests/kalguuran/resourcecrate")]
        public void UnlistedExpeditionChests_UseOtherToggle(string path)
        {
            var settings = new ClickItSettings();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, path, "")
                .Should().Be(MechanicIds.ExpeditionOtherChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.WorldItem, path, "")
                .Should().BeNull();

            settings.ClickExpeditionOtherChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest, path, "")
                .Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssFinalDepthsChest_UsesItsOwnToggleBeforeNormalDepths()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssFinalDepthsChests);
            entry.DisplayName.Should().Be("Final Depths");
            entry.Subgroup.Should().Be("Abyss");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            settings.ClickAbyssChests.Value = true;
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            const string path = "Metadata/Chests/Abyss/AbyssDepthsChestFinal";
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "Chest").Should().Be(MechanicIds.AbyssFinalDepthsChests);
            settings.ClickAbyssFinalDepthsChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, path, "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssJewelleryChest_UsesItsOwnToggleAndAllMetadataParts()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries().Where(x => x.Subgroup == "Abyss" && x.GroupId == "league-chests").ToArray();
            var entry = entries.Single(x => x.Id == MechanicIds.AbyssJewelleryChests);
            entry.DisplayName.Should().Be("Jewellery");
            entries.Select(x => x.Id).ToArray().Should().ContainInOrder(MechanicIds.AbyssWeaponChests, MechanicIds.AbyssJewelleryChests, MechanicIds.AbyssChests);
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/JewelleryChest", "Chest").Should().Be(MechanicIds.AbyssJewelleryChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Abyss/Jewellery", "Chest").Should().BeNull();
            settings.ClickAbyssJewelleryChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/JewelleryChest", "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssCurrencyChest_UsesItsOwnToggleAndAllMetadataParts()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssCurrencyChests);
            entry.DisplayName.Should().Be("Currency");
            entry.Subgroup.Should().Be("Abyss");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/CurrencyChest", "Chest").Should().Be(MechanicIds.AbyssCurrencyChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Abyss/Currency", "Chest").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Other/CurrencyChest", "Chest").Should().BeNull();
            settings.ClickAbyssCurrencyChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/CurrencyChest", "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssArmourChest_UsesItsOwnToggleAndAllMetadataParts()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssArmourChests);
            entry.DisplayName.Should().Be("Armour");
            entry.Subgroup.Should().Be("Abyss");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/ArmourChest", "Chest").Should().Be(MechanicIds.AbyssArmourChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Abyss/Armour", "Chest").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Other/ArmourChest", "Chest").Should().BeNull();
            settings.ClickAbyssArmourChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/ArmourChest", "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssGenericChest_UsesItsOwnToggleAndAllMetadataParts()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssGenericChests);
            entry.DisplayName.Should().Be("Generic");
            entry.Subgroup.Should().Be("Abyss");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/GenericChest", "Chest").Should().Be(MechanicIds.AbyssGenericChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Abyss/Generic", "Chest").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Other/GenericChest", "Chest").Should().BeNull();
            settings.ClickAbyssGenericChests.Value = false;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/GenericChest", "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AbyssDepthsChest_IsVisibleDisabledByDefaultAndMatchesMetadata()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.AbyssChests);
            entry.DisplayName.Should().Be("Normal Depths");
            entry.Subgroup.Should().Be("Abyss");
            entry.Node.Value.Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            enabled.Should().NotContain(MechanicIds.AbyssChests);
            settings.ClickAbyssChests.Value = true;
            enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/AbyssDepthsChest", "Chest").Should().Be(MechanicIds.AbyssChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, false, false, enabled, EntityType.Chest, "Metadata/Chests/Abyss/AbyssDepthsChest", "Chest").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2ChestSettings_WithoutMetadataAreHiddenAndExcludedFromSnapshot()
        {
            var settings = new ClickItSettings();
            var ids = new[] { MechanicIds.ExpeditionChests, MechanicIds.SekhemasCaches };
            var enabled = ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true);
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
                MechanicSettingsVisibility.IsVisible(entry, true).Should().BeFalse();
                MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
                enabled.Should().NotContain(id);
            }
            var beacon = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.VaalBeacon);
            MechanicSettingsVisibility.IsVisible(beacon, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(beacon, false).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.VaalBeacon, true).Should().BeTrue();
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/LeagueIncursionNew/IncursionPedestalEncounter").Should().BeTrue();
            var vaalBeacon = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.VaalBeaconChests);
            vaalBeacon.Subgroup.Should().Be("Vaal");
            settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.SekhemasCaches).Subgroup.Should().Be("Trial of the Sekhemas");
            MechanicSettingsVisibility.IsVisible(vaalBeacon, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(vaalBeacon, false).Should().BeFalse();
            enabled.Should().Contain(MechanicIds.VaalBeaconChests);
            settings.ClickVaalBeaconChests.Value = false;
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true).Should().NotContain(MechanicIds.VaalBeaconChests);
            settings.ClickAbyssChests.Value = false;
            ClickSettingsFactory.BuildEnabledLeagueChestSpecificIds(settings, true, isPoE2: true).Should().NotContain(MechanicIds.AbyssChests);
        }

        [DataTestMethod]
        [DataRow("Large Chest")]
        [DataRow("Submerged Chest")]
        [DataRow("Tangled Chest")]
        [DataRow("Basket")]
        [TestCategory("Regression")]
        public void PoE2OrdinaryContainers_WithoutMetadataAreNotSelected(string name)
            => MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, false, false, null, EntityType.Chest, "", name).Should().BeNull();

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
        public void EssenceCorruptionSelection_MatchesPoE2NamesIgnoringCase()
        {
            var settings = new ClickItSettings();
            settings.CorruptAllEssences.Value = false;
            settings.EssenceCorruptNames.Clear();
            settings.EssenceCorruptNames.Add("not a PoE2 essence");
            EssenceService.HasCorruptionSelection(settings).Should().BeFalse();
            settings.EssenceCorruptNames.Add(ClickItSettings.PoE2EssenceTableNames[0].ToUpperInvariant());
            EssenceService.HasCorruptionSelection(settings).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EssenceDefaults_MigrateOnceAndKeepSubsequentChanges()
        {
            var oldSettings = new ClickItSettings
            {
                PoE2EssenceDefaultsVersion = 1,
                EssenceCorruptNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Greater Essence of Ruin" },
                EssenceDontCorruptNames = new HashSet<string>(ClickItSettings.PoE2EssenceAllNames, StringComparer.OrdinalIgnoreCase)
            };
            var migrated = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(oldSettings))!;
            migrated.EssenceCorruptNames.Should().BeEquivalentTo(ClickItSettings.PoE2DefaultCorruptEssences);
            migrated.EssenceDontCorruptNames.Should().Contain("Perfect Essence of Battle").And.Contain("Lesser Essence of Battle");
            migrated.PoE2EssenceDefaultsVersion.Should().Be(2);
            migrated.EssenceDontCorruptNames.UnionWith(migrated.EssenceCorruptNames);
            migrated.EssenceCorruptNames.Clear();
            var deliberatelyDisabled = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(migrated))!;
            deliberatelyDisabled.EssenceCorruptNames.Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SpecialEssences_AreRemovedFromSavedPoE2CorruptionSelections()
        {
            string[] special = ["Essence of Delirium", "Essence of Horror", "Essence of Hysteria",
                "Essence of Insanity", "Essence of the Abyss", "Essence of the Breach"];
            ClickItSettings.PoE2EssenceTableNames.Should().NotContain(special);
            ClickItSettings.GetEssenceTableNames(false).Should().Equal(ClickItSettings.EssenceAllTableNames)
                .And.Contain("Screaming Essence of Misery");
            var settings = new ClickItSettings();
            settings.EssenceCorruptNames.UnionWith(special.Take(3));
            settings.EssenceDontCorruptNames.UnionWith(special.Skip(3));
            settings.GetCorruptEssenceNames().Should().NotContain(special);
            settings.EssenceCorruptNames.Should().NotContain(special);
            settings.EssenceDontCorruptNames.Should().NotContain(special);
            SettingsDefaultsService.ResetEssenceCorruptionDefaults(settings);
            settings.EssenceCorruptNames.Should().NotContain(special);
            settings.EssenceDontCorruptNames.Should().NotContain(special);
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
        public void AbyssChestsAndStrongboxes_WithoutMetadataAreNotSelected()
        {
            var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MechanicIds.AbyssChests };
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/Abyss/Example", "Abyssal Trove").Should().BeNull();
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/Abyss/Example", "Abyssal Trove").Should().Be(MechanicIds.BasicChests);
            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(true, true, true, enabled, EntityType.Chest,
                "Metadata/Chests/StrongBoxes/Example", "Abyssal Trove Strongbox").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SelectedEssence_AllowsCorruptionOfMixedEncounter()
        {
            var settings = new ClickItSettings();
            var root = new ElementAdapterStub("Essence encounter");
            root.AddChild(new ElementAdapterStub("Greater Essence of Battle"));
            root.AddChild(new ElementAdapterStub("Perfect Essence of Battle"));
            EssenceService.IsSelectedForCorruption(settings, root).Should().BeTrue();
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
            weapons.Select(type => type.Id).Should().Equal(
                "one-hand-swords", "two-hand-swords", "one-hand-maces", "two-hand-maces",
                "daggers", "spears", "quarterstaves", "talisman-weapons",
                "bows", "crossbows", "traps", "wands", "staves", "sceptres");
            ClickItSettings.TryGetSubtypeDefinitions("jewels", out var jewels).Should().BeFalse();
            jewels.Should().BeEmpty();
            settings.ItemTypeBlacklistSubtypeIds["weapons"].Should().Contain("one-hand-axes");
            settings.ItemTypeBlacklistSubtypeIds["jewels"].Should().Contain("abyss-jewels");
        }

        [DataTestMethod]
        [DataRow("weapons", "one-hand-swords", "Items/Weapons/OneHandWeapons/OneHandSwords/FourOneHandSword12Endgame")]
        [DataRow("weapons", "two-hand-swords", "Items/Weapons/TwoHandWeapons/TwoHandSwords/FourTwoHandSword6")]
        [DataRow("weapons", "one-hand-maces", "Items/Weapons/OneHandWeapons/OneHandMaces/FourOneHandMace1")]
        [DataRow("weapons", "two-hand-maces", "Items/Weapons/TwoHandWeapons/TwoHandMaces/FourTwoHandMace7Endgame")]
        [DataRow("weapons", "daggers", "Items/Weapons/OneHandWeapons/Daggers/FourDagger3")]
        [DataRow("weapons", "spears", "Items/Weapons/OneHandWeapons/OneHandSpears/FourSpear13")]
        [DataRow("weapons", "quarterstaves", "Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff1")]
        [DataRow("weapons", "talisman-weapons", "Items/Weapons/TwoHandWeapons/Talismans/Talisman3Endgame")]
        [DataRow("weapons", "bows", "Items/Weapons/TwoHandWeapons/Bows/FourBow2")]
        [DataRow("weapons", "crossbows", "Items/Weapons/TwoHandWeapons/Crossbows/FourCrossbow1")]
        [DataRow("weapons", "traps", "Items/Weapons/TwoHandWeapons/Traps/FourTrap1")]
        [DataRow("weapons", "wands", "Items/Weapons/OneHandWeapons/Wands/FourWand5")]
        [DataRow("weapons", "staves", "Items/Weapons/TwoHandWeapons/Staves/FourStaff1")]
        [DataRow("weapons", "sceptres", "Items/Weapons/OneHandWeapons/Sceptres/FourSceptre1")]
        [DataRow("armour", "helmets", "Items/Armours/Helmets/FourHelmetDex2")]
        [DataRow("armour", "body-armours", "Items/Armours/BodyArmours/FourBodyStr10Endgame")]
        [DataRow("armour", "gloves", "Items/Armours/Gloves/FourGlovesStr2Endgame")]
        [DataRow("armour", "boots", "Items/Armours/Boots/FourBootsInt2")]
        [DataRow("armour", "tower-shields", "Items/Armours/Shields/FourShieldStr1")]
        [DataRow("armour", "tower-shields", "Items/Armours/Shields/FourShieldStrUnique1")]
        [DataRow("armour", "targes", "Items/Armours/Shields/FourShieldStrDex1")]
        [DataRow("armour", "bucklers", "Items/Armours/Shields/FourShieldDex1")]
        [DataRow("armour", "crest-shields", "Items/Armours/Shields/FourShieldStrInt1")]
        [DataRow("armour", "foci", "Items/Armours/Focii/FourFocus2")]
        [TestCategory("Regression")]
        public void PoE2EquipmentSubtypes_IndependentlyControlMatchingItems(string category, string subtype, string metadata)
        {
            string path = "Metadata/" + metadata;
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            var panel = new ItemTypeFiltersPanelRenderer(settings);
            panel.MoveSubtype(category, subtype, moveToClick: true);

            var (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
            WorldItemMetadataPolicy.AllowsItemByCategory(path, string.Empty, null, string.Empty, click, dontClick, isUnique: false, isPoE2: true)
                .Should().BeTrue();

            panel.MoveSubtype(category, subtype, moveToClick: false);
            (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
            WorldItemMetadataPolicy.AllowsItemByCategory(path, string.Empty, null, string.Empty, click, dontClick, isUnique: false, isPoE2: true)
                .Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff1", "2-plus-whetstones", "1-whetstones")]
        [DataRow("Items/Weapons/TwoHandWeapons/Talismans/Talisman3Endgame", "2-plus-whetstones", "1-whetstones")]
        [DataRow("Items/Weapons/TwoHandWeapons/Traps/FourTrap1", "2-plus-whetstones", "1-whetstones")]
        [DataRow("Items/Weapons/TwoHandWeapons/Staves/FourStaff1", "2-plus-etchers", "1-etchers")]
        [DataRow("Items/Weapons/OneHandWeapons/Wands/FourWand1", "2-plus-etchers", "1-etchers")]
        [DataRow("Items/Weapons/OneHandWeapons/Sceptres/FourSceptre1", "2-plus-etchers", "1-etchers")]
        [DataRow("Items/Armours/Focii/FourFocus2", "2-plus-armourers", "1-armourers")]
        [DataRow("Items/Armours/Shields/FourShieldDex1", "2-plus-armourers", "1-armourers")]
        [DataRow("Items/Flasks/FourFlaskLife1", "2-plus-glassblowers", "1-glassblowers")]
        [DataRow("Items/Flasks/FourCharm1", "2-plus-glassblowers", "1-glassblowers")]
        [TestCategory("Regression")]
        public void SalvageEquipment_UsesIndependentQualityTiers(string metadata, string high, string low)
        {
            string path = "Metadata/" + metadata;
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            var panel = new ItemTypeFiltersPanelRenderer(settings);
            bool Allows(int quality, bool isPoE2 = true)
            {
                var (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
                return WorldItemMetadataPolicy.AllowsItemByCategory(path, "", null, "", click, dontClick, isUnique: false, isPoE2, quality);
            }

            Allows(20).Should().BeFalse();
            panel.MoveSubtype(SalvageEquipment.CategoryId, high, moveToClick: true);
            Allows(9).Should().BeFalse();
            Allows(10).Should().BeTrue();
            Allows(20).Should().BeTrue();
            Allows(20, isPoE2: false).Should().BeFalse();

            panel.MoveSubtype(SalvageEquipment.CategoryId, high, moveToClick: false);
            panel.MoveSubtype(SalvageEquipment.CategoryId, low, moveToClick: true);
            settings = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            Allows(0).Should().BeFalse();
            Allows(1).Should().BeTrue();
            Allows(5).Should().BeTrue();
            Allows(9).Should().BeTrue();
            Allows(10).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SalvageEquipment_DefaultDoesNotBlockOrdinaryEquipment()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeBlacklistIds.Remove("armour");
            settings.ItemTypeWhitelistIds.Add("armour");

            var (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
            ClickItSettings.TryGetSubtypeDefinitions(SalvageEquipment.CategoryId, isPoE2: false, out _).Should().BeFalse();
            dontClick.Should().NotContain(rule => rule.StartsWith("special:salvage-", StringComparison.OrdinalIgnoreCase));
            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/Armours/Gloves/FourGlovesStr1", "", null, "",
                click, dontClick, isUnique: false, isPoE2: true, quality: 15).Should().BeTrue();
            SalvageEquipment.GetRule("Metadata/Items/Gems/Test", 20).Should().BeNull();
            SalvageEquipment.GetRule("Metadata/Items/Rings/Test", 20).Should().BeNull();
        }

        [DataTestMethod]
        [DataRow(true, true)]
        [DataRow(false, true)]
        [DataRow(true, false)]
        [TestCategory("Regression")]
        public void PoE2EquipmentSubtypeMigration_PreservesLegacyColumnChoices(bool click, bool allWeapons)
        {
            var settings = new ClickItSettings();
            (click ? settings.ItemTypeBlacklistIds : settings.ItemTypeWhitelistIds).ExceptWith(["armour", "weapons"]);
            (click ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).UnionWith(["armour", "weapons"]);
            var subtypes = click ? settings.ItemTypeWhitelistSubtypeIds : settings.ItemTypeBlacklistSubtypeIds;
            subtypes["armour"] = new(["shields", "foci"], StringComparer.OrdinalIgnoreCase);
            subtypes["weapons"] = new(["one-hand-maces", "two-hand-maces", "sceptres", "bows", "crossbows", "spears", "wands", "staves", "quarterstaves", "talisman-weapons"], StringComparer.OrdinalIgnoreCase);
            if (!allWeapons)
                subtypes["weapons"].Remove("quarterstaves");

            var legacySettings = JObject.Parse(JsonConvert.SerializeObject(settings));
            legacySettings.Remove(nameof(ClickItSettings.PoE2EquipmentFilterVersion));
            settings = legacySettings.ToObject<ClickItSettings>()!;
            subtypes = click ? settings.ItemTypeWhitelistSubtypeIds : settings.ItemTypeBlacklistSubtypeIds;

            subtypes["armour"].Should().BeEquivalentTo(new[] { "shields", "foci", "tower-shields", "targes", "bucklers", "crest-shields" });
            string[] addedWeapons = ["one-hand-swords", "two-hand-swords", "daggers", "traps"];
            if (allWeapons)
                subtypes["weapons"].Should().Contain(addedWeapons);
            else
                subtypes["weapons"].Should().NotIntersectWith(addedWeapons).And.NotContain("quarterstaves");

            var panel = new ItemTypeFiltersPanelRenderer(settings);
            panel.MoveSubtype("armour", "bucklers", moveToClick: !click);
            panel.MoveSubtype("weapons", "daggers", moveToClick: !click);
            var reloaded = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(reloaded);

            var savedSubtypes = click ? reloaded.ItemTypeWhitelistSubtypeIds : reloaded.ItemTypeBlacklistSubtypeIds;
            savedSubtypes["armour"].Should().NotContain("bucklers").And.Contain("targes");
            savedSubtypes["weapons"].Should().NotContain("daggers").And.Contain("one-hand-maces");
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
