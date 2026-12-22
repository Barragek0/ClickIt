namespace ClickIt.UI.Settings
{
    internal static class SettingsUiBootstrapper
    {
        internal static void InitializeScreenNodes(ClickItSettings settings)
            => CreateScreenNodes(settings).ApplyTo(settings);

        internal static ClickItSettingsScreenNodes CreateScreenNodes(ClickItSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            SettingsPanelSafeRenderer safePanelRenderer = new(settings);
            DebugTestingPanelRenderer debugTestingPanelRenderer = new(settings);
            ControlsPanelRenderer controlsPanelRenderer = new(settings);
            PricingPanelRenderer pricingPanelRenderer = new(settings);
            PerformanceSettingsPanelRenderer performancePanelRenderer = new(settings);
            PerformanceSettingsPanelRenderer.SetCurrent(() => performancePanelRenderer);
            ItemTypeFiltersPanelRenderer itemTypeFiltersPanelRenderer = new(settings);
            EssenceCorruptionPanelRenderer essenceCorruptionPanelRenderer = new(settings);
            StrongboxFilterPanelRenderer strongboxFilterPanelRenderer = new(settings);
            LazyModeNearbyMonsterRulesPanelRenderer lazyModeNearbyMonsterRulesPanelRenderer = new(settings);
            MechanicPriorityTablePanelRenderer mechanicPriorityPanelRenderer = new(settings);
            AltarSettingsPanelRenderer? altarSettingsPanelRenderer = HostGame.IsPoE2 ? null : new(settings);
            UltimatumSettingsPanelRenderer ultimatumSettingsPanelRenderer = new(settings);
            BlightSettingsPanelRenderer? blightSettingsPanelRenderer = HostGame.IsPoE2 ? null : new(settings);
            MechanicsEmbeddedSettingsPanelRenderer mechanicsEmbeddedSettingsPanelRenderer = new(settings, itemTypeFiltersPanelRenderer, essenceCorruptionPanelRenderer, strongboxFilterPanelRenderer, ultimatumSettingsPanelRenderer, altarSettingsPanelRenderer, blightSettingsPanelRenderer);
            MechanicsTablePanelRenderer mechanicsTablePanelRenderer = new(settings, mechanicsEmbeddedSettingsPanelRenderer);

            return ClickItSettingsScreen.Compose(new ClickItSettingsScreenBindings(
                debugTestingPanelRenderer.Draw,
                controlsPanelRenderer.Draw,
                pricingPanelRenderer.Draw,
                performancePanelRenderer.Draw,
                lazyModeNearbyMonsterRulesPanelRenderer.Draw,
                () => altarSettingsPanelRenderer?.DrawAltarsPanel(),
                () => altarSettingsPanelRenderer?.DrawAltarModWeights(),
                () => itemTypeFiltersPanelRenderer.DrawPanel(),
                mechanicPriorityPanelRenderer.Draw,
                essenceCorruptionPanelRenderer.DrawPanel,
                strongboxFilterPanelRenderer.DrawPanel,
                mechanicsTablePanelRenderer.Draw,
                () => ultimatumSettingsPanelRenderer.DrawModifierTablePanel(),
                () => ultimatumSettingsPanelRenderer.DrawTakeRewardModifierTablePanel(),
                SettingsUiRenderHelpers.PushStandardSliderWidth,
                SettingsUiRenderHelpers.PopStandardSliderWidth,
                safePanelRenderer.DrawPanel));
        }
    }
}
