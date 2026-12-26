namespace ClickIt.Tests.UI
{
    [TestClass]
    public class ClickItSettingsScreenTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void PerformanceSetupResetSurvivesHostSettingsRoundTrip()
        {
            var settings = new ClickItSettings();
            settings.ShownPerformanceConfirmation.Value = false;
            settings.ForcePerformanceSetupOnNextLoad = true;

            string json = JsonConvert.SerializeObject(settings, SettingsContainer.jsonSettings);
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json, SettingsContainer.jsonSettings)!;
            restored.ShownPerformanceConfirmation.Value.Should().BeFalse();
            restored.ForcePerformanceSetupOnNextLoad.Should().BeTrue();
            new ClickItSettings().ForcePerformanceSetupOnNextLoad.Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(70f, true, 70f)]
        [DataRow(500f, true, 318f)]
        [DataRow(70f, false, 344f)]
        public void TransferRows_KeepArrowAlignedWhenTooltipAndLabelWidthsVary(float textWidth, bool hasTooltip, float expectedLabelWidth)
        {
            var layout = SettingsUiRenderHelpers.CalculateTransferRowLayout(400f, 20f, 28f, 8f, textWidth, 18f, hasTooltip);
            layout.ArrowOffset.Should().Be(352f);
            layout.LabelWidth.Should().Be(expectedLabelWidth);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TransferRows_ReserveRoomForInlineGoodValueControl()
        {
            var layout = SettingsUiRenderHelpers.CalculateTransferRowLayout(400f, 20f, 28f, 8f, 500f, 18f, true, 100f);
            layout.ArrowOffset.Should().Be(352f);
            layout.LabelWidth.Should().Be(210f);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Bootstrap_WiresUltimatumPriorityRendererForCurrentHost()
        {
            var nodes = SettingsUiBootstrapper.CreateScreenNodes(new ClickItSettings());
            object wrapper = nodes.UltimatumModifierTablePanel.DrawDelegate.Target!;
            Action drawPanel = wrapper.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(field => field.GetValue(wrapper)).OfType<Action>().Single();
            object closure = drawPanel.Target!;
            closure.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(field => field.GetValue(closure)).OfType<UltimatumSettingsPanelRenderer>().Should().ContainSingle();
        }

        [TestMethod]
        public void AlertSoundTestState_IsIndependentAcrossSettingsInstancesAndReload()
        {
            var first = new ClickItSettings();
            var second = new ClickItSettings();

            first.UiState.TryBeginAlertSoundTest().Should().BeTrue();
            second.UiState.IsAlertSoundTestPlaying.Should().BeFalse();
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(first))!;
            restored.UiState.IsAlertSoundTestPlaying.Should().BeFalse();

            first.UiState.CancelAlertSoundTest();
            second.UiState.TryBeginAlertSoundTest().Should().BeTrue();
            first.UiState.IsAlertSoundTestPlaying.Should().BeFalse();
            second.UiState.CancelAlertSoundTest();
        }

        [TestMethod]
        public void AlertSoundTestState_DisablesWhilePlaying_AndCanBeStartedAgainAfterCompletion()
        {
            var settings = new ClickItSettings();

            settings.UiState.IsAlertSoundTestPlaying.Should().BeFalse();
            settings.UiState.TryBeginAlertSoundTest().Should().BeTrue();
            settings.UiState.IsAlertSoundTestPlaying.Should().BeTrue();
            settings.UiState.TryBeginAlertSoundTest().Should().BeFalse();

            settings.UiState.CompleteAlertSoundTest(TimeSpan.Zero);

            settings.UiState.IsAlertSoundTestPlaying.Should().BeFalse();
            settings.UiState.TryBeginAlertSoundTest().Should().BeTrue();
            settings.UiState.CancelAlertSoundTest();
            settings.UiState.IsAlertSoundTestPlaying.Should().BeFalse();
        }

        [TestMethod]
        public void ApplyTo_AssignsAllScreenNodes_ToSettingsSurface()
        {
            var settings = new ClickItSettings();
            var nodes = new ClickItSettingsScreenNodes(
                DebugTestingPanel: new CustomNode(),
                ControlsPanel: new CustomNode(),
                PricingPanel: new CustomNode(),
                PerformancePanel: new CustomNode(),
                ControlsSliderWidthStart: new CustomNode(),
                ControlsSliderWidthEnd: new CustomNode(),
                PathfindingSliderWidthStart: new CustomNode(),
                PathfindingSliderWidthEnd: new CustomNode(),
                LazyModeSliderWidthStart: new CustomNode(),
                LazyModeSliderWidthEnd: new CustomNode(),
                LazyModeNearbyMonsterRulesPanel: new CustomNode(),
                PrioritiesSliderWidthStart: new CustomNode(),
                PrioritiesSliderWidthEnd: new CustomNode(),
                DelveSliderWidthStart: new CustomNode(),
                DelveSliderWidthEnd: new CustomNode(),
                AltarsPanel: new CustomNode(),
                AltarModWeights: new CustomNode(),
                ItemTypeFiltersPanel: new CustomNode(),
                MechanicPriorityTablePanel: new CustomNode(),
                EssenceCorruptionTablePanel: new CustomNode(),
                StrongboxFilterTablePanel: new CustomNode(),
                MechanicsTablePanel: new CustomNode(),
                UltimatumModifierTablePanel: new CustomNode(),
                UltimatumTakeRewardModifierTablePanel: new CustomNode());

            nodes.ApplyTo(settings);

            settings.DebugTestingPanel.Should().BeSameAs(nodes.DebugTestingPanel);
            settings.ControlsPanel.Should().BeSameAs(nodes.ControlsPanel);
            settings.PricingPanel.Should().BeSameAs(nodes.PricingPanel);
            settings.PerformancePanel.Should().BeSameAs(nodes.PerformancePanel);
            settings.ControlsSliderWidthStart.Should().BeSameAs(nodes.ControlsSliderWidthStart);
            settings.ControlsSliderWidthEnd.Should().BeSameAs(nodes.ControlsSliderWidthEnd);
            settings.PathfindingSliderWidthStart.Should().BeSameAs(nodes.PathfindingSliderWidthStart);
            settings.PathfindingSliderWidthEnd.Should().BeSameAs(nodes.PathfindingSliderWidthEnd);
            settings.LazyModeSliderWidthStart.Should().BeSameAs(nodes.LazyModeSliderWidthStart);
            settings.LazyModeSliderWidthEnd.Should().BeSameAs(nodes.LazyModeSliderWidthEnd);
            settings.LazyModeNearbyMonsterRulesPanel.Should().BeSameAs(nodes.LazyModeNearbyMonsterRulesPanel);
            settings.PrioritiesSliderWidthStart.Should().BeSameAs(nodes.PrioritiesSliderWidthStart);
            settings.PrioritiesSliderWidthEnd.Should().BeSameAs(nodes.PrioritiesSliderWidthEnd);
            settings.DelveSliderWidthStart.Should().BeSameAs(nodes.DelveSliderWidthStart);
            settings.DelveSliderWidthEnd.Should().BeSameAs(nodes.DelveSliderWidthEnd);
            settings.AltarsPanel.Should().BeSameAs(nodes.AltarsPanel);
            settings.AltarModWeights.Should().BeSameAs(nodes.AltarModWeights);
            settings.ItemTypeFiltersPanel.Should().BeSameAs(nodes.ItemTypeFiltersPanel);
            settings.MechanicPriorityTablePanel.Should().BeSameAs(nodes.MechanicPriorityTablePanel);
            settings.EssenceCorruptionTablePanel.Should().BeSameAs(nodes.EssenceCorruptionTablePanel);
            settings.StrongboxFilterTablePanel.Should().BeSameAs(nodes.StrongboxFilterTablePanel);
            settings.MechanicsTablePanel.Should().BeSameAs(nodes.MechanicsTablePanel);
            settings.UltimatumModifierTablePanel.Should().BeSameAs(nodes.UltimatumModifierTablePanel);
            settings.UltimatumTakeRewardModifierTablePanel.Should().BeSameAs(nodes.UltimatumTakeRewardModifierTablePanel);
        }
    }
}
