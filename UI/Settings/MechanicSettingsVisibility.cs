namespace ClickIt.UI.Settings
{
    // Presentation only: hidden entries remain in the shared settings model.
    internal static class MechanicSettingsVisibility
    {
        internal static bool IsPoE2
        {
            get
            {
#if CLICKIT_POE2
                return true;
#else
                return false;
#endif
            }
        }

        internal static bool IsVisible(MechanicToggleTableEntry entry, bool isPoE2)
        {
            if (!isPoE2)
                return true;

            return !string.Equals(entry.GroupId, "delve", StringComparison.OrdinalIgnoreCase)
                && !(string.Equals(entry.GroupId, "league-chests", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(entry.Subgroup, "Delve", StringComparison.OrdinalIgnoreCase))
                && !string.Equals(entry.Id, MechanicIds.Blight, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(entry.Id, MechanicIds.BlightCyst, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsPriorityVisible(string id, bool isPoE2)
            => !isPoE2 || !(string.Equals(id, MechanicIds.Blight, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, MechanicIds.DelveSulphiteVeins, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, MechanicIds.DelveAzuriteVeins, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, MechanicIds.DelveAzuriteOnGround, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, MechanicIds.DelveEncounterInitiators, StringComparison.OrdinalIgnoreCase));

        internal static void ResetVisiblePriorities(ClickItSettings settings)
        {
            if (!IsPoE2)
            {
                SettingsDefaultsService.ResetMechanicPriorityDefaults(settings);
                return;
            }

            string[] visibleDefaults = MechanicPriorityCatalog.DefaultOrderIds
                .Where(static id => IsPriorityVisible(id, isPoE2: true)).ToArray();
            int next = 0;
            for (int i = 0; i < settings.MechanicPriorityOrder.Count; i++)
                if (IsPriorityVisible(settings.MechanicPriorityOrder[i], isPoE2: true))
                    settings.MechanicPriorityOrder[i] = visibleDefaults[next++];

            foreach (string id in visibleDefaults)
            {
                settings.MechanicPriorityIgnoreDistanceIds.Remove(id);
                settings.MechanicPriorityIgnoreDistanceWithinById[id] = ClickItSettings.MechanicIgnoreDistanceWithinDefault;
            }
            settings.MechanicPriorityIgnoreDistanceIds.Add(MechanicIds.Shrines);
        }
    }
}
