namespace ClickIt.Tests.Features.Labels.Inventory
{
    [TestClass]
    public class InventoryReadModelServiceTests
    {
        [TestMethod]
        [TestCategory("Boundary")]
        public void PurchaseFitDistinguishesUnreadableLayoutFromNoSpace()
        {
            var layout = new InventoryLayoutSnapshot([new(0, 0, 2, 2)], "test", "", true, 1);
            var snapshot = InventorySnapshot.Empty with { HasPrimaryInventory = true, Width = 3, Height = 2, Layout = layout };
            InventoryReadModelService.GetItemFit(snapshot, 1, 2).Status.Should().Be(InventoryFitStatus.Fits);
            InventoryReadModelService.GetItemFit(snapshot, 2, 2).Status.Should().Be(InventoryFitStatus.NoFit);
            InventoryReadModelService.GetItemFit(snapshot with { Layout = layout with { IsReliable = false } }, 1, 1).Status.Should().Be(InventoryFitStatus.LayoutUnreliable);
            InventoryReadModelService.GetItemFit(snapshot with { HasPrimaryInventory = false }, 1, 1).Status.Should().Be(InventoryFitStatus.InventoryUnavailable);
            InventoryReadModelService.GetItemFit(snapshot with { Width = 0 }, 1, 1).Status.Should().Be(InventoryFitStatus.LayoutUnreliable);
            InventoryReadModelService.GetItemFit(snapshot, 0, 1).Status.Should().Be(InventoryFitStatus.ItemSizeUnavailable);
        }

        [TestMethod]
        public void TryBuild_ReturnsLayoutFailureSnapshot_WhenLayoutEntriesCannotBeResolved()
        {
            object primaryInventory = new();
            var service = CreateService(
                tryGetPrimaryServerInventory: _ => (true, primaryInventory),
                tryResolveInventoryCapacity: _ => (true, 60),
                tryResolveInventoryDimensions: _ => (true, 12, 5),
                tryResolveInventoryLayoutEntries: (_, _, _) => (false, Array.Empty<InventoryLayoutEntry>(), "slot-items", "read-failed", false, 0));

            bool success = service.TryBuild(null, out InventorySnapshot snapshot);

            success.Should().BeTrue();
            snapshot.HasPrimaryInventory.Should().BeTrue();
            snapshot.PrimaryInventory.Should().BeSameAs(primaryInventory);
            snapshot.CapacityCells.Should().Be(60);
            snapshot.Layout.Entries.Should().BeEmpty();
            snapshot.FullProbe.HasPrimaryInventory.Should().BeTrue();
            snapshot.FullProbe.Notes.Should().Contain("Unable to resolve inventory layout entries from slot-items");
        }

        [TestMethod]
        public void TryBuild_PrefersInventoryFullFlagProbe_WhenAvailable()
        {
            object primaryInventory = new();
            InventoryLayoutEntry[] entries = [new(1, 1, 1, 1)];
            Entity[] inventoryItems = [(Entity)RuntimeHelpers.GetUninitializedObject(typeof(Entity))];
            int enumerations = 0;
            var service = CreateService(
                tryGetPrimaryServerInventory: _ => (true, primaryInventory),
                tryResolveInventoryCapacity: _ => (true, 60),
                tryResolveInventoryDimensions: _ => (true, 12, 5),
                tryResolveInventoryLayoutEntries: (_, _, _) => (true, entries, "slot-items", "raw:1 parsed:1", true, 1),
                tryReadInventoryFullFlag: _ => (true, true, "IsFull"),
                createInventoryFullFlagProbe: (isFull, source) => new InventoryFullProbe(
                    HasPrimaryInventory: true,
                    UsedFullFlag: true,
                    FullFlagValue: isFull,
                    UsedCellOccupancy: false,
                    CapacityCells: 60,
                    OccupiedCells: 0,
                    InventoryEntityCount: 1,
                    LayoutEntryCount: 1,
                    IsFull: isFull,
                    Source: source,
                    Notes: "from-flag"),
                tryEnumeratePrimaryInventoryItemEntitiesFast: _ => { enumerations++; return (true, inventoryItems); });

            bool success = service.TryBuild(null, out InventorySnapshot snapshot);

            success.Should().BeTrue();
            snapshot.FullProbe.UsedFullFlag.Should().BeTrue();
            snapshot.FullProbe.IsFull.Should().BeTrue();
            snapshot.FullProbe.Source.Should().Be("IsFull");
            snapshot.InventoryItems.Should().HaveCount(1);
            snapshot.OccupiedCells.Should().Be(0);
            service.TryBuild(null, out InventorySnapshot fitSnapshot, includeInventoryItems: false).Should().BeTrue();
            enumerations.Should().Be(1, "fit-only snapshots do not need inventory item entities");
            fitSnapshot.InventoryItems.Should().BeEmpty();
            fitSnapshot.Layout.Should().Be(snapshot.Layout);
            fitSnapshot.FullProbe.Should().Be(snapshot.FullProbe);
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void TryBuild_UsesCellOccupancyProbe_WhenLayoutIsReliable_AndNoFullFlagExists()
        {
            object primaryInventory = new();
            InventoryLayoutEntry[] entries = [new(0, 0, 2, 2), new(2, 0, 1, 1)];
            var service = CreateService(
                tryGetPrimaryServerInventory: _ => (true, primaryInventory),
                tryResolveInventoryCapacity: _ => (true, 60),
                tryResolveInventoryDimensions: _ => (true, 12, 5),
                tryResolveInventoryLayoutEntries: (_, _, _) => (true, entries, "slot-items", "raw:2 parsed:2", true, 2),
                tryReadInventoryFullFlag: _ => (false, false, string.Empty),
                tryResolveOccupiedInventoryCellsFromLayout: (IReadOnlyList<InventoryLayoutEntry> _, int _, int _, out int occupiedCellCount) =>
                {
                    occupiedCellCount = 5;
                    return true;
                },
                isInventoryCellUsageFull: (occupied, capacity) => occupied >= capacity,
                tryEnumeratePrimaryInventoryItemEntitiesFast: _ => (false, Array.Empty<Entity>()));

            bool success = service.TryBuild(null, out InventorySnapshot snapshot);

            success.Should().BeTrue();
            snapshot.Layout.IsReliable.Should().BeTrue();
            snapshot.OccupiedCells.Should().Be(5);
            snapshot.FullProbe.UsedCellOccupancy.Should().BeTrue();
            snapshot.FullProbe.InventoryEntityCount.Should().Be(2);
            snapshot.FullProbe.LayoutEntryCount.Should().Be(2);
            snapshot.FullProbe.IsFull.Should().BeFalse();
            snapshot.FullProbe.Notes.Should().Contain("raw:2 parsed:2");
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void TryBuild_PreservesOccupiedCellFailureSnapshot_WhenLayoutResolverFails()
        {
            object primaryInventory = new();
            var service = CreateService(
                tryGetPrimaryServerInventory: _ => (true, primaryInventory),
                tryResolveInventoryCapacity: _ => (true, 60),
                tryResolveInventoryDimensions: _ => (true, 12, 5),
                tryResolveInventoryLayoutEntries: (_, _, _) => (true, [new InventoryLayoutEntry(0, 0, 1, 1)], "slot-items", "raw:1 parsed:1", true, 1),
                tryReadInventoryFullFlag: _ => (false, false, string.Empty),
                tryResolveOccupiedInventoryCellsFromLayout: (IReadOnlyList<InventoryLayoutEntry> _, int _, int _, out int occupiedCellCount) =>
                {
                    occupiedCellCount = 0;
                    return false;
                });

            bool success = service.TryBuild(null, out InventorySnapshot snapshot);

            success.Should().BeTrue();
            snapshot.HasPrimaryInventory.Should().BeTrue();
            snapshot.PrimaryInventory.Should().BeSameAs(primaryInventory);
            snapshot.Layout.IsReliable.Should().BeTrue();
            snapshot.OccupiedCells.Should().Be(0);
            snapshot.FullProbe.UsedCellOccupancy.Should().BeFalse();
            snapshot.FullProbe.Notes.Should().Be("Unable to resolve occupied cells from slot-items");
        }

        private static InventoryReadModelService CreateService(
            Func<GameController?, (bool Success, object? PrimaryInventory)>? tryGetPrimaryServerInventory = null,
            Func<object, (bool Success, int CapacityCells)>? tryResolveInventoryCapacity = null,
            Func<object, (bool Success, int Width, int Height)>? tryResolveInventoryDimensions = null,
            Func<object, int, int, (bool Success, IReadOnlyList<InventoryLayoutEntry> Entries, string Source, string DebugDetails, bool IsReliable, int RawEntryCount)>? tryResolveInventoryLayoutEntries = null,
            Func<object, (bool Success, bool Full, string Source)>? tryReadInventoryFullFlag = null,
            Func<bool, string, InventoryFullProbe>? createInventoryFullFlagProbe = null,
            InventoryOccupiedCellsResolver? tryResolveOccupiedInventoryCellsFromLayout = null,
            Func<int, int, bool>? isInventoryCellUsageFull = null,
            Func<object, (bool Success, IReadOnlyList<Entity> Entities)>? tryEnumeratePrimaryInventoryItemEntitiesFast = null)
        {
            return new InventoryReadModelService(new InventorySnapshotProviderDependencies(
                TryGetPrimaryServerInventory: tryGetPrimaryServerInventory ?? (_ => (false, null)),
                TryResolveInventoryCapacity: tryResolveInventoryCapacity ?? (_ => (false, 0)),
                TryResolveInventoryDimensions: tryResolveInventoryDimensions ?? (_ => (false, 0, 0)),
                TryResolveInventoryLayoutEntries: tryResolveInventoryLayoutEntries ?? ((_, _, _) => (false, Array.Empty<InventoryLayoutEntry>(), string.Empty, string.Empty, false, 0)),
                TryReadInventoryFullFlag: tryReadInventoryFullFlag ?? (_ => (false, false, string.Empty)),
                CreateInventoryFullFlagProbe: createInventoryFullFlagProbe ?? ((isFull, source) => new InventoryFullProbe(
                    HasPrimaryInventory: true,
                    UsedFullFlag: true,
                    FullFlagValue: isFull,
                    UsedCellOccupancy: false,
                    CapacityCells: 0,
                    OccupiedCells: 0,
                    InventoryEntityCount: 0,
                    LayoutEntryCount: 0,
                    IsFull: isFull,
                    Source: source,
                    Notes: string.Empty)),
                TryResolveOccupiedInventoryCellsFromLayout: tryResolveOccupiedInventoryCellsFromLayout
                    ?? (static (IReadOnlyList<InventoryLayoutEntry> entries, int width, int height, out int occupiedCellCount) =>
                    {
                        occupiedCellCount = 0;
                        return false;
                    }),
                IsInventoryCellUsageFull: isInventoryCellUsageFull ?? ((_, _) => false),
                TryEnumeratePrimaryInventoryItemEntitiesFast: tryEnumeratePrimaryInventoryItemEntitiesFast ?? (_ => (false, Array.Empty<Entity>()))));
        }
    }
}
