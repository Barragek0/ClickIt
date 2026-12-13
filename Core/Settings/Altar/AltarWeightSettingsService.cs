namespace ClickIt.Core.Settings.Altar
{
    internal static class AltarWeightSettingsService
    {
        internal static void InitializeDefaultWeights(ClickItSettings settings)
        {
            // A hand-edited/corrupted config can deserialize ModTiers/ModAlerts as null; never NRE at startup.
            settings.ModTiers ??= new(StringComparer.OrdinalIgnoreCase);
            settings.ModAlerts ??= new(StringComparer.OrdinalIgnoreCase);

            foreach ((string id, string _, string type, int defaultValue) in AltarModsConstants.UpsideMods)
            {
                string compositeKey = BuildCompositeKey(type, id);
                settings.ModTiers.TryAdd(compositeKey, defaultValue);
            }

            foreach ((string id, string _, string type, int defaultValue) in AltarModsConstants.DownsideMods)
            {
                string compositeKey = BuildCompositeKey(type, id);
                settings.ModTiers.TryAdd(compositeKey, defaultValue);
            }

            foreach ((string id, string _, string type, int _) in AltarModsConstants.UpsideMods)
            {
                string compositeKey = BuildCompositeKey(type, id);
                bool isDivineOrbAlert = IsDefaultAlert(id, type);

                if (settings.ModAlerts.TryAdd(compositeKey, false) && isDivineOrbAlert)
                    settings.ModAlerts[compositeKey] = true;

            }
        }

        internal static void ResetSection(ClickItSettings settings, bool isUpside)
        {
            InitializeDefaultWeights(settings);
            var mods = isUpside ? AltarModsConstants.UpsideMods : AltarModsConstants.DownsideMods;
            foreach ((string id, string _, string type, int defaultValue) in mods)
            {
                string key = BuildCompositeKey(type, id);
                settings.ModTiers[key] = defaultValue;
                if (isUpside)
                    settings.ModAlerts[key] = IsDefaultAlert(id, type);
            }
        }

        private static bool IsDefaultAlert(string id, string type)
            => (type == ClickItSettings.AltarTypeMinion && id == "#% chance to drop an additional Divine Orb")
                || (type == ClickItSettings.AltarTypeBoss && id == "Final Boss drops # additional Divine Orbs");

        internal static string BuildCompositeKey(string type, string id)
            => $"{type}|{id}";

        internal static int GetModTier(ClickItSettings settings, string modId)
        {
            if (string.IsNullOrEmpty(modId))
                return 1;

            return settings.ModTiers.TryGetValue(modId, out int value) ? value : 1;
        }

        internal static int GetModTier(ClickItSettings settings, string modId, string type)
        {
            if (string.IsNullOrEmpty(modId))
                return 1;

            string compositeKey = BuildCompositeKey(type, modId);
            return settings.ModTiers.TryGetValue(compositeKey, out int value) ? value : 1;
        }

        internal static bool GetModAlert(ClickItSettings settings, string modId, string type)
        {
            if (string.IsNullOrEmpty(modId))
                return false;

            string compositeKey = BuildCompositeKey(type, modId);
            if (settings.ModAlerts.TryGetValue(compositeKey, out bool enabled))
                return enabled;

            return settings.ModAlerts.TryGetValue(modId, out enabled) && enabled;
        }
    }
}
