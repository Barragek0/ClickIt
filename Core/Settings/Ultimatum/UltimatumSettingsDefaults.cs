namespace ClickIt
{
    public partial class ClickItSettings
    {
        internal List<string> ActiveUltimatumModifierPriority
        {
            get => HostGame.IsPoE2 ? PoE2UltimatumModifierPriority : UltimatumModifierPriority;
            set { if (HostGame.IsPoE2) PoE2UltimatumModifierPriority = value; else UltimatumModifierPriority = value; }
        }

        internal void ResetUltimatumModifierPriorityDefaults()
        {
            lock (UltimatumPrioritySync)
                ActiveUltimatumModifierPriority = [.. (HostGame.IsPoE2 ? UltimatumModifiersConstants.PoE2DefaultPriority : UltimatumModifiersConstants.AllModifierNames)];
        }

        internal void ResetUltimatumTakeRewardModifierDefaults()
        {
            UltimatumTakeRewardModifierNames.Clear();
            UltimatumContinueModifierNames = new HashSet<string>(UltimatumModifiersConstants.AllModifierNamesWithStages, StringComparer.OrdinalIgnoreCase);
        }

        internal void EnsureUltimatumModifiersInitialized()
        {
            lock (UltimatumPrioritySync)
            {
                ActiveUltimatumModifierPriority ??= [];

                if (ActiveUltimatumModifierPriority.Count == 0)
                {
                    if (HostGame.IsPoE2 && UltimatumModifierPriority is { Count: > 0 })
                    {
                        // Older PoE2 settings automatically saved this mixed host default even though the priority UI was unavailable.
                        var previousDefaults = UltimatumModifiersConstants.AllModifierNames
                            .AsValueEnumerable().Where(static name => !name.StartsWith("Wager of ", StringComparison.OrdinalIgnoreCase));
                        if (UltimatumModifierPriority.AsValueEnumerable().SequenceEqual(previousDefaults, StringComparer.OrdinalIgnoreCase))
                        {
                            ResetUltimatumModifierPriorityDefaults();
                            return;
                        }
                        HashSet<string> available = new(UltimatumModifiersConstants.PoE2DefaultPriority, StringComparer.OrdinalIgnoreCase);
                        ActiveUltimatumModifierPriority = UltimatumModifierPriority.AsValueEnumerable().Where(available.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                        foreach (string modifier in UltimatumModifiersConstants.PoE2DefaultPriority)
                            if (!ActiveUltimatumModifierPriority.AsValueEnumerable().Contains(modifier, StringComparer.OrdinalIgnoreCase))
                                ActiveUltimatumModifierPriority.Add(modifier);
                        return;
                    }
                    ResetUltimatumModifierPriorityDefaults();
                    return;
                }

                string[] defaults = HostGame.IsPoE2 ? UltimatumModifiersConstants.PoE2DefaultPriority : UltimatumModifiersConstants.AllModifierNames;
                HashSet<string> valid = new(defaults, StringComparer.OrdinalIgnoreCase);
                HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

                List<string> sanitized = ActiveUltimatumModifierPriority.AsValueEnumerable()
                    .Where(modifier => !string.IsNullOrWhiteSpace(modifier) && valid.Contains(modifier) && seen.Add(modifier))
                    .ToList();

                foreach (string modifier in defaults)
                    if (seen.Add(modifier))
                        sanitized.Add(modifier);


                ActiveUltimatumModifierPriority = sanitized;
            }
        }

        internal void EnsureUltimatumTakeRewardModifiersInitialized()
        {
            UltimatumTakeRewardModifierNames ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            UltimatumContinueModifierNames ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (UltimatumTakeRewardModifierNames.Count == 0 && UltimatumContinueModifierNames.Count == 0)
            {
                UltimatumContinueModifierNames = new HashSet<string>(UltimatumModifiersConstants.AllModifierNamesWithStages, StringComparer.OrdinalIgnoreCase);
                return;
            }

            HashSet<string> allowed = new(UltimatumModifiersConstants.AllModifierNamesWithStages, StringComparer.OrdinalIgnoreCase);
            SettingsDefaultsService.SanitizeMutuallyExclusiveSets(
                UltimatumTakeRewardModifierNames,
                UltimatumContinueModifierNames,
                allowed,
                UltimatumModifiersConstants.AllModifierNamesWithStages);
        }
    }
}
