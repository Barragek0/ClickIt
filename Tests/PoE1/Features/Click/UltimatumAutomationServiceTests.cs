namespace ClickIt.Tests.Features.Click
{
    public partial class UltimatumAutomationServiceTests
    {
        [TestMethod]
        public void TryClickPreferredModifier_ReturnsFalse_WhenGruelingBeginClickFails()
        {
            List<UltimatumDebugEvent> debugEvents = [];
            TestOptionElement beginButton = new(new RectangleF(50f, 60f, 30f, 40f));
            LabelOnGround label = CreateUltimatumLabel(
                options: [(new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)) { IsSaturated = true }, "Ruin I")],
                beginButton: beginButton);
            UltimatumAutomationService service = CreateService(
                settings: CreateInitialUltimatumEnabledSettings(),
                gameController: CreateGameControllerWithIngameData(new FakeIngameData
                {
                    ServerData = new FakeServerData
                    {
                        AtlasPassiveSkillIds = [9882]
                    }
                }),
                publishUltimatumDebug: debugEvents.Add,
                shouldCaptureUltimatumDebug: static () => true,
                ensureCursorInsideGameWindowForClick: static _ => true,
                isClickableInEitherSpace: static (_, _) => false);

            bool result = service.TryClickPreferredModifier(label, new Vector2(100f, 200f));

            result.Should().BeFalse();
            debugEvents.Should().ContainSingle();
            debugEvents[0].Stage.Should().Be("InitialGruelingHandled");
            debugEvents[0].IsGruelingGauntletActive.Should().BeTrue();
            debugEvents[0].ShouldTakeReward.Should().BeFalse();
            debugEvents[0].ClickedConfirm.Should().BeFalse();
            debugEvents[0].Notes.Should().Be("Begin/confirm click failed on initial label");
        }

        [TestMethod]
        public void TryClickPreferredModifier_ReturnsTrue_WhenGruelingBeginClickSucceeds()
        {
            List<UltimatumDebugEvent> debugEvents = [];
            List<(Vector2 ClickPosition, Element? ClickElement)> clicks = [];
            TestOptionElement beginButton = new(new RectangleF(50f, 60f, 30f, 40f));
            LabelOnGround label = CreateUltimatumLabel(
                options: [(new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)) { IsSaturated = true }, "Ruin I")],
                beginButton: beginButton);
            UltimatumAutomationService service = CreateService(
                settings: CreateInitialUltimatumEnabledSettings(),
                gameController: CreateGameControllerWithIngameData(new FakeIngameData
                {
                    ServerData = new FakeServerData
                    {
                        AtlasPassiveSkillIds = [9882]
                    }
                }),
                publishUltimatumDebug: debugEvents.Add,
                shouldCaptureUltimatumDebug: static () => true,
                ensureCursorInsideGameWindowForClick: static _ => true,
                isClickableInEitherSpace: static (_, _) => true,
                performClick: (clickPosition, element, _) => clicks.Add((clickPosition, element)));

            bool result = service.TryClickPreferredModifier(label, new Vector2(100f, 200f));

            result.Should().BeTrue();
            clicks.Should().ContainSingle();
            clicks[0].ClickElement.Should().BeSameAs(beginButton);
            debugEvents.Should().ContainSingle();
            debugEvents[0].Stage.Should().Be("InitialGruelingHandled");
            debugEvents[0].ClickedConfirm.Should().BeTrue();
            debugEvents[0].HasSaturatedChoice.Should().BeTrue();
            debugEvents[0].Notes.Should().Be("Clicked begin/confirm path on initial label");
        }
    }
}
