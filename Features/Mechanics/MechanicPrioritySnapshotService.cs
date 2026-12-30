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
            (MechanicIds.Simulacrum, MechanicIds.SimulacrumEscalation),
            (MechanicIds.Simulacrum, MechanicIds.SimulacrumEndMirror),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumWindow),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumCursedCurrency),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumEntrancePedestal),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumCorruptionTrial),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumSoulCores),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumTrialRewards),
            (MechanicIds.UltimatumInitialOverlay, MechanicIds.UltimatumWaveRewardChest),
            (MechanicIds.RitualInitiate, MechanicIds.RitualCompleted),
            (MechanicIds.AltarsSearingExarch, MechanicIds.AltarsEaterOfWorlds),
            (MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersCopper),
            (MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersPetrifiedWood),
            (MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersBismuth),
            (MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersHourglass),
            (MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersVerisium),
            (MechanicIds.SettlersCrimsonIron, MechanicIds.LostShipment),
            (MechanicIds.StoneAltar, MechanicIds.PrecursorRelay),
            (MechanicIds.StoneAltar, MechanicIds.PrecursorBeacon),
            (MechanicIds.StoneAltar, MechanicIds.CorruptedPrecursorBeacon),
            (MechanicIds.StoneAltar, MechanicIds.VesselOfEstazunti),
            (MechanicIds.StoneAltar, MechanicIds.TemporalTether),
            (MechanicIds.StoneAltar, MechanicIds.DraiochtHengestone),
            (MechanicIds.StoneAltar, MechanicIds.RunicSeal),
            (MechanicIds.StoneAltar, MechanicIds.EzomyteMegalithRocks),
            (MechanicIds.StoneAltar, MechanicIds.EzomyteMegalithEmpoweredRune),
            (MechanicIds.StoneAltar, MechanicIds.DeliriumGrandMirror),
            (MechanicIds.StoneAltar, MechanicIds.Ballista),
            (MechanicIds.BasicChests, MechanicIds.SetAblaze),
            (MechanicIds.HeistSecureLocker, MechanicIds.HeistSecureRepository),
            (MechanicIds.HeistSecureLocker, MechanicIds.HeistHazards),
            (MechanicIds.HeistSecureLocker, MechanicIds.HeistDoors),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveAzuriteVeins),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveAzuriteOnGround),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveEncounterInitiators),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveCrawler),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.IceCavesFossil),
            (MechanicIds.Fates, MechanicIds.FatesBoss),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsCorpse),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsWarProvisions),
            (MechanicIds.Betrayal, MechanicIds.BetrayalCorpseSculpture),
            (MechanicIds.Harvest, MechanicIds.HarvestBossSeeds),
            (MechanicIds.Blight, MechanicIds.BlightTowers),
            (MechanicIds.LeagueChests, MechanicIds.MirageGoldenDjinnCache),
            (MechanicIds.LeagueChests, MechanicIds.MirageSilverDjinnCache),
            (MechanicIds.LeagueChests, MechanicIds.MirageBronzeDjinnCache),
            (MechanicIds.Blight, MechanicIds.BlightCyst),
            (MechanicIds.LegionPillars, MechanicIds.LegionChest),
            (MechanicIds.BreachNodes, MechanicIds.BreachGraspingCoffers),
            (MechanicIds.LeagueChests, MechanicIds.AbyssChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssFinalDepthsChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssWeaponChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssGenericChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssArmourChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssCurrencyChests),
            (MechanicIds.LeagueChests, MechanicIds.AbyssJewelleryChests),
            (MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionChests),
            (MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionBetterCurrencyChests),
            (MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionCurrencyChests),
            (MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionUniqueChests),
            (MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionGenericChests),
            (MechanicIds.ExpeditionShatterRemnants, MechanicIds.ExpeditionOtherChests),
            (MechanicIds.Sanctum, MechanicIds.SekhemasCaches),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsChests),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsSmallChests),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsTreasuryChests),
            (MechanicIds.Sanctum, MechanicIds.SanctumBasicChests),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsSpoilsChests),
            (MechanicIds.Conquerors, MechanicIds.ConquerorsGoldCoffers),
            (MechanicIds.VaalBeacon, MechanicIds.VaalBeaconChests),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveResonatorStash),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveFossil),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveEssence),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveMaps),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveFlareChests),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveDynamiteChests),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveSpecialArmour),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveSpecialWeapon),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveSpecialTrinket),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveCurrency),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveFallbackJewellery),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveFallbackArmour),
            (MechanicIds.DelveSulphiteVeins, MechanicIds.DelveFallbackWeapons),
            (MechanicIds.LeagueChests, MechanicIds.SynthesisSynthesisedStash),
            (MechanicIds.LeagueChests, MechanicIds.AllflameCursedTreasure),
            (MechanicIds.LeagueChests, MechanicIds.AllflameBrinerotPlunder),
            (MechanicIds.LeagueChests, MechanicIds.AllflameCoralNest),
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
