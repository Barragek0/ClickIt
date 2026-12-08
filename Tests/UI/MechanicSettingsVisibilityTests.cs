namespace ClickIt.Tests.UI
{
    [TestClass]
    public class MechanicSettingsVisibilityTests
    {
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
            settings.GetMechanicTableEntries().Should().OnlyContain(entry => MechanicSettingsVisibility.IsVisible(entry, isPoE2: false));
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Blight, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.DelveAzuriteOnGround, isPoE2: true).Should().BeFalse();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Items, isPoE2: true).Should().BeTrue();
            MechanicSettingsVisibility.IsPriorityVisible(MechanicIds.Blight, isPoE2: false).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow(MechanicIds.Betrayal)]
        [DataRow(MechanicIds.Harvest)]
        [DataRow(MechanicIds.LegionPillars)]
        [DataRow(MechanicIds.Sentinel)]
        [DataRow(MechanicIds.Fates)]
        [DataRow(MechanicIds.Memories)]
        [DataRow(MechanicIds.LabyrinthTrials)]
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
        [DataRow("diviner", false)]
        [DataRow("operative", false)]
        [DataRow("regular", true)]
        [DataRow("cartographer", true)]
        public void StrongboxTypes_RespectGameAvailability(string id, bool visibleInPoE2)
        {
            MechanicSettingsVisibility.IsStrongboxTypeVisible(id, isPoE2: true).Should().Be(visibleInPoE2);
            MechanicSettingsVisibility.IsStrongboxTypeVisible(id, isPoE2: false).Should().BeTrue();
        }
    }
}
