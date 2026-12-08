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
    }
}
