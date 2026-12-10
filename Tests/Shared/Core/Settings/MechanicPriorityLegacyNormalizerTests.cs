namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class MechanicPriorityLegacyNormalizerTests
    {
        [TestMethod]
        public void ExpandLegacyMechanicId_CollapsesDoorVariantsIntoDoors()
        {
            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(MechanicIds.HeistDoors)
                .Should()
                .Equal(MechanicIds.Doors);

            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(MechanicIds.AlvaTempleDoors)
                .Should()
                .Equal(MechanicIds.Doors);
        }

        [TestMethod]
        public void ExpandLegacyUltimatumGroup_IncludesCursedCurrencyMechanic()
        {
            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId("ultimatum")
                .Should()
                .Equal(
                    MechanicIds.UltimatumInitialOverlay,
                    MechanicIds.UltimatumWindow,
                    MechanicIds.UltimatumCursedCurrency);
        }
    }
}
