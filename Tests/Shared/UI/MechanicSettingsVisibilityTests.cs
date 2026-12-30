namespace ClickIt.Tests.UI
{
    [TestClass]
    public class MechanicSettingsVisibilityTests
    {
        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, false)]
        [DataRow(false, true)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public void ItemsAndStrongboxes_RespectHostEntriesAndEmptySelections(bool isPoE2, bool selected)
        {
            var settings = new ClickItSettings();
            settings.ClickItems.Value = false;
            settings.ItemTypeWhitelistIds.Clear();
            settings.ItemTypeWhitelistSubtypeIds.Clear();
            settings.ItemTypeBlacklistSubtypeIds.Clear();
            settings.StrongboxClickIds.Clear();
            if (selected)
            {
                settings.ItemTypeWhitelistIds.Add(ItemCategoryCatalog.All.Last(category => category.IsAvailable(isPoE2)).Id);
                settings.StrongboxClickIds.Add(ClickItSettings.StrongboxTableEntries.Last(entry => entry.IsAvailable(isPoE2)).Id);
            }

            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, false, "", isPoE2).Should().Be(selected);
            MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, false, "", isPoE2).Should().Be(selected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChestAndStrongboxLabels_OmitRedundantTypeNames()
        {
            var settings = new ClickItSettings();
            foreach (var entry in settings.GetMechanicTableEntries().Where(entry => entry.GroupId == "league-chests"))
                entry.DisplayName.Should().NotMatchRegex(@"(?i)\bchests?\b");
            foreach (var entry in ClickItSettings.StrongboxTableEntries)
            {
                entry.GetDisplayName(false).Should().NotMatchRegex(@"(?i)\bstrongbox(?:es)?\b");
                entry.GetDisplayName(true).Should().NotMatchRegex(@"(?i)\bstrongbox(?:es)?\b");
            }
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void PriorityTable_ShowsOneRowPerGroupedMechanic(bool isPoE2)
        {
            var rows = MechanicPriorityCatalog.Entries.Where(entry => MechanicSettingsVisibility.IsPriorityVisible(entry.Id, isPoE2)).ToArray();
            rows.Count(entry => entry.Id == MechanicIds.UltimatumInitialOverlay).Should().Be(1);
            rows.Count(entry => entry.DisplayName == "Ritual").Should().Be(1);
            rows.Should().NotContain(entry => entry.DisplayName.Contains("Ultimatum ", StringComparison.Ordinal));
            rows.Should().NotContain(entry => entry.DisplayName.StartsWith("Ritual (", StringComparison.Ordinal));
            rows.Any(entry => entry.DisplayName == "Expedition").Should().Be(isPoE2);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void PriorityCatalog_MatchesEveryVisibleMechanicTableRow(bool isPoE2)
        {
            var settings = new ClickItSettings();
            var expected = settings.GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, isPoE2))
                .Select(entry => MechanicPriorityCatalog.GetPriorityGroupId(entry.GroupId ?? entry.Id))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var actual = MechanicPriorityCatalog.Entries
                .Where(entry => MechanicSettingsVisibility.IsPriorityVisible(entry.Id, isPoE2))
                .Select(entry => entry.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            actual.Should().BeEquivalentTo(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PriorityPanel_ShowsAllHostRowsWhenActionsAreDisabled()
        {
            var settings = new ClickItSettings();
            foreach (var entry in settings.GetMechanicTableEntries())
                entry.Node.Value = false;
            _ = settings.GetMechanicPriorityOrder();
            var renderer = new MechanicPriorityTablePanelRenderer(settings);
            var method = typeof(MechanicPriorityTablePanelRenderer).GetMethod("GetVisibleMechanicPriorityRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var rows = ((IEnumerable)method.Invoke(renderer, null)!).Cast<object>()
                .Select(row => (string)row.GetType().GetProperty("MechanicId")!.GetValue(row)!).ToArray();
            var expected = MechanicPriorityCatalog.Entries.Where(entry => MechanicSettingsVisibility.IsPriorityVisible(entry.Id, HostGame.IsPoE2))
                .Select(entry => entry.Id).ToArray();
            rows.Should().BeEquivalentTo(expected);
            rows.Should().Contain(MechanicIds.UltimatumInitialOverlay);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HarvestTargetPolicy_PreventsDisablingLastEnabledTarget()
        {
            var first = new ToggleNode(true);
            var second = new ToggleNode(false);
            MechanicsEmbeddedSettingsPanelRenderer.HarvestTarget[] targets =
            [
                new("first", "First", first, null, 0, 0, false),
                new("second", "Second", second, null, 0, 0, false)
            ];

            MechanicsEmbeddedSettingsPanelRenderer.CanSetHarvestTarget(targets, "first", false).Should().BeFalse();
            MechanicsEmbeddedSettingsPanelRenderer.CanSetHarvestTarget(targets, "second", true).Should().BeTrue();
            second.Value = true;
            MechanicsEmbeddedSettingsPanelRenderer.CanSetHarvestTarget(targets, "first", false).Should().BeTrue();
            first.Value = false;
            MechanicsEmbeddedSettingsPanelRenderer.CanSetHarvestTarget(targets, "second", false).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("items")]
        [DataRow("strongboxes")]
        [DataRow(MechanicIds.Essences)]
        [TestCategory("Regression")]
        public void SharedFilterExpansion_HighlightsBothRowsAndClosesFromEitherSide(string rowId)
        {
            var settings = new ClickItSettings();
            var renderer = new MechanicsTablePanelRenderer(settings, null!);
            var type = typeof(MechanicsTablePanelRenderer);
            var toggle = type.GetMethod("ToggleExpandedMechanicTableRow", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var expanded = type.GetMethod("IsExpandedMechanicTableRow", BindingFlags.Instance | BindingFlags.NonPublic)!;
            const string click = "Click##Mechanics";
            const string dontClick = "DontClick##Mechanics";
            foreach (string source in new[] { click, dontClick })
            {
                string other = source == click ? dontClick : click;
                toggle.Invoke(renderer, [source, rowId]);
                ((bool)expanded.Invoke(renderer, [click, rowId])!).Should().BeTrue();
                ((bool)expanded.Invoke(renderer, [dontClick, rowId])!).Should().BeTrue();
                toggle.Invoke(renderer, [other, rowId]);
                ((bool)expanded.Invoke(renderer, [click, rowId])!).Should().BeFalse();
                ((bool)expanded.Invoke(renderer, [dontClick, rowId])!).Should().BeFalse();
            }
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void OneSidedMechanicGroup_OnlyShowsAnInactiveHeaderOnTheEmptySideWhileExpanded(bool click)
        {
            var settings = new ClickItSettings();
            var group = new MechanicToggleGroupEntry("doors", "Doors");
            var entries = settings.GetMechanicTableEntries().Where(entry => entry.GroupId == group.Id
                && MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToArray();
            ClickItSettings.SetMechanicGroupState(group.Id, entries, click);
            foreach (bool moveToClick in new[] { false, true })
            {
                bool hasActions = ClickItSettings.ShouldRenderMechanicGroup(group, entries, moveToClick, "");
                bool populated = moveToClick != click;
                SettingsUiRenderHelpers.GetExpandableTransferRowState(hasActions, false).Should().Be((populated, populated));
                SettingsUiRenderHelpers.GetExpandableTransferRowState(hasActions, true).Should().Be((true, populated));
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Doors_UsesPlainActionRowsForVisibleDoorTypes()
        {
            var settings = new ClickItSettings();
            var group = new MechanicToggleGroupEntry("doors", "Doors");
            var entries = settings.GetMechanicTableEntries().Where(entry => entry.GroupId == group.Id
                && MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToList();
            var sections = MechanicsTablePanelRenderer.BuildMechanicActionSections(group, entries, "");
            var section = sections.Should().ContainSingle().Which;
            section.Name.Should().BeEmpty();
            section.Entries.Select(entry => entry.DisplayName)
                .Should().Equal(HostGame.IsPoE2 ? ["Abyss", "Conquerors", "Other"] : new[] { "Other", "Alva Temple" });
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void StrongboxesRow_ReflectsVisibleTypesAndTransfersWithoutChangingHiddenTypes(bool isPoE2)
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["regular"], StrongboxDontClickIds = ["large"] };
            string hidden = isPoE2 ? "arcanist" : "arcane";
            settings.StrongboxDontClickIds.Add(hidden);
            MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, false, "", isPoE2).Should().BeTrue();
            MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, true, "", isPoE2).Should().BeTrue();
            MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, true, "unrelated", isPoE2).Should().BeFalse();
            MechanicSettingsVisibility.MoveVisibleStrongboxTypes(settings, true, isPoE2);
            MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, true, "", isPoE2).Should().BeFalse();
            settings.StrongboxDontClickIds.Should().Contain(hidden);
            settings.StrongboxClickIds.Should().Contain("large").And.Contain("regular");
            MechanicSettingsVisibility.MoveVisibleStrongboxTypes(settings, false, isPoE2);
            MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, false, "", isPoE2).Should().BeFalse();
            settings.StrongboxDontClickIds.Should().Contain("regular").And.Contain("large").And.Contain(hidden);
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [TestCategory("Regression")]
        public void ExpandedMechanicGroup_FollowsItsLastActionAcrossColumns(bool initiallyEnabled)
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ExpeditionShatterRemnants);
            var group = new MechanicToggleGroupEntry("expedition", "Expedition");
            string source = initiallyEnabled ? "Click##Mechanics" : "DontClick##Mechanics";
            string destination = initiallyEnabled ? "DontClick##Mechanics" : "Click##Mechanics";
            entry.Node.Value = initiallyEnabled;
            string expanded = SettingsUiRenderHelpers.BuildExpandedRowKey(source, group.Id);
            entry.Node.Value = !initiallyEnabled;
            bool sourceVisible = ClickItSettings.ShouldRenderMechanicGroup(group, [entry], initiallyEnabled == false, "");
            bool destinationVisible = ClickItSettings.ShouldRenderMechanicGroup(group, [entry], initiallyEnabled, "");
            MechanicsTablePanelRenderer.ResolveExpandedGroupMove(expanded, source, group.Id, sourceVisible, destinationVisible)
                .Should().Be(SettingsUiRenderHelpers.BuildExpandedRowKey(destination, group.Id));
            MechanicsTablePanelRenderer.ResolveExpandedGroupMove(expanded, source, group.Id, true, true).Should().BeNull();
            MechanicsTablePanelRenderer.ResolveExpandedGroupMove(expanded, source, group.Id, false, false).Should().BeNull();
            MechanicsTablePanelRenderer.ResolveExpandedGroupMove("another-row", source, group.Id, false, true).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionGroup_ControlsShatteringAndRemnantsIndependently()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ExpeditionShatterRemnants);
            var remnant = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.ExpeditionRemnants);
            var group = new MechanicToggleGroupEntry("expedition", "Expedition");
            entry.DisplayName.Should().Be("Shatter Remnants / Combine Runes");
            entry.GroupId.Should().Be("expedition");
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicGroup(group, [entry], false, "").Should().BeTrue();
            ClickItSettings.SetMechanicGroupState("expedition", [entry], false);
            settings.ClickExpeditionShatterRemnants.Value.Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicGroup(group, [entry], true, "").Should().BeTrue();
            remnant.DisplayName.Should().Be("Remnants");
            MechanicSettingsVisibility.IsVisible(remnant, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(remnant, false).Should().BeFalse();
            remnant.Tooltip.Should().NotBeNullOrWhiteSpace();
            remnant.Node.Value = true;
            var child = MechanicsTablePanelRenderer.GetDependentAction(settings, "expedition", [entry, remnant]);
            child.Should().NotBeNull();
            child!.Label.Should().Be("Most Valuable Remnant Option");
            child.Tooltip.Should().NotBeNullOrWhiteSpace();
            ClickItSettings.SetMechanicGroupState("expedition", [entry, remnant], false);
            remnant.Node.Value.Should().BeFalse();
            settings.ClickExpeditionMostValuableRemnantOption.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MiscellaneousGroup_ControlsIndependentActions()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.StoneAltar);
            var relay = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.PrecursorRelay);
            var beacon = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.PrecursorBeacon);
            var corruptedBeacon = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.CorruptedPrecursorBeacon);
            var vessel = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.VesselOfEstazunti);
            var seal = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.RunicSeal);
            var megalith = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.EzomyteMegalithRocks);
            var rune = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.EzomyteMegalithEmpoweredRune);
            var mirror = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.DeliriumGrandMirror);
            var ballista = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.Ballista);
            var group = new MechanicToggleGroupEntry("miscellaneous", "Miscellaneous");
            entry.DisplayName.Should().Be("Stone Altar");
            entry.GroupId.Should().Be(group.Id);
            entry.DefaultEnabled.Should().BeTrue();
            entry.Node.Value.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(entry, false).Should().BeFalse();
            relay.DisplayName.Should().Be("Precursor Relay");
            relay.Tooltip.Should().Contain("Atlas point");
            relay.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(relay, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(relay, false).Should().BeFalse();
            corruptedBeacon.DisplayName.Should().Be("Corrupted Precursor Beacon");
            corruptedBeacon.GroupId.Should().Be(group.Id);
            corruptedBeacon.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(corruptedBeacon, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(corruptedBeacon, false).Should().BeFalse();
            vessel.DisplayName.Should().Be("Vessel of Estazunti");
            vessel.GroupId.Should().Be(group.Id);
            vessel.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(vessel, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(vessel, false).Should().BeFalse();
            settings.GetMechanicTableEntries().ToList().IndexOf(corruptedBeacon).Should().Be(settings.GetMechanicTableEntries().ToList().IndexOf(beacon) + 1);
            seal.DisplayName.Should().Be("Runic Seal");
            seal.GroupId.Should().Be(group.Id);
            seal.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(seal, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(seal, false).Should().BeFalse();
            megalith.DisplayName.Should().Be("Ezomyte Megalith Rocks");
            megalith.GroupId.Should().Be(group.Id);
            megalith.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(megalith, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(megalith, false).Should().BeFalse();
            rune.DisplayName.Should().Be("Ezomyte Megalith Empowered Rune");
            rune.GroupId.Should().Be(group.Id);
            rune.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(rune, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(rune, false).Should().BeFalse();
            settings.GetMechanicTableEntries().ToList().IndexOf(rune).Should().Be(settings.GetMechanicTableEntries().ToList().IndexOf(megalith) + 1);
            mirror.DisplayName.Should().Be("Delirium Grand Mirror");
            mirror.GroupId.Should().Be(group.Id);
            mirror.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(mirror, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(mirror, false).Should().BeFalse();
            ballista.DisplayName.Should().Be("Ballista");
            ballista.GroupId.Should().Be(group.Id);
            ballista.DefaultEnabled.Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(ballista, true).Should().BeTrue();
            MechanicSettingsVisibility.IsVisible(ballista, false).Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicGroup(group, [entry, relay, seal, megalith, rune, ballista], false, "").Should().BeTrue();
            ClickItSettings.SetMechanicGroupState(group.Id, [entry, relay, beacon, corruptedBeacon, vessel, seal, megalith, rune, mirror, ballista], false);
            settings.ClickStoneAltar.Value.Should().BeFalse();
            settings.ClickPrecursorRelay.Value.Should().BeFalse();
            settings.ClickPrecursorBeacon.Value.Should().BeFalse();
            settings.ClickCorruptedPrecursorBeacon.Value.Should().BeFalse();
            settings.ClickVesselOfEstazunti.Value.Should().BeFalse();
            settings.ClickRunicSeal.Value.Should().BeFalse();
            settings.ClickEzomyteMegalithRocks.Value.Should().BeFalse();
            settings.ClickEzomyteMegalithEmpoweredRune.Value.Should().BeFalse();
            settings.ClickDeliriumGrandMirror.Value.Should().BeFalse();
            settings.ClickBallista.Value.Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicGroup(group, [entry, relay, seal, megalith, rune, ballista], true, "").Should().BeTrue();
        }
        [TestMethod]
        [TestCategory("Settings")]
        public void CampaignStrongboxes_DefaultOnForExistingFiltersAndPreserveSubsequentChanges()
        {
            var settings = new ClickItSettings { StrongboxClickIds = ["regular"], StrongboxDontClickIds = ["large"] };
            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(settings);
            settings.StrongboxClickIds.Should().Contain("campaign-act4").And.Contain("campaign-act6");
            settings.StrongboxDontClickIds.Should().Contain("large");
            settings.StrongboxClickIds.Remove("campaign-act4");
            settings.StrongboxDontClickIds.Add("campaign-act4");
            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(settings);
            settings.StrongboxClickIds.Should().NotContain("campaign-act4");
            settings.StrongboxDontClickIds.Should().Contain("campaign-act4");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxSections_AreHostAwareAndSearchable()
        {
            var settings = new ClickItSettings();
            var renderer = new StrongboxFilterPanelRenderer(settings);
            renderer.GetSharedSections().Should().Equal(HostGame.IsPoE2 ? ["Base", "Abyss", "Campaign"] : ["Base"]);
            settings.UiState.StrongboxSearchFilter = "Campaign";
            renderer.GetSharedSections().Should().Equal(HostGame.IsPoE2 ? ["Campaign"] : []);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ItemAndStrongboxSearch_MatchDisplayMetadataAndIdOrSection()
        {
            ItemCategoryDefinition category = ItemCategoryCatalog.All.First(item => item.IsAvailable(HostGame.IsPoE2));
            MethodInfo itemMatch = typeof(ItemTypeFiltersPanelRenderer).GetMethod("MatchesItemTypeSearch", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (string term in new[] { category.GetDisplayName(HostGame.IsPoE2), category.GetMetadataIdentifiers(HostGame.IsPoE2)[0], category.Id })
                ((bool)itemMatch.Invoke(null, [category, term])!).Should().BeTrue(term);

            ClickItSettings.StrongboxFilterEntry entry = StrongboxFilterPanelRenderer.VisibleEntries[0];
            MethodInfo boxMatch = typeof(StrongboxFilterPanelRenderer).GetMethod("MatchesStrongboxSearch", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (string term in new[] { entry.GetDisplayName(HostGame.IsPoE2), entry.GetMetadataIdentifiers(HostGame.IsPoE2).First(), entry.Section })
                ((bool)boxMatch.Invoke(null, [entry, term])!).Should().BeTrue(term);
        }

        [DataTestMethod]
        [DataRow("Base")]
        [DataRow("Campaign")]
        [DataRow("base")]
        [DataRow("Missing")]
        [TestCategory("Regression")]
        public void StrongboxSectionEntries_PreserveCatalogOrderAndExactSectionMatch(string section)
        {
            var expected = StrongboxFilterPanelRenderer.VisibleEntries.Where(entry => entry.Section == section).ToArray();
            StrongboxFilterPanelRenderer.GetSharedSectionEntries(section).Should().Equal(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChestSections_PreserveGroupOrderFiltersAndColumnSnapshots()
        {
            List<MechanicToggleTableEntry> entries =
            [
                new("first", "Alpha", new ToggleNode(true), Subgroup: "Act 3"),
                new("second", "Beta", new ToggleNode(false), Subgroup: "act 2"),
                new("third", "Gamma", new ToggleNode(false), Subgroup: "ACT 3"),
                new("other", "Other", new ToggleNode(true))
            ];
            var sections = MechanicsTablePanelRenderer.BuildChestSections(entries, "Other Basic Chests", "Basic & Campaign Chests", "", "");
            sections.Select(section => section.Name).Should().Equal("act 2", "Act 3", "Other Basic Chests");
            sections[1].Entries.Select(entry => entry.Id).Should().Equal("first", "third");
            var (click, dontClick) = MechanicsTablePanelRenderer.SplitChestSectionEntries(sections[1].Entries);
            click.Select(entry => entry.Id).Should().Equal("first");
            dontClick.Select(entry => entry.Id).Should().Equal("third");

            entries[0].Node.Value = false;
            click.Should().ContainSingle("the existing column snapshot is kept during a transfer");
            MechanicsTablePanelRenderer.SplitChestSectionEntries(sections[1].Entries).DontClick
                .Select(entry => entry.Id).Should().Equal("first", "third");
            MechanicsTablePanelRenderer.BuildChestSections(entries, "Other Basic Chests", "Basic & Campaign Chests", "act 3", "gamma")
                .Should().ContainSingle().Which.Entries.Select(entry => entry.Id).Should().Equal("third");
            MechanicsTablePanelRenderer.BuildChestSections(entries, "Other Basic Chests", "Basic & Campaign Chests", "missing", "")
                .Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChestSubgroupNames_PreserveOriginalDeduplicationAndOrdering()
        {
            List<MechanicToggleTableEntry> entries =
            [
                new("one", "One", new ToggleNode(true), Subgroup: "Zeta"),
                new("two", "Two", new ToggleNode(true), Subgroup: "act 3"),
                new("three", "Three", new ToggleNode(true), Subgroup: "ACT 3"),
                new("four", "Four", new ToggleNode(true), Subgroup: "  "),
                new("five", "Five", new ToggleNode(true)),
                new("six", "Six", new ToggleNode(true), Subgroup: "Act 2")
            ];
            var method = typeof(MechanicsTablePanelRenderer).GetMethod("GetOrderedSubgroupNames", BindingFlags.Static | BindingFlags.NonPublic)!;

            ((string[])method.Invoke(null, [entries])!).Should().Equal("Act 2", "act 3", "Zeta");
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void ItemsRow_ReflectsVisibleCategoriesAndMovesThemWithoutLosingSubtypeSettings(bool isPoE2)
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            var categories = ItemCategoryCatalog.All.Where(category => category.IsAvailable(isPoE2)).Take(2).ToArray();
            settings.ItemTypeWhitelistIds.Clear();
            settings.ItemTypeBlacklistIds.Clear();
            settings.ItemTypeWhitelistIds.Add(categories[0].Id);
            settings.ItemTypeBlacklistIds.Add(categories[1].Id);
            settings.ItemTypeBlacklistSubtypeIds[categories[1].Id] = new HashSet<string> { "saved-subtype" };
            settings.ClickItems.Value = true;

            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, false, "", isPoE2).Should().BeTrue();
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, true, "", isPoE2).Should().BeTrue();
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, true, "unrelated", isPoE2).Should().BeFalse();
            MechanicSettingsVisibility.MoveVisibleItemCategories(settings, true, isPoE2);
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, true, "", isPoE2).Should().BeFalse();
            settings.ItemTypeWhitelistSubtypeIds[categories[1].Id].Should().Contain("saved-subtype");
            MechanicSettingsVisibility.MoveVisibleItemCategories(settings, false, isPoE2);
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, false, "", isPoE2).Should().BeFalse();
            settings.ItemTypeBlacklistSubtypeIds[categories[1].Id].Should().Contain("saved-subtype");
            settings.ItemTypeBlacklistIds.Remove(categories[0].Id);
            settings.ItemTypeWhitelistIds.Add(categories[0].Id);
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, false, "", isPoE2).Should().BeTrue("enabled categories remain clickable when the item switch is off");
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, true, "", isPoE2).Should().BeTrue();
            MechanicSettingsVisibility.MoveVisibleItemCategories(settings, true, isPoE2);
            settings.ClickItems.Value.Should().BeTrue();
            settings.ItemTypeWhitelistIds.Should().Contain(categories[1].Id);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("items", "Items")]
        [DataRow("strongboxes", "Strongboxes")]
        [DataRow("league-chests", "League Mechanic Chests")]
        [DataRow("basic-chests", "Basic & Campaign Chests")]
        public void SharedFilterVisibility_FollowsMainTableSearch(string rowId, string matchingFilter)
        {
            var entries = new ClickItSettings().GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToArray();
            MechanicsTablePanelRenderer.IsSharedFilterVisible(entries, rowId, matchingFilter).Should().BeTrue();
            MechanicsTablePanelRenderer.IsSharedFilterVisible(entries, rowId, "no matching mechanic xyz").Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(3, 0, 6, 2, true, 3, 1)]
        [DataRow(3, 0, 6, 2, false, 0, 0)]
        [DataRow(-1, 2, 4, 5, true, 2, 2)]
        [DataRow(2, -1, 4, 0, true, 2, 0)]
        [TestCategory("Regression")]
        public void ExpandedItemCategory_KeepsClickedSlotAndReservesSpaceAcrossBothColumns(
            int clickIndex, int dontClickIndex, int clickCount, int dontClickCount, bool anchorClick, int expectedClick, int expectedDontClick)
        {
            ItemTypeFiltersPanelRenderer.GetExpandedSplit(clickIndex, dontClickIndex, clickCount, dontClickCount, anchorClick)
                .Should().Be((expectedClick, expectedDontClick));
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [TestCategory("Regression")]
        public void ExpandedItemCategory_KeepsItsSlotAfterLastSubtypeMoves(bool startsInClick)
        {
            var settings = new ClickItSettings();
            var renderer = new ItemTypeFiltersPanelRenderer(settings);
            const string category = "armour";
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Remove(category);
            settings.ItemTypeBlacklistIds.Remove(category);
            settings.ItemTypeWhitelistSubtypeIds.Remove(category);
            settings.ItemTypeBlacklistSubtypeIds.Remove(category);
            (startsInClick ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).Add(category);
            settings.UiState.ExpandedItemTypeRowKey = $"{(startsInClick ? "Click##ItemType" : "Don't Click##ItemType")}:{category}";
            ClickItSettings.TryGetSubtypeDefinitions(category, out var subtypes).Should().BeTrue();
            var initial = renderer.GetStableExpandedSplit(category, startsInClick ? 3 : 1, startsInClick ? 1 : 3, 7, 7, startsInClick);
            foreach (var subtype in subtypes)
                renderer.MoveSubtype(category, subtype.Id, !startsInClick);
            (startsInClick ? settings.ItemTypeBlacklistIds : settings.ItemTypeWhitelistIds).Should().Contain(category);
            var after = renderer.GetStableExpandedSplit(category, startsInClick ? -1 : 1, startsInClick ? 1 : -1, 6, 7, !startsInClick);
            after.Should().Be(initial);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumGroup_RemainsVisibleWhenLastMemberMovesWhileExpanded()
        {
            var group = new UltimatumModifierGroupEntry("group", "Group", ["First", "Second"]);
            var source = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            UltimatumSettingsPanelRenderer.ShouldRenderUltimatumModifierGroup(group, source, "", true).Should().BeTrue();
            UltimatumSettingsPanelRenderer.ShouldRenderUltimatumModifierGroup(group, source, "First", true).Should().BeTrue();
            UltimatumSettingsPanelRenderer.ShouldRenderUltimatumModifierGroup(group, source, "unmatched", true).Should().BeFalse();
            UltimatumSettingsPanelRenderer.ShouldRenderUltimatumModifierGroup(group, source, "", false).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [TestCategory("Regression")]
        public void ItemsRow_AccountsForMixedSubtypesWhenMovingTheWholeGroup(bool moveToClick)
        {
            const string category = "wombgifts";
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistIds.Clear();
            settings.ItemTypeBlacklistIds.Clear();
            settings.ItemTypeWhitelistSubtypeIds.Clear();
            settings.ItemTypeBlacklistSubtypeIds.Clear();
            settings.ClickItems.Value = moveToClick;
            var target = moveToClick ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds;
            var subtypeSelections = moveToClick ? settings.ItemTypeWhitelistSubtypeIds : settings.ItemTypeBlacklistSubtypeIds;
            target.Add(category);
            ClickItSettings.TryGetSubtypeDefinitions(category, out var definitions).Should().BeTrue();
            subtypeSelections[category] = new(StringComparer.OrdinalIgnoreCase) { definitions[0].Id };

            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, moveToClick, "", HostGame.IsPoE2).Should().BeTrue();
            MechanicSettingsVisibility.MoveVisibleItemCategories(settings, moveToClick, HostGame.IsPoE2);
            MechanicSettingsVisibility.ShouldRenderItemsRow(settings, moveToClick, "", HostGame.IsPoE2).Should().BeFalse();
            subtypeSelections[category].Should().BeEquivalentTo(definitions.Select(subtype => subtype.Id));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SharedFilterVisibility_EnumeratesReadOnlyEntries()
        {
            var entry = new MechanicToggleTableEntry("test-entry", "Test Entry", new ToggleNode(true));
            var entries = new EnumeratorOnlyReadOnlyList<MechanicToggleTableEntry>(entry);

            MechanicsTablePanelRenderer.IsSharedFilterVisible(entries, "test-entry", "test").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MechanicSubgroupEntries_PreserveOrderAndMatchCaseInsensitively()
        {
            List<MechanicToggleTableEntry> entries =
            [
                new("first", "First", new ToggleNode(true), Subgroup: "Delve"),
                new("other", "Other", new ToggleNode(true), Subgroup: "Abyss"),
                new("second", "Second", new ToggleNode(false), Subgroup: "DELVE"),
                new("none", "None", new ToggleNode(true))
            ];
            MethodInfo method = typeof(MechanicsTablePanelRenderer).GetMethod("GetSubgroupEntries", BindingFlags.Static | BindingFlags.NonPublic)!;

            ((MechanicToggleTableEntry[])method.Invoke(null, [entries, "delve"])!).Select(entry => entry.Id)
                .Should().Equal("first", "second");
            ((MechanicToggleTableEntry[])method.Invoke(null, [entries, "missing"])!).Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ResetVisibleChestGroup_PreservesOtherGroupsAndHiddenHostSettings()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries();
            var visible = entries.First(entry => entry.GroupId == "league-chests" && MechanicSettingsVisibility.IsVisible(entry, true));
            var hidden = entries.Single(entry => entry.Id == MechanicIds.LeagueChests);
            var other = entries.Single(entry => entry.Id == MechanicIds.Items);
            visible.Node.Value = !visible.DefaultEnabled;
            hidden.Node.Value = !hidden.DefaultEnabled;
            other.Node.Value = !other.DefaultEnabled;

            MechanicSettingsVisibility.ResetVisibleMechanicGroup(entries, "league-chests", true);

            visible.Node.Value.Should().Be(visible.DefaultEnabled);
            hidden.Node.Value.Should().Be(!hidden.DefaultEnabled);
            other.Node.Value.Should().Be(!other.DefaultEnabled);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpandedBasicChestLayout_PreservesAnchorAndPartitionsBothColumns()
        {
            var basic = new MechanicsTablePanelRenderer.MechanicsLayoutRow("basic-chests", true);
            for (int scenario = 0; scenario < 800; scenario++)
            {
                int clickBefore = scenario % 5;
                int clickAfter = scenario / 5 % 4;
                int dontBefore = scenario / 20 % 5;
                int dontAfter = scenario / 100 % 4;
                bool anchorClick = scenario / 400 == 1;
                var click = Enumerable.Range(0, clickBefore + clickAfter).Select(i => new MechanicsTablePanelRenderer.MechanicsLayoutRow($"click{i}", i % 2 == 0)).ToList();
                var dontClick = Enumerable.Range(0, dontBefore + dontAfter).Select(i => new MechanicsTablePanelRenderer.MechanicsLayoutRow($"dont{i}", i % 2 == 0)).ToList();
                click.Insert(clickBefore, basic);
                dontClick.Insert(dontBefore, basic);
                var (left, right) = MechanicsTablePanelRenderer.PlanSharedMechanicLayout(click, dontClick, anchorClick, basic);
                int slot = anchorClick ? clickBefore : dontBefore;
                var leftRows = click.Where(row => row != basic).ToArray();
                var rightRows = dontClick.Where(row => row != basic).ToArray();
                left.Before.Should().BeEquivalentTo(leftRows.Take(slot));
                left.After.Should().BeEquivalentTo(leftRows.Skip(slot));
                right.Before.Should().BeEquivalentTo(rightRows.Take(slot));
                right.After.Should().BeEquivalentTo(rightRows.Skip(slot));
            }
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [TestCategory("Regression")]
        public void ExpandedGroupLayout_KeepsItsOriginalAnchorWhenTheGroupChangesColumns(bool anchorClick)
        {
            var renderer = new MechanicsTablePanelRenderer(new ClickItSettings(), null!);
            var marker = new MechanicsTablePanelRenderer.MechanicsLayoutRow(MechanicIds.SummoningCircles, true);
            var clickRows = Enumerable.Range(0, 10)
                .Select(i => new MechanicsTablePanelRenderer.MechanicsLayoutRow($"click{i}", false))
                .Append(marker).ToArray();
            var dontClickRows = new[] { new MechanicsTablePanelRenderer.MechanicsLayoutRow("other", false), marker };

            bool initialAnchor = renderer.GetSharedLayoutAnchor(marker.Id, anchorClick);
            bool transferredAnchor = renderer.GetSharedLayoutAnchor(marker.Id, !anchorClick);
            var initial = MechanicsTablePanelRenderer.PlanSharedMechanicLayout(clickRows, dontClickRows, initialAnchor, marker);
            var transferred = MechanicsTablePanelRenderer.PlanSharedMechanicLayout(clickRows, dontClickRows, transferredAnchor, marker);

            transferredAnchor.Should().Be(anchorClick);
            transferred.Click.Before.Should().BeEquivalentTo(initial.Click.Before).And.HaveCount(anchorClick ? 10 : 1);
            transferred.DontClick.Before.Should().BeEquivalentTo(initial.DontClick.Before);
            renderer.GetSharedLayoutAnchor("another-group", false).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpandedGroupLayout_ReanchorsWhenClosedAndReopened()
        {
            var renderer = new MechanicsTablePanelRenderer(new ClickItSettings(), null!);
            var toggle = typeof(MechanicsTablePanelRenderer).GetMethod("ToggleExpandedMechanicTableRow", BindingFlags.Instance | BindingFlags.NonPublic)!;
            const string group = MechanicIds.SummoningCircles;
            toggle.Invoke(renderer, ["Click##Mechanics", group]);
            renderer.GetSharedLayoutAnchor(group, true).Should().BeTrue();
            toggle.Invoke(renderer, ["DontClick##Mechanics", group]);
            toggle.Invoke(renderer, ["DontClick##Mechanics", group]);
            renderer.GetSharedLayoutAnchor(group, false).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(MechanicIds.Items)]
        [DataRow(MechanicIds.Strongboxes)]
        [TestCategory("Regression")]
        public void ExpandedStandaloneFilter_KeepsItsAnchorAfterMovingSides(string rowId)
        {
            var renderer = new MechanicsTablePanelRenderer(new ClickItSettings(), null!);
            renderer.GetSharedLayoutAnchor(rowId, true).Should().BeTrue();
            renderer.GetSharedLayoutAnchor(rowId, false).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BasicChestLayoutRows_FollowSearchAndTransfersAndKeepTheAnchorSlot()
        {
            var settings = new ClickItSettings();
            settings.ClickShrines.Value = true;
            settings.UiState.MechanicsSearchFilter = "Shrines";
            var renderer = new MechanicsTablePanelRenderer(settings, null!);
            var method = typeof(MechanicsTablePanelRenderer).GetMethod("GetMechanicsLayoutRows", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var entries = settings.GetMechanicTableEntries().Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToArray();
            var shrine = new MechanicsTablePanelRenderer.MechanicsLayoutRow(MechanicIds.Shrines, false);
            var basic = new MechanicsTablePanelRenderer.MechanicsLayoutRow("basic-chests", true);
            var click = (List<MechanicsTablePanelRenderer.MechanicsLayoutRow>)method.Invoke(renderer, [entries, false, basic])!;
            var dontClick = (List<MechanicsTablePanelRenderer.MechanicsLayoutRow>)method.Invoke(renderer, [entries, true, basic])!;
            click.Should().Equal(shrine, basic);
            dontClick.Should().Equal(basic);

            settings.ClickShrines.Value = false;
            click = (List<MechanicsTablePanelRenderer.MechanicsLayoutRow>)method.Invoke(renderer, [entries, false, basic])!;
            dontClick = (List<MechanicsTablePanelRenderer.MechanicsLayoutRow>)method.Invoke(renderer, [entries, true, basic])!;
            click.Should().Equal(basic);
            dontClick.Should().Equal(shrine, basic);
        }

        [DataTestMethod]
        [DataRow("basic-chests")]
        [DataRow("doors")]
        [DataRow("heist")]
        [DataRow("delve")]
        [DataRow("harvest")]
        [DataRow("ritual-altars")]
        [TestCategory("Settings")]
        public void MechanicGroupExpansion_IsSharedBetweenColumns(string groupId)
        {
            var settings = new ClickItSettings();
            var renderer = new MechanicsTablePanelRenderer(settings, null!);
            var type = typeof(MechanicsTablePanelRenderer);
            var toggle = type.GetMethod("ToggleExpandedMechanicTableRow", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var expanded = type.GetMethod("IsExpandedMechanicTableRow", BindingFlags.Instance | BindingFlags.NonPublic)!;
            const string click = "Click##Mechanics";
            const string dontClick = "DontClick##Mechanics";
            toggle.Invoke(renderer, [click, groupId]);
            ((bool)expanded.Invoke(renderer, [click, groupId])!).Should().BeTrue();
            ((bool)expanded.Invoke(renderer, [dontClick, groupId])!).Should().BeTrue();
            toggle.Invoke(renderer, [dontClick, groupId]);
            ((bool)expanded.Invoke(renderer, [click, groupId])!).Should().BeFalse();
            ((bool)expanded.Invoke(renderer, [dontClick, groupId])!).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroupTransfers_LeaveDependentAndNonClickSettingsAlone()
        {
            var settings = new ClickItSettings();
            settings.RevealDelveMap.Value = true;
            settings.HarvestRerollTargetMods.Value = true;
            settings.ClickSummoningCircleRunes.Value = true;
            var entries = settings.GetMechanicTableEntries();

            foreach (var group in new[] { "delve", "harvest", MechanicIds.SummoningCircles })
                ClickItSettings.SetMechanicGroupState(group, entries, false);

            settings.RevealDelveMap.Value.Should().BeTrue();
            settings.HarvestRerollTargetMods.Value.Should().BeTrue();
            settings.ClickSummoningCircleRunes.Value.Should().BeTrue();
            settings.ClickSummoningCircles.Value.Should().BeFalse();
            settings.ClickHarvest.Value.Should().BeFalse();
            settings.HarvestBossSeeds.Value.Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(MechanicIds.SummoningCircles)]
        [DataRow(MechanicIds.Fates)]
        [TestCategory("Regression")]
        public void DependentAction_RequiresItsParentAndPreservesItsSavedChoice(string groupId)
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries().Where(entry => entry.GroupId == groupId).ToArray();
            var parent = entries.Single(entry => entry.Id == groupId);
            parent.Node.Value = true;
            var child = MechanicsTablePanelRenderer.GetDependentAction(settings, groupId, entries);
            child.Should().NotBeNull();
            child!.Node.Value = false;
            MechanicsTablePanelRenderer.GetDependentAction(settings, groupId, entries)!.Node.Value.Should().BeFalse();
            parent.Node.Value = false;
            MechanicsTablePanelRenderer.GetDependentAction(settings, groupId, entries).Should().BeNull();
            parent.Node.Value = true;
            MechanicsTablePanelRenderer.GetDependentAction(settings, groupId, entries)!.Node.Value.Should().BeFalse();
            MechanicsTablePanelRenderer.GetDependentAction(settings, groupId, []).Should().BeNull();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("items", false)]
        [DataRow("strongboxes", false)]
        [DataRow("league-chests", false)]
        public void SharedFilterRows_UseHostAppropriateLayout(string rowId, bool poe2Only)
        {
            var settings = new ClickItSettings();
            var renderer = new MechanicsTablePanelRenderer(settings, null!);
            var type = typeof(MechanicsTablePanelRenderer);
            var toggle = type.GetMethod("ToggleExpandedMechanicTableRow", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var sharedRow = type.GetMethod("GetSharedFilterRowId", BindingFlags.Instance | BindingFlags.NonPublic)!;
            toggle.Invoke(renderer, ["Click##Mechanics", rowId]);
            sharedRow.Invoke(renderer, null).Should().Be(poe2Only && !HostGame.IsPoE2 ? null : rowId);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("items", false)]
        [DataRow("strongboxes", false)]
        [DataRow("league-chests", true)]
        public void SharedFilterLayout_AnchorsSelectedRowAndKeepsOverflow(string id, bool isGroup)
        {
            var marker = new MechanicsTablePanelRenderer.MechanicsLayoutRow(id, isGroup);
            var first = new MechanicsTablePanelRenderer.MechanicsLayoutRow("first", false);
            var second = new MechanicsTablePanelRenderer.MechanicsLayoutRow("second", true);
            var third = new MechanicsTablePanelRenderer.MechanicsLayoutRow("third", false);
            var (click, dontClick) = MechanicsTablePanelRenderer.PlanSharedMechanicLayout(
                [first, marker, second], [first, second, third, marker], true, marker);
            click.Before.Should().BeEquivalentTo(new[] { first });
            click.After.Should().BeEquivalentTo(new[] { second });
            dontClick.Before.Should().BeEquivalentTo(new[] { first });
            dontClick.After.Should().BeEquivalentTo(new[] { second, third });
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LeagueChestGroup_SearchMatchesPoe2Subgroup()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToArray();
            var group = new MechanicToggleGroupEntry("league-chests", "League Mechanic Chests");
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "Conquerors").Should().Be(HostGame.IsPoE2);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void DelveChestFallbacks_AppearUnderDelveWithClearLabels()
        {
            var entries = new ClickItSettings().GetMechanicTableEntries();
            foreach (var (id, name) in new[]
            {
                (MechanicIds.DelveFallbackArmour, "Armour (Fallback)"),
                (MechanicIds.DelveFallbackJewellery, "Jewellery (Fallback)"),
                (MechanicIds.DelveFallbackWeapons, "Weapons (Fallback)")
            })
            {
                var entry = entries.Single(item => item.Id == id);
                entry.DisplayName.Should().Be(name);
                entry.Subgroup.Should().Be("Delve");
                entry.IsFallback.Should().BeTrue();
                entry.Tooltip.Should().Contain("remaining Delve").And.Contain("do not match a more specific option");
                MechanicSettingsVisibility.IsVisible(entry, false).Should().BeTrue();
                MechanicSettingsVisibility.IsVisible(entry, true).Should().BeFalse();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LeagueChestGroup_SearchMatchesPoe1DelveSubgroup()
        {
            if (HostGame.IsPoE2)
                return;

            var entries = new ClickItSettings().GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, false)).ToArray();
            var group = new MechanicToggleGroupEntry("league-chests", "League Mechanic Chests");
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "Delve").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void LeagueChestGroup_UsesHostSpecificVisibleEntries()
        {
            var entries = new ClickItSettings().GetMechanicTableEntries().Where(entry => entry.GroupId == "league-chests").ToArray();
            entries.Count(entry => MechanicSettingsVisibility.IsVisible(entry, false)).Should().Be(24);
            entries.Count(entry => MechanicSettingsVisibility.IsVisible(entry, true)).Should().Be(21);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void BasicChestGroup_SearchMatchesActHeadingInPoE2()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToArray();
            var group = new MechanicToggleGroupEntry("basic-chests", "Basic Chests");
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "Act 5").Should().Be(HostGame.IsPoE2);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void SanctumMechanic_UsesHostSpecificTableName()
        {
            var settings = new ClickItSettings();
            var entry = settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.Sanctum);
            entry.DisplayName.Should().Be(HostGame.IsPoE2 ? "Trial of the Sekhemas" : "Sanctum");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void UltimatumGroup_UsesHostSpecificTableName()
        {
            var groups = (MechanicToggleGroupEntry[])typeof(MechanicsTablePanelRenderer)
                .GetField("MechanicToggleGroups", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            groups.Single(group => group.Id == "ultimatum").DisplayName
                .Should().Be(HostGame.IsPoE2 ? "Trial of Chaos" : "Ultimatum");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void VisibleUltimatumActions_HaveTooltips()
        {
            var entries = new ClickItSettings().GetMechanicTableEntries()
                .Where(entry => entry.GroupId == "ultimatum" && MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2));
            entries.Should().OnlyContain(entry => !string.IsNullOrWhiteSpace(entry.Tooltip));
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void MechanicsRenderer_FiltersEntriesForTheCurrentHost()
        {
            var settings = new ClickItSettings();
            var renderer = new MechanicsTablePanelRenderer(settings, null!);
            var method = typeof(MechanicsTablePanelRenderer).GetMethod("GetVisibleEntries", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var entries = (IReadOnlyList<MechanicToggleTableEntry>)method.Invoke(renderer, null)!;

            entries.Should().Equal(settings.GetMechanicTableEntries()
                .Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)));
            method.Invoke(renderer, null).Should().BeSameAs(entries);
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
            foreach (string id in new[] { MechanicIds.Items, MechanicIds.Essences, MechanicIds.Strongboxes })
                ((bool)method.Invoke(null, [id])!).Should().BeTrue(id);
        }

        [DataTestMethod]
        [DataRow("doors", "Doors", 2, 3)]
        [DataRow("heist", "Heist", 4, 0)]
        [DataRow("ritual-altars", "Ritual", 2, 2)]
        [DataRow("settlers", "Settlers", 7, 0)]
        [DataRow("delve", "Delve", 5, 0)]
        [DataRow("harvest", "Harvest", 2, 0)]
        [DataRow("blight", "Blight", 2, 0)]
        [DataRow("betrayal", "Betrayal", 2, 0)]
        [DataRow("simulacrum", "Simulacrum", 1, 2)]
        [DataRow("fates", "Fates", 1, 0)]
        [DataRow("altars", "Altars", 2, 0)]
        [DataRow("ultimatum", "Ultimatum", 3, 5)]
        [DataRow("conquerors", "Conquerors", 0, 2)]
        [DataRow("expedition", "Expedition", 0, 2)]
        [DataRow("miscellaneous", "Miscellaneous", 0, 12)]
        [DataRow(MechanicIds.SummoningCircles, "Summoning Circles", 0, 1)]
        [TestCategory("Regression")]
        public void SharedMechanicActions_PartitionEveryVisibleActionOnce(string id, string name, int poe1, int poe2)
        {
            var settings = new ClickItSettings();
            var group = new MechanicToggleGroupEntry(id, name);
            var visible = settings.GetMechanicTableEntries().Where(entry => MechanicSettingsVisibility.IsVisible(entry, HostGame.IsPoE2)).ToArray();
            var entries = visible.Where(entry => entry.GroupId == id).ToList();
            var sections = MechanicsTablePanelRenderer.BuildMechanicActionSections(group, entries, "");
            var actions = sections.SelectMany(section => section.Entries).ToArray();
            actions.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(entries);
            actions.Should().HaveCount(HostGame.IsPoE2 ? poe2 : poe1);
            MechanicsTablePanelRenderer.IsSharedFilterVisible(visible, id, "").Should().Be(actions.Length > 0);

            for (int i = 0; i < actions.Length; i++)
                actions[i].Node.Value = i % 2 == 0;
            var (click, dontClick) = MechanicsTablePanelRenderer.SplitChestSectionEntries(actions);
            click.Should().Equal(actions.Where(entry => entry.Node.Value));
            dontClick.Should().Equal(actions.Where(entry => !entry.Node.Value));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HarvestTreesAndBossSeedsHaveSeparateOrderedSectionsEvenOnOppositeSides()
        {
            var settings = new ClickItSettings();
            settings.ClickHarvest.Value = false;
            settings.HarvestBossSeeds.Value = true;
            var entries = settings.GetMechanicTableEntries().Where(entry => entry.GroupId == "harvest").Reverse().ToList();
            var group = new MechanicToggleGroupEntry("harvest", "Harvest");
            var sections = MechanicsTablePanelRenderer.BuildMechanicActionSections(group, entries, "");
            sections.Select(section => section.Entries.Single().Id).Should().Equal(MechanicIds.Harvest, MechanicIds.HarvestBossSeeds);
            MechanicsTablePanelRenderer.SplitChestSectionEntries(sections[0].Entries).Click.Should().BeEmpty();
            MechanicsTablePanelRenderer.SplitChestSectionEntries(sections[1].Entries).DontClick.Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SharedMechanicSearch_MatchesSubgroupInBothParentAndActionTable()
        {
            var settings = new ClickItSettings();
            var group = new MechanicToggleGroupEntry("heist", "Heist");
            var entries = settings.GetMechanicTableEntries().Where(entry => entry.GroupId == group.Id).ToList();
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "Chests").Should().BeTrue();
            var sections = MechanicsTablePanelRenderer.BuildMechanicActionSections(group, entries, "Chests");
            sections.Should().ContainSingle().Which.Entries.Select(entry => entry.Id)
                .Should().Equal(MechanicIds.HeistSecureLocker, MechanicIds.HeistSecureRepository);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void MechanicGroups_ShowBothColumnsForMixedActionsAndMoveAllActions()
        {
            var settings = new ClickItSettings();
            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();
            var group = new MechanicToggleGroupEntry("conquerors", "Conquerors");
            settings.ClickConquerorsCorpse.Value = true;
            settings.ClickConquerorsWarProvisions.Value = false;
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "").Should().BeTrue();
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, "").Should().BeTrue();
            ClickItSettings.SetMechanicGroupState(group.Id, entries, false);
            settings.ClickConquerorsCorpse.Value.Should().BeFalse();
            settings.ClickConquerorsWarProvisions.Value.Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "").Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, "").Should().BeTrue();
            ClickItSettings.SetMechanicGroupState(group.Id, entries, true);
            settings.ClickConquerorsCorpse.Value.Should().BeTrue();
            settings.ClickConquerorsWarProvisions.Value.Should().BeTrue();
            ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, "").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void MechanicGroups_ReuseExistingActionSettings()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries();
            entries.Single(x => x.Id == MechanicIds.Betrayal).Node.Should().BeSameAs(settings.ClickBetrayal);
            entries.Single(x => x.Id == MechanicIds.BetrayalCorpseSculpture).Node.Should().BeSameAs(settings.ClickBetrayalCorpseSculpture);
            entries.Single(x => x.Id == MechanicIds.Harvest).Node.Should().BeSameAs(settings.ClickHarvest);
            entries.Single(x => x.Id == MechanicIds.HarvestBossSeeds).Node.Should().BeSameAs(settings.HarvestBossSeeds);
            entries.Single(x => x.Id == MechanicIds.Blight).Node.Should().BeSameAs(settings.ClickBlightPump);
            entries.Single(x => x.Id == MechanicIds.BlightTowers).Node.Should().BeSameAs(settings.ClickBlightTowers);
            entries.Single(x => x.Id == MechanicIds.Simulacrum).Node.Should().BeSameAs(settings.ClickSimulacrum);
            entries.Single(x => x.Id == MechanicIds.SimulacrumEndMirror).Node.Should().BeSameAs(settings.ClickSimulacrumEndMirror);
            entries.Single(x => x.Id == MechanicIds.Fates).Node.Should().BeSameAs(settings.ClickFates);
            settings.ClickConquerors.Value = false;
            settings.ClickConquerorsCorpse.Value = true;
            settings.ClickConquerorsWarProvisions.Value = false;
            entries.Single(x => x.Id == MechanicIds.ConquerorsCorpse).Node.Value.Should().BeTrue();
            entries.Single(x => x.Id == MechanicIds.ConquerorsWarProvisions).Node.Value.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void RedesignedMechanicGroups_ExposeTheCorrectActionsForEachHost()
        {
            var settings = new ClickItSettings();
            var entries = settings.GetMechanicTableEntries();
            var expected = new Dictionary<string, string[]>
            {
                ["betrayal"] = ["Betrayal Encounters", "Corpse Sculpture"],
                ["blight"] = ["Start Encounter", "Build Towers"],
                ["harvest"] = ["Harvest Trees", "Boss Seeds"],
                ["simulacrum"] = ["Start Next Round", "End Mirror"],
                ["fates"] = ["Fate Encounters"],
                ["conquerors"] = ["Search Corpse", "War Provisions"]
            };

            foreach (var pair in expected)
            {
                var groupEntries = entries.Where(x => x.GroupId == pair.Key).ToArray();
                groupEntries.Select(x => x.DisplayName).Should().Equal(pair.Value);
                groupEntries.Where(x => x.Id != MechanicIds.SimulacrumEndMirror).Should().OnlyContain(x => MechanicSettingsVisibility.IsVisible(x, pair.Key == "conquerors"));
                if (pair.Key != "simulacrum")
                    groupEntries.Should().OnlyContain(x => !MechanicSettingsVisibility.IsVisible(x, pair.Key != "conquerors"));
                else
                    groupEntries.Should().OnlyContain(x => MechanicSettingsVisibility.IsVisible(x, true));
                var group = new MechanicToggleGroupEntry(pair.Key, pair.Key);
                ClickItSettings.SetMechanicGroupState(pair.Key, entries, false);
                ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, "").Should().BeTrue();
                ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "").Should().BeFalse();
                ClickItSettings.SetMechanicGroupState(pair.Key, entries, true);
                ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, "").Should().BeFalse();
                ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, "").Should().BeTrue();
            }

            settings.GetMechanicTableEntries().Single(x => x.Id == MechanicIds.Betrayal).DefaultEnabled.Should().BeFalse();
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
            var poe2OnlyIds = new[] { MechanicIds.SimulacrumEndMirror, MechanicIds.SpiresOfDesharSisters, MechanicIds.DesharFallenDekhara, MechanicIds.TitanGrottoSword, MechanicIds.TraitorsPassageBellChest, MechanicIds.VastiriOutskirtsChest, MechanicIds.ManorRampartsBody, MechanicIds.OghamFarmlandsLuteBox, MechanicIds.CemeteryOfTheEternalsSarcophagus, MechanicIds.TombOfTheConsortChest, MechanicIds.GrelwoodRunicSeal, MechanicIds.ShrikeIslandCorpseNest, MechanicIds.ShrikeIslandImpaledKarui, MechanicIds.HeartOfTheTribeChest, MechanicIds.PlazaOfPatronsChest, MechanicIds.TheUndercroftChests, MechanicIds.Ballista, MechanicIds.RunicSeal, MechanicIds.EzomyteMegalithRocks, MechanicIds.EzomyteMegalithEmpoweredRune, MechanicIds.DeliriumGrandMirror, MechanicIds.PrecursorRelay, MechanicIds.PrecursorBeacon, MechanicIds.CorruptedPrecursorBeacon, MechanicIds.VesselOfEstazunti, MechanicIds.TemporalTether, MechanicIds.DraiochtHengestone, MechanicIds.StoneAltar, MechanicIds.SummoningCircles, MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionRemnants, MechanicIds.FaridunWarCache, MechanicIds.ImpaledCorpse, MechanicIds.EffigyChest, MechanicIds.KethChest, MechanicIds.KethLowerChest, MechanicIds.UnrememberedChest, MechanicIds.DesharCorpseChest, MechanicIds.PathOfMourningChests, MechanicIds.SandsweptMarshBasket, MechanicIds.JungleRuinsChests, MechanicIds.VenomCryptsSarcophagi, MechanicIds.VenomCryptsVial, MechanicIds.ChimeralWetlandsChests, MechanicIds.AbyssChests, MechanicIds.AbyssFinalDepthsChests, MechanicIds.AbyssWeaponChests, MechanicIds.AbyssGenericChests, MechanicIds.AbyssArmourChests, MechanicIds.AbyssCurrencyChests, MechanicIds.AbyssJewelleryChests, MechanicIds.AbyssDoors, MechanicIds.TreasuryDoors, MechanicIds.BreachHands, MechanicIds.ExpeditionChests, MechanicIds.ExpeditionBetterCurrencyChests, MechanicIds.ExpeditionCurrencyChests, MechanicIds.ExpeditionUniqueChests, MechanicIds.ExpeditionGenericChests, MechanicIds.ExpeditionOtherChests, MechanicIds.SekhemasCaches, MechanicIds.ConquerorsChests, MechanicIds.ConquerorsSmallChests, MechanicIds.ConquerorsTreasuryChests, MechanicIds.ConquerorsGoldCoffers, MechanicIds.SanctumBasicChests, MechanicIds.ConquerorsSpoilsChests, MechanicIds.VaalBeaconChests, MechanicIds.VaalBeacon, MechanicIds.Conquerors };
            settings.GetMechanicTableEntries().Where(entry => entry.Id != MechanicIds.KedgeBayDeadMansChest && entry.Id != MechanicIds.JourneysEndExplodingChests && entry.Id != MechanicIds.WhakapanuPetrifiedPirate && entry.Id != MechanicIds.SingingCavernsBeckoningClam && entry.Id != MechanicIds.HallsOfTheDeadTotem && entry.Id != MechanicIds.ArastasBells && entry.Id != MechanicIds.ExcavationChest && entry.Id != MechanicIds.OriathHarbourChest && entry.Id != MechanicIds.SlumsOfTheopolisChests && entry.Id != MechanicIds.CisternsChest && entry.Id != MechanicIds.HallowedTombs && entry.Id != MechanicIds.GardensOfCeciliaMazeChests && entry.Id != MechanicIds.FallenEstates && entry.Id != MechanicIds.HighTemplarGemChest && entry.Id != MechanicIds.HighTemplarCurrency && entry.Id != MechanicIds.CradleOfTheNineChests && entry.Id != MechanicIds.ProcessionHall && entry.Id != MechanicIds.NobleTerracesBell && entry.Id != MechanicIds.SquareOfTheSaviour && entry.Id != MechanicIds.LumeriusLoot && entry.Id != MechanicIds.TheBeastLoot && entry.Id != MechanicIds.AbandonedPrisonLever && entry.Id != MechanicIds.AbandonedPrisonRiotArmaments).Should().OnlyContain(entry =>
                MechanicSettingsVisibility.IsVisible(entry, isPoE2: false) == (!poe2OnlyIds.Contains(entry.Id) && entry.Id != MechanicIds.OtherRareBasicChests && entry.Id != MechanicIds.OtherMagicBasicChests && entry.Id != MechanicIds.OtherNormalBasicChests && entry.Id != MechanicIds.IsleOfKinFossil && entry.Id != MechanicIds.IsleOfKinFlayedSailer && entry.Id != MechanicIds.IsleOfKinBeastPen && entry.Id != MechanicIds.IsleOfKinRhoaPen && entry.Id != MechanicIds.SetAblaze && entry.Id != MechanicIds.DrownedCityBarrels && entry.Id != MechanicIds.UtzaalGoldenIdol && entry.Id != MechanicIds.UtzaalGloriousIdol && entry.Id != MechanicIds.AggoratExceptionalIdol && entry.Id != MechanicIds.AggoratElegantIdol && entry.Id != MechanicIds.UtzaalChests && entry.Id != MechanicIds.UltimatumEntrancePedestal && entry.Id != MechanicIds.UltimatumCorruptionTrial && entry.Id != MechanicIds.UltimatumSoulCores && entry.Id != MechanicIds.UltimatumTrialRewards && entry.Id != MechanicIds.UltimatumWaveRewardChest && entry.Id != MechanicIds.ConquerorsCorpse && entry.Id != MechanicIds.ConquerorsWarProvisions));
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Blight, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.KedgeBayDeadMansChest), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.JourneysEndExplodingChests), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.WhakapanuPetrifiedPirate), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.SingingCavernsBeckoningClam), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.HallsOfTheDeadTotem), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.ArastasBells), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.ExcavationChest), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.OriathHarbourChest), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.SlumsOfTheopolisChests), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.CisternsChest), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.HallowedTombs), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.GardensOfCeciliaMazeChests), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.FallenEstates), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.HighTemplarGemChest), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.HighTemplarCurrency), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.CradleOfTheNineChests), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.ProcessionHall), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.NobleTerracesBell), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.SquareOfTheSaviour), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.LumeriusLoot), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.TheBeastLoot), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.AbandonedPrisonLever), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsVisible(settings.GetMechanicTableEntries().Single(entry => entry.Id == MechanicIds.AbandonedPrisonRiotArmaments), isPoE2: false).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.DelveAzuriteOnGround, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Items, isPoE2: true).Should().BeTrue();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Blight, isPoE2: false).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow(MechanicIds.Beyond)]
        [DataRow(MechanicIds.Betrayal)]
        [DataRow(MechanicIds.Harvest)]
        [DataRow(MechanicIds.LegionPillars)]
        [DataRow(MechanicIds.Sentinel)]
        [DataRow(MechanicIds.Fates)]
        [DataRow(MechanicIds.Memories)]
        [DataRow(MechanicIds.LabyrinthTrials)]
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
        [DataRow("salvageable-equipment", false, true)]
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
