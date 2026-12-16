namespace ClickIt.Core.Settings.Normalization
{
    internal static class MechanicPriorityLegacyNormalizer
    {
        internal static void Normalize(ClickItSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            HashSet<string> normalizedIgnoreDistance = settings.MechanicPriorityIgnoreDistanceIds.AsValueEnumerable()
                .SelectMany(ExpandLegacyMechanicId).Where(static id => !string.IsNullOrWhiteSpace(id))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (normalizedIgnoreDistance.Count > 0)
                settings.MechanicPriorityIgnoreDistanceIds = normalizedIgnoreDistance;

            if (settings.MechanicPriorityIgnoreDistanceWithinById.Count == 0)
                return;

            Dictionary<string, int> normalizedWithinById = new(StringComparer.OrdinalIgnoreCase);
            // Prefer the first saved priority when several old rows collapse into one.
            foreach (string id in settings.MechanicPriorityOrder.Concat(settings.MechanicPriorityIgnoreDistanceWithinById.Keys))
            {
                if (string.IsNullOrWhiteSpace(id) || !settings.MechanicPriorityIgnoreDistanceWithinById.TryGetValue(id, out int value))
                    continue;
                foreach (string expandedId in ExpandLegacyMechanicId(id))
                {
                    if (string.IsNullOrWhiteSpace(expandedId))
                        continue;

                    normalizedWithinById.TryAdd(expandedId, value);
                }
            }

            if (normalizedWithinById.Count > 0)
                settings.MechanicPriorityIgnoreDistanceWithinById = normalizedWithinById;
        }

        internal static IEnumerable<string> ExpandLegacyMechanicId(string? mechanicId)
        {
            if (string.IsNullOrWhiteSpace(mechanicId))
                yield break;

            string groupedId = MechanicPriorityCatalog.GetPriorityGroupId(mechanicId);
            if (!string.Equals(groupedId, mechanicId, StringComparison.OrdinalIgnoreCase))
            {
                yield return groupedId;
                yield break;
            }

            if (mechanicId.Equals("sulphite-veins", StringComparison.OrdinalIgnoreCase))
            {
                yield return MechanicIds.DelveSulphiteVeins;
                yield break;
            }

            if (mechanicId.Equals("azurite-veins", StringComparison.OrdinalIgnoreCase))
            {
                yield return MechanicIds.DelveSulphiteVeins;
                yield break;
            }

            if (mechanicId.Equals("delve-spawners", StringComparison.OrdinalIgnoreCase))
            {
                yield return MechanicIds.DelveSulphiteVeins;
                yield break;
            }

            if (mechanicId.Equals(MechanicIds.TreasuryDoors, StringComparison.OrdinalIgnoreCase)
                || mechanicId.Equals(MechanicIds.AbyssDoors, StringComparison.OrdinalIgnoreCase)
                || mechanicId.Equals(MechanicIds.HeistDoors, StringComparison.OrdinalIgnoreCase)
                || mechanicId.Equals(MechanicIds.AlvaTempleDoors, StringComparison.OrdinalIgnoreCase))
            {
                yield return MechanicIds.Doors;
                yield break;
            }

            yield return mechanicId;
        }
    }
}
