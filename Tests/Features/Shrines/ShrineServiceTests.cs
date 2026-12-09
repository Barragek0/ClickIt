namespace ClickIt.Tests.Features.Shrines
{
    [TestClass]
    public class ShrineServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void GetNearestClickableShrine_CanPrioritizeCursorWithoutChangingAutomaticOrder()
        {
            var service = CreateService();
            Entity nearPlayer = EntityProbeFactory.Create(distancePlayer: 10);
            Entity nearCursor = EntityProbeFactory.Create(distancePlayer: 40);
            var cache = new TimedValueCache<int, List<Entity>>(200);
            cache.SetValue(0, 0, [nearPlayer, nearCursor]);
            RuntimeMemberAccessor.SetRequiredMember(service, "_shrineCache", cache);
            RuntimeMemberAccessor.SetRequiredMember(service, "_shrineCacheTimer", new Stopwatch());
            float CursorDistance(Entity entity) => ReferenceEquals(entity, nearCursor) ? 1 : 100;

            service.GetNearestClickableShrine(cursorDistanceResolver: CursorDistance).Should().BeSameAs(nearPlayer);
            service.GetNearestClickableShrine(cursorDistanceResolver: CursorDistance, prioritizeCursor: true).Should().BeSameAs(nearCursor);
            service.GetNearestClickableShrine(cursorDistanceResolver: CursorDistance,
                isDistanceEligible: distance => distance < 20, prioritizeCursor: true).Should().BeSameAs(nearPlayer);
        }

        [TestMethod]
        public void InvalidateCache_ClearsCachedShrines()
        {
            var service = CreateService();
            SeedNullShrineCache(service, cacheTimestampMs: 123);

            service.InvalidateCache();

            service.GetNearestClickableShrine().Should().BeNull();
        }

        [TestMethod]
        public void GetNearestClickableShrine_ReturnsNull_WhenCacheContainsOnlyNullEntries()
        {
            var service = CreateService();

            SeedNullShrineCache(service, cacheTimestampMs: 0);

            var nearest = service.GetNearestClickableShrine();

            nearest.Should().BeNull();
        }

        [TestMethod]
        public void IsShrine_ReturnsFalse_WhenEntityPathCannotBeRead()
        {
            Entity shrine = ExileCoreOpaqueFactory.CreateOpaqueEntity();

            ShrineService.IsShrine(shrine).Should().BeFalse();
        }

        [TestMethod]
        public void IsClickableShrineCandidate_ReturnsFalse_WhenEntityStateCannotBeRead()
        {
            Entity shrine = ExileCoreOpaqueFactory.CreateOpaqueEntity();

            ShrineService.IsClickableShrineCandidate(shrine).Should().BeFalse();
        }

        private static ShrineService CreateService()
        {
            var gc = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            var camera = (Camera)RuntimeHelpers.GetUninitializedObject(typeof(Camera));
            return new ShrineService(gc, camera);
        }

        private static void SeedNullShrineCache(ShrineService service, long cacheTimestampMs)
        {
            var cache = new TimedValueCache<int, List<Entity>>(200);
            cache.SetValue(0, cacheTimestampMs, [null!]);
            RuntimeMemberAccessor.SetRequiredMember(service, "_shrineCache", cache);
            RuntimeMemberAccessor.SetRequiredMember(service, "_shrineCacheTimer", new Stopwatch());
        }
    }
}
