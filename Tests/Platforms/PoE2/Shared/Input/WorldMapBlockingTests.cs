namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class WorldMapBlockingTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void VisibleWorldMap_BlocksInput_AndInvisibleMapDoesNot()
        {
            var ui = new UiProbe { WorldMap = new ElementProbe { IsVisible = true } };
            UiBlockingState state = InputHandler.CaptureUiBlockingState(ui);
            state.WorldMapOpen.Should().BeTrue();
            InputHandler.ResolveUiBlockingReason(state, otherUltimatumClickEnabled: false).Should().Be("World map is open.");

            ui.WorldMap.IsVisible = false;
            state = InputHandler.CaptureUiBlockingState(ui);
            state.WorldMapOpen.Should().BeFalse();
            InputHandler.ResolveUiBlockingReason(state, otherUltimatumClickEnabled: false).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HostContract_ExposesWorldMapAsAnElement()
        {
            PropertyInfo property = typeof(IngameUIElements).GetProperty("WorldMap")!;
            typeof(Element).IsAssignableFrom(property.PropertyType).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExistingHostPanelProperties_ExposeBooleanVisibility()
        {
            string[] names = ["ChatTitlePanel", "Atlas", "AtlasPanel", "AtlasTreePanel", "TreePanel", "UltimatumPanel",
                "SyndicatePanel", "BetrayalWindow", "IncursionWindow", "RitualWindow", "SanctumFloorWindow",
                "SanctumRewardWindow", "MicrotransactionShopWindow", "ResurrectPanel", "NpcDialog", "WorldMap"];
            foreach (string name in names)
            {
                PropertyInfo? panel = typeof(IngameUIElements).GetProperty(name);
                if (panel != null)
                    panel.PropertyType.GetProperty("IsVisible")?.PropertyType.Should().Be(typeof(bool), name);
            }
        }

        public sealed class UiProbe
        {
            public ElementProbe WorldMap { get; set; } = new();
        }

        public sealed class ElementProbe
        {
            public bool IsVisible { get; set; }
        }
    }
}
