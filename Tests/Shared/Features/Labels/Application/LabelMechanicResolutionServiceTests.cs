namespace ClickIt.Tests.Features.Labels.Application
{
    [TestClass]
    public class LabelMechanicResolutionServiceTests
    {
        [TestMethod]
        public void GetMechanicIdForLabel_ReturnsNull_WhenLabelIsNull()
        {
            int clickSettingsCallCount = 0;
            var service = new LabelMechanicResolutionService(
                gameController: null,
                createClickSettings: _ =>
                {
                    clickSettingsCallCount++;
                    return new ClickSettings();
                },
                worldItemMetadataPolicy: new WorldItemMetadataPolicy(),
                inventoryInteractionPolicy: InteractionRuleTestFactory.CreateInventoryInteractionPolicy(allowClosedDoorPast: false));

            string? mechanicId = service.GetMechanicIdForLabel(null);

            mechanicId.Should().BeNull();
            clickSettingsCallCount.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CreateMechanicScan_OnlyReadsSettingsOncePerScan()
        {
            int settingsReads = 0;
            bool clickTransitions = true;
            var service = new LabelMechanicResolutionService(
                gameController: null,
                createClickSettings: _ =>
                {
                    settingsReads++;
                    return new ClickSettings { ClickAreaTransitions = clickTransitions };
                },
                worldItemMetadataPolicy: new WorldItemMetadataPolicy(),
                inventoryInteractionPolicy: InteractionRuleTestFactory.CreateInventoryInteractionPolicy(allowClosedDoorPast: false));
            var first = ExileCoreVisibleObjectBuilder.CreateSelectableLabel();
            var second = ExileCoreVisibleObjectBuilder.CreateSelectableLabel();
            Entity item = EntityProbeFactory.Create(path: "Metadata/Terrain/Example/AreaTransition", type: EntityType.AreaTransition);

            var scan = service.CreateMechanicScan();
            settingsReads.Should().Be(0);
            scan(first, item).Should().Be(MechanicIds.AreaTransitions);
            clickTransitions = false;
            scan(second, item).Should().Be(MechanicIds.AreaTransitions);
            settingsReads.Should().Be(1);

            service.CreateMechanicScan()(second, item).Should().BeNull();
            settingsReads.Should().Be(2);
        }
    }
}
