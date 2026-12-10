namespace ClickIt.Tests.Features.Labels.Classification
{
    [TestClass]
    public partial class LabelClassificationPolicyTests
    {
        private static readonly MethodInfo GetNamedInteractableMechanicIdMethod = typeof(MechanicClassifier)
            .GetMethod("GetNamedInteractableMechanicId", BindingFlags.Static | BindingFlags.NonPublic)!;

        [TestMethod]
        public void GetNamedInteractableMechanicId_UsesDoorMechanicForHeistDoorPath_WithoutMatchingBasicVariant()
        {
            string heistDoorVariant = "Metadata/Heist/Objects/Level/Door_NPCCatburglar";
            string basicHeistDoor = "Metadata/Heist/Objects/Level/Door_Basic";

            string? variantEnabled = InvokeNamedInteractableMechanic(clickDoors: false, clickHeistDoors: true, clickLevers: false, metadataPath: heistDoorVariant);
            string? variantDisabled = InvokeNamedInteractableMechanic(clickDoors: false, clickHeistDoors: false, clickLevers: false, metadataPath: heistDoorVariant);
            string? basicWithHeistToggle = InvokeNamedInteractableMechanic(clickDoors: false, clickHeistDoors: true, clickLevers: false, metadataPath: basicHeistDoor);
            string? basicWithDoorToggle = InvokeNamedInteractableMechanic(clickDoors: true, clickHeistDoors: true, clickLevers: false, metadataPath: basicHeistDoor);

            variantEnabled.Should().Be(MechanicIds.HeistDoors);
            variantDisabled.Should().BeNull();
            basicWithHeistToggle.Should().BeNull();
            basicWithDoorToggle.Should().Be(MechanicIds.Doors);
        }



        [TestMethod]
        public void PathHelpers_DetectHarvestAndSettlersOrePaths()
        {
            var rh1 = MechanicClassifier.IsHarvestPath("Metadata/Harvest/Objects/HarvestEncounterTree");
            rh1.Should().BeTrue();
            var rh2 = MechanicClassifier.IsHarvestPath("Nothing/Here");
            rh2.Should().BeFalse();

            var rs1 = MechanicClassifier.IsSettlersOrePath("Metadata/Terrain/Leagues/Settlers/Node/Objects/NodeTypes/PetrifiedWood");
            rs1.Should().BeTrue();
            var rs2 = MechanicClassifier.IsSettlersOrePath("Random/Path");
            rs2.Should().BeFalse();
        }

        [TestMethod]
        public void IsBasicChestName_AcceptsExpectedNames_IgnoresCase()
        {
            var cb1 = MechanicClassifier.IsBasicChestName("chest");
            cb1.Should().Be(!HostGame.IsPoE2);
            var cb2 = MechanicClassifier.IsBasicChestName("Golden Chest");
            cb2.Should().Be(!HostGame.IsPoE2);
            var cb3 = MechanicClassifier.IsBasicChestName("weapon rack");
            cb3.Should().Be(!HostGame.IsPoE2);
            var cb4 = MechanicClassifier.IsBasicChestName("mystery");
            cb4.Should().BeFalse();
            var cb5 = MechanicClassifier.IsBasicChestName(null);
            cb5.Should().BeFalse();
            var cb6 = MechanicClassifier.IsBasicChestName("aMpHoRa");
            cb6.Should().Be(!HostGame.IsPoE2);
            MechanicClassifier.IsBasicChestName("Vase").Should().Be(!HostGame.IsPoE2);
            MechanicClassifier.IsBasicChestName("vAsE").Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        public void RequiresTargetabilityGate_IsLimitedToSettlersOrePaths()
        {
            var settlersOre = LabelTargetabilityPolicy.RequiresTargetabilityGate("Metadata/Terrain/Leagues/Settlers/Node/Objects/NodeTypes/PetrifiedWood");
            settlersOre.Should().BeTrue();

            var nonSettlersPath = LabelTargetabilityPolicy.RequiresTargetabilityGate("Metadata/Terrain/Leagues/Delve/Objects/AzuriteVein");
            nonSettlersPath.Should().BeFalse();

            var emptyPath = LabelTargetabilityPolicy.RequiresTargetabilityGate(string.Empty);
            emptyPath.Should().BeFalse();
        }

        private static string? InvokeNamedInteractableMechanic(bool clickDoors, bool clickHeistDoors, bool clickLevers, string? metadataPath)
            => (string?)GetNamedInteractableMechanicIdMethod.Invoke(null, [clickDoors, clickHeistDoors, clickLevers, null, metadataPath]);
    }
}
