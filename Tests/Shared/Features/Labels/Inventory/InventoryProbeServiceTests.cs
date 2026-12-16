namespace ClickIt.Tests.Features.Labels.Inventory
{
    [TestClass]
    public class InventoryProbeServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void WarmForFirstUse_DoesNotRetainStartupInventoryDecisionOrLayout()
        {
            int reads = 0;
            object inventory = new();
            var layout = new InventoryLayoutCache(cacheWindowMs: 10000);
            var service = new InventoryProbeService(new InventoryProbeServiceDependencies(
                CacheWindowMs: 10000,
                DebugTrailCapacity: 8,
                TryBuildInventorySnapshot: _ =>
                {
                    reads++;
                    layout.Set(inventory, Environment.TickCount64, 12, 5, InventoryLayoutSnapshot.Empty);
                    return (true, InventorySnapshot.Empty with { HasPrimaryInventory = true });
                },
                LayoutCache: layout));

            service.WarmForFirstUse(null);
            layout.TryGet(inventory, Environment.TickCount64, 12, 5, out _).Should().BeFalse();
            service.IsInventoryFull(null, out _);
            service.IsInventoryFull(null, out _);
            reads.Should().Be(2, "the first real probe must read current inventory state");
        }

        [TestMethod]
        public void GetLatestDebug_ReturnsEmpty_WhenNoDebugWasPublished()
        {
            InventoryProbeService service = CreateProbeService();

            InventoryDebugSnapshot snapshot = service.GetLatestDebug();

            snapshot.Should().Be(InventoryDebugSnapshot.Empty);
        }

        [TestMethod]
        public void GetLatestDebugTrail_ReturnsPublishedTrailEntries()
        {
            InventoryProbeService service = CreateProbeService();

            service.PublishDebug(CreateDebugSnapshot("First", 1));
            service.PublishDebug(CreateDebugSnapshot("Second", 2));

            IReadOnlyList<string> trail = service.GetLatestDebugTrail();

            trail.Should().NotBeEmpty();
            trail[^1].Should().Contain("Second");
        }

        private static InventoryProbeService CreateProbeService()
        {
            return new InventoryProbeService(new InventoryProbeServiceDependencies(
                CacheWindowMs: 50,
                DebugTrailCapacity: 8,
                TryBuildInventorySnapshot: _ => (true, default),
                LayoutCache: new InventoryLayoutCache(cacheWindowMs: 50)));
        }

        private static InventoryDebugSnapshot CreateDebugSnapshot(string stage, long sequence)
        {
            return new InventoryDebugSnapshot(
                HasData: true,
                Stage: stage,
                InventoryFull: false,
                InventoryFullSource: "CellOccupancy",
                HasPrimaryInventory: true,
                UsedFullFlag: false,
                FullFlagValue: false,
                UsedCellOccupancy: true,
                CapacityCells: 60,
                OccupiedCells: 12,
                InventoryEntityCount: 10,
                LayoutEntryCount: 10,
                GroundItemPath: "Metadata/Items/Test",
                GroundItemName: "Test",
                IsGroundStackable: false,
                MatchingPathCount: 0,
                PartialMatchingStackCount: 0,
                HasPartialMatchingStack: false,
                DecisionAllowPickup: true,
                Notes: string.Empty,
                Sequence: sequence,
                TimestampMs: 0);
        }
    }
}
