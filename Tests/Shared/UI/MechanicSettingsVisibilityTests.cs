namespace ClickIt.Tests.UI
{
    [TestClass]
    public class MechanicSettingsVisibilityTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void SanctumMechanic_UsesHostSpecificTableName()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.Sanctum);
            entry.DisplayName.Should().Be(HostGame.IsPoE2 ? "Sekhemas" : "Sanctum");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void MechanicsRenderer_FiltersEntriesForTheCurrentHost()
        {
            var settings = new ClickItSettings();
            var renderer = new MechanicsTablePanelRenderer(settings, null!);
            var method = typeof(MechanicsTablePanelRenderer).GetMethod("GetVisibleEntries", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var entries = (IReadOnlyList<MechanicToggleTableEntry>)method.Invoke(renderer, null)!;

            entries.Should().BeEquivalentTo(settings.GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)));
            entries.Any(entry => entry.Id == MechanicIds.AbyssChests).Should().Be(HostGame.IsPoE2);
            settings.GetMechanicTableEntries().Should().Contain(entry => entry.Id == MechanicIds.AbyssChests);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void StrongboxRenderer_FiltersEntriesForTheCurrentHost()
        {
            StrongboxFilterPanelRenderer.VisibleEntries.Should().BeEquivalentTo(
                ClickItSettings.StrongboxTableEntries.Where(entry => entry.IsAvailable(HostGame.IsPoE2)));
            StrongboxFilterPanelRenderer.VisibleEntries.Any(entry => entry.Id == "researcher").Should().Be(HostGame.IsPoE2);
            StrongboxFilterPanelRenderer.VisibleEntries.Any(entry => entry.Id == "arcanist").Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ResetStrongboxFilters_PreservesHiddenSelections()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(settings);
            string hidden = HostGame.IsPoE2 ? "arcanist" : "researcher";
            settings.StrongboxDontClickIds.Remove(hidden);
            settings.StrongboxClickIds.Add(hidden);
            settings.StrongboxClickIds.Remove("large");
            settings.StrongboxDontClickIds.Add("large");

            MechanicSettingsVisibility.ResetVisibleStrongboxTypes(settings);

            settings.StrongboxClickIds.Should().Contain(hidden).And.Contain("large");
            settings.StrongboxDontClickIds.Should().NotContain(hidden).And.NotContain("large");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void CommonMechanics_KeepTheirSubmenus()
        {
            var method = typeof(MechanicsTablePanelRenderer).GetMethod("HasMechanicEntrySubmenu", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (string id in new[] { MechanicIds.Items, MechanicIds.Essences, MechanicIds.Strongboxes, MechanicIds.Simulacrum, MechanicIds.Conquerors })
                ((bool)method.Invoke(null, [id])!).Should().BeTrue(id);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE2_HidesUnavailableMechanicRowsWithoutChangingSavedNodes()
        {
            var settings = new ClickItSettings();
            IReadOnlyList<MechanicToggleTableEntry> all = settings.GetMechanicTableEntries();
            MechanicToggleTableEntry blight = all.Single(entry => entry.Id == MechanicIds.Blight);
            MechanicToggleTableEntry delve = all.First(entry => entry.GroupId == "delve");
            MechanicToggleTableEntry delveChest = all.First(entry => entry.GroupId == "league-chests" && entry.Subgroup == "Delve");
            MechanicToggleTableEntry items = all.Single(entry => entry.Id == MechanicIds.Items);
            blight.Node.Value = true;
            delve.Node.Value = false;
            delveChest.Node.Value = true;

            MechanicSettingsVisibility.IsVisible(blight, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(delve, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(delveChest, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(items, isPoE2: true).Should().BeTrue();
            all.Should().Contain(blight).And.Contain(delve).And.Contain(delveChest);
            blight.Node.Value.Should().BeTrue();
            delve.Node.Value.Should().BeFalse();
            delveChest.Node.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PoE1_RetainsAllRows_AndPoE2HidesUnavailablePriorityRows()
        {
            var settings = new ClickItSettings();
            var poe2OnlyIds = new[] { MechanicIds.FaridunWarCache, MechanicIds.ImpaledCorpse, MechanicIds.EffigyChest, MechanicIds.KethChest, MechanicIds.KethLowerChest, MechanicIds.UnrememberedChest, MechanicIds.DesharCorpseChest, MechanicIds.PathOfMourningChests, MechanicIds.SandsweptMarshBasket, MechanicIds.JungleRuinsChests, MechanicIds.VenomCryptsSarcophagi, MechanicIds.VenomCryptsVial, MechanicIds.ChimeralWetlandsChests, MechanicIds.AbyssChests, MechanicIds.AbyssFinalDepthsChests, MechanicIds.AbyssWeaponChests, MechanicIds.AbyssGenericChests, MechanicIds.AbyssArmourChests, MechanicIds.AbyssCurrencyChests, MechanicIds.AbyssJewelleryChests, MechanicIds.AbyssDoors, MechanicIds.TreasuryDoors, MechanicIds.BreachHands, MechanicIds.ExpeditionChests, MechanicIds.ExpeditionBetterCurrencyChests, MechanicIds.ExpeditionCurrencyChests, MechanicIds.ExpeditionUniqueChests, MechanicIds.ExpeditionGenericChests, MechanicIds.ExpeditionOtherChests, MechanicIds.SekhemasCaches, MechanicIds.ConquerorsChests, MechanicIds.ConquerorsSmallChests, MechanicIds.ConquerorsTreasuryChests, MechanicIds.SanctumBasicChests, MechanicIds.ConquerorsSpoilsChests, MechanicIds.VaalBeaconChests, MechanicIds.VaalBeacon, MechanicIds.Conquerors };
            settings.GetMechanicTableEntries().Should().OnlyContain(entry =>
                MechanicSettingsVisibility.IsVisible(entry, isPoE2: false) == (!poe2OnlyIds.Contains(entry.Id) && entry.Id != MechanicIds.SetAblaze));
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Blight, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.DelveAzuriteOnGround, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Items, isPoE2: true).Should().BeTrue();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Blight, isPoE2: false).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow(MechanicIds.Simulacrum)]
        [DataRow(MechanicIds.Beyond)]
        [DataRow(MechanicIds.Betrayal)]
        [DataRow(MechanicIds.Harvest)]
        [DataRow(MechanicIds.LegionPillars)]
        [DataRow(MechanicIds.Sentinel)]
        [DataRow(MechanicIds.Fates)]
        [DataRow(MechanicIds.Memories)]
        [DataRow(MechanicIds.LabyrinthTrials)]
        [DataRow(MechanicIds.UltimatumInitialOverlay)]
        [DataRow(MechanicIds.UltimatumWindow)]
        [DataRow(MechanicIds.UltimatumCursedCurrency)]
        [DataRow(MechanicIds.AlvaTempleDoors)]
        [DataRow(MechanicIds.AltarsSearingExarch)]
        [DataRow(MechanicIds.SettlersVerisium)]
        public void PoE1OnlyMechanics_AreHiddenFromBothTablesInPoE2(string id)
        {
            var settings = new ClickItSettings();
            MechanicToggleTableEntry entry = settings.GetMechanicTableEntries().Single(row => row.Id == id);
            MechanicSettingsVisibility.IsVisible(entry, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(id, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(entry, isPoE2: false).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow("divination-cards", false)]
        [DataRow("resonators", false)]
        [DataRow("heist-contracts", false)]
        [DataRow("expedition-logbooks", true)]
        [DataRow("omens", true)]
        [DataRow("currency", true)]
        public void ItemCategories_RespectGameAvailability(string id, bool visibleInPoE2)
        {
            MechanicSettingsVisibility.IsItemCategoryVisible(id, isPoE2: true).Should().Be(visibleInPoE2);
            MechanicSettingsVisibility.IsItemCategoryVisible(id, isPoE2: false).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow("maps", true, false)]
        [DataRow("waystones", false, true)]
        [DataRow("runes", false, true)]
        [DataRow("soul-cores", false, true)]
        [DataRow("tablets", false, true)]
        [DataRow("wombgifts", true, true)]
        [DataRow("stone-of-passage", true, false)]
        public void ItemCategories_UseCatalogAvailabilityForBothGames(string id, bool poe1, bool poe2)
        {
            MechanicSettingsVisibility.IsItemCategoryVisible(id, isPoE2: false).Should().Be(poe1);
            MechanicSettingsVisibility.IsItemCategoryVisible(id, isPoE2: true).Should().Be(poe2);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ResetItemFilters_PreservesSelectionsForTheOtherGame()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            string hidden = HostGame.IsPoE2 ? "maps" : "waystones";
            settings.ItemTypeWhitelistIds.Remove(hidden);
            settings.ItemTypeBlacklistIds.Add(hidden);
            settings.ItemTypeWhitelistIds.Remove("currency");
            settings.ItemTypeBlacklistIds.Add("currency");

            MechanicSettingsVisibility.ResetVisibleItemCategories(settings);

            settings.ItemTypeBlacklistIds.Should().Contain(hidden).And.NotContain("currency");
            settings.ItemTypeWhitelistIds.Should().Contain("currency").And.NotContain(hidden);
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow("diviner", false)]
        [DataRow("operative", false)]
        [DataRow("regular", true)]
        [DataRow("cartographer", true)]
        [DataRow("large", true)]
        public void StrongboxTypes_RespectGameAvailability(string id, bool visibleInPoE2)
        {
            MechanicSettingsVisibility.IsStrongboxTypeVisible(id, isPoE2: true).Should().Be(visibleInPoE2);
            MechanicSettingsVisibility.IsStrongboxTypeVisible(id, isPoE2: false).Should().BeTrue();
        }
    }
}
