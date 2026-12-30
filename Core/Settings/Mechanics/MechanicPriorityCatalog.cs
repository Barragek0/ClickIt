namespace ClickIt.Core.Settings.Mechanics
{
    internal sealed record MechanicPriorityEntry(string Id, string DisplayName);

    internal static class MechanicPriorityCatalog
    {
        private static readonly HashSet<string> PoE1Only = new(StringComparer.OrdinalIgnoreCase)
        {
            MechanicIds.BetrayalCorpseSculpture, MechanicIds.HarvestBossSeeds, MechanicIds.BlightTowers,
            MechanicIds.Blight, MechanicIds.BlightCyst, MechanicIds.LabyrinthTrials,
            MechanicIds.Beyond,
            MechanicIds.Betrayal, MechanicIds.LegionPillars, MechanicIds.Sentinel,
            MechanicIds.Fates, MechanicIds.Memories, MechanicIds.Harvest,
            MechanicIds.UltimatumWindow, MechanicIds.UltimatumCursedCurrency,
            MechanicIds.AlvaTempleDoors,
            MechanicIds.MirageGoldenDjinnCache, MechanicIds.MirageSilverDjinnCache, MechanicIds.MirageBronzeDjinnCache,
            MechanicIds.HeistSecureLocker, MechanicIds.HeistSecureRepository, MechanicIds.HeistHazards,
            MechanicIds.LegionChest, MechanicIds.SynthesisSynthesisedStash,
            MechanicIds.AllflameCursedTreasure, MechanicIds.AllflameBrinerotPlunder, MechanicIds.AllflameCoralNest,
            MechanicIds.DelveResonatorStash, MechanicIds.DelveMaps, MechanicIds.DelveSpecialArmour,
            MechanicIds.DelveSpecialWeapon, MechanicIds.DelveSpecialTrinket, MechanicIds.DelveCurrency,
            MechanicIds.DelveFallbackJewellery, MechanicIds.DelveFallbackArmour, MechanicIds.DelveFallbackWeapons,
            MechanicIds.DelveFlareChests, MechanicIds.DelveDynamiteChests, MechanicIds.DelveFossil, MechanicIds.DelveEssence,
            MechanicIds.AltarsSearingExarch, MechanicIds.AltarsEaterOfWorlds,
            MechanicIds.LostShipment, MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersCopper,
            MechanicIds.SettlersPetrifiedWood, MechanicIds.SettlersBismuth,
            MechanicIds.SettlersHourglass, MechanicIds.SettlersVerisium,
            MechanicIds.DelveSulphiteVeins, MechanicIds.DelveAzuriteVeins,
            MechanicIds.DelveAzuriteOnGround, MechanicIds.DelveEncounterInitiators, MechanicIds.DelveCrawler
        };

        private static readonly HashSet<string> PoE2Only = new(StringComparer.OrdinalIgnoreCase)
        {
            MechanicIds.SimulacrumEndMirror,
            MechanicIds.ExpeditionShatterRemnants,
            MechanicIds.ExpeditionRemnants,
            MechanicIds.StoneAltar,
            MechanicIds.PrecursorRelay,
            MechanicIds.PrecursorBeacon,
            MechanicIds.CorruptedPrecursorBeacon,
            MechanicIds.VesselOfEstazunti,
            MechanicIds.TemporalTether,
            MechanicIds.DraiochtHengestone,
            MechanicIds.RunicSeal,
            MechanicIds.EzomyteMegalithRocks,
            MechanicIds.EzomyteMegalithEmpoweredRune,
            MechanicIds.DeliriumGrandMirror,
            MechanicIds.Ballista,
            MechanicIds.SummoningCircles,
            MechanicIds.GrelwoodRunicSeal,
            MechanicIds.TombOfTheConsortChest,
            MechanicIds.CemeteryOfTheEternalsSarcophagus,
            MechanicIds.OghamFarmlandsLuteBox,
            MechanicIds.ManorRampartsBody,
            MechanicIds.VastiriOutskirtsChest,
            MechanicIds.TraitorsPassageBellChest,
            MechanicIds.TitanGrottoSword,
            MechanicIds.DesharFallenDekhara,
            MechanicIds.SpiresOfDesharSisters,
            MechanicIds.KedgeBayDeadMansChest,
            MechanicIds.JourneysEndExplodingChests,
            MechanicIds.WhakapanuPetrifiedPirate,
            MechanicIds.ShrikeIslandCorpseNest,
            MechanicIds.ShrikeIslandImpaledKarui,
            MechanicIds.HeartOfTheTribeChest,
            MechanicIds.SingingCavernsBeckoningClam,
            MechanicIds.HallsOfTheDeadTotem,
            MechanicIds.ArastasBells,
            MechanicIds.ExcavationChest,
            MechanicIds.OriathHarbourChest,
            MechanicIds.PlazaOfPatronsChest,
            MechanicIds.TheUndercroftChests,
            MechanicIds.SlumsOfTheopolisChests,
            MechanicIds.CisternsChest,
            MechanicIds.HallowedTombs,
            MechanicIds.GardensOfCeciliaMazeChests,
            MechanicIds.FallenEstates,
            MechanicIds.HighTemplarGemChest,
            MechanicIds.HighTemplarCurrency,
            MechanicIds.CradleOfTheNineChests,
            MechanicIds.ProcessionHall,
            MechanicIds.NobleTerracesBell,
            MechanicIds.SquareOfTheSaviour,
            MechanicIds.LumeriusLoot,
            MechanicIds.TheBeastLoot,
            MechanicIds.AbandonedPrisonLever,
            MechanicIds.AbandonedPrisonRiotArmaments,
            MechanicIds.ConquerorsCorpse, MechanicIds.ConquerorsWarProvisions,
            MechanicIds.SetAblaze, MechanicIds.DrownedCityBarrels, MechanicIds.IsleOfKinFossil, MechanicIds.IsleOfKinFlayedSailer, MechanicIds.IsleOfKinBeastPen, MechanicIds.IsleOfKinRhoaPen, MechanicIds.OtherRareBasicChests, MechanicIds.OtherMagicBasicChests, MechanicIds.OtherNormalBasicChests, MechanicIds.UtzaalGoldenIdol, MechanicIds.UtzaalGloriousIdol, MechanicIds.AggoratExceptionalIdol, MechanicIds.AggoratElegantIdol, MechanicIds.AggoratExquisiteIdol, MechanicIds.UtzaalChests, MechanicIds.UltimatumEntrancePedestal, MechanicIds.UltimatumCorruptionTrial, MechanicIds.UltimatumSoulCores, MechanicIds.UltimatumTrialRewards, MechanicIds.UltimatumWaveRewardChest,
            MechanicIds.ConquerorsGoldCoffers,
            MechanicIds.ExpeditionBetterCurrencyChests, MechanicIds.ExpeditionCurrencyChests, MechanicIds.ExpeditionUniqueChests, MechanicIds.ExpeditionGenericChests, MechanicIds.ExpeditionOtherChests,
            MechanicIds.AbyssChests, MechanicIds.AbyssFinalDepthsChests, MechanicIds.AbyssWeaponChests, MechanicIds.AbyssGenericChests, MechanicIds.AbyssArmourChests, MechanicIds.AbyssCurrencyChests, MechanicIds.AbyssJewelleryChests, MechanicIds.AbyssDoors, MechanicIds.TreasuryDoors, MechanicIds.BreachHands, MechanicIds.ExpeditionChests, MechanicIds.SekhemasCaches,
            MechanicIds.FaridunWarCache, MechanicIds.ImpaledCorpse, MechanicIds.EffigyChest, MechanicIds.KethChest, MechanicIds.KethLowerChest, MechanicIds.UnrememberedChest, MechanicIds.DesharCorpseChest, MechanicIds.PathOfMourningChests, MechanicIds.SandsweptMarshBasket, MechanicIds.JungleRuinsChests, MechanicIds.VenomCryptsSarcophagi, MechanicIds.VenomCryptsVial, MechanicIds.ChimeralWetlandsChests, MechanicIds.ConquerorsChests, MechanicIds.ConquerorsSmallChests, MechanicIds.ConquerorsTreasuryChests, MechanicIds.SanctumBasicChests, MechanicIds.ConquerorsSpoilsChests, MechanicIds.VaalBeaconChests, MechanicIds.VaalBeacon, MechanicIds.Conquerors
        };

        private static readonly HashSet<string> PoE2WithoutMetadata = new(StringComparer.OrdinalIgnoreCase)
        {
            MechanicIds.BreachHands,
            MechanicIds.ExpeditionChests, MechanicIds.SekhemasCaches
        };

        internal static bool IsAvailable(string id, bool isPoE2)
            => isPoE2 ? !PoE1Only.Contains(id) && !PoE2WithoutMetadata.Contains(id) : !PoE2Only.Contains(id);

        internal static string GetPriorityGroupId(string id)
            => id.ToLowerInvariant() switch
            {
                "ultimatum" or MechanicIds.UltimatumInitialOverlay or MechanicIds.UltimatumWindow
                    or MechanicIds.UltimatumCursedCurrency or MechanicIds.UltimatumEntrancePedestal
                    or MechanicIds.UltimatumCorruptionTrial or MechanicIds.UltimatumSoulCores
                    or MechanicIds.UltimatumTrialRewards or MechanicIds.UltimatumWaveRewardChest => MechanicIds.UltimatumInitialOverlay,
                "ritual" or "ritual-altars" or MechanicIds.RitualInitiate or MechanicIds.RitualCompleted => MechanicIds.RitualInitiate,
                "settlers" or "settlers-ore" or MechanicIds.SettlersCrimsonIron or MechanicIds.SettlersCopper
                    or MechanicIds.SettlersPetrifiedWood or MechanicIds.SettlersBismuth
                    or MechanicIds.SettlersHourglass or MechanicIds.SettlersVerisium or MechanicIds.LostShipment => MechanicIds.SettlersCrimsonIron,
                "delve" or MechanicIds.DelveSulphiteVeins or MechanicIds.DelveAzuriteVeins
                    or MechanicIds.DelveAzuriteOnGround or MechanicIds.DelveEncounterInitiators
                    or MechanicIds.DelveCrawler => MechanicIds.DelveSulphiteVeins,
                "altars" or MechanicIds.AltarsSearingExarch or MechanicIds.AltarsEaterOfWorlds => MechanicIds.AltarsSearingExarch,
                "miscellaneous" or MechanicIds.StoneAltar or MechanicIds.PrecursorRelay
                    or MechanicIds.PrecursorBeacon or MechanicIds.CorruptedPrecursorBeacon or MechanicIds.VesselOfEstazunti or MechanicIds.TemporalTether or MechanicIds.DraiochtHengestone
                    or MechanicIds.RunicSeal or MechanicIds.EzomyteMegalithRocks or MechanicIds.EzomyteMegalithEmpoweredRune or MechanicIds.DeliriumGrandMirror or MechanicIds.Ballista => MechanicIds.StoneAltar,
                "expedition" or MechanicIds.ExpeditionShatterRemnants or MechanicIds.ExpeditionRemnants => MechanicIds.ExpeditionShatterRemnants,
                MechanicIds.SetAblaze => MechanicIds.BasicChests,
                "heist" or MechanicIds.HeistSecureLocker or MechanicIds.HeistSecureRepository
                    or MechanicIds.HeistHazards or MechanicIds.HeistDoors => MechanicIds.HeistSecureLocker,
                MechanicIds.ConquerorsCorpse or MechanicIds.ConquerorsWarProvisions => MechanicIds.Conquerors,
                MechanicIds.BetrayalCorpseSculpture => MechanicIds.Betrayal,
                MechanicIds.HarvestBossSeeds => MechanicIds.Harvest,
                MechanicIds.BlightTowers => MechanicIds.Blight,
                MechanicIds.SimulacrumEscalation or MechanicIds.SimulacrumEndMirror => MechanicIds.Simulacrum,
                _ => id
            };

        public static readonly MechanicPriorityEntry[] Entries =
        [
            new(MechanicIds.AltarsSearingExarch, "Altars"),
            new(MechanicIds.Shrines, "Shrines"),
            new(MechanicIds.UltimatumInitialOverlay, HostGame.IsPoE2 ? "Trial of Chaos" : "Ultimatum"),
            new(MechanicIds.Essences, "Essences"),
            new(MechanicIds.Items, "Items"),
            new(MechanicIds.Strongboxes, "Strongboxes"),
            new(MechanicIds.ExpeditionShatterRemnants, "Expedition"),
            new(MechanicIds.StoneAltar, "Miscellaneous"),
            new(MechanicIds.BasicChests, "Basic & Campaign Chests"),
            new(MechanicIds.LeagueChests, "League Mechanic Chests"),
            new(MechanicIds.Doors, "Doors"),
            new(MechanicIds.Levers, "Levers"),
            new(MechanicIds.AreaTransitions, "Area Transitions"),
            new(MechanicIds.LabyrinthTrials, "Labyrinth Trials"),
            new(MechanicIds.CraftingRecipes, "Crafting Recipes"),
            new(MechanicIds.Harvest, "Harvest"),
            new(MechanicIds.Sanctum, HostGame.IsPoE2 ? "Trial of the Sekhemas" : "Sanctum"),
            new(MechanicIds.Betrayal, "Betrayal"),
            new(MechanicIds.Blight, "Blight"),
            new(MechanicIds.BreachNodes, "Breach Nodes"),
            new(MechanicIds.VaalBeacon, "Vaal Beacon"),
            new(MechanicIds.SummoningCircles, "Summoning Circles"),
            new(MechanicIds.Conquerors, "Conquerors"),
            new(MechanicIds.LegionPillars, "Legion Pillars"),
            new(MechanicIds.Beyond, "Beyond"),
            new(MechanicIds.Sentinel, "Sentinel"),
            new(MechanicIds.Fates, "Fates"),
            new(MechanicIds.Simulacrum, "Simulacrum"),
            new(MechanicIds.HeistSecureLocker, "Heist"),
            new(MechanicIds.Memories, "Memories"),
            new(MechanicIds.SettlersCrimsonIron, "Settlers"),
            new(MechanicIds.RitualInitiate, "Ritual"),
            new(MechanicIds.DelveSulphiteVeins, "Delve"),
        ];

        public static readonly IReadOnlyDictionary<string, MechanicPriorityEntry> EntriesById =
            Entries.AsValueEnumerable().ToDictionary(static x => x.Id, static x => x, StringComparer.OrdinalIgnoreCase);

        public static readonly string[] DefaultOrderIds =
        [
            MechanicIds.Shrines,
            MechanicIds.Items,
            MechanicIds.AltarsSearingExarch,
            MechanicIds.Essences,
            MechanicIds.Strongboxes,
            MechanicIds.ExpeditionShatterRemnants,
            MechanicIds.StoneAltar,
            MechanicIds.RitualInitiate,
            MechanicIds.UltimatumInitialOverlay,
            MechanicIds.Harvest,
            MechanicIds.CraftingRecipes,
            MechanicIds.LeagueChests,
            MechanicIds.BasicChests,
            MechanicIds.Doors,
            MechanicIds.Levers,
            MechanicIds.AreaTransitions,
            MechanicIds.LabyrinthTrials,
            MechanicIds.Betrayal,
            MechanicIds.Sanctum,
            MechanicIds.Blight,
            MechanicIds.BreachNodes,
            MechanicIds.VaalBeacon,
            MechanicIds.SummoningCircles,
            MechanicIds.Conquerors,
            MechanicIds.LegionPillars,
            MechanicIds.Beyond,
            MechanicIds.Sentinel,
            MechanicIds.Fates,
            MechanicIds.Simulacrum,
            MechanicIds.HeistSecureLocker,
            MechanicIds.Memories,
            MechanicIds.SettlersCrimsonIron,
            MechanicIds.DelveSulphiteVeins,
        ];

        public static readonly IReadOnlySet<string> Ids = Entries.AsValueEnumerable().Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
