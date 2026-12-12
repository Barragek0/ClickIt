namespace ClickIt.Features.Mechanics
{
    internal readonly record struct MechanicPrioritySnapshot(
        IReadOnlyDictionary<string, int> PriorityIndexMap,
        IReadOnlySet<string> IgnoreDistanceSet,
        IReadOnlyDictionary<string, int> IgnoreDistanceWithinByMechanicId);

    internal sealed class MechanicPrioritySnapshotService : IMechanicPrioritySnapshotProvider
    {
        private static readonly IReadOnlyDictionary<string, int> EmptyPriorityMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly IReadOnlySet<string> EmptyIgnoreDistanceSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly IReadOnlyDictionary<string, int> EmptyIgnoreDistanceWithinMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private IReadOnlyList<string>? _cachedPriorityOrder;
        private IReadOnlyCollection<string>? _cachedIgnoreDistanceIds;
        private IReadOnlyDictionary<string, int>? _cachedIgnoreDistanceWithinById;

        private IReadOnlyDictionary<string, int> _priorityIndexMap = EmptyPriorityMap;
        private IReadOnlySet<string> _ignoreDistanceSet = EmptyIgnoreDistanceSet;
        private IReadOnlyDictionary<string, int> _ignoreDistanceWithinMap = EmptyIgnoreDistanceWithinMap;

        internal MechanicPrioritySnapshot Refresh(
            IReadOnlyList<string> mechanicPriorities,
            IReadOnlyCollection<string> ignoreDistance,
            IReadOnlyDictionary<string, int> ignoreDistanceWithinByMechanicId)
        {
            if (!ReferenceEquals(_cachedPriorityOrder, mechanicPriorities))
            {
                _cachedPriorityOrder = mechanicPriorities;
                _priorityIndexMap = BuildPriorityIndexMap(mechanicPriorities);
            }

            if (!ReferenceEquals(_cachedIgnoreDistanceIds, ignoreDistance))
            {
                _cachedIgnoreDistanceIds = ignoreDistance;
                HashSet<string> expandedIgnoreDistanceSet = new(ignoreDistance, StringComparer.OrdinalIgnoreCase);
                AddIgnoreDistanceAliasesFromGroups(expandedIgnoreDistanceSet);
                _ignoreDistanceSet = expandedIgnoreDistanceSet;
            }

            if (!ReferenceEquals(_cachedIgnoreDistanceWithinById, ignoreDistanceWithinByMechanicId))
            {
                _cachedIgnoreDistanceWithinById = ignoreDistanceWithinByMechanicId;
                Dictionary<string, int> expandedIgnoreDistanceWithinMap = new(ignoreDistanceWithinByMechanicId, StringComparer.OrdinalIgnoreCase);
                AddGroupAliasesToIndexMap(expandedIgnoreDistanceWithinMap);
                _ignoreDistanceWithinMap = expandedIgnoreDistanceWithinMap;
            }

            return Snapshot;
        }

        internal MechanicPrioritySnapshot Snapshot
            => new(_priorityIndexMap, _ignoreDistanceSet, _ignoreDistanceWithinMap);

        MechanicPrioritySnapshot IMechanicPrioritySnapshotProvider.Refresh(
            IReadOnlyList<string> mechanicPriorities,
            IReadOnlyCollection<string> ignoreDistance,
            IReadOnlyDictionary<string, int> ignoreDistanceWithinByMechanicId)
            => Refresh(mechanicPriorities, ignoreDistance, ignoreDistanceWithinByMechanicId);

        MechanicPrioritySnapshot IMechanicPrioritySnapshotProvider.Snapshot
            => Snapshot;

        private static Dictionary<string, int> BuildPriorityIndexMap(IReadOnlyList<string> priorities)
        {
            Dictionary<string, int> map = new(StringComparer.OrdinalIgnoreCase);
            int visibleIndex = 0;
            for (int i = 0; i < priorities.Count; i++)
            {
                string id = priorities[i] ?? string.Empty;
                if (id.Length > 0)
                {
                    map.TryAdd(id, HostGame.IsPoE2 ? visibleIndex : i);
                    if (!HostGame.IsPoE2 || MechanicPriorityCatalog.IsAvailable(id, isPoE2: true))
                        visibleIndex++;
                }
            }

            AddGroupAliasesToIndexMap(map);

            return map;
        }

        private static readonly (string Group, string Specific)[] GroupAliases =
        [
            (MechanicIds.LeagueChests, MechanicIds.MirageGoldenDjinnCache),
            (MechanicIds.LeagueChests, MechanicIds.MirageSilverDjinnCache),
            (MechanicIds.LeagueChests, MechanicIds.MirageBronzeDjinnCache),
            (MechanicIds.LeagueChests, MechanicIds.HeistSecureLocker),
            (MechanicIds.LeagueChests, MechanicIds.HeistSecureRepository),
            (MechanicIds.LeagueChests, MechanicIds.HeistHazards),
            (MechanicIds.LeagueChests, MechanicIds.BlightCyst),
            (MechanicIds.LeagueChests, MechanicIds.LegionChest),
            (MechanicIds.LeagueChests, MechanicIds.BreachGraspingCoffers),
            (MechanicIds.LeagueChests, MechanicIds.AbyssChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssFinalDepthsChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssWeaponChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssGenericChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssArmourChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssCurrencyChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssJewelleryChests),
            (MechanicIds.LeagueChests, MechanicIds.ExpeditionChests),
            (MechanicIds.LeagueChests, MechanicIds.ExpeditionBetterCurrencyChests),
            (MechanicIds.LeagueChests, MechanicIds.ExpeditionCurrencyChests),
            (MechanicIds.LeagueChests, MechanicIds.ExpeditionUniqueChests),
            (MechanicIds.LeagueChests, MechanicIds.ExpeditionGenericChests),
            (MechanicIds.LeagueChests, MechanicIds.ExpeditionOtherChests),
            (MechanicIds.LeagueChests, MechanicIds.SekhemasCaches),
            (MechanicIds.LeagueChests, MechanicIds.ConquerorsChests),
            (MechanicIds.LeagueChests, MechanicIds.ConquerorsSmallChests),
            (MechanicIds.LeagueChests, MechanicIds.ConquerorsTreasuryChests),
            (MechanicIds.LeagueChests, MechanicIds.SanctumBasicChests),
            (MechanicIds.LeagueChests, MechanicIds.UltimatumWaveRewardChest),
            (MechanicIds.LeagueChests, MechanicIds.ConquerorsSpoilsChests),
            (MechanicIds.LeagueChests, MechanicIds.VaalBeaconChests),
            (MechanicIds.LeagueChests, MechanicIds.DelveResonatorStash),
            (MechanicIds.LeagueChests, MechanicIds.DelveFossil),
            (MechanicIds.LeagueChests, MechanicIds.DelveEssence),
            (MechanicIds.LeagueChests, MechanicIds.DelveMaps),
            (MechanicIds.LeagueChests, MechanicIds.DelveFlareChests),
            (MechanicIds.LeagueChests, MechanicIds.DelveDynamiteChests),
            (MechanicIds.LeagueChests, MechanicIds.DelveSpecialArmour),
            (MechanicIds.LeagueChests, MechanicIds.DelveSpecialWeapon),
            (MechanicIds.LeagueChests, MechanicIds.DelveSpecialTrinket),
            (MechanicIds.LeagueChests, MechanicIds.DelveCurrency),
            (MechanicIds.LeagueChests, MechanicIds.DelveFallbackJewellery),
            (MechanicIds.LeagueChests, MechanicIds.DelveFallbackArmour),
            (MechanicIds.LeagueChests, MechanicIds.DelveFallbackWeapons),
            (MechanicIds.LeagueChests, MechanicIds.SynthesisSynthesisedStash),
            (MechanicIds.LeagueChests, MechanicIds.AllflameCursedTreasure),
            (MechanicIds.LeagueChests, MechanicIds.AllflameBrinerotPlunder),
            (MechanicIds.LeagueChests, MechanicIds.AllflameCoralNest),
            (MechanicIds.Doors, MechanicIds.HeistDoors),
            (MechanicIds.Doors, MechanicIds.AbyssDoors),
            (MechanicIds.Doors, MechanicIds.TreasuryDoors),
            (MechanicIds.Doors, MechanicIds.AlvaTempleDoors),
        ];

        private static void AddGroupAliasesToIndexMap(Dictionary<string, int> map)
        {
            foreach ((string group, string specific) in GroupAliases)
            {
                if (map.ContainsKey(specific) || !map.TryGetValue(group, out int groupIndex))
                    continue;
                map[specific] = groupIndex;
            }
        }

        private static void AddIgnoreDistanceAliasesFromGroups(HashSet<string> ignoreDistanceSet)
        {
            foreach ((string group, string specific) in GroupAliases)
            {
                if (ignoreDistanceSet.Contains(group))
                    ignoreDistanceSet.Add(specific);
            }
        }
    }
}
