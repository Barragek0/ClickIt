namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class GameInputSafetyHostTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void HostContract_ExposesEscapeStateRatherThanIngameDataPauseFlag()
        {
            typeof(IngameData).GetProperty("IsPaused").Should().BeNull();
            typeof(TheGame).GetProperty("IsEscapeState")!.PropertyType.Should().Be(typeof(bool));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsPaused_UsesTheHostEscapeState_AndBlocksWhenItIsUnreadable()
        {
            var controller = (ControllerProbe)RuntimeHelpers.GetUninitializedObject(typeof(ControllerProbe));
            controller.IngameState = new object();
            controller.Game = new GameProbe { IsEscapeState = false };
            GameInputSafety.IsPaused(controller).Should().BeFalse();

            controller.Game = new GameProbe { IsEscapeState = true };
            GameInputSafety.IsPaused(controller).Should().BeTrue();

            controller.Game = new object();
            GameInputSafety.IsPaused(controller).Should().BeTrue();
            controller.Game = null;
            GameInputSafety.IsPaused(controller).Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Boundary")]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        [DataRow(true, true)]
        public void UnreadableState_BlocksInputRegardlessOfPauseOverrides(bool settingOverride, bool callOverride)
        {
            var controller = (ControllerProbe)RuntimeHelpers.GetUninitializedObject(typeof(ControllerProbe));
            controller.Game = new GameProbe { IsEscapeState = false };
            var settings = new ClickItSettings();
            settings.AllowMouseInputWhilePaused.Value = settingOverride;

            GameInputSafety.ShouldBlockInput(controller, settings, callOverride).Should().BeTrue();
            GameInputSafety.ShouldBlockInput(null, settings, callOverride).Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(false, false, true)]
        [DataRow(true, false, false)]
        [DataRow(false, true, false)]
        public void KnownPausedState_RespectsPauseOverrides(bool settingOverride, bool callOverride, bool blocked)
        {
            var controller = (ControllerProbe)RuntimeHelpers.GetUninitializedObject(typeof(ControllerProbe));
            controller.IngameState = new object();
            controller.Game = new GameProbe { IsEscapeState = true };
            var settings = new ClickItSettings();
            settings.AllowMouseInputWhilePaused.Value = settingOverride;

            GameInputSafety.ShouldBlockInput(controller, settings, callOverride).Should().Be(blocked);
        }

        [TestMethod]
        [TestCategory("Scenario")]
        public void NormalGameState_AllowsTheSharedInputGate_ButEscapeBlocksIt()
        {
            var controller = (ControllerProbe)RuntimeHelpers.GetUninitializedObject(typeof(ControllerProbe));
            controller.IngameState = new object();
            var game = new GameProbe { IsEscapeState = false };
            controller.Game = game;
            var settings = new ClickItSettings();

            bool allowed = InputHandler.ShouldAllowClickWithoutInputState(
                isPoeActive: true, isPanelOpen: false, isInTownOrHideout: false,
                isInToggleItemsPostClickBlockWindow: false, isEscapeState: false,
                uiBlockingReason: null, blockOnOpenPanels: false,
                isGamePaused: GameInputSafety.ShouldBlockInput(controller, settings));
            allowed.Should().BeTrue();

            game.IsEscapeState = true;
            allowed = InputHandler.ShouldAllowClickWithoutInputState(
                isPoeActive: true, isPanelOpen: false, isInTownOrHideout: false,
                isInToggleItemsPostClickBlockWindow: false, isEscapeState: false,
                uiBlockingReason: null, blockOnOpenPanels: false,
                isGamePaused: GameInputSafety.ShouldBlockInput(controller, settings));
            allowed.Should().BeFalse();
        }

        public sealed class ControllerProbe : GameController
        {
            public ControllerProbe() : base(null!, null!, null!) { }
            public new object? IngameState { get; set; }
            public new object? Game { get; set; }
        }

        public sealed class GameProbe
        {
            public bool IsEscapeState { get; set; }
        }
    }
}
