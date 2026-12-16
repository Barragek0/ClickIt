namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class InputHandlerToggleItemsTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void TriggerToggleItems_AccountsForBothKeypressWaits()
        {
            var settings = new ClickItSettings();
            settings.ToggleItems.Value = true;
            int taps = 0;
            var controller = new ToggleItemsController(settings, (_, delay) => { taps++; ClickPipelineTiming.Sleep(delay); });
            ClickPipelineTiming.ResetSleepTime();
            try
            {
                controller.TriggerToggleItems(() => true).Should().BeTrue();
                taps.Should().Be(2);
                ClickPipelineTiming.ReadSleepTimeMs().Should().BeGreaterThan(0);
            }
            finally { ClickPipelineTiming.ResetSleepTime(); }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TriggerToggleItems_RechecksAuthorizationBeforeEachTap()
        {
            var settings = new ClickItSettings();
            settings.ToggleItems.Value = true;
            settings.ToggleItemsPostToggleClickBlockMs.Value = 250;
            int taps = 0;
            bool authorized = true;
            var controller = new ToggleItemsController(settings, (_, _) => { taps++; authorized = false; });

            controller.TriggerToggleItems(() => authorized).Should().BeTrue();
            taps.Should().Be(1);
            controller.IsInPostClickBlockWindow().Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TriggerToggleItems_DoesNotTapWhenAuthorizationIsUnavailable()
        {
            var settings = new ClickItSettings();
            settings.ToggleItems.Value = true;
            int taps = 0;
            var controller = new ToggleItemsController(settings, (_, _) => taps++);

            controller.TriggerToggleItems(() => false).Should().BeFalse();
            taps.Should().Be(0);
        }

        [TestMethod]
        public void GetToggleItemsPostClickBlockMs_ClampsNegativeValueToZero()
        {
            var settings = new ClickItSettings();
            settings.ToggleItemsPostToggleClickBlockMs.Value = -25;
            var controller = new ToggleItemsController(settings, static (_, _) => { });

            controller.GetToggleItemsPostClickBlockMs().Should().Be(0);
        }

        [TestMethod]
        public void IsInToggleItemsPostClickBlockWindow_ReturnsTrue_WhenInsideBlockWindow()
        {
            var settings = new ClickItSettings();
            settings.ToggleItemsPostToggleClickBlockMs.Value = 500;
            var controller = new ToggleItemsController(settings, static (_, _) => { });

            long now = Environment.TickCount64;
            controller.SetLastToggleItemsTimestamp(now - 50L);

            bool inWindow = controller.IsInPostClickBlockWindow();

            inWindow.Should().BeTrue();
        }

        [TestMethod]
        public void IsInToggleItemsPostClickBlockWindow_ReturnsFalse_WhenTimestampIsInFuture()
        {
            var settings = new ClickItSettings();
            settings.ToggleItemsPostToggleClickBlockMs.Value = 500;
            var controller = new ToggleItemsController(settings, static (_, _) => { });

            long now = Environment.TickCount64;
            controller.SetLastToggleItemsTimestamp(now + 100L);

            bool inWindow = controller.IsInPostClickBlockWindow();

            inWindow.Should().BeFalse();
        }

        [TestMethod]
        public void TriggerToggleItems_ReturnsFalse_WhenDisabled()
        {
            var settings = new ClickItSettings();
            settings.ToggleItems.Value = false;
            var controller = new ToggleItemsController(settings, static (_, _) => { });

            bool triggered = controller.TriggerToggleItems();

            triggered.Should().BeFalse();
        }

        [TestMethod]
        public void TriggerToggleItems_ReturnsFalse_WhenIntervalHasNotElapsed()
        {
            var settings = new ClickItSettings();
            settings.ToggleItems.Value = true;
            settings.ToggleItemsIntervalMs.Value = 1000;
            var controller = new ToggleItemsController(settings, static (_, _) => { });

            controller.SetLastToggleItemsTimestamp(Environment.TickCount64);

            bool triggered = controller.TriggerToggleItems();

            triggered.Should().BeFalse();
        }
    }
}
