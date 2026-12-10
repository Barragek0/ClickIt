namespace ClickIt.Tests.Features.Labels.Classification
{
    [TestClass]
    public class WorldItemMetadataPolicyTests
    {
        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, true, false, true)]
        [DataRow(true, false, true, false)]
        [DataRow(false, true, false, true)]
        [DataRow(false, false, true, false)]
        public void UniqueEquipment_UsesUniqueSelectionBeforeBaseCategory(bool poe2, bool uniqueAllowed, bool uniqueBlocked, bool expected)
        {
            string[] allow = uniqueAllowed ? ["special:unique-items"] : [];
            string[] block = uniqueBlocked ? ["special:unique-items", "Items/Armours/"] : ["Items/Armours/"];
            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/Armours/Gloves/Gloves1", "", null, "", allow, block, true, poe2)
                .Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, false, true)]
        [DataRow(false, true, true)]
        [DataRow(false, false, false)]
        public void UniqueWaystone_EitherSelectionCanAllowIt(bool uniqueAllowed, bool waystoneAllowed, bool expected)
        {
            string[] allow = [.. (uniqueAllowed ? new[] { "special:unique-items" } : []), .. (waystoneAllowed ? new[] { "Items/Maps/MapKey" } : [])];
            string[] block = [.. (!uniqueAllowed ? new[] { "special:unique-items" } : []), .. (!waystoneAllowed ? new[] { "Items/Maps/MapKey" } : [])];
            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/Maps/MapKeyTier1", "", null, "", allow, block, true, true)
                .Should().Be(expected);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, true)]
        [DataRow(false, false)]
        public void QuestSelection_TakesPriorityOverUniqueAndOtherCategories(bool questAllowed, bool expected)
        {
            string[] allow = questAllowed ? ["Items/QuestItems", "special:unique-items"] : ["special:unique-items"];
            string[] block = questAllowed ? ["Items/Currency/"] : ["Items/QuestItems"];
            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/QuestItems/Test", "", null, "", allow, block, true, true)
                .Should().Be(expected);
        }

        [DataTestMethod]
        [DataRow("Metadata/MiscellaneousObjects/WorldItem", "Metadata/Items/Currency/CurrencyModValues", "Metadata/Items/Currency/CurrencyModValues")]
        [DataRow("Metadata/Items/Currency/CurrencyModValues", "Metadata/Items/Currency/Alternate", "Metadata/Items/Currency/CurrencyModValues")]
        [DataRow("", "Metadata/Items/Currency/CurrencyModValues", "Metadata/Items/Currency/CurrencyModValues")]
        [DataRow("Metadata/Items/Currency/CurrencyModValues", "", "Metadata/Items/Currency/CurrencyModValues")]
        [DataRow("", "", "")]
        public void SelectBestWorldItemMetadataPath_ReturnsExpectedPath(string resolvedMetadata, string componentMetadata, string expected)
        {
            string result = WorldItemMetadataPolicy.SelectBestWorldItemMetadataPath(resolvedMetadata, componentMetadata);

            result.Should().Be(expected);
        }

        [TestMethod]
        public void GetWorldItemMetadataPath_ReturnsEmpty_WhenItemIsNull()
        {
            var policy = new WorldItemMetadataPolicy();

            string result = policy.GetWorldItemMetadataPath(null!);

            result.Should().BeEmpty();
        }

        [TestMethod]
        public void GetWorldItemBaseName_ReturnsEmpty_WhenItemIsNull()
        {
            var policy = new WorldItemMetadataPolicy();

            string result = policy.GetWorldItemBaseName(null!);

            result.Should().BeEmpty();
        }

        [TestMethod]
        public void ShouldAllowWorldItemByMetadata_UsesInventoryDelegate_WhenFiltersPass()
        {
            var policy = new WorldItemMetadataPolicy();
            var settings = new ClickSettings
            {
                ItemTypeWhitelistMetadata = [],
                ItemTypeBlacklistMetadata = []
            };

            Entity? capturedItem = null;
            GameController? capturedController = null;
            bool delegateCalled = false;

            bool result = policy.ShouldAllowWorldItemByMetadata(
                settings,
                item: null!,
                gameController: null,
                label: null,
                shouldAllowWhenInventoryFull: (item, gameController) =>
                {
                    delegateCalled = true;
                    capturedItem = item;
                    capturedController = gameController;
                    return true;
                });

            result.Should().BeTrue();
            delegateCalled.Should().BeTrue();
            capturedItem.Should().BeNull();
            capturedController.Should().BeNull();
        }

        [TestMethod]
        public void ShouldAllowWorldItemByMetadata_ReturnsFalse_WithoutCallingDelegate_WhenWhitelistRejects()
        {
            var policy = new WorldItemMetadataPolicy();
            var settings = new ClickSettings
            {
                ItemTypeWhitelistMetadata = ["Items/Currency/"],
                ItemTypeBlacklistMetadata = []
            };

            bool delegateCalled = false;

            bool result = policy.ShouldAllowWorldItemByMetadata(
                settings,
                item: null!,
                gameController: ExileCoreOpaqueFactory.CreateOpaqueGameController(),
                label: ExileCoreOpaqueFactory.CreateOpaqueLabel(),
                shouldAllowWhenInventoryFull: (_, _) =>
                {
                    delegateCalled = true;
                    return true;
                });

            result.Should().BeFalse();
            delegateCalled.Should().BeFalse();
        }
    }
}