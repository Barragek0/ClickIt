namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class InteractionHostContractTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void HostEntityAndLabel_ExposeMembersUsedByTheSharedInteractionPipeline()
        {
            foreach (string name in new[] { "IsValid", "IsHidden", "IsTargetable", "DistancePlayer", "Path", "Type", "Address" })
                typeof(Entity).GetProperty(name).Should().NotBeNull($"the interaction pipeline reads Entity.{name}");

            typeof(Entity).GetProperty("GridPos")!.PropertyType.Should().Be(typeof(System.Numerics.Vector2));
            typeof(Entity).GetProperty("Pos")!.PropertyType.Should().Be(typeof(System.Numerics.Vector3));
            typeof(LabelOnGround).GetProperty("Label")!.PropertyType.Should().BeAssignableTo<Element>();
            typeof(LabelOnGround).GetProperty("ItemOnGround")!.PropertyType.Should().BeAssignableTo<Entity>();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PositionProfiles_SelectThePoE2Coordinates()
        {
            var entity = new EntityPositionProbe
            {
                GridPos = new System.Numerics.Vector2(12, 34),
                Pos = new System.Numerics.Vector3(56, 78, 90)
            };

            DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.GridPosNum, out object? grid).Should().BeTrue();
            grid.Should().Be(entity.GridPos);
            DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.PosNum, out object? world).Should().BeTrue();
            world.Should().Be(entity.Pos);
        }

        public sealed class EntityPositionProbe
        {
            public System.Numerics.Vector2 GridPos { get; set; }
            public System.Numerics.Vector3 Pos { get; set; }
        }
    }
}
