namespace ClickIt
{
    internal static class ClickItSettingsMigrationService
    {
        private static readonly SettingsDefaultsService DefaultsService = new();
        private static readonly SettingsNormalizationService NormalizationService = new();

        internal static void Apply(ClickItSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            if (HostGame.IsPoE2 && !settings.PoE2BasicChestRarityMigrated)
            {
                bool enabled = settings.ClickBasicChests.Value;
                settings.ClickOtherRareBasicChests.Value = enabled;
                settings.ClickOtherMagicBasicChests.Value = enabled;
                settings.ClickOtherNormalBasicChests.Value = enabled;
                settings.PoE2BasicChestRarityMigrated = true;
            }

            if (HostGame.IsPoE2 && !settings.PoE2IdolSettingsMerged)
            {
                settings.ClickUtzaalGoldenIdol.Value &= settings.ClickUtzaalGloriousIdol.Value;
                settings.PoE2IdolSettingsMerged = true;
            }

            DefaultsService.Apply(settings);
            NormalizationService.Apply(settings);
        }
    }

    public partial class ClickItSettings
    {
        [OnDeserializing]
        internal void OnDeserializingPrepareUltimatumMigration(StreamingContext context)
        {
            if (HostGame.IsPoE2)
            {
                PoE2UltimatumModifierPriority = [];
                PoE2IdolSettingsMerged = false;
                PoE2BasicChestRarityMigrated = false;
                PoE2EquipmentFilterVersion = 0;
            }
        }

        [OnDeserialized]
        internal void OnDeserializedApplySettingsMigration(StreamingContext context)
        {
            ClickItSettingsMigrationService.Apply(this);
        }
    }
}
