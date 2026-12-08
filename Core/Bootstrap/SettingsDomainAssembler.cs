namespace ClickIt.Core.Bootstrap
{
    internal readonly record struct SettingsDomainServices(
        AlertService AlertService,
        ClickItSettings EffectiveSettings);

    internal static class SettingsDomainAssembler
    {
        // Thin runtime entry wrapper so the injected internal overload stays testable without runtime traversal.
        public static SettingsDomainServices Assemble(ClickIt owner)
        {
            ArgumentNullException.ThrowIfNull(owner);

            return Assemble(
                owner.GetAlertService(),
                owner.GetEffectiveSettingsForLifecycle());
        }
        internal static SettingsDomainServices Assemble(
            AlertService alertService,
            ClickItSettings effectiveSettings)
            => new(alertService, effectiveSettings);

        public static void WireActions(
            ClickItSettings settings,
            ClickItSettings effectiveSettings,
            AlertService alertService,
            PluginServiceRegistry registry)
        {
            WireActions(settings, alertService, registry);
            if (!ReferenceEquals(settings, effectiveSettings))
                WireActions(effectiveSettings, alertService, registry);
        }

        private static void WireActions(ClickItSettings settings, AlertService alertService, PluginServiceRegistry registry)
        {
            // Preserve the subscribed nodes, since the settings properties may be replaced before teardown.
            ButtonNode openConfigDirectory = settings.OpenConfigDirectory;
            ButtonNode reloadAlertSound = settings.ReloadAlertSound;
            ButtonNode testAlertSound = settings.TestAlertSound;
            Action playTestAlertSound = () => PlayTestAlertSound(settings, alertService);

            openConfigDirectory.OnPressed += alertService.OpenConfigDirectory;
            reloadAlertSound.OnPressed += alertService.ReloadAlertSound;
            testAlertSound.OnPressed += playTestAlertSound;

            registry.Register(() => openConfigDirectory.OnPressed -= alertService.OpenConfigDirectory);
            registry.Register(() => reloadAlertSound.OnPressed -= alertService.ReloadAlertSound);
            registry.Register(() => testAlertSound.OnPressed -= playTestAlertSound);
        }

        private static void PlayTestAlertSound(ClickItSettings settings, AlertService alertService)
        {
            if (!settings.UiState.TryBeginAlertSoundTest())
                return;

            if (alertService.TryPlayTestSound(out TimeSpan playbackDuration))
                settings.UiState.CompleteAlertSoundTest(playbackDuration);
            else
                settings.UiState.CancelAlertSoundTest();
        }
    }
}
