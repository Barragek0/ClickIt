namespace ClickIt.Tests.Features.Labels.Classification
{
    [TestClass]
    public class WorldItemMetadataPolicyTests
    {
        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(MechanicIds.Doors, "Metadata/Objects/DoorRandom", false)]
        [DataRow(MechanicIds.Levers, "Metadata/Objects/Switch_Once", false)]
        [DataRow(MechanicIds.HeistDoors, "Metadata/Heist/Door", true)]
        [DataRow(MechanicIds.AlvaTempleDoors, "Metadata/Incursion/Door", true)]
        [DataRow(MechanicIds.AbyssDoors, "Metadata/Abyss/Door", true)]
        [DataRow(MechanicIds.TreasuryDoors, "Metadata/Sanctum/TreasureDoor", true)]
        [DataRow(MechanicIds.BasicChests, "Metadata/Terrain/4_5_1/Objects/PrisonLever", true)]
        [DataRow(MechanicIds.Sanctum, "Metadata/Sanctum/Objects/Lever", true)]
        [DataRow(MechanicIds.StoneAltar, "Metadata/Maps/Augury/Objects/DoorLever", true)]
        [DataRow(MechanicIds.BasicChests, "Metadata/Chests/OrdinaryChest", true)]
        [DataRow(null, "Metadata/Items/Currency/Test", true)]
        public void GroundLabelSnapshots_ExcludeDoorsAndLevers(string? mechanicId, string path, bool retained)
        {
            var cache = new GroundLabelSnapshotCache();
            var snapshot = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                path.ToLowerInvariant(), "Test", false, 142, 242, "Test", LabelMechanicId: mechanicId);

            cache.Observe(1, snapshot);

            cache.TryGet(1, 142, out _).Should().Be(retained);
            cache.TryGetByItemId(1, 42, out _).Should().Be(retained);
            cache.Count(1).Should().Be(retained ? 1 : 0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemSnapshots_PreserveKnownFactsAndRejectOldAreaObservations()
        {
            var cache = new GroundLabelSnapshotCache();
            var observed = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/Test", "Test", true, 142, 242, "Test");
            cache.Observe(1, observed);
            long revision = cache.Revision(1);
            cache.Observe(1, observed with { ObservedAtMs = 123 });
            cache.Revision(1).Should().Be(revision);
            var copy = new GroundLabelSnapshotCache.Snapshot[1];
            cache.CopyTo(1, copy, out long copiedRevision).Should().Be(1);
            copiedRevision.Should().Be(revision);
            cache.Observe(1, observed with { BaseName = "Changed" });
            cache.Revision(1).Should().BeGreaterThan(revision);
            cache.Observe(1, observed);
            cache.TryGetByItemId(1, 42, out var indexed).Should().BeTrue();
            indexed.Should().Be(observed);
            cache.Observe(1, observed with { BaseName = "", IsUnique = null });
            cache.TryGet(1, 142, out var retained).Should().BeTrue();
            retained.Should().Be(observed);

            cache.TryGet(2, 142, out _).Should().BeFalse();
            cache.TryGetByItemId(2, 42, out _).Should().BeFalse();
            cache.Observe(1, observed);
            cache.TryGet(2, 142, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void GroundItemSnapshots_MatchRecreatedLabelOnlyForSameItemPositionAndText()
        {
            var cache = new GroundLabelSnapshotCache();
            var item = new GroundLabelSnapshotCache.Snapshot(6669, new NumericsVector2(1076, 1077),
                "Metadata/Items/Currency/CurrencyRerollRare", "Chaos Orb", false, 100, 200, "Chaos Orb");
            cache.Observe(1, item);
            cache.TryMatchRecreatedLabel(1, 6669, item.Grid, item.LabelText, 101, 201, out var match).Should().BeTrue();
            match.Should().Be(item with { LabelAddress = 101, LabelElementAddress = 201 });
            cache.TryGet(1, 100, out _).Should().BeFalse();
            cache.TryGet(1, 101, out var rebound).Should().BeTrue();
            rebound.Should().Be(match);
            cache.TryGetByItemId(1, 6669, out rebound).Should().BeTrue();
            rebound.Should().Be(match);
            cache.TryMatchRecreatedLabel(1, 6670, item.Grid, item.LabelText, 101, 201, out _).Should().BeFalse();
            cache.TryMatchRecreatedLabel(1, 6669, new NumericsVector2(1077, 1077), item.LabelText, 101, 201, out _).Should().BeFalse();
            cache.TryMatchRecreatedLabel(1, 6669, item.Grid, "Different item", 101, 201, out _).Should().BeFalse();
            cache.TryMatchRecreatedLabel(1, 6669, item.Grid, item.LabelText, 0, 201, out _).Should().BeFalse();
            cache.TryMatchRecreatedLabel(2, 6669, item.Grid, item.LabelText, 101, 201, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemSnapshots_RebindingReusedAddressRemovesPreviousIdentity()
        {
            var cache = new GroundLabelSnapshotCache();
            var item = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/Test", "Test", true, 100, 200, "Test");
            cache.Observe(1, item);
            cache.Observe(1, item with { ItemId = 2, LabelAddress = 101, LabelElementAddress = 201 });

            cache.TryMatchRecreatedLabel(1, 1, item.Grid, item.LabelText, 101, 202, out var rebound).Should().BeTrue();
            cache.Count(1).Should().Be(1);
            cache.TryGetByItemId(1, 2, out _).Should().BeFalse();
            cache.TryGetByItemId(1, 1, out var current).Should().BeTrue();
            current.Should().Be(rebound);
            cache.TryGet(1, 100, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void GroundItemSnapshots_BoundStorageAndDoNotMergeDifferentMetadata()
        {
            var cache = new GroundLabelSnapshotCache();
            var first = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(1, 2),
                "Metadata/Items/First", "First", true, 1, 10, "First");
            cache.Observe(1, first);
            cache.Observe(1, first with { Metadata = "Metadata/Items/Replacement", BaseName = "", IsUnique = null });
            cache.TryGet(1, 1, out var replacement).Should().BeTrue();
            replacement.BaseName.Should().BeEmpty();
            replacement.IsUnique.Should().BeNull();

            for (int id = 2; id <= 16_385; id++)
                cache.Observe(1, first with { ItemId = id, LabelAddress = id });
            cache.TryGet(1, 1, out _).Should().BeFalse();
            cache.TryGetByItemId(1, 1, out _).Should().BeFalse();
            cache.TryGet(1, 16_385, out _).Should().BeTrue();
            cache.GetRecentForDiagnostics(1, 2).Select(item => item.ItemId).Should().Equal(16_385, 16_384);
            cache.GetRecentForDiagnostics(2, 2).Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void GroundLabelSnapshots_RecycleIdentityCapacityAndRejectEvictedObservations()
        {
            var hub = new EntityEventHub();
            var cache = new GroundLabelSnapshotCache(hub);
            int area = hub.AreaRevision;
            var first = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(1, 2),
                "Metadata/Items/Currency/Test", "Original", true, 1, 10, "Test");
            cache.Observe(area, first, hub.BeginGroundLabelObservation(1));
            var staleObservation = hub.BeginGroundLabelObservation(1);

            for (int id = 2; id <= GroundLabelSnapshotCache.MaxEntries + 10_000; id++)
                cache.Observe(area, first with { ItemId = id, LabelAddress = id }, hub.BeginGroundLabelObservation(id));

            cache.Count(area).Should().Be(GroundLabelSnapshotCache.MaxEntries);
            hub.GetGroundLabelGeneration(1).Should().BeNull();
            hub.GetGroundLabelGeneration(10_000).Should().BeNull();
            cache.Observe(area, first, staleObservation);
            cache.TryGetByItemId(area, 1, out _).Should().BeFalse();

            cache.Observe(area, first with { BaseName = "New" }, hub.BeginGroundLabelObservation(1));
            cache.TryGetByItemId(area, 1, out var replacement).Should().BeTrue();
            replacement.Generation.Should().BeGreaterThan(staleObservation.Generation!.Value);
            cache.Observe(area, first, staleObservation);
            cache.TryGetByItemId(area, 1, out replacement).Should().BeTrue();
            replacement.BaseName.Should().Be("New");

            long otherId = GroundLabelSnapshotCache.MaxEntries + 10_001L;
            cache.Observe(area, first with { ItemId = otherId }, hub.BeginGroundLabelObservation(otherId));
            hub.GetGroundLabelGeneration(1).Should().BeNull();
            hub.GetGroundLabelGeneration(otherId).Should().HaveValue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemSnapshots_RecreatedLabelsDoNotConsumeAdditionalCapacity()
        {
            var cache = new GroundLabelSnapshotCache();
            var item = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/Test", "Test", true, 1, 2, "Test");
            for (int id = 1; id <= 10_000; id++)
                cache.Observe(1, item with { ItemId = id, LabelAddress = id });

            for (int label = 10_001; label <= 30_000; label++)
                cache.Observe(1, item with { LabelAddress = label, BaseName = "", IsUnique = null });

            cache.Count(1).Should().Be(10_000);
            cache.TryGet(1, 1, out _).Should().BeFalse();
            cache.TryGetByItemId(1, 10_000, out _).Should().BeTrue();
            cache.TryGetByItemId(1, 1, out var retained).Should().BeTrue();
            retained.LabelAddress.Should().Be(30_000);
            retained.BaseName.Should().Be("Test");
            retained.IsUnique.Should().BeTrue();
            cache.GetRecentForDiagnostics(1, 2).Should().HaveCount(2);
            cache.Observe(1, item with { LabelAddress = 30_001, Grid = new NumericsVector2(99, 99), BaseName = "", IsUnique = null });
            cache.TryGetByItemId(1, 1, out retained).Should().BeTrue();
            retained.BaseName.Should().BeEmpty();
            retained.IsUnique.Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemSnapshots_DoNotCarryFactsAcrossReusedLabelIdentity()
        {
            var cache = new GroundLabelSnapshotCache();
            var first = new GroundLabelSnapshotCache.Snapshot(1, new NumericsVector2(3, 4),
                "Metadata/Items/Currency/Test", "Old name", true, 100, 200, "Old label");
            cache.Observe(1, first);

            cache.Observe(1, first with { ItemId = 2, BaseName = "", IsUnique = null });
            cache.TryGetByItemId(1, 1, out _).Should().BeFalse();
            cache.TryGetByItemId(1, 2, out _).Should().BeTrue();
            cache.TryGet(1, 100, out var replacement).Should().BeTrue();
            replacement.BaseName.Should().BeEmpty();
            replacement.IsUnique.Should().BeNull();

            cache.Observe(1, first with { LabelElementAddress = 201, BaseName = "", IsUnique = null });
            cache.TryGet(1, 100, out replacement).Should().BeTrue();
            replacement.BaseName.Should().BeEmpty();
            replacement.IsUnique.Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UniqueSelection_EnumeratesReadOnlyFilterLists()
        {
            var allow = new EnumeratorOnlyReadOnlyList<string>("SPECIAL:UNIQUE-ITEMS");
            var block = new EnumeratorOnlyReadOnlyList<string>();

            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/Armours/Gloves/Gloves1", "", null, "", allow, block, true, true)
                .Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void QuestSelection_EnumeratesReadOnlyFilterLists()
        {
            var allow = new EnumeratorOnlyReadOnlyList<string>("items/questitems");
            var block = new EnumeratorOnlyReadOnlyList<string>("ITEMS/QUESTITEMS");

            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/QuestItems/Test", "", null, "", allow, block, false, true)
                .Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UniqueSpecialCategory_EnumeratesReadOnlyWhitelist()
        {
            var allow = new EnumeratorOnlyReadOnlyList<string>("Items/Maps/MapKey");
            var block = new EnumeratorOnlyReadOnlyList<string>("special:unique-items");

            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/Maps/MapKeyTier1", "", null, "", allow, block, true, true)
                .Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UniqueSelection_MatchesSpecialIdentifierIgnoringCase()
        {
            const string path = "Metadata/Items/Armours/Gloves/Gloves1";
            WorldItemMetadataPolicy.AllowsItemByCategory(path, "", null, "", ["SPECIAL:UNIQUE-ITEMS"], [], true, true)
                .Should().BeTrue();
            WorldItemMetadataPolicy.AllowsItemByCategory(path, "", null, "", [], ["SPECIAL:UNIQUE-ITEMS"], true, true)
                .Should().BeFalse();
        }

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
        [TestCategory("Regression")]
        [DataRow(true)]
        [DataRow(false)]
        public void QuestSelection_UsesCaseInsensitiveRulesAndBlockWins(bool blocked)
        {
            string[] allow = ["items/questitems"];
            string[] block = blocked ? ["ITEMS/QUESTITEMS"] : [];
            WorldItemMetadataPolicy.AllowsItemByCategory("Metadata/Items/QuestItems/Test", "", null, "", allow, block, false, true)
                .Should().Be(!blocked);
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
