namespace ClickIt.Tests.Shared.Game
{
    [TestClass]
    public class EntityQueryServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void InvalidEntityLookup_UsesIdAndStopsFindingRemovedEntries()
        {
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities();
            object wrapper = RuntimeMemberAccessor.GetRequiredMemberValue(controller, nameof(GameController.EntityListWrapper))!;
            Entity item = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/WorldItem", isValid: false);
            var index = new Dictionary<uint, Entity> { [12413] = item };
            RuntimeMemberAccessor.SetRequiredMember(wrapper, "NotValidDict", index);

            EntityQueryService.TryGetInvalidEntityById(controller, 12413, out Entity? found).Should().BeTrue();
            found.Should().BeSameAs(item);
            EntityQueryService.TryGetInvalidEntityById(controller, 0, out _).Should().BeFalse();
            EntityQueryService.TryGetInvalidEntityById(controller, (long)uint.MaxValue + 1, out _).Should().BeFalse();
            index.Remove(12413);
            EntityQueryService.TryGetInvalidEntityById(controller, 12413, out found).Should().BeFalse();
            found.Should().BeNull();
            EntityQueryService.TryGetInvalidEntityById(null, 12413, out _).Should().BeFalse();
        }
    }
}
