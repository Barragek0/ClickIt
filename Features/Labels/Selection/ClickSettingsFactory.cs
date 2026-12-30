namespace ClickIt.Features.Labels.Selection
{
    internal sealed class ClickSettingsFactory(
        ClickItSettings settings,
        IMechanicPrioritySnapshotProvider mechanicPrioritySnapshotProvider,
        Func<IReadOnlyList<LabelOnGround>?, bool> hasLazyModeRestrictedItems,
        Func<Keys, bool> isClickHotkeyHeld,
        GameController? gameController = null,
        Func<bool>? isClickHotkeyActive = null)
    {
        private readonly ClickItSettings _settings = settings;
        private readonly IMechanicPrioritySnapshotProvider _mechanicPrioritySnapshotProvider = mechanicPrioritySnapshotProvider;
        private readonly Func<IReadOnlyList<LabelOnGround>?, bool> _hasLazyModeRestrictedItems = hasLazyModeRestrictedItems;
        private readonly Func<Keys, bool> _isClickHotkeyHeld = isClickHotkeyHeld;

        internal ClickSettings Create(IReadOnlyList<LabelOnGround>? allLabels)
        {
            bool hasRestricted = _hasLazyModeRestrictedItems(allLabels);
            bool hotkeyHeld = isClickHotkeyActive?.Invoke() ?? Keyboard.IsHotkeyDown(_settings.ClickLabelKey, _isClickHotkeyHeld);
            bool applyLazyRestrictions = _settings.LazyMode.Value && hasRestricted && !hotkeyHeld;

            bool poe1MechanicsAvailable = !HostGame.IsPoE2;
            bool settlersOreEnabled = poe1MechanicsAvailable && !applyLazyRestrictions;
            bool leagueChestsEnabled = !applyLazyRestrictions;
            IReadOnlySet<string> enabledLeagueChestSpecificIds = BuildEnabledLeagueChestSpecificIds(_settings, leagueChestsEnabled, isPoE2: HostGame.IsPoE2);
            (IReadOnlyList<string> mechanicPriorities, IReadOnlyCollection<string> ignoreDistance,
                IReadOnlyDictionary<string, int> ignoreDistanceWithinByMechanicId) = _settings.GetMechanicPrioritySettings();
            MechanicPrioritySnapshot mechanicPrioritySnapshot = _mechanicPrioritySnapshotProvider.Refresh(
                mechanicPriorities,
                ignoreDistance,
                ignoreDistanceWithinByMechanicId);
            (IReadOnlyList<string> itemWhitelist, IReadOnlyList<string> itemBlacklist) = _settings.GetItemTypeMetadataIdentifiers();
            (IReadOnlyList<string> strongboxClick, IReadOnlyList<string> strongboxDontClick) = _settings.GetStrongboxMetadataIdentifiers();
            PricingPreferences pricing = _settings.Pricing ?? new();
            PricingReadContext? pricingContext = pricing.Pickup.Enabled ? _settings.TransientState.PricingSnapshot?.Invoke() : null;

            return new ClickSettings
            {
                DelveEncounterComplete = !HostGame.IsPoE2 && MechanicClassifier.HasVisibleDelveCompletionLabel(allLabels),
                DelveStrongboxEncounterActive = HostGame.IsPoE2 ? null : MechanicClassifier.GetDelveStrongboxEncounterActive(gameController, allLabels),
                ClickDistanceEnabled = _settings.ClickDistanceEnabled.Value,
                ClickDistance = _settings.ClickDistance.Value,
                ClickItems = _settings.ClickItems.Value,
                PricingPreferences = pricing,
                PricingSnapshot = pricingContext?.GetSelectedSnapshot(pricing, HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1),
                ItemTypeWhitelistMetadata = itemWhitelist,
                ItemTypeBlacklistMetadata = itemBlacklist,
                ClickBasicChests = _settings.ClickBasicChests.Value,
                ClickOtherRareBasicChests = HostGame.IsPoE2 && _settings.ClickOtherRareBasicChests.Value,
                ClickOtherMagicBasicChests = HostGame.IsPoE2 && _settings.ClickOtherMagicBasicChests.Value,
                ClickOtherNormalBasicChests = HostGame.IsPoE2 && _settings.ClickOtherNormalBasicChests.Value,
                ClickGrelwoodRunicSeal = HostGame.IsPoE2 && _settings.ClickGrelwoodRunicSeal.Value,
                ClickTombOfTheConsortChest = HostGame.IsPoE2 && _settings.ClickTombOfTheConsortChest.Value,
                ClickCemeteryOfTheEternalsSarcophagus = HostGame.IsPoE2 && _settings.ClickCemeteryOfTheEternalsSarcophagus.Value,
                ClickOghamFarmlandsLuteBox = HostGame.IsPoE2 && _settings.ClickOghamFarmlandsLuteBox.Value,
                ClickManorRampartsBody = HostGame.IsPoE2 && _settings.ClickManorRampartsBody.Value,
                ClickVastiriOutskirtsChest = HostGame.IsPoE2 && _settings.ClickVastiriOutskirtsChest.Value,
                ClickTraitorsPassageBellChest = HostGame.IsPoE2 && _settings.ClickTraitorsPassageBellChest.Value,
                ClickTitanGrottoSword = HostGame.IsPoE2 && _settings.ClickTitanGrottoSword.Value,
                ClickDesharFallenDekhara = HostGame.IsPoE2 && _settings.ClickDesharFallenDekhara.Value,
                ClickSpiresOfDesharSisters = HostGame.IsPoE2 && _settings.ClickSpiresOfDesharSisters.Value,
                ClickFaridunWarCache = HostGame.IsPoE2 && _settings.ClickFaridunWarCache.Value,
                ClickImpaledCorpse = HostGame.IsPoE2 && _settings.ClickImpaledCorpse.Value,
                ClickEffigyChest = HostGame.IsPoE2 && _settings.ClickEffigyChest.Value,
                ClickKethChest = HostGame.IsPoE2 && _settings.ClickKethChest.Value,
                ClickKethLowerChest = HostGame.IsPoE2 && _settings.ClickKethLowerChest.Value,
                ClickUnrememberedChest = HostGame.IsPoE2 && _settings.ClickUnrememberedChest.Value,
                ClickDesharCorpseChest = HostGame.IsPoE2 && _settings.ClickDesharCorpseChest.Value,
                ClickPathOfMourningChests = HostGame.IsPoE2 && _settings.ClickPathOfMourningChests.Value,
                ClickSandsweptMarshBasket = HostGame.IsPoE2 && _settings.ClickSandsweptMarshBasket.Value,
                ClickJungleRuinsChests = HostGame.IsPoE2 && _settings.ClickJungleRuinsChests.Value,
                ClickVenomCryptsSarcophagi = HostGame.IsPoE2 && _settings.ClickVenomCryptsSarcophagi.Value,
                ClickVenomCryptsVial = HostGame.IsPoE2 && _settings.ClickVenomCryptsVial.Value,
                ClickChimeralWetlandsChests = HostGame.IsPoE2 && _settings.ClickChimeralWetlandsChests.Value,
                ClickDrownedCityBarrels = HostGame.IsPoE2 && _settings.ClickDrownedCityBarrels.Value,
                ClickIsleOfKinFossil = HostGame.IsPoE2 && _settings.ClickIsleOfKinFossil.Value,
                ClickIsleOfKinFlayedSailer = HostGame.IsPoE2 && _settings.ClickIsleOfKinFlayedSailer.Value,
                ClickKedgeBayDeadMansChest = HostGame.IsPoE2 && _settings.ClickKedgeBayDeadMansChest.Value,
                ClickWhakapanuPetrifiedPirate = HostGame.IsPoE2 && _settings.ClickWhakapanuPetrifiedPirate.Value,
                ClickShrikeIslandCorpseNest = HostGame.IsPoE2 && _settings.ClickShrikeIslandCorpseNest.Value,
                ClickShrikeIslandImpaledKarui = HostGame.IsPoE2 && _settings.ClickShrikeIslandImpaledKarui.Value,
                ClickHeartOfTheTribeChest = HostGame.IsPoE2 && _settings.ClickHeartOfTheTribeChest.Value,
                ClickSingingCavernsBeckoningClam = HostGame.IsPoE2 && _settings.ClickSingingCavernsBeckoningClam.Value,
                ClickHallsOfTheDeadTotem = HostGame.IsPoE2 && _settings.ClickHallsOfTheDeadTotem.Value,
                ClickArastasBells = HostGame.IsPoE2 && _settings.ClickArastasBells.Value,
                ClickExcavationChest = HostGame.IsPoE2 && _settings.ClickExcavationChest.Value,
                ClickOriathHarbourChest = HostGame.IsPoE2 && _settings.ClickOriathHarbourChest.Value,
                ClickPlazaOfPatronsChest = HostGame.IsPoE2 && _settings.ClickPlazaOfPatronsChest.Value,
                ClickTheUndercroftChests = HostGame.IsPoE2 && _settings.ClickTheUndercroftChests.Value,
                ClickSlumsOfTheopolisChests = HostGame.IsPoE2 && _settings.ClickSlumsOfTheopolisChests.Value,
                ClickCisternsChest = HostGame.IsPoE2 && _settings.ClickCisternsChest.Value,
                ClickHallowedTombs = HostGame.IsPoE2 && _settings.ClickHallowedTombs.Value,
                ClickGardensOfCeciliaMazeChests = HostGame.IsPoE2 && _settings.ClickGardensOfCeciliaMazeChests.Value,
                ClickFallenEstates = HostGame.IsPoE2 && _settings.ClickFallenEstates.Value,
                ClickHighTemplarGemChest = HostGame.IsPoE2 && _settings.ClickHighTemplarGemChest.Value,
                ClickHighTemplarCurrency = HostGame.IsPoE2 && _settings.ClickHighTemplarCurrency.Value,
                ClickCradleOfTheNineChests = HostGame.IsPoE2 && _settings.ClickCradleOfTheNineChests.Value,
                ClickProcessionHall = HostGame.IsPoE2 && _settings.ClickProcessionHall.Value,
                ClickNobleTerracesBell = HostGame.IsPoE2 && _settings.ClickNobleTerracesBell.Value,
                ClickSquareOfTheSaviour = HostGame.IsPoE2 && _settings.ClickSquareOfTheSaviour.Value,
                ClickLumeriusLoot = HostGame.IsPoE2 && _settings.ClickLumeriusLoot.Value,
                ClickExpeditionShatterRemnants = HostGame.IsPoE2 && _settings.ClickExpeditionShatterRemnants.Value,
                ClickStoneAltar = HostGame.IsPoE2 && _settings.ClickStoneAltar.Value,
                ClickPrecursorRelay = HostGame.IsPoE2 && _settings.ClickPrecursorRelay.Value,
                ClickPrecursorBeacon = HostGame.IsPoE2 && _settings.ClickPrecursorBeacon.Value,
                ClickCorruptedPrecursorBeacon = HostGame.IsPoE2 && _settings.ClickCorruptedPrecursorBeacon.Value,
                ClickVesselOfEstazunti = HostGame.IsPoE2 && _settings.ClickVesselOfEstazunti.Value,
                ClickTemporalTether = HostGame.IsPoE2 && _settings.ClickTemporalTether.Value,
                ClickDraiochtHengestone = HostGame.IsPoE2 && _settings.ClickDraiochtHengestone.Value,
                ClickRunicSeal = HostGame.IsPoE2 && _settings.ClickRunicSeal.Value,
                ClickEzomyteMegalithRocks = HostGame.IsPoE2 && _settings.ClickEzomyteMegalithRocks.Value,
                ClickEzomyteMegalithEmpoweredRune = HostGame.IsPoE2 && _settings.ClickEzomyteMegalithEmpoweredRune.Value,
                ClickDeliriumGrandMirror = HostGame.IsPoE2 && _settings.ClickDeliriumGrandMirror.Value,
                ClickBallista = HostGame.IsPoE2 && _settings.ClickBallista.Value,
                ClickTheBeastLoot = HostGame.IsPoE2 && _settings.ClickTheBeastLoot.Value,
                ClickAbandonedPrisonLever = HostGame.IsPoE2 && _settings.ClickAbandonedPrisonLever.Value,
                ClickAbandonedPrisonRiotArmaments = HostGame.IsPoE2 && _settings.ClickAbandonedPrisonRiotArmaments.Value,
                ClickJourneysEndExplodingChests = HostGame.IsPoE2 && _settings.ClickJourneysEndExplodingChests.Value,
                ClickIsleOfKinBeastPen = HostGame.IsPoE2 && _settings.ClickIsleOfKinBeastPen.Value,
                ClickIsleOfKinRhoaPen = HostGame.IsPoE2 && _settings.ClickIsleOfKinRhoaPen.Value,
                ClickUtzaalGoldenIdol = HostGame.IsPoE2 && _settings.ClickUtzaalGoldenIdol.Value,
                ClickAggoratExceptionalIdol = HostGame.IsPoE2 && _settings.ClickAggoratExceptionalIdol.Value,
                ClickUtzaalChests = HostGame.IsPoE2 && _settings.ClickUtzaalChests.Value,
                ClickLeagueChests = leagueChestsEnabled,
                ClickLeagueChestsOther = poe1MechanicsAvailable && leagueChestsEnabled && _settings.ClickLeagueChestsOther.Value,
                EnabledLeagueChestSpecificIds = enabledLeagueChestSpecificIds,
                ClickDoors = _settings.ClickDoors.Value,
                ClickAbyssDoors = HostGame.IsPoE2 && _settings.ClickAbyssDoors.Value,
                ClickTreasuryDoors = HostGame.IsPoE2 && _settings.ClickTreasuryDoors.Value,
                ClickHeistDoors = poe1MechanicsAvailable && _settings.ClickHeistDoors.Value,
                ClickLevers = _settings.ClickLevers.Value,
                ClickAreaTransitions = _settings.ClickAreaTransitions.Value,
                ClickLabyrinthTrials = poe1MechanicsAvailable && _settings.ClickLabyrinthTrials.Value,
                ClickHarvest = poe1MechanicsAvailable && _settings.ClickHarvest.Value,
                HarvestBossSeeds = poe1MechanicsAvailable && _settings.HarvestBossSeeds.Value,
                ClickSulphite = !HostGame.IsPoE2 && _settings.ClickSulphiteVeins.Value,
                ClickAzurite = !HostGame.IsPoE2 && _settings.ClickAzuriteVeins.Value,
                ClickAzuriteOnGround = !HostGame.IsPoE2 && _settings.ClickAzuriteOnGround.Value,
                ClickDelveSpawners = !HostGame.IsPoE2 && _settings.ClickDelveSpawners.Value,
                ClickDelveCrawler = !HostGame.IsPoE2 && _settings.ClickDelveCrawler.Value,
                ClickSimulacrum = _settings.ClickSimulacrum.Value,
                ClickSimulacrumEndMirror = HostGame.IsPoE2 && _settings.ClickSimulacrumEndMirror.Value,
                SimulacrumEscalationChoice = HostGame.IsPoE2 ? _settings.SimulacrumEscalationChoice.Value : 0,
                HighlightEater = poe1MechanicsAvailable && _settings.HighlightEaterAltars.Value,
                HighlightExarch = poe1MechanicsAvailable && _settings.HighlightExarchAltars.Value,
                ClickEater = poe1MechanicsAvailable && _settings.ClickEaterAltars.Value,
                ClickExarch = poe1MechanicsAvailable && _settings.ClickExarchAltars.Value,
                CorruptEssences = EssenceService.HasCorruptionSelection(_settings),
                ClickEssences = _settings.ClickEssences.Value,
                ClickCrafting = _settings.ClickCraftingRecipes.Value,
                ClickBreach = _settings.ClickBreachNodes.Value,
                ClickVaalBeacon = HostGame.IsPoE2 && _settings.ClickVaalBeacon.Value,
                ClickSummoningCircles = HostGame.IsPoE2 && _settings.ClickSummoningCircles.Value,
                ClickSummoningCircleRunes = HostGame.IsPoE2 && _settings.ClickSummoningCircles.Value && _settings.ClickSummoningCircleRunes.Value,
                ClickSetAblaze = HostGame.IsPoE2 && _settings.ClickSetAblaze.Value,
                ClickUltimatumEntrancePedestal = HostGame.IsPoE2 && _settings.ClickUltimatumEntrancePedestal.Value,
                ClickUltimatumCorruptionTrial = HostGame.IsPoE2 && _settings.ClickUltimatumCorruptionTrial.Value,
                ClickUltimatumSoulCores = HostGame.IsPoE2 && _settings.ClickUltimatumSoulCores.Value,
                ClickUltimatumTrialRewards = HostGame.IsPoE2 && _settings.ClickUltimatumTrialRewards.Value,
                ClickConquerorsCorpse = HostGame.IsPoE2 && _settings.ClickConquerorsCorpse.Value,
                ClickConquerorsWarProvisions = HostGame.IsPoE2 && _settings.ClickConquerorsWarProvisions.Value,
                ClickSettlersOre = settlersOreEnabled && _settings.ClickSettlersOre.Value,
                ClickSettlersCrimsonIron = settlersOreEnabled && _settings.ClickSettlersCrimsonIron.Value,
                ClickSettlersCopper = settlersOreEnabled && _settings.ClickSettlersCopper.Value,
                ClickSettlersPetrifiedWood = settlersOreEnabled && _settings.ClickSettlersPetrifiedWood.Value,
                ClickSettlersBismuth = settlersOreEnabled && _settings.ClickSettlersBismuth.Value,
                ClickSettlersVerisium = settlersOreEnabled && _settings.ClickSettlersVerisium.Value,
                ClickStrongboxes = _settings.ClickStrongboxes.Value,
                StrongboxClickMetadata = strongboxClick,
                StrongboxDontClickMetadata = strongboxDontClick,
                ClickSanctum = _settings.ClickSanctum.Value,
                ClickBetrayal = poe1MechanicsAvailable && _settings.ClickBetrayal.Value,
                ClickBetrayalCorpseSculpture = poe1MechanicsAvailable && _settings.ClickBetrayalCorpseSculpture.Value,
                ClickBlight = poe1MechanicsAvailable && _settings.ClickBlight.Value,
                ClickBlightPump = poe1MechanicsAvailable && _settings.ClickBlightPump.Value,
                ClickAlvaTempleDoors = poe1MechanicsAvailable && _settings.ClickAlvaTempleDoors.Value,
                ClickLegionPillars = poe1MechanicsAvailable && _settings.ClickLegionPillars.Value,
                ClickBeyond = poe1MechanicsAvailable && _settings.ClickBeyond.Value,
                ClickSentinel = poe1MechanicsAvailable && _settings.ClickSentinel.Value,
                ClickFates = poe1MechanicsAvailable && _settings.ClickFates.Value,
                ClickMemories = poe1MechanicsAvailable && _settings.ClickMemories.Value,
                ClickRitualInitiate = _settings.ClickRitualInitiate.Value,
                ClickRitualCompleted = _settings.CanClickCompletedRitualAltars(EntityEventHub.Instance.AreaRevision),
                ClickInitialUltimatum = _settings.IsInitialUltimatumClickEnabled(),
                ClickOtherUltimatum = poe1MechanicsAvailable && _settings.IsOtherUltimatumClickEnabled(),
                ClickUltimatumCursedCurrency = poe1MechanicsAvailable && _settings.ClickUltimatumCursedCurrency.Value,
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
            MechanicIds.DelveFossil, MechanicIds.DelveEssence, MechanicIds.AbyssChests,
            MechanicIds.BreachHands, MechanicIds.ExpeditionChests, MechanicIds.SekhemasCaches,
            MechanicIds.VaalBeaconChests, MechanicIds.AbyssWeaponChests, MechanicIds.AbyssGenericChests, MechanicIds.AbyssArmourChests, MechanicIds.AbyssCurrencyChests, MechanicIds.AbyssJewelleryChests, MechanicIds.AbyssFinalDepthsChests,
            MechanicIds.ExpeditionBetterCurrencyChests, MechanicIds.ExpeditionCurrencyChests, MechanicIds.ExpeditionUniqueChests, MechanicIds.ExpeditionGenericChests, MechanicIds.ExpeditionOtherChests, MechanicIds.ConquerorsChests, MechanicIds.ConquerorsSpoilsChests, MechanicIds.ConquerorsSmallChests, MechanicIds.ConquerorsTreasuryChests, MechanicIds.SanctumBasicChests, MechanicIds.UltimatumWaveRewardChest,
            MechanicIds.ConquerorsGoldCoffers
        ];
        private static readonly long s_poe1LeagueChestMask = BuildLeagueChestAvailabilityMask(isPoE2: false);
        private static readonly long s_poe2LeagueChestMask = BuildLeagueChestAvailabilityMask(isPoE2: true);

        internal static IReadOnlySet<string> BuildEnabledLeagueChestSpecificIds(ClickItSettings settings, bool leagueChestsEnabled, bool? isPoE2 = null)
        {
            if (!leagueChestsEnabled)
                return s_emptyEnabledLeagueChestIds;

            long flags = PackLeagueChestFlags(settings);
            if (isPoE2.HasValue)
                flags &= isPoE2.Value ? s_poe2LeagueChestMask : s_poe1LeagueChestMask;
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

        private static long BuildLeagueChestAvailabilityMask(bool isPoE2)
        {
            long mask = 0;
            for (int i = 0; i < s_leagueChestIdsByBit.Length; i++)
                if (MechanicPriorityCatalog.IsAvailable(s_leagueChestIdsByBit[i], isPoE2))
                    mask |= 1L << i;
            return mask;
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
            if (settings.ClickAbyssChests.Value) flags |= 1L << 26;
            if (settings.ClickExpeditionChests.Value) flags |= 1L << 28;
            if (settings.ClickSekhemasCaches.Value) flags |= 1L << 29;
            if (settings.ClickVaalBeaconChests.Value) flags |= 1L << 30;
            if (settings.ClickAbyssWeaponChests.Value) flags |= 1L << 31;
            if (settings.ClickAbyssGenericChests.Value) flags |= 1L << 32;
            if (settings.ClickAbyssArmourChests.Value) flags |= 1L << 33;
            if (settings.ClickAbyssCurrencyChests.Value) flags |= 1L << 34;
            if (settings.ClickAbyssJewelleryChests.Value) flags |= 1L << 35;
            if (settings.ClickAbyssFinalDepthsChests.Value) flags |= 1L << 36;
            if (settings.ClickExpeditionBetterCurrencyChests.Value) flags |= 1L << 37;
            if (settings.ClickExpeditionCurrencyChests.Value) flags |= 1L << 38;
            if (settings.ClickExpeditionUniqueChests.Value) flags |= 1L << 39;
            if (settings.ClickExpeditionGenericChests.Value) flags |= 1L << 40;
            if (settings.ClickExpeditionOtherChests.Value) flags |= 1L << 41;
            if (settings.ClickConquerorsChests.Value) flags |= 1L << 42;
            if (settings.ClickConquerorsSpoilsChests.Value) flags |= 1L << 43;
            if (settings.ClickConquerorsSmallChests.Value) flags |= 1L << 44;
            if (settings.ClickConquerorsTreasuryChests.Value) flags |= 1L << 45;
            if (settings.ClickSanctumBasicChests.Value) flags |= 1L << 46;
            if (settings.ClickUltimatumWaveRewardChest.Value) flags |= 1L << 47;
            if (settings.ClickConquerorsGoldCoffers.Value) flags |= 1L << 48;
            return flags;
        }

    }
}
