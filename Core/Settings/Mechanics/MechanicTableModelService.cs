namespace ClickIt.Core.Settings.Mechanics
{
    internal static class MechanicTableModelService
    {
        private const string LeagueChestSubgroupMirage = "Mirage";
        private const string HeistSubgroupChests = "Chests";
        private const string HeistSubgroupDoors = "Doors";
        private const string HeistSubgroupHazards = "Hazards";
        private const string LeagueChestSubgroupBlight = "Blight";
        private const string LeagueChestSubgroupLegion = "Legion";
        private const string LeagueChestSubgroupBreach = "Breach";
        private const string LeagueChestSubgroupDelve = "Delve";
        private const string LeagueChestSubgroupSynthesis = "Synthesis";
        private const string LeagueChestSubgroupAllflame = "Allflame";

        internal static bool ShouldRenderEntry(MechanicToggleTableEntry entry, bool moveToClick, string filter)
        {
            bool inSourceSet = moveToClick ? !entry.Node.Value : entry.Node.Value;
            return inSourceSet && SettingsUiRenderHelpers.MatchesSearch(filter, entry.DisplayName);
        }

        internal static bool ShouldRenderGroup(MechanicToggleGroupEntry group, IReadOnlyList<MechanicToggleTableEntry> entries, bool moveToClick, string filter)
        {
            bool matchesFilter = SettingsUiRenderHelpers.MatchesSearch(filter, group.DisplayName);

            foreach (MechanicToggleTableEntry entry in entries)
            {
                if (!string.Equals(entry.GroupId, group.Id, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool inSourceSet = moveToClick ? !entry.Node.Value : entry.Node.Value;
                bool childMatchesFilter = SettingsUiRenderHelpers.MatchesSearch(filter, entry.DisplayName);
                bool subgroupMatchesFilter = !string.IsNullOrWhiteSpace(entry.Subgroup)
                    && SettingsUiRenderHelpers.MatchesSearch(filter, entry.Subgroup);
                if (inSourceSet && (matchesFilter || childMatchesFilter || subgroupMatchesFilter))
                    return true;
            }

            return false;
        }

        internal static void SetGroupState(string groupId, IReadOnlyList<MechanicToggleTableEntry> entries, bool enabled)
        {
            foreach (MechanicToggleTableEntry entry in entries)
                if (string.Equals(entry.GroupId, groupId, StringComparison.OrdinalIgnoreCase))
                    entry.Node.Value = enabled;


        }

        internal static IReadOnlyList<MechanicToggleTableEntry> GetTableEntries(ClickItSettings settings)
        {
            ClickItSettingsRuntimeCacheState runtimeCache = settings.TransientState.RuntimeCache;
            if (runtimeCache.MechanicTableEntriesCache == null)
            {
                runtimeCache.MechanicTableEntriesCache = BuildTableEntries(settings);
                runtimeCache.MechanicToggleNodeByIdCache = BuildToggleNodeById(runtimeCache.MechanicTableEntriesCache);
            }

            return runtimeCache.MechanicTableEntriesCache;
        }

        private static Dictionary<string, ToggleNode> BuildToggleNodeById(IEnumerable<MechanicToggleTableEntry> entries)
        {
            Dictionary<string, ToggleNode> nodesById = new(StringComparer.OrdinalIgnoreCase);
            foreach (MechanicToggleTableEntry entry in entries)
                nodesById[entry.Id] = entry.Node;


            return nodesById;
        }

        private static MechanicToggleTableEntry[] BuildTableEntries(ClickItSettings settings)
        {
            return
            [
                new(MechanicIds.GrelwoodRunicSeal, "Grelwood Runic Seal", settings.ClickGrelwoodRunicSeal, "basic-chests", true, "Act 1"),
                new(MechanicIds.TombOfTheConsortChest, "Tomb of the Consort Chest", settings.ClickTombOfTheConsortChest, "basic-chests", true, "Act 1"),
                new(MechanicIds.CemeteryOfTheEternalsSarcophagus, "Cemetery of the Eternals Sarcophagus", settings.ClickCemeteryOfTheEternalsSarcophagus, "basic-chests", true, "Act 1", Tooltip: "Always drops a random ring."),
                new(MechanicIds.OghamFarmlandsLuteBox, "Ogham Farmlands Lute Box", settings.ClickOghamFarmlandsLuteBox, "basic-chests", true, "Act 1"),
                new(MechanicIds.ManorRampartsBody, "Manor Ramparts Body", settings.ClickManorRampartsBody, "basic-chests", true, "Act 1"),
                new(MechanicIds.FaridunWarCache, "Mawdun Quarry Faridun War Cache", settings.ClickFaridunWarCache, "basic-chests", true, "Act 2", Tooltip: "Always gives an Artificer's Orb."),
                new(MechanicIds.VastiriOutskirtsChest, "Vastiri Outskirts Chest", settings.ClickVastiriOutskirtsChest, "basic-chests", true, "Act 2"),
                new(MechanicIds.TraitorsPassageBellChest, "Traitor's Passage Bell Chest", settings.ClickTraitorsPassageBellChest, "basic-chests", true, "Act 2"),
                new(MechanicIds.TitanGrottoSword, "Titan Grotto Sword", settings.ClickTitanGrottoSword, "basic-chests", true, "Act 2", Tooltip: "Drops a random rune."),
                new(MechanicIds.ImpaledCorpse, "Impaled Corpse", settings.ClickImpaledCorpse, "basic-chests", true, "Act 2"),
                new(MechanicIds.EffigyChest, "Effigy", settings.ClickEffigyChest, "basic-chests", true, "Act 2", Tooltip: "Drops a level 2 Uncut Support Gem."),
                new(MechanicIds.KethChest, "Keth Chest", settings.ClickKethChest, "basic-chests", true, "Act 2", Tooltip: "Rare chest containing a magic amulet."),
                new(MechanicIds.KethLowerChest, "Keth Lower Chest", settings.ClickKethLowerChest, "basic-chests", true, "Act 2", Tooltip: "Drops a level 7 spirit gem."),
                new(MechanicIds.UnrememberedChest, "Deshar Unremembered", settings.ClickUnrememberedChest, "basic-chests", true, "Act 2", Tooltip: "Drops an Artificer's Orb."),
                new(MechanicIds.DesharCorpseChest, "Deshar Corpse Chest", settings.ClickDesharCorpseChest, "basic-chests", true, "Act 2"),
                new(MechanicIds.DesharFallenDekhara, "Deshar Fallen Dekhara", settings.ClickDesharFallenDekhara, "basic-chests", true, "Act 2", Tooltip: "+2 passive points."),
                new(MechanicIds.SpiresOfDesharSisters, "Spires of Deshar Sisters", settings.ClickSpiresOfDesharSisters, "basic-chests", true, "Act 2"),
                new(MechanicIds.PathOfMourningChests, "Path of Mourning Chests", settings.ClickPathOfMourningChests, "basic-chests", true, "Act 2", Tooltip: "Four rare chests and a tier 2 support gem."),
                new(MechanicIds.SandsweptMarshBasket, "Sandswept Marsh Basket", settings.ClickSandsweptMarshBasket, "basic-chests", true, "Act 3", Tooltip: "Drops a Lesser Jeweller's Orb on the first run."),
                new(MechanicIds.JungleRuinsChests, "Jungle Ruins Chests", settings.ClickJungleRuinsChests, "basic-chests", true, "Act 3"),
                new(MechanicIds.VenomCryptsSarcophagi, "Venom Crypts Sarcophagi", settings.ClickVenomCryptsSarcophagi, "basic-chests", true, "Act 3", Tooltip: "Sarcophagi vary in rarity and loot; a rare sarcophagus can contain a level 3 Uncut Support Gem."),
                new(MechanicIds.VenomCryptsVial, "Venom Crypts Vial", settings.ClickVenomCryptsVial, "basic-chests", true, "Act 3", Tooltip: "Drops Corpse-snake Venom, a quest item to take to Servi."),
                new(MechanicIds.ChimeralWetlandsChests, "Chimeral Wetlands Chests", settings.ClickChimeralWetlandsChests, "basic-chests", true, "Act 3", Tooltip: "Always drops a rare helmet or rare chestplate."),
                new(MechanicIds.DrownedCityBarrels, "Drowned City Barrels", settings.ClickDrownedCityBarrels, "basic-chests", true, "Act 3", Tooltip: "A rare chest and two rare monsters."),
                new(MechanicIds.UtzaalGoldenIdol, "Utzaal Idols", settings.ClickUtzaalGoldenIdol, "basic-chests", true, "Act 3"),
                new(MechanicIds.AggoratExceptionalIdol, "Aggorat Idols", settings.ClickAggoratExceptionalIdol, "basic-chests", true, "Act 3"),
                new(MechanicIds.UtzaalChests, "Utzaal Chests", settings.ClickUtzaalChests, "basic-chests", true, "Act 3", Tooltip: "Rare and magic chests."),
                new(MechanicIds.SetAblaze, "Set Ablaze", settings.ClickSetAblaze, "basic-chests", true, "Act 3", Tooltip: "Sets the effigy ablaze."),
                new(MechanicIds.IsleOfKinFossil, "Isle of Kin Fossil", settings.ClickIsleOfKinFossil, "basic-chests", true, "Act 4", Tooltip: "Always drops a Lesser Jeweller's Orb."),
                new(MechanicIds.IsleOfKinFlayedSailer, "Isle of Kin Flayed Sailer", settings.ClickIsleOfKinFlayedSailer, "basic-chests", true, "Act 4", Tooltip: "Required to complete the quest."),
                new(MechanicIds.IsleOfKinBeastPen, "Isle of Kin Beast Pen", settings.ClickIsleOfKinBeastPen, "basic-chests", true, "Act 4", Tooltip: "Always gives a tier 4 support gem."),
                new(MechanicIds.IsleOfKinRhoaPen, "Isle of Kin Rhoa Pen", settings.ClickIsleOfKinRhoaPen, "basic-chests", true, "Act 4"),
                new(MechanicIds.KedgeBayDeadMansChest, "Kedge Bay Dead Mans Chest", settings.ClickKedgeBayDeadMansChest, "basic-chests", true, "Act 4"),
                new(MechanicIds.JourneysEndExplodingChests, "Journeys End Exploding Chests", settings.ClickJourneysEndExplodingChests, "basic-chests", true, "Act 4"),
                new(MechanicIds.WhakapanuPetrifiedPirate, "Whakapanu Island Petrified Pirate", settings.ClickWhakapanuPetrifiedPirate, "basic-chests", true, "Act 4"),
                new(MechanicIds.ShrikeIslandCorpseNest, "Shrike Island Corpse Nest", settings.ClickShrikeIslandCorpseNest, "basic-chests", true, "Act 4"),
                new(MechanicIds.ShrikeIslandImpaledKarui, "Shrike Island Impaled Karui", settings.ClickShrikeIslandImpaledKarui, "basic-chests", true, "Act 4"),
                new(MechanicIds.HeartOfTheTribeChest, "Heart of the Tribe Chest", settings.ClickHeartOfTheTribeChest, "basic-chests", true, "Act 4"),
                new(MechanicIds.SingingCavernsBeckoningClam, "Singing Caverns Beckoning Clam", settings.ClickSingingCavernsBeckoningClam, "basic-chests", true, "Act 4", Tooltip: "Drops a quest item."),
                new(MechanicIds.HallsOfTheDeadTotem, "Halls of the Dead Totem", settings.ClickHallsOfTheDeadTotem, "basic-chests", true, "Act 4", Tooltip: "Allows you to choose between two permanent buffs."),
                new(MechanicIds.ArastasBells, "Arastas Bells", settings.ClickArastasBells, "basic-chests", true, "Act 4", "One bell drops 3 Exalted Orbs; the other drops 3 Regal Orbs."),
                new(MechanicIds.ExcavationChest, "Excavation Chest", settings.ClickExcavationChest, "basic-chests", true, "Act 4"),
                new(MechanicIds.AbandonedPrisonLever, "Abandoned Prison Lever", settings.ClickAbandonedPrisonLever, "basic-chests", true, "Act 4"),
                new(MechanicIds.AbandonedPrisonRiotArmaments, "Abandoned Prison Weapon Racks", settings.ClickAbandonedPrisonRiotArmaments, "basic-chests", true, "Act 4"),
                new(MechanicIds.OriathHarbourChest, "Oriath Harbour Chest", settings.ClickOriathHarbourChest, "basic-chests", true, "Act 5"),
                new(MechanicIds.PlazaOfPatronsChest, "Plaza of Patrons Chest", settings.ClickPlazaOfPatronsChest, "basic-chests", true, "Act 5"),
                new(MechanicIds.SlumsOfTheopolisChests, "Slums of Theopolis Chests", settings.ClickSlumsOfTheopolisChests, "basic-chests", true, "Act 5"),
                new(MechanicIds.CisternsChest, "Cisterns Chest", settings.ClickCisternsChest, "basic-chests", true, "Act 5"),
                new(MechanicIds.HallowedTombs, "Hallowed Tombs", settings.ClickHallowedTombs, "basic-chests", true, "Act 5"),
                new(MechanicIds.GardensOfCeciliaMazeChests, "Gardens of Cecilia Maze Chests", settings.ClickGardensOfCeciliaMazeChests, "basic-chests", true, "Act 5"),
                new(MechanicIds.FallenEstates, "Fallen Estates", settings.ClickFallenEstates, "basic-chests", true, "Act 5"),
                new(MechanicIds.HighTemplarGemChest, "High Templar Gem Chest", settings.ClickHighTemplarGemChest, "basic-chests", true, "Act 5"),
                new(MechanicIds.HighTemplarCurrency, "High Templar Currency", settings.ClickHighTemplarCurrency, "basic-chests", true, "Act 5"),
                new(MechanicIds.CradleOfTheNineChests, "Cradle of the Nine Chests", settings.ClickCradleOfTheNineChests, "basic-chests", true, "Act 5"),
                new(MechanicIds.ProcessionHall, "Procession Hall", settings.ClickProcessionHall, "basic-chests", true, "Act 5"),
                new(MechanicIds.NobleTerracesBell, "Noble Terraces Bell", settings.ClickNobleTerracesBell, "basic-chests", true, "Act 5"),
                new(MechanicIds.SquareOfTheSaviour, "Square of the Saviour", settings.ClickSquareOfTheSaviour, "basic-chests", true, "Act 5"),
                new(MechanicIds.TheUndercroftChests, "The Undercroft Chests", settings.ClickTheUndercroftChests, "basic-chests", true, "Act 5"),
                new(MechanicIds.LumeriusLoot, "Lumerius Loot", settings.ClickLumeriusLoot, "basic-chests", true, "Act 6"),
                new(MechanicIds.TheBeastLoot, "The Beast Loot", settings.ClickTheBeastLoot, "basic-chests", true, "Act 6"),
                new(MechanicIds.BasicChests, "Basic Chests", settings.ClickBasicChests, "basic-chests", false),
                new(MechanicIds.OtherRareBasicChests, "Rare", settings.ClickOtherRareBasicChests, "basic-chests", true),
                new(MechanicIds.OtherMagicBasicChests, "Magic", settings.ClickOtherMagicBasicChests, "basic-chests", false),
                new(MechanicIds.OtherNormalBasicChests, "Normal", settings.ClickOtherNormalBasicChests, "basic-chests", false),
                new(MechanicIds.MirageGoldenDjinnCache, "Golden Djinn's Cache", settings.ClickMirageGoldenDjinnCache, "league-chests", true, LeagueChestSubgroupMirage),
                new(MechanicIds.MirageSilverDjinnCache, "Silver Djinn's Cache", settings.ClickMirageSilverDjinnCache, "league-chests", true, LeagueChestSubgroupMirage),
                new(MechanicIds.MirageBronzeDjinnCache, "Bronze Djinn's Cache", settings.ClickMirageBronzeDjinnCache, "league-chests", true, LeagueChestSubgroupMirage),
                new(MechanicIds.HeistSecureLocker, "Secure Locker (small chest)", settings.ClickHeistSecureLocker, "heist", true, HeistSubgroupChests),
                new(MechanicIds.HeistSecureRepository, "Secure Repository (big chest)", settings.ClickHeistSecureRepository, "heist", true, HeistSubgroupChests),
                new(MechanicIds.HeistHazards, "Hazards", settings.ClickHeistHazards, "heist", false, HeistSubgroupHazards),
                new(MechanicIds.BlightCyst, "Blight Cyst", settings.ClickBlightCyst, "league-chests", true, LeagueChestSubgroupBlight),
                new(MechanicIds.LegionChest, "Legion", settings.ClickLegionChest, "league-chests", true, LeagueChestSubgroupLegion),
                new(MechanicIds.BreachGraspingCoffers, "Grasping Coffers", settings.ClickBreachGraspingCoffers, "league-chests", true, LeagueChestSubgroupBreach),
                new(MechanicIds.AbyssCurrencyChests, "Currency", settings.ClickAbyssCurrencyChests, "league-chests", true, "Abyss"),
                new(MechanicIds.AbyssGenericChests, "Generic", settings.ClickAbyssGenericChests, "league-chests", true, "Abyss"),
                new(MechanicIds.AbyssArmourChests, "Armour", settings.ClickAbyssArmourChests, "league-chests", true, "Abyss"),
                new(MechanicIds.AbyssWeaponChests, "Weapon", settings.ClickAbyssWeaponChests, "league-chests", true, "Abyss"),
                new(MechanicIds.AbyssJewelleryChests, "Jewellery", settings.ClickAbyssJewelleryChests, "league-chests", true, "Abyss"),
                new(MechanicIds.AbyssChests, "Normal Depths", settings.ClickAbyssChests, "league-chests", false, "Abyss"),
                new(MechanicIds.AbyssFinalDepthsChests, "Final Depths", settings.ClickAbyssFinalDepthsChests, "league-chests", true, "Abyss"),
                new(MechanicIds.ExpeditionChests, "Excavated", settings.ClickExpeditionChests, "league-chests", true, "Expedition"),
                new(MechanicIds.ExpeditionBetterCurrencyChests, "Better Currency", settings.ClickExpeditionBetterCurrencyChests, "league-chests", true, "Expedition"),
                new(MechanicIds.ExpeditionCurrencyChests, "Currency", settings.ClickExpeditionCurrencyChests, "league-chests", true, "Expedition"),
                new(MechanicIds.ExpeditionUniqueChests, "Unique", settings.ClickExpeditionUniqueChests, "league-chests", true, "Expedition"),
                new(MechanicIds.ExpeditionGenericChests, "Generic", settings.ClickExpeditionGenericChests, "league-chests", true, "Expedition"),
                new(MechanicIds.ExpeditionOtherChests, "Other", settings.ClickExpeditionOtherChests, "league-chests", true, "Expedition"),
                new(MechanicIds.SekhemasCaches, "Trial Reward Caches", settings.ClickSekhemasCaches, "league-chests", true, "Trial of the Sekhemas"),
                new(MechanicIds.SanctumBasicChests, "Basic", settings.ClickSanctumBasicChests, "league-chests", false, HostGame.IsPoE2 ? "Trial of the Sekhemas" : "Sanctum"),
                new(MechanicIds.UltimatumWaveRewardChest, "Wave Reward", settings.ClickUltimatumWaveRewardChest, "league-chests", true, HostGame.IsPoE2 ? "Trial of Chaos" : "Ultimatum", "Opens the wave reward chest before selecting another modifier."),
                new(MechanicIds.ConquerorsChests, "Supplies", settings.ClickConquerorsChests, "league-chests", true, "Conquerors"),
                new(MechanicIds.ConquerorsSmallChests, "Small", settings.ClickConquerorsSmallChests, "league-chests", true, "Conquerors"),
                new(MechanicIds.ConquerorsTreasuryChests, "Treasury", settings.ClickConquerorsTreasuryChests, "league-chests", true, "Conquerors"),
                new(MechanicIds.ConquerorsSpoilsChests, "War", settings.ClickConquerorsSpoilsChests, "league-chests", true, "Conquerors"),
                new(MechanicIds.ConquerorsGoldCoffers, "Gold Coffers", settings.ClickConquerorsGoldCoffers, "league-chests", true, "Conquerors"),
                new(MechanicIds.VaalBeaconChests, "Vaal Beacon", settings.ClickVaalBeaconChests, "league-chests", true, "Vaal"),
                new(MechanicIds.DelveCurrency, "Currency", settings.ClickDelveCurrency, "league-chests", true, LeagueChestSubgroupDelve, "Matches any chest containing currency items."),
                new(MechanicIds.DelveResonatorStash, "Resonator", settings.ClickDelveResonatorStash, "league-chests", true, LeagueChestSubgroupDelve, "Matches any chest containing resonators."),
                new(MechanicIds.DelveFossil, "Fossil", settings.ClickDelveFossil, "league-chests", true, LeagueChestSubgroupDelve, "Matches Delve chests containing fossils."),
                new(MechanicIds.DelveEssence, "Essence", settings.ClickDelveEssence, "league-chests", true, LeagueChestSubgroupDelve, "Matches Delve chests containing Essences."),
                new(MechanicIds.DelveMaps, "Maps", settings.ClickDelveMaps, "league-chests", false, LeagueChestSubgroupDelve, "Matches any chest containing maps."),
                new(MechanicIds.DelveFlareChests, "Flares", settings.ClickDelveFlareChests, "league-chests", true, LeagueChestSubgroupDelve, "Contains flares."),
                new(MechanicIds.DelveDynamiteChests, "Dynamite", settings.ClickDelveDynamiteChests, "league-chests", true, LeagueChestSubgroupDelve, "Contains Dynamite."),
                new(MechanicIds.DelveSpecialArmour, "Special Armour", settings.ClickDelveSpecialArmour, "league-chests", true, LeagueChestSubgroupDelve, "Contains armour that can have Delve-specific modifiers, such as 'Reduced Cold Damage Taken'."),
                new(MechanicIds.DelveSpecialTrinket, "Special Jewellery", settings.ClickDelveSpecialTrinket, "league-chests", true, LeagueChestSubgroupDelve, "Contains jewellery that can have Delve-specific modifiers, such as 'Curse Enemies with Frostbite on Hit'."),
                new(MechanicIds.DelveSpecialWeapon, "Special Weapon", settings.ClickDelveSpecialWeapon, "league-chests", false, LeagueChestSubgroupDelve, "Contains weapons that can have Delve-specific modifiers, such as 'Adds x to x Chaos Damage to Spells'."),
                new(MechanicIds.DelveFallbackArmour, "Armour (Fallback)", settings.ClickDelveFallbackArmour, "league-chests", false, LeagueChestSubgroupDelve, "Matches remaining Delve armour chests that do not match a more specific option.", IsFallback: true),
                new(MechanicIds.DelveFallbackJewellery, "Jewellery (Fallback)", settings.ClickDelveFallbackJewellery, "league-chests", false, LeagueChestSubgroupDelve, "Matches remaining Delve jewellery chests that do not match a more specific option.", IsFallback: true),
                new(MechanicIds.DelveFallbackWeapons, "Weapons (Fallback)", settings.ClickDelveFallbackWeapons, "league-chests", false, LeagueChestSubgroupDelve, "Matches remaining Delve weapon chests that do not match a more specific option.", IsFallback: true),
                new(MechanicIds.SynthesisSynthesisedStash, "Synthesised Stash", settings.ClickSynthesisSynthesisedStash, "league-chests", true, LeagueChestSubgroupSynthesis),
                new(MechanicIds.AllflameCursedTreasure, "Cursed Treasure", settings.ClickAllflameCursedTreasure, "league-chests", true, LeagueChestSubgroupAllflame),
                new(MechanicIds.AllflameBrinerotPlunder, "Brinerot Plunder", settings.ClickAllflameBrinerotPlunder, "league-chests", true, LeagueChestSubgroupAllflame),
                new(MechanicIds.AllflameCoralNest, "Coral Nest", settings.ClickAllflameCoralNest, "league-chests", true, LeagueChestSubgroupAllflame),
                new(MechanicIds.LeagueChests, "Other League Mechanic", settings.ClickLeagueChestsOther, "league-chests", true),
                new(MechanicIds.Shrines, "Shrines", settings.ClickShrines, null, true),
                new(MechanicIds.AreaTransitions, "Area Transitions", settings.ClickAreaTransitions, null, false),
                new(MechanicIds.LabyrinthTrials, "Labyrinth Trials", settings.ClickLabyrinthTrials, null, false),
                new(MechanicIds.CraftingRecipes, "Crafting Recipes", settings.ClickCraftingRecipes, null, true),
                new(MechanicIds.AbyssDoors, "Abyss", settings.ClickAbyssDoors, "doors", false),
                new(MechanicIds.TreasuryDoors, "Conquerors", settings.ClickTreasuryDoors, "doors", true),
                new(MechanicIds.Doors, "Other", settings.ClickDoors, "doors", false),
                new(MechanicIds.HeistDoors, "Doors", settings.ClickHeistDoors, "heist", false, HeistSubgroupDoors),
                new(MechanicIds.Levers, "Levers", settings.ClickLevers, null, false),
                new(MechanicIds.AlvaTempleDoors, "Alva Temple", settings.ClickAlvaTempleDoors, "doors", true),
                new(MechanicIds.Betrayal, "Betrayal Encounters", settings.ClickBetrayal, "betrayal", false),
                new(MechanicIds.BetrayalCorpseSculpture, "Corpse Sculpture", settings.ClickBetrayalCorpseSculpture, "betrayal", true, Tooltip: "Click Corpse Sculptures independently of other Betrayal interactions."),
                new(MechanicIds.Blight, "Start Encounter", settings.ClickBlightPump, "blight", true, Tooltip: "Click the Blight pump to start the encounter. Disable this to start encounters manually."),
                new(MechanicIds.BlightTowers, "Build Towers", settings.ClickBlightTowers, "blight", false, Tooltip: "Build towers during an active Blight encounter using the selected strategy."),
                new(MechanicIds.BreachNodes, "Breach Nodes", settings.ClickBreachNodes, null, false),
                new(MechanicIds.VaalBeacon, "Vaal Beacon", settings.ClickVaalBeacon, null, true),
                new(MechanicIds.SummoningCircles, "Rocks", settings.ClickSummoningCircles, MechanicIds.SummoningCircles, true, Tooltip: "Click Summoning Circle rocks."),
                new(MechanicIds.ConquerorsCorpse, "Search Corpse", settings.ClickConquerorsCorpse, "conquerors", true),
                new(MechanicIds.ExpeditionShatterRemnants, "Shatter Remnants / Combine Runes", settings.ClickExpeditionShatterRemnants, "expedition", true),
                new(MechanicIds.ExpeditionRemnants, "Remnants", settings.ClickExpeditionRemnants, "expedition", false,
                    Tooltip: "Open remnant rewards while holding the click key, after planned explosives are placed and other Expedition clicks take priority."),
                new(MechanicIds.StoneAltar, "Stone Altar", settings.ClickStoneAltar, "miscellaneous", true),
                new(MechanicIds.PrecursorRelay, "Precursor Relay", settings.ClickPrecursorRelay, "miscellaneous", true, Tooltip: "Gives an Atlas point."),
                new(MechanicIds.PrecursorBeacon, "Precursor Beacon", settings.ClickPrecursorBeacon, "miscellaneous", true),
                new(MechanicIds.CorruptedPrecursorBeacon, "Corrupted Precursor Beacon", settings.ClickCorruptedPrecursorBeacon, "miscellaneous", true),
                new(MechanicIds.VesselOfEstazunti, "Vessel of Estazunti", settings.ClickVesselOfEstazunti, "miscellaneous", true),
                new(MechanicIds.TemporalTether, "Temporal Tether", settings.ClickTemporalTether, "miscellaneous", true),
                new(MechanicIds.DraiochtHengestone, "Draiocht Hengestone", settings.ClickDraiochtHengestone, "miscellaneous", true),
                new(MechanicIds.RunicSeal, "Runic Seal", settings.ClickRunicSeal, "miscellaneous", true),
                new(MechanicIds.EzomyteMegalithRocks, "Ezomyte Megalith Rocks", settings.ClickEzomyteMegalithRocks, "miscellaneous", true),
                new(MechanicIds.EzomyteMegalithEmpoweredRune, "Ezomyte Megalith Empowered Rune", settings.ClickEzomyteMegalithEmpoweredRune, "miscellaneous", true),
                new(MechanicIds.DeliriumGrandMirror, "Delirium Grand Mirror", settings.ClickDeliriumGrandMirror, "miscellaneous", true),
                new(MechanicIds.Ballista, "Ballista", settings.ClickBallista, "miscellaneous", true),
                new(MechanicIds.ConquerorsWarProvisions, "War Provisions", settings.ClickConquerorsWarProvisions, "conquerors", true),
                new(MechanicIds.LegionPillars, "Legion Pillars", settings.ClickLegionPillars, null, true),
                new(MechanicIds.Beyond, "Beyond", settings.ClickBeyond, null, false),
                new(MechanicIds.Sentinel, "Sentinel", settings.ClickSentinel, null, true),
                new(MechanicIds.Fates, "Fate Encounters", settings.ClickFates, "fates", false),
                new(MechanicIds.Memories, "Memories", settings.ClickMemories, null, true),
                new(MechanicIds.Harvest, "Harvest Trees", settings.ClickHarvest, "harvest", true),
                new(MechanicIds.HarvestBossSeeds, "Boss Seeds", settings.HarvestBossSeeds, "harvest", true, Tooltip: "Click Harvest boss seeds independently of opening regular Harvest trees."),
                new(MechanicIds.Sanctum, HostGame.IsPoE2 ? "Trial of the Sekhemas" : "Sanctum", settings.ClickSanctum, null, true),
                new(MechanicIds.Simulacrum, "Start Next Round", settings.ClickSimulacrum, "simulacrum", true, Tooltip: "Starts the next round after eligible loot and other targets."),
                new(MechanicIds.SimulacrumEndMirror, "End Mirror", settings.ClickSimulacrumEndMirror, "simulacrum", true),
                new(MechanicIds.Items, "Items", settings.ClickItems, null, true),
                new(MechanicIds.Essences, "Essences", settings.ClickEssences, null, true),
                new(MechanicIds.Strongboxes, "Strongboxes", settings.ClickStrongboxes, null, true),
                new(MechanicIds.RitualInitiate, "Uncompleted Altars", settings.ClickRitualInitiate, "ritual-altars", true),
                new(MechanicIds.RitualCompleted, "Completed Altars", settings.ClickRitualCompleted, "ritual-altars", true),
                new(MechanicIds.LostShipment, "Lost Shipment", settings.ClickLostShipmentCrates, "settlers", true),
                new(MechanicIds.SettlersCrimsonIron, "Crimson Iron", settings.ClickSettlersCrimsonIron, "settlers", true),
                new(MechanicIds.SettlersCopper, "Copper", settings.ClickSettlersCopper, "settlers", true),
                new(MechanicIds.SettlersPetrifiedWood, "Petrified Wood", settings.ClickSettlersPetrifiedWood, "settlers", true),
                new(MechanicIds.SettlersBismuth, "Bismuth", settings.ClickSettlersBismuth, "settlers", true),
                new(MechanicIds.SettlersHourglass, "Hourglass", settings.ClickSettlersOre, "settlers", true),
                new(MechanicIds.SettlersVerisium, "Verisium", settings.ClickSettlersVerisium, "settlers", true),
                new(MechanicIds.DelveAzuriteVeins, "Azurite Veins", settings.ClickAzuriteVeins, "delve", true),
                new(MechanicIds.DelveAzuriteOnGround, "Azurite on Ground", settings.ClickAzuriteOnGround, "delve", true),
                new(MechanicIds.DelveSulphiteVeins, "Sulphite Veins", settings.ClickSulphiteVeins, "delve", true),
                new(MechanicIds.DelveEncounterInitiators, "Encounter Initiators", settings.ClickDelveSpawners, "delve", true),
                new(MechanicIds.DelveCrawler, "Crawler", settings.ClickDelveCrawler, "delve", true, Tooltip: "Eligible chests within pathfinding range are clicked or approached before the Crawler."),
                new(MechanicIds.UltimatumEntrancePedestal, "Entrance Pedestal", settings.ClickUltimatumEntrancePedestal, "ultimatum", true, Tooltip: "Clicks the entrance pedestal to enter the Trial of Chaos."),
                new(MechanicIds.UltimatumCorruptionTrial, "Start Corruption Trial", settings.ClickUltimatumCorruptionTrial, "ultimatum", true, Tooltip: "Clicks the timer to start the Corruption Trial encounter."),
                new(MechanicIds.UltimatumSoulCores, "Pickup Soul Cores", settings.ClickUltimatumSoulCores, "ultimatum", true, Tooltip: "Clicks Soul Core pickups during the trial."),
                new(MechanicIds.UltimatumTrialRewards, "Trial Rewards", settings.ClickUltimatumTrialRewards, "ultimatum", true, Tooltip: "Opens the trial reward chest."),
                new(MechanicIds.UltimatumInitialOverlay, HostGame.IsPoE2 ? "Choose Modifiers" : "Initial Ultimatum Overlay", settings.ClickInitialUltimatum, "ultimatum", HostGame.IsPoE2, Tooltip: HostGame.IsPoE2 ? "Reads the three modifiers, selects the highest-priority choice and confirms it. Configure the order in Modifier Priority below." : "Selects a modifier from the initial Ultimatum interaction and clicks Begin."),
                new(MechanicIds.UltimatumWindow, "Ultimatum Window", settings.ClickUltimatumChoices, "ultimatum", false, Tooltip: "Selects and confirms choices in later Ultimatum windows using your configured settings."),
                new(MechanicIds.UltimatumCursedCurrency, "Cursed Currency", settings.ClickUltimatumCursedCurrency, "ultimatum", false, Tooltip: "Clicks Cursed Currency objects in Ultimatum encounters."),
                new(MechanicIds.AltarsSearingExarch, "Searing Exarch", settings.ClickExarchAltars, "altars", false),
                new(MechanicIds.AltarsEaterOfWorlds, "Eater of Worlds", settings.ClickEaterAltars, "altars", false)
            ];
        }
    }
}
