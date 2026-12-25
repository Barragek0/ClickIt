
namespace ClickIt.Features.Labels.Classification
{
    internal static class MechanicClassifier
    {
        // Move classifier preparation and its first-use runtime work to startup
        // without reading game state on the input path.
        internal static void PrepareForFirstUse()
        {
            Func<LabelOnGround, Entity, ClickSettings, GameController?, IWorldItemMetadataPolicy, InventoryInteractionPolicy, string?> classifier = GetClickableMechanicId;
            RuntimeMethodPreparation.Prepare(classifier);
        }

        private const string BlightCystPathMarker = "Chests/Blight";
        private const string LegionChestPathMarker = "Chests/LegionChests";
        private const string BreachGraspingCoffersPathMarker = "Breach/BreachBoxChest";
        private const string SynthesisSynthesisedStashPathMarker = "SynthesisChests/SynthesisChest";
        private const string AllflameCursedTreasurePathMarker = "LeagueDeepwater/CursedTreasure";
        private const string AllflameBrinerotPlunderPathMarker = "LeagueDeepwater/BrinerotStores";
        private const string AllflameCoralNestPathMarker = "LeagueDeepwater/GiantCoralChest";
        private const string HeistHazardsPathMarker = "Heist/Objects/Level/Hazards";

        private readonly record struct LeagueChestRule(
            string SpecificId,
            Func<string?, string?, bool> Matches);

        private static readonly LeagueChestRule[] LeagueChestRules =
        [
            new(MechanicIds.MirageGoldenDjinnCache, static (name, _) => IsMirageGoldenDjinnCacheName(name)),
            new(MechanicIds.MirageSilverDjinnCache, static (name, _) => IsMirageSilverDjinnCacheName(name)),
            new(MechanicIds.MirageBronzeDjinnCache, static (name, _) => IsMirageBronzeDjinnCacheName(name)),
            new(MechanicIds.HeistSecureRepository, static (name, _) => IsHeistSecureRepositoryName(name)),
            new(MechanicIds.HeistSecureLocker, static (name, _) => IsHeistSecureLockerName(name)),
            new(MechanicIds.HeistHazards, static (_, path) => IsHeistHazardsPath(path)),
            new(MechanicIds.BlightCyst, static (_, path) => IsBlightCystPath(path)),
            new(MechanicIds.LegionChest, static (_, path) => IsLegionChestPath(path)),
            new(MechanicIds.BreachGraspingCoffers, static (_, path) => IsBreachGraspingCoffersPath(path)),
            new(MechanicIds.DelveSpecialArmour, static (_, path) => path?.Contains("DelveChests/DelveChestSpecialArmour", StringComparison.OrdinalIgnoreCase) == true),
            new(MechanicIds.DelveSpecialWeapon, static (_, path) => path?.Contains("DelveChests/DelveChestSpecialWeapon", StringComparison.OrdinalIgnoreCase) == true),
            new(MechanicIds.DelveSpecialTrinket, static (_, path) => path?.Contains("DelveChests/DelveChestSpecialTrinket", StringComparison.OrdinalIgnoreCase) == true),
            new(MechanicIds.SynthesisSynthesisedStash, static (_, path) => IsSynthesisSynthesisedStashPath(path)),
            new(MechanicIds.AllflameCursedTreasure, static (_, path) => IsAllflameCursedTreasurePath(path)),
            new(MechanicIds.AllflameBrinerotPlunder, static (_, path) => IsAllflameBrinerotPlunderPath(path)),
            new(MechanicIds.AllflameCoralNest, static (_, path) => IsAllflameCoralNestPath(path)),
            new(MechanicIds.DelveFlareChests, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Flares", StringComparison.OrdinalIgnoreCase) && path.Contains("Supplies", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveDynamiteChests, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Dynamite", StringComparison.OrdinalIgnoreCase) && path.Contains("Supplies", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveFossil, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Fossil", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveEssence, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Essence", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveCurrency, static (_, path) => path?.Contains("DelveChest", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Currency", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveResonatorStash, static (_, path) => path?.Contains("DelveChest", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Resonator", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveMaps, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Map", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveFallbackJewellery, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Trinket", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveFallbackArmour, static (_, path) => path?.Contains("DelveChests", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Armour", StringComparison.OrdinalIgnoreCase)),
            new(MechanicIds.DelveFallbackWeapons, static (_, path) => path?.Contains("DelveChest", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Weapon", StringComparison.OrdinalIgnoreCase)),
        ];

        internal static string? GetClickableMechanicId(
            LabelOnGround label,
            Entity item,
            ClickSettings settings,
            GameController? gameController,
            IWorldItemMetadataPolicy worldItemMetadataPolicy,
            InventoryInteractionPolicy inventoryInteractionPolicy)
        {
            EntityType type = DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? rawType)
                && rawType is EntityType resolvedType
                ? resolvedType
                : default;
            if (type == EntityType.Chest && IsChestOpened(item))
                return null;

            string path = type == EntityType.WorldItem
                ? worldItemMetadataPolicy.GetWorldItemMetadataPath(item)
                : (DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                    ? resolvedPath
                    : string.Empty);
            if (type == EntityType.WorldItem && string.IsNullOrEmpty(path)
                && DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string worldEntityPath)
                && MechanicIds.IsDelveAzuriteShardPath(worldEntityPath))
                path = worldEntityPath;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem)
            {
                int escalation = MechanicIds.GetSimulacrumEscalationChoice(path);
                if (escalation != 0)
                    return escalation == settings.SimulacrumEscalationChoice ? MechanicIds.SimulacrumEscalation : null;
            }

            if (type != EntityType.WorldItem && IsExpeditionStrongbox(path))
                return null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.GrelwoodRunicSealPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickGrelwoodRunicSeal ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.TombOfTheConsortChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickTombOfTheConsortChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.CemeteryOfTheEternalsSarcophagusPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickCemeteryOfTheEternalsSarcophagus ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.OghamFarmlandsLuteBoxPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickOghamFarmlandsLuteBox ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.ManorRampartsBodyPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickManorRampartsBody ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.VastiriOutskirtsChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickVastiriOutskirtsChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.TraitorsPassageBellChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickTraitorsPassageBellChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.TitanGrottoSwordPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickTitanGrottoSword ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.DesharFallenDekharaPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickDesharFallenDekhara ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.SpiresOfDesharSistersPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickSpiresOfDesharSisters ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && IsTreasuryDoorPath(path))
                return settings.ClickTreasuryDoors ? MechanicIds.TreasuryDoors : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.SetAblazePath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickSetAblaze ? MechanicIds.SetAblaze : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.IsleOfKinFlayedSailerPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickIsleOfKinFlayedSailer ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.KedgeBayDeadMansChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickKedgeBayDeadMansChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.WhakapanuPetrifiedPiratePath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickWhakapanuPetrifiedPirate ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.ShrikeIslandCorpseNestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickShrikeIslandCorpseNest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.ShrikeIslandImpaledKaruiPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickShrikeIslandImpaledKarui ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.SingingCavernsBeckoningClamPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickSingingCavernsBeckoningClam ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.HallsOfTheDeadTotemPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickHallsOfTheDeadTotem ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && IsArastasBellsPath(path))
                return settings.ClickArastasBells ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.ExcavationChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickExcavationChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.OriathHarbourChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickOriathHarbourChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.PlazaOfPatronsChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickPlazaOfPatronsChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.TheUndercroftChestsPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickTheUndercroftChests ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type == EntityType.Chest
                && (path.Contains(MechanicIds.SlumsOfTheopolisCisternChestPath, StringComparison.OrdinalIgnoreCase)
                    || path.Contains(MechanicIds.HeartOfTheTribeChestPath, StringComparison.OrdinalIgnoreCase)))
            {
                int? areaLevel = null;
                try { areaLevel = gameController?.Area?.CurrentArea?.RealLevel; }
                catch { /* An unreadable area falls through to the ordinary chest rules. */ }
                return GetChestMechanicIdFromConfiguredRules(
                    settings.ClickBasicChests, settings.ClickLeagueChests, settings.ClickLeagueChestsOther,
                    settings.EnabledLeagueChestSpecificIds, type, path, string.Empty,
                    usePoE2ChestRarity: true, otherBasicChestEntity: item,
                    clickOtherRareBasicChests: settings.ClickOtherRareBasicChests,
                    clickOtherMagicBasicChests: settings.ClickOtherMagicBasicChests,
                    clickOtherNormalBasicChests: settings.ClickOtherNormalBasicChests,
                    areaLevel: areaLevel, clickSlumsOfTheopolisChests: settings.ClickSlumsOfTheopolisChests,
                    clickHeartOfTheTribeChest: settings.ClickHeartOfTheTribeChest);
            }

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && path.Contains(MechanicIds.SlumsOfTheopolisLandmarkChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickSlumsOfTheopolisChests ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.CisternsChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickCisternsChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.HallowedTombsPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickHallowedTombs ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.GardensOfCeciliaMazeChestsPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickGardensOfCeciliaMazeChests ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.FallenEstatesPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickFallenEstates ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.HighTemplarGemChestPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickHighTemplarGemChest ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.HighTemplarCurrencyPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickHighTemplarCurrency ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && IsCradleOfTheNineChestPath(path))
                return settings.ClickCradleOfTheNineChests ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.ProcessionHallPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickProcessionHall ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && IsNobleTerracesBellPath(path))
                return settings.ClickNobleTerracesBell ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && IsSquareOfTheSaviourPath(path))
                return settings.ClickSquareOfTheSaviour ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.LumeriusLootPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickLumeriusLoot ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.TheBeastLootPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickTheBeastLoot ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.ExpeditionEncounterPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickExpeditionShatterRemnants ? MechanicIds.ExpeditionShatterRemnants : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.StoneAltarPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickStoneAltar ? MechanicIds.StoneAltar : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.PrecursorRelayPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickPrecursorRelay ? MechanicIds.PrecursorRelay : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.PrecursorBeaconPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickPrecursorBeacon ? MechanicIds.PrecursorBeacon : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.EndsWith(MechanicIds.TemporalTetherPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickTemporalTether ? MechanicIds.TemporalTether : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.EndsWith(MechanicIds.DraiochtHengestonePath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickDraiochtHengestone ? MechanicIds.DraiochtHengestone : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.RunicSealPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickRunicSeal ? MechanicIds.RunicSeal : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.BallistaPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickBallista ? MechanicIds.Ballista : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.SummoningCircleRunesPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickSummoningCircles && settings.ClickSummoningCircleRunes ? MechanicIds.SummoningCircles : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.SummoningCirclesPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickSummoningCircles ? MechanicIds.SummoningCircles : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && IsCampaignStrongboxPath(path))
                return !IsLockedChest(item)
                    && AllowsCampaignStrongbox(path, settings.StrongboxClickMetadata ?? [], settings.StrongboxDontClickMetadata ?? [])
                        ? MechanicIds.Strongboxes : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && IsAbandonedPrisonLeverPath(path))
                return settings.ClickAbandonedPrisonLever ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.AbandonedPrisonRiotArmamentsPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickAbandonedPrisonRiotArmaments ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.JourneysEndExplodingChestsPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickJourneysEndExplodingChests ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.IsleOfKinBeastPenPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickIsleOfKinBeastPen ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.IsleOfKinRhoaPenPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickIsleOfKinRhoaPen ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && (path.Contains(MechanicIds.AggoratExceptionalIdolPath, StringComparison.OrdinalIgnoreCase)
                    || path.Contains(MechanicIds.AggoratElegantIdolPath, StringComparison.OrdinalIgnoreCase)
                    || path.Contains(MechanicIds.AggoratExquisiteIdolPath, StringComparison.OrdinalIgnoreCase)))
                return settings.ClickAggoratExceptionalIdol ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.UtzaalGoldenIdolPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickUtzaalGoldenIdol ? MechanicIds.BasicChests : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && IsPoE2AdditionalLeverPath(path))
                return settings.ClickLevers ? MechanicIds.Levers : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && (path.Contains("Doors/BrutalistDoor", StringComparison.OrdinalIgnoreCase)
                    || path.Contains("Objects/DoorRandom", StringComparison.OrdinalIgnoreCase)
                    || path.Contains("Objects/ChapelDoor", StringComparison.OrdinalIgnoreCase)))
                return settings.ClickDoors ? MechanicIds.Doors : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.UltimatumEntrancePedestalPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickUltimatumEntrancePedestal ? MechanicIds.UltimatumEntrancePedestal : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.UltimatumCorruptionTrialPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickUltimatumCorruptionTrial ? MechanicIds.UltimatumCorruptionTrial : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.UltimatumSoulCoresPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickUltimatumSoulCores ? MechanicIds.UltimatumSoulCores : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem
                && path.Contains(MechanicIds.UltimatumTrialRewardsPath, StringComparison.OrdinalIgnoreCase))
                return settings.ClickUltimatumTrialRewards ? MechanicIds.UltimatumTrialRewards : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && Constants.IsUltimatumInteractablePath(path))
                return settings.ClickInitialUltimatum ? MechanicIds.UltimatumInitialOverlay : null;

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && IsConquerorsGoldCoffersPath(path))
            {
                if (DynamicAccess.TryGetComponent(item, out Chest? chest)
                    && ((DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsOpened, out bool opened) && opened)
                        || (DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsLocked, out bool locked) && locked)
                        || (DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.OpenOnDamage, out bool openOnDamage) && openOnDamage)))
                    return null;

                return GetChestMechanicIdFromConfiguredRules(settings.ClickBasicChests, settings.ClickLeagueChests,
                    settings.ClickLeagueChestsOther, settings.EnabledLeagueChestSpecificIds, type, path, string.Empty);
            }

            if (HostGame.IsPoE2 && IsSanctumBasicChestPath(path))
                return GetChestMechanicIdFromConfiguredRules(settings.ClickBasicChests, settings.ClickLeagueChests,
                    settings.ClickLeagueChestsOther, settings.EnabledLeagueChestSpecificIds, type, path, string.Empty);

            string? mechanicId = ResolvePrimaryMechanicId(settings, path, label, gameController, inventoryInteractionPolicy,
                suppressSanctum: HostGame.IsPoE2 && type == EntityType.WorldItem);
            if (mechanicId == MechanicIds.DelveAzuriteOnGround && !CanClickGroundAzurite(item))
                return null;
            if (!string.IsNullOrWhiteSpace(mechanicId))
                return mechanicId;

            if ((HostGame.IsPoE2 && IsSanctumLeverPath(path))
                || (HostGame.IsPoE2 && (path.Contains(MechanicIds.ConquerorsCorpsePath, StringComparison.OrdinalIgnoreCase)
                || path.Contains(MechanicIds.ConquerorsWarProvisionsPath, StringComparison.OrdinalIgnoreCase)))
                || MechanicIds.IsSimulacrumPath(path)
                || (HostGame.IsPoE2 && MechanicIds.GetSimulacrumEscalationChoice(path) != 0)
                || IsHarvestBossSeedPath(path)
                || MechanicIds.IsDelveAzuriteShardPath(path)
                || MechanicIds.IsDelveCrawlerPath(path)
                || MechanicIds.IsIceCavesFossilPath(path)
                || MechanicIds.IsTangledFossilInitiatorPath(path)
                || path.Contains(MechanicIds.BetrayalCorpseSculpturePath, StringComparison.OrdinalIgnoreCase)
                || path.Contains(MechanicIds.BeyondInitiatorPath, StringComparison.OrdinalIgnoreCase)
                || path.Contains(MechanicIds.SentinelEncounterPath, StringComparison.OrdinalIgnoreCase)
                || MechanicIds.IsFatesPath(path)
                || path.Contains(MechanicIds.BeginMemoryLinePath, StringComparison.OrdinalIgnoreCase))
                return null;

            if (type == EntityType.WorldItem)
            {
                if (!worldItemMetadataPolicy.ShouldAllowWorldItemByMetadata(
                        settings,
                        path,
                        item,
                        gameController,
                        label,
                        inventoryInteractionPolicy.ShouldAllowWorldItemWhenInventoryFull))
                    return null;

                if (ShouldClickWorldItemCore(settings.ClickItems || (settings.ItemTypeWhitelistMetadata?.Count ?? 0) > 0, type, item))
                    return MechanicIds.Items;
            }

            return ResolveFallbackMechanicId(settings, type, path, label, item, gameController);
        }

        internal static bool CanClickGroundAzurite(Entity? item)
            => TryReadGroundAzuriteForce(item, out int force) && force == 0;

        internal static bool TryReadGroundAzuriteForce(Entity? item, out int force)
        {
            force = default;
            return DynamicAccess.TryGetComponent(item, out Magnetic? magnetic)
                && DynamicAccess.TryReadInt(magnetic, static component => component.Force, out force);
        }

        internal static string? GetAreaTransitionMechanicId(bool clickAreaTransitions, bool clickLabyrinthTrials, EntityType type, string path)
        {
            bool isAreaTransition = type == EntityType.AreaTransition
                || path.Contains("AreaTransition", StringComparison.OrdinalIgnoreCase);
            if (!isAreaTransition)
                return null;

            if (!HostGame.IsPoE2 && IsLabyrinthTrialTransitionPath(path))
                return clickLabyrinthTrials ? MechanicIds.LabyrinthTrials : null;

            return clickAreaTransitions ? MechanicIds.AreaTransitions : null;
        }

        internal static bool IsLabyrinthTrialTransitionPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            return path.Contains("LabyrinthTrial", StringComparison.OrdinalIgnoreCase)
                || path.Contains("Labyrinth/Trial", StringComparison.OrdinalIgnoreCase)
                || path.Contains("TrialPortal", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ShouldClickWorldItemCore(bool clickItems, EntityType type, Entity item)
            => ShouldClickWorldItemCore(
                clickItems,
                type,
                DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                    ? resolvedPath
                    : string.Empty);

        internal static bool ShouldClickWorldItemCore(bool clickItems, EntityType type, string? itemPath)
        {
            if (!clickItems || type != EntityType.WorldItem)
                return false;

            return string.IsNullOrEmpty(itemPath)
                || (!itemPath.Contains("strongbox", StringComparison.OrdinalIgnoreCase)
                    && !MechanicIds.IsDelveAzuriteShardPath(itemPath));
        }

        internal static string? GetChestMechanicIdFromConfiguredRules(
            bool clickBasicChests,
            bool clickLeagueChests,
            bool clickLeagueChestsOther,
            IReadOnlySet<string>? enabledSpecificLeagueChestIds,
            EntityType type,
            string? path,
            string renderName,
            bool brinerotPlunderOpened = false,
            bool clickFaridunWarCache = false,
            bool clickImpaledCorpse = false,
            bool clickEffigyChest = false,
            bool clickKethChest = false,
            bool clickKethLowerChest = false,
            bool clickUnrememberedChest = false,
            bool clickDesharCorpseChest = false,
            bool clickPathOfMourningChests = false,
            bool clickSandsweptMarshBasket = false,
            bool clickJungleRuinsChests = false,
            bool clickVenomCryptsSarcophagi = false,
            bool clickVenomCryptsVial = false,
            bool clickChimeralWetlandsChests = false,
            bool clickDrownedCityBarrels = false,
            bool clickUtzaalChests = false,
            bool usePoE2ChestRarity = false,
            Entity? otherBasicChestEntity = null,
            bool clickOtherRareBasicChests = false,
            bool clickOtherMagicBasicChests = false,
            bool clickOtherNormalBasicChests = false,
            bool clickIsleOfKinFossil = false,
            int? areaLevel = null,
            bool clickSlumsOfTheopolisChests = false,
            bool clickHeartOfTheTribeChest = false)
        {
            if (MechanicIds.IsTangledFossilInitiatorPath(path))
                return null;

            if (IsHeistHazardsPath(path))
            {
                if (!clickLeagueChests)
                    return null;

                return IsLeagueChestSpecificRuleEnabled(enabledSpecificLeagueChestIds, MechanicIds.HeistHazards)
                    ? MechanicIds.HeistHazards
                    : null;
            }

            if (HostGame.IsPoE2 && type != EntityType.WorldItem && IsConquerorsGoldCoffersPath(path))
                return clickLeagueChests && IsLeagueChestSpecificRuleEnabled(enabledSpecificLeagueChestIds, MechanicIds.ConquerorsGoldCoffers)
                    ? MechanicIds.ConquerorsGoldCoffers : null;

            if (type != EntityType.Chest)
                return null;

            if (IsStrongboxIdentity(path, renderName))
                return null;

            if (HostGame.IsPoE2)
            {
                if (areaLevel == 53 && path?.Contains(MechanicIds.HeartOfTheTribeChestPath, StringComparison.OrdinalIgnoreCase) == true)
                    return clickHeartOfTheTribeChest ? MechanicIds.BasicChests : null;
                if (areaLevel is > 0 and < 60 && path?.Contains(MechanicIds.SlumsOfTheopolisCisternChestPath, StringComparison.OrdinalIgnoreCase) == true)
                    return clickSlumsOfTheopolisChests ? MechanicIds.BasicChests : null;
                if (path?.Contains("4_1_1/Objects/Landmark_Chest", StringComparison.OrdinalIgnoreCase) == true)
                    return clickIsleOfKinFossil ? MechanicIds.BasicChests : null;
                if (path?.Contains("Chests/BarrelSunkenCity", StringComparison.OrdinalIgnoreCase) == true)
                    return clickDrownedCityBarrels ? MechanicIds.BasicChests : null;
                if (path?.Contains("Chests/VaalStoneChestNoDisable", StringComparison.OrdinalIgnoreCase) == true)
                    return clickUtzaalChests ? MechanicIds.BasicChests : null;
                if (path?.Contains("Caravan/DreadnoughtMarakethChestQuarryLandmark", StringComparison.OrdinalIgnoreCase) == true)
                    return clickFaridunWarCache ? MechanicIds.BasicChests : null;
                if (path?.Contains("Chests/ImpaledGuardBodyLandmark", StringComparison.OrdinalIgnoreCase) == true)
                    return clickImpaledCorpse ? MechanicIds.BasicChests : null;
                if (areaLevel is > 0 and <= 50 && path?.Contains("Chests/Effigy", StringComparison.OrdinalIgnoreCase) == true)
                    return clickEffigyChest ? MechanicIds.BasicChests : null;
                if (path?.Contains("LandmarkSkeletonChest", StringComparison.OrdinalIgnoreCase) == true)
                    return clickUnrememberedChest ? MechanicIds.BasicChests : null;
                if (path?.Contains("CorpseChestCampsiteVastiriOutskirts", StringComparison.OrdinalIgnoreCase) == true)
                    return clickDesharCorpseChest ? MechanicIds.BasicChests : null;
                if (path?.Contains("2_9/Objects/TrappedChest", StringComparison.OrdinalIgnoreCase) == true)
                    return clickPathOfMourningChests ? MechanicIds.BasicChests : null;
                if (path?.Contains("CarverTribeWickerBasketLandmark02", StringComparison.OrdinalIgnoreCase) == true)
                    return clickSandsweptMarshBasket ? MechanicIds.BasicChests : null;
                if (path?.Contains("PetrosphereChest", StringComparison.OrdinalIgnoreCase) == true)
                    return clickJungleRuinsChests ? MechanicIds.BasicChests : null;
                if (path?.Contains("VaalSarcophagusLandmark", StringComparison.OrdinalIgnoreCase) == true)
                    return clickVenomCryptsSarcophagi ? MechanicIds.BasicChests : null;
                if (path?.Contains("SnakeLadyPotionChest", StringComparison.OrdinalIgnoreCase) == true)
                    return clickVenomCryptsVial ? MechanicIds.BasicChests : null;
                if (path?.Contains("Objects/Landmark_Chest", StringComparison.OrdinalIgnoreCase) == true
                    && path.Contains("Act3", StringComparison.OrdinalIgnoreCase))
                    return clickChimeralWetlandsChests ? MechanicIds.BasicChests : null;
                if (path?.Contains("Chest", StringComparison.OrdinalIgnoreCase) == true
                    && path.Contains("Keth", StringComparison.OrdinalIgnoreCase)
                    && path.Contains("LowerTemple", StringComparison.OrdinalIgnoreCase))
                    return clickKethLowerChest ? MechanicIds.BasicChests : null;
                if (path?.Contains("Chest", StringComparison.OrdinalIgnoreCase) == true
                    && path.Contains("Keth", StringComparison.OrdinalIgnoreCase)
                    && path.Contains("Burial", StringComparison.OrdinalIgnoreCase))
                    return clickKethChest ? MechanicIds.BasicChests : null;

                string? specificId = path?.Contains(MechanicIds.UltimatumWaveRewardChestPath, StringComparison.OrdinalIgnoreCase) == true ? MechanicIds.UltimatumWaveRewardChest
                    : IsSanctumBasicChestPath(path) ? MechanicIds.SanctumBasicChests
                    : path?.Contains("Conquerors", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Supplies", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ConquerorsChests
                    : path?.Contains("Conquerors", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Spoils", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ConquerorsSpoilsChests
                    : path?.Contains("Conquerors", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Small", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ConquerorsSmallChests
                    : path?.Contains("Conquerors", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Missions", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ConquerorsTreasuryChests
                    : path?.Contains("Expedition", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Currency2", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ExpeditionBetterCurrencyChests
                    : path?.Contains("Expedition", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Currency1", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ExpeditionCurrencyChests
                    : path?.Contains("Expedition", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Unique", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ExpeditionUniqueChests
                    : path?.Contains("Expedition", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Generic", StringComparison.OrdinalIgnoreCase) ? MechanicIds.ExpeditionGenericChests
                    : IsOtherExpeditionChestPath(path) ? MechanicIds.ExpeditionOtherChests
                    : path?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Depths", StringComparison.OrdinalIgnoreCase) && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Final", StringComparison.OrdinalIgnoreCase) ? MechanicIds.AbyssFinalDepthsChests
                    : path?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Weapon", StringComparison.OrdinalIgnoreCase) ? MechanicIds.AbyssWeaponChests
                    : path?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Armour", StringComparison.OrdinalIgnoreCase) ? MechanicIds.AbyssArmourChests
                    : path?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Currency", StringComparison.OrdinalIgnoreCase) ? MechanicIds.AbyssCurrencyChests
                    : path?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Jewellery", StringComparison.OrdinalIgnoreCase) ? MechanicIds.AbyssJewelleryChests
                    : path?.Contains("Abyss", StringComparison.OrdinalIgnoreCase) == true && path.Contains("Chest", StringComparison.OrdinalIgnoreCase) && path.Contains("Generic", StringComparison.OrdinalIgnoreCase) ? MechanicIds.AbyssGenericChests
                    : path?.Contains("Abyss/AbyssDepthsChest", StringComparison.OrdinalIgnoreCase) == true ? MechanicIds.AbyssChests
                    : IsBreachGraspingCoffersPath(path) ? MechanicIds.BreachGraspingCoffers
                    : path?.Contains("LeagueIncursion/EncounterChest", StringComparison.OrdinalIgnoreCase) == true
                        ? MechanicIds.VaalBeaconChests : null;
                if (specificId != null)
                    return clickLeagueChests && IsLeagueChestSpecificRuleEnabled(enabledSpecificLeagueChestIds, specificId) ? specificId : null;

                if (path?.Contains("/Chests/", StringComparison.OrdinalIgnoreCase) != true)
                    return null;
                if (!usePoE2ChestRarity)
                    return clickBasicChests ? MechanicIds.BasicChests : null;
                if (!clickOtherRareBasicChests && !clickOtherMagicBasicChests && !clickOtherNormalBasicChests)
                    return null;
                MonsterRarity? rarity = DynamicAccess.TryGetComponent(otherBasicChestEntity, out ObjectMagicProperties? properties)
                    && DynamicAccess.TryGetDynamicValue(properties, DynamicAccessProfiles.Rarity, out object? rawRarity)
                    && rawRarity is MonsterRarity value ? value : null;
                return IsOtherBasicChestRarityEnabled(rarity, clickOtherRareBasicChests, clickOtherMagicBasicChests, clickOtherNormalBasicChests)
                    ? MechanicIds.BasicChests : null;
            }

            bool isBasic = IsBasicChestName(renderName);
            if (clickBasicChests && isBasic)
                return MechanicIds.BasicChests;

            if (!clickLeagueChests || isBasic)
                return null;

            if (TryResolveConfiguredLeagueChestMechanicId(renderName, path, enabledSpecificLeagueChestIds, brinerotPlunderOpened, out string? configuredMechanicId))
                return configuredMechanicId;

            if (clickLeagueChestsOther && (!HostGame.IsPoE2 || !string.IsNullOrWhiteSpace(renderName)))
                return MechanicIds.LeagueChests;

            return null;
        }

        internal static bool IsOtherExpeditionChestPath(string? path)
            => path != null
               && (path.Contains("Chests/LeaguesExpedition/", StringComparison.OrdinalIgnoreCase)
                   || path.Contains("Chests/LeagueExpedition/", StringComparison.OrdinalIgnoreCase)
                   || path.Contains("Chests/Expedition/", StringComparison.OrdinalIgnoreCase)
                   || (path.Contains("Chests", StringComparison.OrdinalIgnoreCase)
                       && path.Contains("Kalguuran", StringComparison.OrdinalIgnoreCase)
                       && path.Contains("Crate", StringComparison.OrdinalIgnoreCase))
                   || (path.Contains("Expedition", StringComparison.OrdinalIgnoreCase)
                       && path.Contains("Chest", StringComparison.OrdinalIgnoreCase)
                       && path.Contains("LeagueFaction", StringComparison.OrdinalIgnoreCase)));

        internal static bool IsOtherBasicChestRarityEnabled(MonsterRarity? rarity, bool rare, bool magic, bool normal)
            => rarity switch
            {
                MonsterRarity.Rare => rare,
                MonsterRarity.Magic => magic,
                MonsterRarity.White => normal,
                _ => false,
            };

        internal static bool TryGetSettlersOreMechanicId(string? path, out string? mechanicId)
        {
            return MechanicRuleCatalog.TryResolveSettlersOreMechanicId(path, out mechanicId);
        }

        internal static bool IsHarvestPath(string path)
            => path.Contains("Harvest/Objects/HarvestEncounterTree", StringComparison.OrdinalIgnoreCase);

        internal static bool IsHarvestBossSeedPath(string path)
            => path.Contains("Leagues/Harvest/Objects/BossSeed", StringComparison.OrdinalIgnoreCase);

        internal static bool IsSettlersOrePath(string path)
        {
            return MechanicRuleCatalog.IsSettlersOrePath(path);
        }

        internal static bool IsBasicChestName(string? name)
        {
            name ??= string.Empty;
            if (HostGame.IsPoE2)
                return false;
            return name.Equals("chest", StringComparison.OrdinalIgnoreCase)
                || name.Equals("tribal chest", StringComparison.OrdinalIgnoreCase)
                || name.Equals("golden chest", StringComparison.OrdinalIgnoreCase)
                || name.Equals("bone chest", StringComparison.OrdinalIgnoreCase)
                || name.Contains("cocoon", StringComparison.OrdinalIgnoreCase)
                || name.Equals("weapon rack", StringComparison.OrdinalIgnoreCase)
                || name.Equals("armour rack", StringComparison.OrdinalIgnoreCase)
                || name.Equals("trunk", StringComparison.OrdinalIgnoreCase)
                || name.Equals("sealed remains", StringComparison.OrdinalIgnoreCase)
                || name.Equals("bindle", StringComparison.OrdinalIgnoreCase)
                || name.Equals("amphora", StringComparison.OrdinalIgnoreCase)
                || name.Equals("vase", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ResolvePrimaryMechanicId(
            ClickSettings settings,
            string path,
            LabelOnGround label,
            GameController? gameController,
            InventoryInteractionPolicy inventoryInteractionPolicy,
            bool suppressSanctum)
        {
            string? special = GetSpecialPathMechanicId(settings, path, label, gameController, inventoryInteractionPolicy, suppressSanctum);
            if (!string.IsNullOrWhiteSpace(special) || MechanicIds.IsSimulacrumPath(path)
                || (HostGame.IsPoE2 && MechanicIds.GetSimulacrumEscalationChoice(path) != 0))
                return special;

            string? altar = GetAltarMechanicId(settings, path);
            if (!string.IsNullOrWhiteSpace(altar))
                return altar;

            if (ShouldClickEssence(settings.ClickEssences || settings.CorruptEssences, label))
                return MechanicIds.Essences;

            return GetRitualMechanicId(settings.ClickRitualInitiate, settings.ClickRitualCompleted, path, label);
        }

        private static string? ResolveFallbackMechanicId(ClickSettings settings, EntityType type, string path, LabelOnGround label, Entity item, GameController? gameController)
        {
            LabelItemMetadata metadata = ResolveLabelItemMetadata(label);

            int? areaLevel = null;
            if (HostGame.IsPoE2 && type == EntityType.Chest && metadata.Path.Contains("Chests/Effigy", StringComparison.OrdinalIgnoreCase))
            {
                try { areaLevel = gameController?.Area?.CurrentArea?.RealLevel; }
                catch { /* An unreadable area falls through to the ordinary chest rules. */ }
            }

            // Brinerot Plunder has an unreliable IsLocked flag. Use IsOpened for this rule.
            bool brinerotPlunderOpened = IsAllflameBrinerotPlunderPath(path)
                && DynamicAccess.TryGetLabelItemOnGround(label, out Entity? brinerotItem)
                && IsChestOpened(brinerotItem);
            string? chest = GetChestMechanicIdFromConfiguredRules(
                settings.ClickBasicChests,
                settings.ClickLeagueChests,
                settings.ClickLeagueChestsOther,
                settings.EnabledLeagueChestSpecificIds,
                type,
                metadata.Path,
                metadata.RenderName,
                brinerotPlunderOpened,
                settings.ClickFaridunWarCache,
                settings.ClickImpaledCorpse,
                settings.ClickEffigyChest,
                settings.ClickKethChest,
                settings.ClickKethLowerChest,
                settings.ClickUnrememberedChest,
                settings.ClickDesharCorpseChest,
                settings.ClickPathOfMourningChests,
                settings.ClickSandsweptMarshBasket,
                settings.ClickJungleRuinsChests,
                settings.ClickVenomCryptsSarcophagi,
                settings.ClickVenomCryptsVial,
                settings.ClickChimeralWetlandsChests,
                settings.ClickDrownedCityBarrels,
                settings.ClickUtzaalChests,
                usePoE2ChestRarity: HostGame.IsPoE2,
                otherBasicChestEntity: item,
                clickOtherRareBasicChests: settings.ClickOtherRareBasicChests,
                clickOtherMagicBasicChests: settings.ClickOtherMagicBasicChests,
                clickOtherNormalBasicChests: settings.ClickOtherNormalBasicChests,
                clickIsleOfKinFossil: settings.ClickIsleOfKinFossil,
                areaLevel: areaLevel);
            if (HostGame.IsPoE2 && MechanicIds.IsExpeditionChest(chest))
            {
                bool canOpen = DynamicAccess.TryGetComponent<TriggerableBlockage>(item, out object? blockage)
                    ? DynamicAccess.TryReadBool(blockage, DynamicAccessProfiles.IsOpened, out bool opened) && opened
                    : DynamicAccess.TryHasComponent<TriggerableBlockage>(item, out bool hasBlockage) && !hasBlockage
                        && IsUnopenedTargetableChest(item);
                return canOpen ? chest : null;
            }
            if (!string.IsNullOrWhiteSpace(chest))
                return chest;

            if (HostGame.IsPoE2 && IsAbyssDoorPath(path))
                return settings.ClickAbyssDoors ? MechanicIds.AbyssDoors : null;

            string? named = GetNamedInteractableMechanicId(
                settings.ClickDoors,
                settings.ClickHeistDoors,
                settings.ClickLevers,
                metadata.RenderName,
                path);
            if (!string.IsNullOrWhiteSpace(named))
                return named;

            return GetAreaTransitionMechanicId(settings.ClickAreaTransitions, settings.ClickLabyrinthTrials, type, path);
        }

        private readonly record struct LabelItemMetadata(string Path, string RenderName);

        private static LabelItemMetadata ResolveLabelItemMetadata(LabelOnGround? label)
        {
            DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item);

            string path = DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            string renderName = DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string resolvedRenderName)
                ? resolvedRenderName
                : string.Empty;
            return new LabelItemMetadata(path, renderName);
        }

        private static bool TryResolveConfiguredLeagueChestMechanicId(
            string? renderName,
            string? path,
            IReadOnlySet<string>? enabledSpecificLeagueChestIds,
            bool brinerotPlunderOpened,
            out string? mechanicId)
        {
            if (TryResolveHeistSecureChestMechanicId(renderName, path, enabledSpecificLeagueChestIds, out mechanicId))
                return true;

            for (int i = 0; i < LeagueChestRules.Length; i++)
            {
                LeagueChestRule rule = LeagueChestRules[i];
                if (!rule.Matches(renderName, path))
                    continue;

                if (brinerotPlunderOpened
                    && string.Equals(rule.SpecificId, MechanicIds.AllflameBrinerotPlunder, StringComparison.Ordinal))
                {
                    mechanicId = null;
                    return true;
                }

                mechanicId = IsLeagueChestSpecificRuleEnabled(enabledSpecificLeagueChestIds, rule.SpecificId)
                    ? rule.SpecificId
                    : null;
                return true;
            }

            return false;
        }

        private static bool TryResolveHeistSecureChestMechanicId(
            string? renderName,
            string? path,
            IReadOnlySet<string>? enabledSpecificLeagueChestIds,
            out string? mechanicId)
        {
            mechanicId = null;
            bool isLockerByName = IsHeistSecureLockerName(renderName);
            bool isRepositoryByName = IsHeistSecureRepositoryName(renderName);
            bool isHeistSecureContainerPath = IsHeistSecureContainerPath(path);
            if (!isLockerByName && !isRepositoryByName && !isHeistSecureContainerPath)
                return false;

            bool lockerEnabled = IsLeagueChestSpecificRuleEnabled(enabledSpecificLeagueChestIds, MechanicIds.HeistSecureLocker);
            bool repositoryEnabled = IsLeagueChestSpecificRuleEnabled(enabledSpecificLeagueChestIds, MechanicIds.HeistSecureRepository);

            if (isRepositoryByName)
            {
                mechanicId = repositoryEnabled ? MechanicIds.HeistSecureRepository : null;
                return true;
            }

            if (isLockerByName)
            {
                mechanicId = lockerEnabled ? MechanicIds.HeistSecureLocker : null;
                return true;
            }

            // An unidentified container is safe only when both possible types are enabled.
            mechanicId = (lockerEnabled && repositoryEnabled)
                ? MechanicIds.LeagueChests
                : null;
            return true;
        }

        private static bool IsLeagueChestSpecificRuleEnabled(IReadOnlySet<string>? enabledSpecificLeagueChestIds, string? specificId)
            => enabledSpecificLeagueChestIds != null
               && !string.IsNullOrWhiteSpace(specificId)
               && enabledSpecificLeagueChestIds.Contains(specificId);

        private static bool IsMirageGoldenDjinnCacheName(string? name)
            => IsDjinnCacheName(name, "golden");

        private static bool IsMirageSilverDjinnCacheName(string? name)
            => IsDjinnCacheName(name, "silver");

        private static bool IsMirageBronzeDjinnCacheName(string? name)
            => IsDjinnCacheName(name, "bronze");

        private static bool IsHeistSecureLockerName(string? name)
            => !string.IsNullOrWhiteSpace(name)
               && name.Contains("Secure Locker", StringComparison.OrdinalIgnoreCase);

        private static bool IsHeistSecureRepositoryName(string? name)
            => !string.IsNullOrWhiteSpace(name)
            && name.Contains("Secure Repository", StringComparison.OrdinalIgnoreCase);

        private static bool IsHeistSecureContainerPath(string? path)
           => !string.IsNullOrWhiteSpace(path)
            && path.Contains("/LeagueHeist/", StringComparison.OrdinalIgnoreCase);

        private static bool IsBreachGraspingCoffersPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(BreachGraspingCoffersPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsBlightCystPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(BlightCystPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsLegionChestPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(LegionChestPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsSynthesisSynthesisedStashPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(SynthesisSynthesisedStashPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsAllflameCursedTreasurePath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(AllflameCursedTreasurePathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsAllflameBrinerotPlunderPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(AllflameBrinerotPlunderPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsAllflameCoralNestPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(AllflameCoralNestPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsHeistHazardsPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains(HeistHazardsPathMarker, StringComparison.OrdinalIgnoreCase);

        private static bool IsDjinnCacheName(string? name, string tier)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(tier))
                return false;

            return name.Equals($"{tier} djinn's cache", StringComparison.OrdinalIgnoreCase)
                || name.Equals($"{tier} djinns cache", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsConquerorsGoldCoffersPath(string? path)
            => path?.Contains("Conquerors/EndgameGoldChest", StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsSanctumBasicChestPath(string? path)
            => path?.Contains("Sanctum", StringComparison.OrdinalIgnoreCase) == true
                && path.Contains("SmallChest", StringComparison.OrdinalIgnoreCase);

        internal static bool IsSanctumLeverPath(string? path)
            => path?.Contains("Sanctum", StringComparison.OrdinalIgnoreCase) == true
                && path.Contains("Lever", StringComparison.OrdinalIgnoreCase);

        internal static bool IsPoE2AdditionalLeverPath(string? path)
            => path?.Contains("FlowingMetal_StartButton", StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains("VaalForgeMasterSluceLever", StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains("4_5_2/Objects/PrisonBossDoorLever", StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains("UniqueReactor_02/Objects/BossPlatformLever", StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsAbandonedPrisonLeverPath(string? path)
            => path?.Contains(MechanicIds.AbandonedPrisonLeverPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.AbandonedPrisonCellLeverPath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsCampaignStrongboxPath(string? path)
            => path?.Contains(MechanicIds.AbandonedPrisonStrongboxPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.SolitaryConfinementStrongboxPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.NexusOfNightmareStrongboxPath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool AllowsCampaignStrongbox(string path, IReadOnlyList<string> clickMetadata, IReadOnlyList<string> dontClickMetadata)
            => !MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, dontClickMetadata)
                && MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, string.Empty, clickMetadata);

        internal static bool IsSquareOfTheSaviourPath(string? path)
            => path?.Contains(MechanicIds.SquareOfTheSaviourPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.SquareOfTheSaviourAlternatePath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsNobleTerracesBellPath(string? path)
            => path?.Contains(MechanicIds.NobleTerracesBellPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.NobleTerracesAlchemyBellPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.NobleTerracesRegalBellPath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsCradleOfTheNineChestPath(string? path)
            => path?.Contains(MechanicIds.CradleOfTheNineChestsPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.CradleOfTheNineLibraryChestPath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsSlumsOfTheopolisChestPath(string? path)
            => path?.Contains(MechanicIds.SlumsOfTheopolisLandmarkChestPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.SlumsOfTheopolisCisternChestPath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsArastasBellsPath(string? path)
            => path?.Contains(MechanicIds.ArastasBellsPath, StringComparison.OrdinalIgnoreCase) == true
                || path?.Contains(MechanicIds.ArastasExaltedBellPath, StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsTreasuryDoorPath(string? path)
            => path?.Contains("TreasureDoor", StringComparison.OrdinalIgnoreCase) == true;

        internal static bool IsAbyssDoorPath(string? path)
            => path?.Contains("/Abyss/", StringComparison.OrdinalIgnoreCase) == true
                && path.Contains("Door", StringComparison.OrdinalIgnoreCase);

        private static string? GetNamedInteractableMechanicId(
            bool clickDoors,
            bool clickHeistDoors,
            bool clickLevers,
            string? renderName,
            string? metadataPath)
        {
            _ = renderName;
            string path = metadataPath?.Trim() ?? string.Empty;
            bool isHeistDoor = IsHeistDoorPath(path);

            bool isDoor = path.Contains("MiscellaneousObjects/Lights", StringComparison.OrdinalIgnoreCase)
                || path.Contains("MiscellaneousObjects/Door", StringComparison.OrdinalIgnoreCase)
                || path.Contains("Heist/Objects/Level/Door_Basic", StringComparison.OrdinalIgnoreCase);
            bool isLever = path.Contains("Switch_Once", StringComparison.OrdinalIgnoreCase);

            if (clickHeistDoors && isHeistDoor)
                return MechanicIds.HeistDoors;
            if (clickDoors && isDoor)
                return MechanicIds.Doors;
            if (clickLevers && isLever)
                return MechanicIds.Levers;

            return null;
        }

        private static bool IsHeistDoorPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains("Heist/Objects/Level/Door", StringComparison.OrdinalIgnoreCase)
               && !path.Contains("Heist/Objects/Level/Door_Basic", StringComparison.OrdinalIgnoreCase);

        internal static bool IsSettlersPetrifiedWoodPath(string path)
            => MechanicRuleCatalog.IsSettlersPetrifiedWoodPath(path);

        private static string? GetSpecialPathMechanicId(
            ClickSettings settings,
            string path,
            LabelOnGround label,
            GameController? gameController,
            InventoryInteractionPolicy inventoryInteractionPolicy,
            bool suppressSanctum)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            if (TryGetSettlersOreMechanicId(path, out string? settlersMechanicId) && !string.IsNullOrWhiteSpace(settlersMechanicId))
                return SettlersMechanicPolicy.IsEnabled(SettlersClickFlags.From(settings), settlersMechanicId)
        ? settlersMechanicId
        : null;


            return InteractionMechanicRuleCatalog.TryResolve(settings, path, label, gameController, inventoryInteractionPolicy, suppressSanctum);
        }

        private static string? GetAltarMechanicId(ClickSettings settings, string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            if (settings.ClickExarch
                && path.Contains(Constants.CleansingFireAltar, StringComparison.OrdinalIgnoreCase))
                return MechanicIds.AltarsSearingExarch;


            if (settings.ClickEater
                && path.Contains(Constants.TangleAltar, StringComparison.OrdinalIgnoreCase))
                return MechanicIds.AltarsEaterOfWorlds;


            return null;
        }

        internal static bool ShouldClickEssence(bool clickEssences, LabelOnGround label)
        {
            if (!clickEssences)
                return false;

            return LabelContainsText(label, "The monster is imprisoned by powerful Essences.");
        }

        internal static string? GetRitualMechanicId(bool clickRitualInitiate, bool clickRitualCompleted, string path, LabelOnGround label)
        {
            if (string.IsNullOrEmpty(path) || !path.Contains("Leagues/Ritual", StringComparison.OrdinalIgnoreCase))
                return null;

            bool hasFavoursText = LabelContainsText(label, "Interact to view Favours");
            if (clickRitualInitiate && !hasFavoursText)
                return MechanicIds.RitualInitiate;
            if (clickRitualCompleted && hasFavoursText)
                return MechanicIds.RitualCompleted;

            return null;
        }

        internal static bool ShouldClickStrongbox(ClickSettings settings, string path, LabelOnGround label)
        {
            if (IsExpeditionStrongbox(path))
                return false;

            if (!TryGetLabelItem(label, out object? item) || item == null)
                return false;
            string renderName = DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string resolvedRenderName)
                ? resolvedRenderName
                : string.Empty;
            if (!IsStrongboxIdentity(path, renderName))
                return false;

            // Only reject on a confirmed locked read; an unreadable flag must not hide an openable strongbox.
            if (IsStrongboxBlocked(item, settings.DelveStrongboxEncounterActive))
                return false;

            IReadOnlyList<string> clickMetadata = settings.StrongboxClickMetadata ?? [];
            return clickMetadata.Count != 0 && AllowsStrongboxByMetadata(path, renderName, GetStrongboxUniqueStatus(item),
                clickMetadata, settings.StrongboxDontClickMetadata ?? []);
        }

        internal static bool? GetStrongboxUniqueStatus(object item)
            => HostGame.IsPoE2 ? ReadStrongboxUniqueStatus(item) : IsUniqueStrongbox(item);

        internal static bool AllowsStrongboxByMetadata(string path, string renderName, bool? uniqueStatus,
            IReadOnlyList<string> clickMetadata, IReadOnlyList<string> dontClickMetadata)
        {
            if (clickMetadata.Count == 0)
                return false;
            if (HostGame.IsPoE2 && uniqueStatus == null && ContainsStrongboxUniqueIdentifier(dontClickMetadata))
                return false;
            if (uniqueStatus == true)
            {
                if (ContainsStrongboxUniqueIdentifier(dontClickMetadata))
                    return false;

                return ContainsStrongboxUniqueIdentifier(clickMetadata);
            }

            bool dontClickMatch = MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, renderName, dontClickMetadata);
            if (dontClickMatch)
                return false;

            return MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, renderName, clickMetadata);
        }

        private static bool LabelContainsText(LabelOnGround? label, string text)
        {
            return LabelElementSearch.TryGetLabelAdapter(label, out IElementAdapter? adapter)
                && LabelElementSearch.GetElementByStringCore(adapter, text) != null;
        }

        private static bool TryGetLabelItem(LabelOnGround? label, out object? item)
        {
            return DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.ItemOnGround, out item)
                && item != null;
        }

        private static bool TryGetChestLocked(object item, out bool isLocked)
        {
            isLocked = false;
            if (!DynamicAccess.TryGetComponent<Chest>(item, out object? rawChest)
                || rawChest == null)
                return false;

            return DynamicAccess.TryReadBool(rawChest, DynamicAccessProfiles.IsLocked, out isLocked);
        }

        // A chest that reports IsLocked (the strongbox overlay's red-frame condition) cannot be opened, so it is excluded from every click path regardless of its mechanic resolution.
        internal static bool IsLockedChest(object item)
            => TryGetChestLocked(item, out bool isLocked) && isLocked;

        // Delve chest labels can arrive through the shared entity and label feeds with a stale or non-Chest entity type.
        // Their Chest component remains the authoritative lock state, so check the path as well as the component.
        internal static bool IsLockedDelveChest(object item, bool inAzuriteMine = false)
            => DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path)
                && path.Contains("Delve", StringComparison.OrdinalIgnoreCase)
                && (!inAzuriteMine || !path.Contains("strongbox", StringComparison.OrdinalIgnoreCase))
                && !MechanicIds.IsTangledFossilInitiatorPath(path)
                && IsLockedChest(item);

        internal static bool IsUnopenedTargetableChest(Entity entity)
            => DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool targetable) && targetable
                && DynamicAccess.TryGetComponent<Chest>(entity, out object? chest) && chest != null
                && DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsOpened, out bool opened) && !opened;

        internal static bool HasVisibleDelveCompletionLabel(IReadOnlyList<LabelOnGround>? labels)
        {
            if (labels == null)
                return false;
            foreach (LabelOnGround label in labels)
            {
                if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                    && entity != null
                    && DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                    && MechanicIds.IsDelveCrawlerPath(path)
                    && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? element)
                    && element != null
                    && DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsVisible, out bool visible)
                    && visible
                    && TryGetDelveEncounterComplete(entity, out bool complete)
                    && complete)
                    return true;
            }
            return false;
        }

        internal static bool TryGetDelveEncounterComplete(Entity entity, out bool complete)
        {
            bool found = TryReadState(entity, "encounter_complete", out int value);
            complete = found && value == 1;
            return found;
        }

        // Null preserves normal strongbox rules outside the mine. In the mine, require an
        // exact encounter node and a confirmed zero before overriding the chest lock flag.
        internal static bool? GetDelveStrongboxEncounterActive(GameController? gameController, IReadOnlyList<LabelOnGround>? labels)
        {
            if (HostGame.IsPoE2 || !AreaClassification.IsAzuriteMine(gameController))
                return null;

            EntityEventHub hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(gameController);
            foreach (Entity node in hub.DelveEncounterNodes.Snapshot())
                if (IsActiveDelveEncounterNode(node))
                    return true;

            return HasActiveDelveEncounter(labels);
        }

        private static bool IsActiveDelveEncounterNode(Entity entity)
            => DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) && valid
                && TryReadState(entity, "encounter_complete", out int value) && value == 0;

        internal static bool HasActiveDelveEncounter(IReadOnlyList<LabelOnGround>? labels)
        {
            if (labels == null)
                return false;
            foreach (LabelOnGround label in labels)
            {
                if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                    && entity != null
                    && DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                    && MechanicIds.IsDelveEncounterNodePath(path)
                    && IsActiveDelveEncounterNode(entity))
                    return true;
            }
            return false;
        }

        private static bool TryReadState(object item, string stateName, out int value)
        {
            value = default;
            if (!DynamicAccess.TryGetComponent<StateMachine>(item, out object? machine)
                || !DynamicAccess.TryGetDynamicValue(machine, static stateMachine => stateMachine.States, out object? rawStates)
                || rawStates is not IEnumerable states)
                return false;

            try
            {
                foreach (object? state in states)
                {
                    if (DynamicAccess.TryReadString(state, static entry => entry.Name, out string name)
                        && string.Equals(name, stateName, StringComparison.Ordinal)
                        && DynamicAccess.TryReadInt(state, static entry => entry.Value, out value))
                        return true;
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        internal static bool IsChestOpened(object? item)
        {
            if (item == null
                || !DynamicAccess.TryGetComponent<Chest>(item, out object? rawChest)
                || rawChest == null)
                return false;

            return DynamicAccess.TryReadBool(rawChest, DynamicAccessProfiles.IsOpened, out bool isOpened) && isOpened;
        }

        // Locked strongboxes (the overlay's red frame) are excluded from the clickable scope in non-lazy mode; lazy mode has its own strongbox restrictions.
        internal static bool IsLockedStrongbox(object item, bool? delveEncounterActive = null)
            => IsStrongbox(item) && IsStrongboxBlocked(item, delveEncounterActive);

        internal static bool IsStrongbox(object? item)
        {
            if (!DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path))
                return false;
            if (path.Contains("strongbox", StringComparison.OrdinalIgnoreCase))
                return true;
            string name = HostGame.IsPoE2 && DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string renderName)
                ? renderName : string.Empty;
            return IsStrongboxIdentity(path, name);
        }

        internal static bool IsExpeditionStrongbox(string? path)
            => path?.EndsWith("Expedition", StringComparison.OrdinalIgnoreCase) == true
                && IsStrongboxIdentity(path, null);

        internal static bool IsStrongboxIdentity(string? path, string? renderName)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;
            if (HostGame.IsPoE2 && path.Contains("StrongBoxes/", StringComparison.OrdinalIgnoreCase))
                return true;
            if (path.Contains("strongbox", StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        internal static bool IsStrongboxBlocked(object item, bool? delveEncounterActive)
            => delveEncounterActive == null
                ? IsLockedChest(item)
                : delveEncounterActive != true || !TryReadState(item, "started", out int started) || started != 0;

        private static bool ContainsStrongboxUniqueIdentifier(IReadOnlyList<string> metadataIdentifiers)
        {
            if (metadataIdentifiers == null || metadataIdentifiers.Count == 0)
                return false;

            return metadataIdentifiers.AsValueEnumerable().Contains("special:strongbox-unique", StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsUniqueStrongbox(object item)
        {
            if (!DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Rarity, out object? rawRarity)
                || rawRarity == null)
                return false;

            return rawRarity switch
            {
                MonsterRarity rarity => rarity == MonsterRarity.Unique,
                int rarityValue => rarityValue == (int)MonsterRarity.Unique,
                _ => false,
            };
        }

        internal static bool? ReadStrongboxUniqueStatus(object? item)
        {
            if (!DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Rarity, out object? raw))
                return null;
            int value = raw switch
            {
                MonsterRarity rarity => (int)rarity,
                int number => number,
                _ => -1,
            };
            return value switch
            {
                (int)MonsterRarity.White or (int)MonsterRarity.Magic or (int)MonsterRarity.Rare => false,
                (int)MonsterRarity.Unique => true,
                _ => null,
            };
        }
    }

    internal static class MetadataIdentifierRuleSet
    {
        internal static bool ContainsAnyMetadataIdentifier(string metadataPath, string itemName, IReadOnlyList<string> identifiers)
            => ContainsAnyMetadataIdentifier(metadataPath, itemName, item: null, labelText: string.Empty, identifiers);

        internal static bool ContainsAnyMetadataIdentifier(string metadataPath, string itemName, Entity? item, string labelText, IReadOnlyList<string> identifiers)
        {
            if (identifiers == null || identifiers.Count == 0)
                return false;

            metadataPath ??= string.Empty;
            itemName ??= string.Empty;
            labelText ??= string.Empty;

            for (int i = 0; i < identifiers.Count; i++)
            {
                string identifier = identifiers[i] ?? string.Empty;
                if (identifier.Length == 0)
                    continue;

                if (TryGetSpecialRule(identifier, out string specialRule))
                {
                    if (MatchesSpecialRule(specialRule, metadataPath, itemName, item, labelText))
                        return true;
                    continue;
                }

                if (MetadataIdentifierMatcher.ContainsSingle(metadataPath, itemName, identifier))
                    return true;
            }

            return false;
        }

        private static bool TryGetSpecialRule(string identifier, out string specialRule)
        {
            specialRule = string.Empty;
            if (!identifier.StartsWith("special:", StringComparison.OrdinalIgnoreCase))
                return false;

            specialRule = identifier["special:".Length..].Trim();
            return specialRule.Length > 0;
        }

        private static bool MatchesSpecialRule(string specialRule, string metadataPath, string itemName, Entity? item, string labelText)
        {
            if (specialRule.Equals("regular-strongbox", StringComparison.OrdinalIgnoreCase))
            {
                int separator = metadataPath.LastIndexOf('/');
                if (separator < 0 || !metadataPath[..separator].EndsWith("/StrongBoxes", StringComparison.OrdinalIgnoreCase)
                    && !metadataPath[..separator].Equals("StrongBoxes", StringComparison.OrdinalIgnoreCase))
                    return false;
                string name = metadataPath[(separator + 1)..];
                return name.Equals("Strongbox", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("StrongboxLow", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("StrongboxHigh", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("StrongboxHardMode", StringComparison.OrdinalIgnoreCase);
            }
            if (specialRule.Equals("unique-items", StringComparison.OrdinalIgnoreCase))
                return item != null && IsUniqueItem(item);
            if (specialRule.Equals("heist-quest-contract", StringComparison.OrdinalIgnoreCase))
                return IsHeistQuestContract(itemName);
            if (specialRule.Equals("heist-non-quest-contract", StringComparison.OrdinalIgnoreCase))
                return IsHeistNonQuestContract(itemName);
            if (specialRule.Equals("inscribed-ultimatum", StringComparison.OrdinalIgnoreCase))
                return (item != null && IsInscribedUltimatum(item)) || metadataPath.Contains("ItemisedTrial", StringComparison.OrdinalIgnoreCase);
            if (specialRule.Equals("jewels-regular", StringComparison.OrdinalIgnoreCase))
                return IsRegularJewelsMetadataPath(metadataPath);
            if (specialRule.Equals("mysterious-wombgift-label", StringComparison.OrdinalIgnoreCase))
                return string.Equals(labelText.Trim(), "Mysterious Wombgift", StringComparison.OrdinalIgnoreCase);
            if (specialRule.Equals("poe2-vault-key", StringComparison.OrdinalIgnoreCase))
                return metadataPath.Contains("VaultKey", StringComparison.OrdinalIgnoreCase)
                    && !metadataPath.Contains("/QuestItems/", StringComparison.OrdinalIgnoreCase);
            if (specialRule.Equals("poe2-general-currency", StringComparison.OrdinalIgnoreCase))
                return ItemCategoryCatalog.IsPoE2GeneralCurrency(metadataPath);
            if (specialRule.Equals("poe2-tower-shields", StringComparison.OrdinalIgnoreCase))
                return MetadataIdentifierMatcher.ContainsSingle(metadataPath, itemName, "Items/Armours/Shields/")
                    && !MetadataIdentifierMatcher.ContainsSingle(metadataPath, itemName, "Items/Armours/Shields/FourShieldStrDex")
                    && !MetadataIdentifierMatcher.ContainsSingle(metadataPath, itemName, "Items/Armours/Shields/FourShieldDex")
                    && !MetadataIdentifierMatcher.ContainsSingle(metadataPath, itemName, "Items/Armours/Shields/FourShieldStrInt");
            if (specialRule.Equals("poe2-expedition-logbook", StringComparison.OrdinalIgnoreCase))
                return metadataPath.EndsWith("/Items/Expedition/Expedition2Logbook", StringComparison.OrdinalIgnoreCase);

            return false;
        }

        private static bool IsRegularJewelsMetadataPath(string metadataPath)
        {
            return metadataPath.Contains("Items/Jewels/", StringComparison.OrdinalIgnoreCase)
                && !metadataPath.Contains("Items/Jewels/JewelAbyss", StringComparison.OrdinalIgnoreCase)
                && !metadataPath.Contains("Items/Jewels/JewelPassiveTreeExpansion", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUniqueItem(Entity item)
        {
            try
            {
                WorldItem? worldItemComp = item.GetComponent<WorldItem>();
                Entity? itemEntity = worldItemComp?.ItemEntity;
                Mods? mods = itemEntity?.GetComponent<Mods>();
                return mods?.ItemRarity == ItemRarity.Unique
                    && !(itemEntity?.Path?.StartsWith("Metadata/Items/Metamorphosis/", StringComparison.OrdinalIgnoreCase) ?? false);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsHeistQuestContract(string itemName)
            => !string.IsNullOrWhiteSpace(itemName) && Constants.HeistQuestContractNames.Contains(itemName);

        private static bool IsHeistNonQuestContract(string itemName)
            => !string.IsNullOrWhiteSpace(itemName)
               && itemName.StartsWith("Contract:", StringComparison.OrdinalIgnoreCase)
               && !Constants.HeistQuestContractNames.Contains(itemName);

        private static bool IsInscribedUltimatum(Entity item)
        {
            try
            {
                WorldItem? worldItemComp = item.GetComponent<WorldItem>();
                Entity? itemEntity = worldItemComp?.ItemEntity;
                return itemEntity?.Path?.Contains("ItemisedTrial", StringComparison.OrdinalIgnoreCase) == true;
            }
            catch
            {
                return false;
            }
        }
    }

    internal interface IWorldItemMetadataPolicy
    {
        string GetWorldItemMetadataPath(Entity item);
        string GetWorldItemBaseName(Entity item);
        bool ShouldAllowWorldItemByMetadata(ClickSettings settings, Entity item, GameController? gameController, LabelOnGround? label, Func<Entity, GameController?, bool> shouldAllowWhenInventoryFull);
        bool ShouldAllowWorldItemByMetadata(ClickSettings settings, string metadataPath, Entity item, GameController? gameController, LabelOnGround? label, Func<Entity, GameController?, bool> shouldAllowWhenInventoryFull);
    }

    internal sealed class WorldItemMetadataPolicy(
        GroundLabelSnapshotCache? groundItemSnapshots = null,
        Func<bool>? shouldObserveGroundItems = null,
        Func<bool>? shouldObservePrices = null) : IWorldItemMetadataPolicy
    {
        internal void ObserveVisibleGroundItem(GameController gameController, LabelOnGround label, Entity item)
        {
            if (groundItemSnapshots == null || shouldObserveGroundItems?.Invoke() != true)
                return;
            try
            {
                EntityEventHub hub = EntityEventHub.Instance;
                hub.EnsureSubscribed(gameController);
                ObserveGroundItem(hub, label, item, out _);
            }
            catch
            {
                // A failed observation must not change the visible-label snapshot.
            }
        }

        public string GetWorldItemMetadataPath(Entity item)
        {
            try
            {
                string resolvedMetadata = EntityHelpers.ResolveWorldItemMetadataPath(item);
                if (TryGetWorldItemComponentMetadata(item, out string componentMetadata))
                    return SelectBestWorldItemMetadataPath(resolvedMetadata, componentMetadata);

                return resolvedMetadata;
            }
            catch
            {
                return string.Empty;
            }
        }

        public string GetWorldItemBaseName(Entity item)
        {
            return ResolveWorldItemBaseName(item);
        }

        public bool ShouldAllowWorldItemByMetadata(ClickSettings settings, Entity item, GameController? gameController, LabelOnGround? label, Func<Entity, GameController?, bool> shouldAllowWhenInventoryFull)
            => ShouldAllowWorldItemByMetadata(settings, GetWorldItemMetadataPath(item), item, gameController, label, shouldAllowWhenInventoryFull);

        public bool ShouldAllowWorldItemByMetadata(ClickSettings settings, string metadataPath, Entity item, GameController? gameController, LabelOnGround? label, Func<Entity, GameController?, bool> shouldAllowWhenInventoryFull)
        {
            string metadata = metadataPath;
            string itemName = ResolveWorldItemBaseName(item);
            string labelText = GetWorldItemLabelText(label);

            IReadOnlyList<string> whitelist = settings.ItemTypeWhitelistMetadata ?? [];
            IReadOnlyList<string> blacklist = settings.ItemTypeBlacklistMetadata ?? [];

            bool isUnique = MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, itemName, item, labelText, ["special:unique-items"]);
            GroundItemPriceFacts? observedPrice = null;
            bool readPrice = false;
            if (groundItemSnapshots != null && shouldObserveGroundItems?.Invoke() == true && gameController != null && label != null)
            {
                try
                {
                    EntityEventHub hub = EntityEventHub.Instance;
                    hub.EnsureSubscribed(gameController);
                    readPrice = ObserveGroundItem(hub, label, item, out observedPrice);
                }
                catch { /* Optional observations must not affect live filtering. */ }
            }
            if (!AllowsItemByCategory(metadata, itemName, item, labelText, whitelist, blacklist, isUnique, HostGame.IsPoE2)
                || !shouldAllowWhenInventoryFull(item, gameController))
                return false;
            PricingPreferences? pricing = settings.PricingPreferences;
            if (pricing?.Pickup.Enabled != true || isUnique || settings.PricingSnapshot == null)
                return true;
            GroundItemPriceFacts? facts = readPrice ? observedPrice : WorldItemPriceFactReader.Read(item, HostGame.IsPoE2);
            return GroundItemPricePolicy.AllowsPickup(pricing, HostGame.IsPoE2, settings.PricingSnapshot, facts, metadata, itemName, isUnique, item);
        }

        private bool ObserveGroundItem(EntityEventHub hub, LabelOnGround label, Entity item, out GroundItemPriceFacts? priceFacts)
        {
            priceFacts = null;
            if (groundItemSnapshots == null)
                return false;

            try
            {
                int areaRevision = hub.AreaRevision;
                long itemId = item.Id;
                if (itemId <= 0)
                    return false;
                var observation = hub.BeginGroundLabelObservation(itemId);
                if (!DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) || !valid
                    || !DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsHidden, out bool hidden) || hidden
                    || !DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) || !visible
                    || !ClickableLabelPolicy.IsLabelElementValid(label))
                    return false;
                long labelAddress = label.Address;
                if (labelAddress == 0 || !TryReadLabelIdentity(label, out long elementAddress, out string labelText))
                    return false;
                if (!DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.GridPosNum, out object? rawGrid)
                    || rawGrid is not NumericsVector2 grid)
                    return false;
                bool readPrice = shouldObservePrices?.Invoke() == true;
                if (groundItemSnapshots.TryGet(areaRevision, labelAddress, out var existing)
                    && existing.ItemId == itemId && existing.Generation == observation.Generation && existing.Grid == grid
                    && existing.LabelElementAddress == elementAddress && existing.LabelText == labelText
                    && !string.IsNullOrWhiteSpace(existing.BaseName)
                    && !readPrice
                    && (existing.IsUnique.HasValue || Environment.TickCount64 - existing.ObservedAtMs < 5_000))
                    return false;

                bool? isUnique = null;
                Entity? inner = EntityHelpers.TryGetWorldItemEntity(item);
                string metadata = EntityHelpers.ResolveWorldItemMetadataPath(item, inner);
                if (string.IsNullOrWhiteSpace(metadata))
                    return false;
                string itemName = string.Empty;
                Base? baseItem = null;
                try
                {
                    baseItem = inner?.GetComponent<Base>();
                    itemName = baseItem?.Name ?? string.Empty;
                    Mods? mods = inner?.GetComponent<Mods>();
                    if (mods != null)
                        isUnique = mods.ItemRarity == ItemRarity.Unique
                            && !(inner?.Path?.StartsWith("Metadata/Items/Metamorphosis/", StringComparison.OrdinalIgnoreCase) ?? false);
                }
                catch { }
                if (readPrice && inner != null)
                    priceFacts = WorldItemPriceFactReader.ReadItem(inner, metadata, baseItem, HostGame.IsPoE2);
                groundItemSnapshots.Observe(areaRevision, new(itemId, grid, metadata, itemName, isUnique,
                    labelAddress, elementAddress, labelText, Environment.TickCount64, PriceFacts: priceFacts,
                    Quality: HostGame.IsPoE2 ? SalvageEquipment.ReadQuality(metadata, inner) : 0), observation);
                return readPrice;
            }
            catch
            {
                // Observation is optional; a failed remote read cannot change the current selection.
                return false;
            }
        }

        internal static bool TryReadLabelIdentity(LabelOnGround label, out long elementAddress, out string text)
        {
            elementAddress = 0;
            text = string.Empty;
            try
            {
                if (!DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawLabel)
                    || rawLabel is not Element element || element.Address == 0)
                    return false;
                elementAddress = element.Address;
                return DynamicAccess.TryReadString(element, static value => value.GetText(512), out text);
            }
            catch { return false; }
        }

        internal static bool AllowsItemByCategory(string metadata, string itemName, Entity? item, string labelText,
            IReadOnlyList<string> whitelist, IReadOnlyList<string> blacklist, bool isUnique, bool isPoE2, int? quality = null)
        {
            ItemCategoryCatalog.TryGet("quest-items", out ItemCategoryDefinition quest);
            IReadOnlyList<string> questRules = quest.GetMetadataIdentifiers(isPoE2);
            bool isQuest = MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, itemName, item, labelText, questRules);
            if (isQuest)
            {
                bool questAllowed = questRules.AsValueEnumerable().Any(rule => whitelist.Contains(rule, StringComparer.OrdinalIgnoreCase));
                bool questBlocked = questRules.AsValueEnumerable().Any(rule => blacklist.Contains(rule, StringComparer.OrdinalIgnoreCase));
                if (questAllowed || questBlocked)
                    return questAllowed && !questBlocked;
            }

            bool uniqueAllowed = whitelist.Contains("special:unique-items", StringComparer.OrdinalIgnoreCase);
            bool uniqueBlocked = blacklist.Contains("special:unique-items", StringComparer.OrdinalIgnoreCase);
            if (isUnique && (uniqueAllowed || uniqueBlocked))
            {
                string[] equipment = ["armour", "weapons", "amulets", "belts", "rings", "quivers", "flasks", "jewels", "charms"];
                bool isEquipment = equipment.AsValueEnumerable().Any(id => ItemCategoryCatalog.TryGet(id, out ItemCategoryDefinition category)
                    && category.IsAvailable(isPoE2)
                    && MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, itemName, item, labelText, category.GetMetadataIdentifiers(isPoE2)));
                if (isEquipment || uniqueAllowed)
                    return uniqueAllowed;
                // Other special categories such as waystones can independently allow a unique item.
                return whitelist.Any(rule => !rule.Equals("special:unique-items", StringComparison.OrdinalIgnoreCase)
                    && MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, itemName, item, labelText, [rule]));
            }

            if (isPoE2 && whitelist.AsValueEnumerable().Any(static rule => SalvageEquipment.IsRule(rule))
                && SalvageEquipment.GetRule(metadata, quality ?? SalvageEquipment.ReadQuality(metadata, item, onGround: true)) is { } salvageRule
                && whitelist.Contains(salvageRule, StringComparer.OrdinalIgnoreCase))
                return true;

            return (whitelist.Count == 0 || MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, itemName, item, labelText, whitelist))
                && !MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, itemName, item, labelText, blacklist);
        }

        internal static string SelectBestWorldItemMetadataPath(string resolvedMetadata, string componentMetadata)
        {
            if (string.IsNullOrWhiteSpace(componentMetadata))
                return resolvedMetadata ?? string.Empty;
            if (string.IsNullOrWhiteSpace(resolvedMetadata))
                return componentMetadata;

            if (resolvedMetadata.Contains("Metadata/MiscellaneousObjects/", StringComparison.OrdinalIgnoreCase))
                return componentMetadata;

            return resolvedMetadata;
        }

        private static bool TryGetWorldItemComponentMetadata(Entity? item, out string metadata)
        {
            metadata = string.Empty;
            if (item == null)
                return false;

            try
            {
                WorldItem? worldItemComp = item.GetComponent<WorldItem>();
                Entity? itemEntity = worldItemComp?.ItemEntity;
                string candidate = itemEntity?.Metadata ?? string.Empty;
                if (string.IsNullOrWhiteSpace(candidate))
                    return false;

                metadata = candidate;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string ResolveWorldItemBaseName(Entity item)
        {
            try
            {
                WorldItem? worldItemComp = item.GetComponent<WorldItem>();
                Entity? itemEntity = worldItemComp?.ItemEntity;
                return itemEntity?.GetComponent<Base>()?.Name ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static string GetWorldItemLabelText(LabelOnGround? label)
        {
            try
            {
                return label?.Label?.GetText(512) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }

}
