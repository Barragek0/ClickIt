namespace ClickIt.Core.Settings.Mechanics
{
    internal sealed record MechanicPriorityEntry(string Id, string DisplayName);

    internal static class MechanicPriorityCatalog
    {
        private static readonly HashSet<string> PoE1Only = new(StringComparer.OrdinalIgnoreCase)
        {
            MechanicIds.BetrayalCorpseSculpture, MechanicIds.HarvestBossSeeds, MechanicIds.BlightTowers,
            MechanicIds.Blight, MechanicIds.BlightCyst, MechanicIds.LabyrinthTrials,
            MechanicIds.Simulacrum, MechanicIds.Beyond,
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
            MechanicIds.ExpeditionShatterRemnants,
            MechanicIds.StoneAltar,
            MechanicIds.PrecursorRelay,
            MechanicIds.SummoningCircles,
            MechanicIds.KedgeBayDeadMansChest,
            MechanicIds.JourneysEndExplodingChests,
            MechanicIds.WhakapanuPetrifiedPirate,
            MechanicIds.SingingCavernsBeckoningClam,
            MechanicIds.HallsOfTheDeadTotem,
            MechanicIds.ArastasBells,
            MechanicIds.ExcavationChest,
            MechanicIds.OriathHarbourChest,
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

        public static readonly MechanicPriorityEntry[] Entries =
        [
            new(MechanicIds.AltarsSearingExarch, "Searing Exarch"),
            new(MechanicIds.AltarsEaterOfWorlds, "Eater of Worlds"),
            new(MechanicIds.Shrines, "Shrines"),
            new(MechanicIds.LostShipment, "Lost Shipment"),
            new(MechanicIds.UltimatumInitialOverlay, "Initial Ultimatum Overlay"),
            new(MechanicIds.UltimatumWindow, "Ultimatum Window"),
            new(MechanicIds.UltimatumCursedCurrency, "Cursed Currency"),
            new(MechanicIds.UltimatumEntrancePedestal, "Ultimatum Entrance Pedestal"),
            new(MechanicIds.UltimatumCorruptionTrial, "Ultimatum Corruption Trial"),
            new(MechanicIds.UltimatumSoulCores, "Ultimatum Soul Cores"),
            new(MechanicIds.UltimatumTrialRewards, "Ultimatum Trial Rewards"),
            new(MechanicIds.Essences, "Essences"),
            new(MechanicIds.Items, "Items"),
            new(MechanicIds.Strongboxes, "Strongboxes"),
            new(MechanicIds.ExpeditionShatterRemnants, "Expedition: Shatter Remnants"),
            new(MechanicIds.StoneAltar, "Stone Altar"),
            new(MechanicIds.PrecursorRelay, "Precursor Relay"),
            new(MechanicIds.BasicChests, "Basic & Campaign Chests"),
            new(MechanicIds.LeagueChests, "League Mechanic Chests"),
            new(MechanicIds.Doors, "Doors"),
            new(MechanicIds.Levers, "Levers"),
            new(MechanicIds.AreaTransitions, "Area Transitions"),
            new(MechanicIds.LabyrinthTrials, "Labyrinth Trials"),
            new(MechanicIds.CraftingRecipes, "Crafting Recipes"),
            new(MechanicIds.Harvest, "Harvest Encounter"),
            new(MechanicIds.Sanctum, "Sanctum"),
            new(MechanicIds.Betrayal, "Betrayal"),
            new(MechanicIds.Blight, "Blight"),
            new(MechanicIds.BreachNodes, "Breach Nodes"),
            new(MechanicIds.VaalBeacon, "Vaal Beacon"),
            new(MechanicIds.SummoningCircles, "Summoning Circles"),
            new(MechanicIds.SetAblaze, "Set Ablaze"),
            new(MechanicIds.Conquerors, "Conquerors"),
            new(MechanicIds.LegionPillars, "Legion Pillars"),
            new(MechanicIds.Beyond, "Beyond"),
            new(MechanicIds.Sentinel, "Sentinel"),
            new(MechanicIds.Fates, "Fates"),
            new(MechanicIds.Memories, "Memories"),
            new(MechanicIds.SettlersCrimsonIron, "Settlers Crimson Iron"),
            new(MechanicIds.SettlersCopper, "Settlers Copper"),
            new(MechanicIds.SettlersPetrifiedWood, "Settlers Petrified Wood"),
            new(MechanicIds.SettlersBismuth, "Settlers Bismuth"),
            new(MechanicIds.SettlersHourglass, "Settlers Hourglass"),
            new(MechanicIds.SettlersVerisium, "Settlers Verisium"),
            new(MechanicIds.RitualInitiate, "Ritual (Initiate)"),
            new(MechanicIds.RitualCompleted, "Ritual (Completed)"),
            new(MechanicIds.DelveSulphiteVeins, "Sulphite Veins"),
            new(MechanicIds.DelveAzuriteVeins, "Azurite Veins"),
            new(MechanicIds.DelveAzuriteOnGround, "Azurite on Ground"),
            new(MechanicIds.DelveEncounterInitiators, "Delve Encounter Initiators")
        ];

        public static readonly IReadOnlyDictionary<string, MechanicPriorityEntry> EntriesById =
            Entries.AsValueEnumerable().ToDictionary(static x => x.Id, static x => x, StringComparer.OrdinalIgnoreCase);

        public static readonly string[] DefaultOrderIds =
        [
            MechanicIds.Shrines,
            MechanicIds.LostShipment,
            MechanicIds.Items,
            MechanicIds.AltarsSearingExarch,
            MechanicIds.AltarsEaterOfWorlds,
            MechanicIds.Essences,
            MechanicIds.Strongboxes,
            MechanicIds.ExpeditionShatterRemnants,
            MechanicIds.StoneAltar,
            MechanicIds.PrecursorRelay,
            MechanicIds.RitualInitiate,
            MechanicIds.RitualCompleted,
            MechanicIds.UltimatumInitialOverlay,
            MechanicIds.UltimatumWindow,
            MechanicIds.UltimatumCursedCurrency,
            MechanicIds.UltimatumEntrancePedestal,
            MechanicIds.UltimatumCorruptionTrial,
            MechanicIds.UltimatumSoulCores,
            MechanicIds.UltimatumTrialRewards,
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
            MechanicIds.SetAblaze,
            MechanicIds.Conquerors,
            MechanicIds.LegionPillars,
            MechanicIds.Beyond,
            MechanicIds.Sentinel,
            MechanicIds.Fates,
            MechanicIds.Memories,
            MechanicIds.SettlersCrimsonIron,
            MechanicIds.SettlersCopper,
            MechanicIds.SettlersPetrifiedWood,
            MechanicIds.SettlersBismuth,
            MechanicIds.SettlersHourglass,
            MechanicIds.SettlersVerisium,
            MechanicIds.DelveSulphiteVeins,
            MechanicIds.DelveAzuriteVeins,
            MechanicIds.DelveAzuriteOnGround,
            MechanicIds.DelveEncounterInitiators
        ];

        public static readonly IReadOnlySet<string> Ids = Entries.AsValueEnumerable().Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
