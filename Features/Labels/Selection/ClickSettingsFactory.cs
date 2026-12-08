namespace ClickIt.Features.Labels.Selection
{
    internal sealed class ClickSettingsFactory(
        ClickItSettings settings,
        IMechanicPrioritySnapshotProvider mechanicPrioritySnapshotProvider,
        Func<IReadOnlyList<LabelOnGround>?, bool> hasLazyModeRestrictedItems,
        Func<Keys, bool> isClickHotkeyHeld,
        GameController? gameController = null)
    {
        private readonly ClickItSettings _settings = settings;
        private readonly IMechanicPrioritySnapshotProvider _mechanicPrioritySnapshotProvider = mechanicPrioritySnapshotProvider;
        private readonly Func<IReadOnlyList<LabelOnGround>?, bool> _hasLazyModeRestrictedItems = hasLazyModeRestrictedItems;
        private readonly Func<Keys, bool> _isClickHotkeyHeld = isClickHotkeyHeld;

        internal ClickSettings Create(IReadOnlyList<LabelOnGround>? allLabels)
        {
            bool hasRestricted = _hasLazyModeRestrictedItems(allLabels);
            bool hotkeyHeld = _isClickHotkeyHeld(_settings.ClickLabelKeyBinding);
            bool applyLazyRestrictions = _settings.LazyMode.Value && hasRestricted && !hotkeyHeld;

            bool settlersOreEnabled = !applyLazyRestrictions;
            bool leagueChestsEnabled = !applyLazyRestrictions;
            IReadOnlySet<string> enabledLeagueChestSpecificIds = BuildEnabledLeagueChestSpecificIds(_settings, leagueChestsEnabled, includeDelve: !HostGame.IsPoE2);
            IReadOnlyList<string> mechanicPriorities = _settings.GetMechanicPriorityOrder();
            IReadOnlyCollection<string> ignoreDistance = _settings.GetMechanicPriorityIgnoreDistanceIds();
            IReadOnlyDictionary<string, int> ignoreDistanceWithinByMechanicId = _settings.GetMechanicPriorityIgnoreDistanceWithinById();
            MechanicPrioritySnapshot mechanicPrioritySnapshot = _mechanicPrioritySnapshotProvider.Refresh(
                mechanicPriorities,
                ignoreDistance,
                ignoreDistanceWithinByMechanicId);

            return new ClickSettings
            {
                DelveEncounterComplete = !HostGame.IsPoE2 && MechanicClassifier.HasVisibleDelveCompletionLabel(allLabels),
                DelveStrongboxEncounterActive = HostGame.IsPoE2 ? null : MechanicClassifier.GetDelveStrongboxEncounterActive(gameController, allLabels),
                ClickDistanceEnabled = _settings.ClickDistanceEnabled.Value,
                ClickDistance = _settings.ClickDistance.Value,
                ClickItems = _settings.ClickItems.Value,
                ItemTypeWhitelistMetadata = _settings.GetItemTypeWhitelistMetadataIdentifiers(),
                ItemTypeBlacklistMetadata = _settings.GetItemTypeBlacklistMetadataIdentifiers(),
                ClickBasicChests = _settings.ClickBasicChests.Value,
                ClickLeagueChests = leagueChestsEnabled,
                ClickLeagueChestsOther = leagueChestsEnabled && _settings.ClickLeagueChestsOther.Value,
                EnabledLeagueChestSpecificIds = enabledLeagueChestSpecificIds,
                ClickDoors = _settings.ClickDoors.Value,
                ClickHeistDoors = _settings.ClickHeistDoors.Value,
                ClickLevers = _settings.ClickLevers.Value,
                ClickAreaTransitions = _settings.ClickAreaTransitions.Value,
                ClickLabyrinthTrials = _settings.ClickLabyrinthTrials.Value,
                ClickHarvest = _settings.ClickHarvest.Value,
                HarvestBossSeeds = _settings.HarvestBossSeeds.Value,
                ClickSulphite = !HostGame.IsPoE2 && _settings.ClickSulphiteVeins.Value,
                ClickAzurite = !HostGame.IsPoE2 && _settings.ClickAzuriteVeins.Value,
                ClickAzuriteOnGround = !HostGame.IsPoE2 && _settings.ClickAzuriteOnGround.Value,
                ClickDelveSpawners = !HostGame.IsPoE2 && _settings.ClickDelveSpawners.Value,
                ClickDelveCrawler = !HostGame.IsPoE2 && _settings.ClickDelveCrawler.Value,
                ClickSimulacrum = _settings.ClickSimulacrum.Value,
                HighlightEater = _settings.HighlightEaterAltars.Value,
                HighlightExarch = _settings.HighlightExarchAltars.Value,
                ClickEater = _settings.ClickEaterAltars.Value,
                ClickExarch = _settings.ClickExarchAltars.Value,
                CorruptEssences = EssenceService.HasCorruptionSelection(_settings),
                ClickEssences = _settings.ClickEssences.Value,
                ClickCrafting = _settings.ClickCraftingRecipes.Value,
                ClickBreach = _settings.ClickBreachNodes.Value,
                ClickSettlersOre = settlersOreEnabled && _settings.ClickSettlersOre.Value,
                ClickSettlersCrimsonIron = settlersOreEnabled && _settings.ClickSettlersCrimsonIron.Value,
                ClickSettlersCopper = settlersOreEnabled && _settings.ClickSettlersCopper.Value,
                ClickSettlersPetrifiedWood = settlersOreEnabled && _settings.ClickSettlersPetrifiedWood.Value,
                ClickSettlersBismuth = settlersOreEnabled && _settings.ClickSettlersBismuth.Value,
                ClickSettlersVerisium = settlersOreEnabled && _settings.ClickSettlersVerisium.Value,
                ClickStrongboxes = _settings.ClickStrongboxes.Value,
                StrongboxClickMetadata = _settings.GetStrongboxClickMetadataIdentifiers(),
                StrongboxDontClickMetadata = _settings.GetStrongboxDontClickMetadataIdentifiers(),
                ClickSanctum = _settings.ClickSanctum.Value,
                ClickBetrayal = _settings.ClickBetrayal.Value,
                ClickBetrayalCorpseSculpture = _settings.ClickBetrayalCorpseSculpture.Value,
                ClickBlight = _settings.ClickBlight.Value,
                ClickBlightPump = _settings.ClickBlightPump.Value,
                ClickAlvaTempleDoors = _settings.ClickAlvaTempleDoors.Value,
                ClickLegionPillars = _settings.ClickLegionPillars.Value,
                ClickBeyond = _settings.ClickBeyond.Value,
                ClickSentinel = _settings.ClickSentinel.Value,
                ClickFates = _settings.ClickFates.Value,
                ClickMemories = _settings.ClickMemories.Value,
                ClickRitualInitiate = _settings.ClickRitualInitiate.Value,
                ClickRitualCompleted = _settings.ClickRitualCompleted.Value,
                ClickInitialUltimatum = _settings.IsInitialUltimatumClickEnabled(),
                ClickOtherUltimatum = _settings.IsOtherUltimatumClickEnabled(),
                ClickUltimatumCursedCurrency = _settings.ClickUltimatumCursedCurrency.Value,
                MechanicPriorityIndexMap = mechanicPrioritySnapshot.PriorityIndexMap,
                IgnoreDistanceMechanicIds = mechanicPrioritySnapshot.IgnoreDistanceSet,
                IgnoreDistanceWithinByMechanicId = mechanicPrioritySnapshot.IgnoreDistanceWithinByMechanicId,
                MechanicPriorityDistancePenalty = _settings.MechanicPriorityDistancePenalty.Value,
            };
        }

        private static readonly HashSet<string> s_emptyEnabledLeagueChestIds = new(StringComparer.OrdinalIgnoreCase);

        // Publish flags and IDs together so concurrent click paths cannot observe mismatched snapshots.
        private sealed record LeagueChestSnapshot(long Flags, HashSet<string> Ids);
        private static LeagueChestSnapshot? s_cachedLeagueChestSnapshot;
        private static readonly string[] s_leagueChestIdsByBit =
        [
            MechanicIds.MirageGoldenDjinnCache, MechanicIds.MirageSilverDjinnCache, MechanicIds.MirageBronzeDjinnCache,
            MechanicIds.HeistSecureLocker, MechanicIds.HeistSecureRepository, MechanicIds.HeistHazards,
            MechanicIds.BlightCyst, MechanicIds.LegionChest, MechanicIds.BreachGraspingCoffers,
            MechanicIds.SynthesisSynthesisedStash, MechanicIds.AllflameCursedTreasure, MechanicIds.AllflameBrinerotPlunder,
            MechanicIds.AllflameCoralNest, MechanicIds.DelveResonatorStash, MechanicIds.DelveMaps,
            MechanicIds.DelveSpecialArmour, MechanicIds.DelveSpecialWeapon, MechanicIds.DelveSpecialTrinket,
            MechanicIds.DelveCurrency, MechanicIds.DelveFallbackJewellery, MechanicIds.DelveFallbackArmour,
            MechanicIds.DelveFallbackWeapons, MechanicIds.DelveFlareChests, MechanicIds.DelveDynamiteChests,
            MechanicIds.DelveFossil, MechanicIds.DelveEssence
        ];

        internal static IReadOnlySet<string> BuildEnabledLeagueChestSpecificIds(ClickItSettings settings, bool leagueChestsEnabled, bool includeDelve = true)
        {
            if (!leagueChestsEnabled)
                return s_emptyEnabledLeagueChestIds;

            long flags = PackLeagueChestFlags(settings);
            if (!includeDelve)
                flags &= (1L << 13) - 1; // Bits 13-25 are Delve-specific chest IDs.
            LeagueChestSnapshot? snapshot = Volatile.Read(ref s_cachedLeagueChestSnapshot);
            if (snapshot != null && flags == snapshot.Flags)
                return snapshot.Ids;

            HashSet<string> enabled = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < s_leagueChestIdsByBit.Length; i++)
                if ((flags & (1L << i)) != 0)
                    enabled.Add(s_leagueChestIdsByBit[i]);
            Volatile.Write(ref s_cachedLeagueChestSnapshot, new LeagueChestSnapshot(flags, enabled));
            return enabled;
        }

        // Keep the bit order aligned with s_leagueChestIdsByBit.
        private static long PackLeagueChestFlags(ClickItSettings settings)
        {
            long flags = 0;
            if (settings.ClickMirageGoldenDjinnCache.Value) flags |= 1L << 0;
            if (settings.ClickMirageSilverDjinnCache.Value) flags |= 1L << 1;
            if (settings.ClickMirageBronzeDjinnCache.Value) flags |= 1L << 2;
            if (settings.ClickHeistSecureLocker.Value) flags |= 1L << 3;
            if (settings.ClickHeistSecureRepository.Value) flags |= 1L << 4;
            if (settings.ClickHeistHazards.Value) flags |= 1L << 5;
            if (settings.ClickBlightCyst.Value) flags |= 1L << 6;
            if (settings.ClickLegionChest.Value) flags |= 1L << 7;
            if (settings.ClickBreachGraspingCoffers.Value) flags |= 1L << 8;
            if (settings.ClickSynthesisSynthesisedStash.Value) flags |= 1L << 9;
            if (settings.ClickAllflameCursedTreasure.Value) flags |= 1L << 10;
            if (settings.ClickAllflameBrinerotPlunder.Value) flags |= 1L << 11;
            if (settings.ClickAllflameCoralNest.Value) flags |= 1L << 12;
            if (settings.ClickDelveResonatorStash.Value) flags |= 1L << 13;
            if (settings.ClickDelveMaps.Value) flags |= 1L << 14;
            if (settings.ClickDelveSpecialArmour.Value) flags |= 1L << 15;
            if (settings.ClickDelveSpecialWeapon.Value) flags |= 1L << 16;
            if (settings.ClickDelveSpecialTrinket.Value) flags |= 1L << 17;
            if (settings.ClickDelveCurrency.Value) flags |= 1L << 18;
            if (settings.ClickDelveFallbackJewellery.Value) flags |= 1L << 19;
            if (settings.ClickDelveFallbackArmour.Value) flags |= 1L << 20;
            if (settings.ClickDelveFallbackWeapons.Value) flags |= 1L << 21;
            if (settings.ClickDelveFlareChests.Value) flags |= 1L << 22;
            if (settings.ClickDelveDynamiteChests.Value) flags |= 1L << 23;
            if (settings.ClickDelveFossil.Value) flags |= 1L << 24;
            if (settings.ClickDelveEssence.Value) flags |= 1L << 25;
            return flags;
        }

    }
}
