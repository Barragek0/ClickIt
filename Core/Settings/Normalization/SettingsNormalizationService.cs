namespace ClickIt.Core.Settings.Normalization
{
    internal sealed class SettingsNormalizationService
    {
        private const int LazyModeNearbyMonsterCountMin = 0;
        private const int LazyModeNearbyMonsterCountMax = 200;
        private const int LazyModeNearbyMonsterDistanceMin = 1;
        private const int LazyModeNearbyMonsterDistanceMax = 300;

        public void Apply(ClickItSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            settings.Pricing = (settings.Pricing ?? new()).Normalize();
            settings.ClickFrequencyTarget.Value = SystemMath.Max(80, settings.ClickFrequencyTarget.Value);
            settings.HumaniseMouseSpeedPercent.Value = SystemMath.Clamp(settings.HumaniseMouseSpeedPercent.Value, 100, 200);
            settings.RandomClickDelayMs.Value = SystemMath.Clamp(settings.RandomClickDelayMs.Value,
                ClickItSettings.RandomClickDelayMinMs, ClickItSettings.RandomClickDelayMaxMs);
            EnsureLazyModeNearbyMonsterFiltersInitialized(settings);

            // A saved file can enable both options. The explicit target wins.
            if (settings.TargetDelveTimeLostCavern.Value && settings.AvoidDelveTimeLostCavern.Value)
                settings.AvoidDelveTimeLostCavern.Value = false;
            if (settings.TargetDelveStonewoodHollow.Value && settings.AvoidDelveStonewoodHollow.Value)
                settings.AvoidDelveStonewoodHollow.Value = false;
            if (settings.TargetDelveAzurite3.Value && settings.AvoidDelveAzurite3.Value)
                settings.AvoidDelveAzurite3.Value = false;
        }

        internal static void EnsureLazyModeNearbyMonsterFiltersInitialized(ClickItSettings settings)
        {
            settings.LazyModeNormalMonsterBlockCount = SanitizeLazyModeNearbyMonsterCount(settings.LazyModeNormalMonsterBlockCount);
            settings.LazyModeNormalMonsterBlockDistance = SanitizeLazyModeNearbyMonsterDistance(settings.LazyModeNormalMonsterBlockDistance);

            settings.LazyModeMagicMonsterBlockCount = SanitizeLazyModeNearbyMonsterCount(settings.LazyModeMagicMonsterBlockCount);
            settings.LazyModeMagicMonsterBlockDistance = SanitizeLazyModeNearbyMonsterDistance(settings.LazyModeMagicMonsterBlockDistance);

            settings.LazyModeRareMonsterBlockCount = SanitizeLazyModeNearbyMonsterCount(settings.LazyModeRareMonsterBlockCount);
            settings.LazyModeRareMonsterBlockDistance = SanitizeLazyModeNearbyMonsterDistance(settings.LazyModeRareMonsterBlockDistance);

            settings.LazyModeUniqueMonsterBlockCount = SanitizeLazyModeNearbyMonsterCount(settings.LazyModeUniqueMonsterBlockCount);
            settings.LazyModeUniqueMonsterBlockDistance = SanitizeLazyModeNearbyMonsterDistance(settings.LazyModeUniqueMonsterBlockDistance);
        }

        internal static int SanitizeLazyModeNearbyMonsterCount(int value)
            => SystemMath.Clamp(value, LazyModeNearbyMonsterCountMin, LazyModeNearbyMonsterCountMax);

        internal static int SanitizeLazyModeNearbyMonsterDistance(int value)
            => SystemMath.Clamp(value, LazyModeNearbyMonsterDistanceMin, LazyModeNearbyMonsterDistanceMax);
    }
}
