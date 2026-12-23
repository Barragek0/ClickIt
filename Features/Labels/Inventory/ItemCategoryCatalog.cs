namespace ClickIt.Features.Labels.Inventory
{
    internal enum ItemListKind
    {
        Whitelist,
        Blacklist
    }

    internal sealed record ItemCategoryDefinition(
        string Id,
        string DisplayName,
        IReadOnlyList<string> MetadataIdentifiers,
        ItemListKind DefaultList,
        IReadOnlyList<string> ExampleItems,
        ItemCategoryCatalog.Game Availability = ItemCategoryCatalog.Game.Both,
        IReadOnlyList<string>? PoE2MetadataIdentifiers = null,
        string? PoE2DisplayName = null,
        IReadOnlyList<string>? PoE2ExampleItems = null,
        string? InitialSelectionFromId = null)
    {
        public ItemCategoryDefinition(string id, string displayName, IReadOnlyList<string> metadataIdentifiers, ItemListKind defaultList)
            : this(id, displayName, metadataIdentifiers, defaultList, [])
        {
        }

        public ItemCategoryDefinition(string id, string displayName, string metadataIdentifier, ItemListKind defaultList)
            : this(id, displayName, [metadataIdentifier], defaultList, [])
        {
        }

        public ItemCategoryDefinition(string id, string displayName, string metadataIdentifier, ItemListKind defaultList, IReadOnlyList<string> exampleItems)
            : this(id, displayName, [metadataIdentifier], defaultList, exampleItems)
        {
        }

        internal bool IsAvailable(bool isPoE2) => ItemCategoryCatalog.IsAvailable(Availability, isPoE2);

        internal IReadOnlyList<string> GetMetadataIdentifiers(bool isPoE2)
            => isPoE2 && PoE2MetadataIdentifiers != null ? PoE2MetadataIdentifiers : MetadataIdentifiers;

        internal string GetDisplayName(bool isPoE2) => isPoE2 ? PoE2DisplayName ?? DisplayName : DisplayName;
        internal IReadOnlyList<string> GetExampleItems(bool isPoE2) => isPoE2 ? PoE2ExampleItems ?? ExampleItems : ExampleItems;
    }

    internal static class ItemCategoryCatalog
    {
        internal enum Game { Both, PoE1, PoE2, Unavailable }

        internal static bool IsAvailable(Game availability, bool isPoE2)
            => availability == Game.Both || (isPoE2 ? availability == Game.PoE2 : availability == Game.PoE1);

        public static readonly ItemCategoryDefinition[] All =
        [
            new("currency", "Currency", ["Items/Currency/"], ItemListKind.Whitelist, ["Chaos Orb", "Divine Orb", "Orb of Alchemy"], PoE2MetadataIdentifiers: ["special:poe2-general-currency"]),
            new("wombgifts", "Wombgifts", ["special:mysterious-wombgift-label", "Chayula/EquipmentFruit", "Chayula/CurrencyFruit", "Chayula/UniqueItemFruit"], ItemListKind.Whitelist, ["Mysterious Wombgift", "Provisioning Wombgift", "Lavish Wombgift", "Ancient Wombgift"], PoE2MetadataIdentifiers: ["Items/Brequel/Fruit"], PoE2ExampleItems: ["Lavish Wombgift", "Ornate Wombgift", "Banded Wombgift", "Signet Wombgift", "Revelatory Wombgift"]),
            new("unique-items", "Unique Items", ["special:unique-items"], ItemListKind.Whitelist, ["Tabula Rasa", "Headhunter"], PoE2ExampleItems: ["Headhunter"]),
            new("inscribed-ultimatums", "Inscribed Ultimatums", ["special:inscribed-ultimatum"], ItemListKind.Whitelist, ["Inscribed Ultimatum"], PoE2MetadataIdentifiers: ["Items/UltimatumKey", "Items/Ultimatum/UltimatumKey", "Items/Ultimatum/ItemisedTrial"]),
            // Keep the persisted category ID so existing saves retain their whitelist/blacklist choice.
            new("scarabs", "Threads", ["Items/Threads/"], ItemListKind.Whitelist, ["Blight Thread"], Game.PoE1),
            new("heist-contracts", "Heist Contracts", ["special:heist-non-quest-contract"], ItemListKind.Whitelist, ["Contract: Bunker", "Contract: Smuggler's Den"], Game.PoE1),
            new("heist-quest-contracts", "Heist Quest Contracts", ["special:heist-quest-contract"], ItemListKind.Blacklist, ["Contract: Trial Run", "Contract: The Finest Costumes"], Game.PoE1),
            new("rogue-markers", "Rogue Markers", ["Items/Heist/HeistCoin"], ItemListKind.Whitelist, ["Rogue's Marker"], Game.PoE1),
            new("stone-of-passage", "Stone of Passage", ["Incursion/IncursionKey"], ItemListKind.Whitelist, ["Stone of Passage"], Game.PoE1),
            new("charts", "Charts", ["Items/Deepwater"], ItemListKind.Whitelist, ["Coral Forest Chart", "Sandy Seabed Chart"], Game.PoE1),
            new("quest-items", "Quest Items", ["Items/QuestItems"], ItemListKind.Whitelist, ["Bust of Marceus Lioneye", "Sewer Keys"], PoE2MetadataIdentifiers: ["Items/QuestItems", "Items/Quest/", "Items/Currency/CastawayExplosive"]),

            new("armour", "Armour", ["Items/Armours/"], ItemListKind.Blacklist, ["Iron Hat", "Astral Plate"], PoE2ExampleItems: ["Warlord Cuirass", "Twig Focus"]),
            new("weapons", "Weapons", ["Items/Weapons/"], ItemListKind.Blacklist, ["Rusted Sword", "Driftwood Wand"], PoE2ExampleItems: ["Volatile Wand", "Wrapped Quarterstaff"]),
            new("amulets", "Amulets", ["Items/Amulets/"], ItemListKind.Blacklist, ["Coral Amulet", "Citrine Amulet"], PoE2ExampleItems: ["Crimson Amulet", "Gold Amulet"]),
            new("belts", "Belts", ["Items/Belts/"], ItemListKind.Blacklist, ["Leather Belt", "Stygian Vise"], PoE2ExampleItems: ["Rawhide Belt", "Ornate Belt"]),
            new("rings", "Rings", "Items/Rings/", ItemListKind.Blacklist, ["Iron Ring", "Amethyst Ring"]),
            new("quivers", "Quivers", ["Items/Quivers/"], ItemListKind.Blacklist, ["Two-Point Arrow Quiver", "Penetrating Arrow Quiver"], PoE2ExampleItems: ["Broadhead Quiver", "Fire Quiver"]),

            new("gems", "Skill Gems", ["Items/Gems/"], ItemListKind.Blacklist, ["Fireball", "Added Lightning Damage Support"], PoE2MetadataIdentifiers: ["Items/Gems/", "Items/Gem/"], PoE2ExampleItems: ["Uncut Skill Gem", "Uncut Support Gem"]),
            new("jewels", "Jewels", ["Items/Jewels/"], ItemListKind.Blacklist, ["Crimson Jewel", "Murderous Eye Jewel", "Large Cluster Jewel"], PoE2ExampleItems: ["Ruby", "Time-Lost Sapphire"]),

            new("flasks", "Flasks", ["Items/Flasks/"], ItemListKind.Blacklist, ["Divine Life Flask", "Granite Flask"], PoE2MetadataIdentifiers: ["Items/Flasks/FourFlaskLife", "Items/Flasks/FourFlaskMana"], PoE2ExampleItems: ["Lesser Life Flask", "Lesser Mana Flask"]),
            new(SalvageEquipment.CategoryId, "Salvageable Equipment", SalvageEquipment.Rules, ItemListKind.Blacklist, [], Game.PoE2),
            new("tinctures", "Tinctures", ["Items/Tinctures/"], ItemListKind.Blacklist, ["Prismatic Tincture", "Ironwood Tincture"], Game.PoE1),

            new("maps", "Maps", ["Items/Maps/"], ItemListKind.Whitelist, ["Map (Tier 1)", "Map (Tier 16)"], Game.PoE1),
            new("waystones", "Waystones", ["Items/Maps/MapKey"], ItemListKind.Whitelist, ["Waystone (Tier 1)", "Waystone (Tier 15)"], Game.PoE2, InitialSelectionFromId: "maps"),
            new("tablets", "Tablets", ["Items/TowerAugment/"], ItemListKind.Whitelist, ["Ritual Tablet", "Breach Tablet"], Game.PoE2),
            new("runes", "Runes", ["Items/SoulCores/Rune", "Items/SoulCores/Emergent"], ItemListKind.Whitelist, ["Desert Rune", "Greater Glacial Rune"], Game.PoE2),
            new("soul-cores", "Soul Cores", ["Items/SoulCores/SoulCore", "Items/SoulCores/Thesis"], ItemListKind.Whitelist, ["Soul Core of Tacati", "Guatelitzi's Thesis"], Game.PoE2),
            new("idols", "Idols", ["Items/SoulCores/Idol", "Items/SoulCores/Talisman", "Items/SoulCores/Carved"], ItemListKind.Whitelist, ["Idol of Sirrius", "Idol of Yeena"], Game.PoE2),
            new("abyssal-eyes", "Abyssal Eyes", ["Items/SoulCores/AmanamusGaze", "Items/SoulCores/TecrodsGaze", "Items/SoulCores/KurgalsGaze", "Items/SoulCores/UlamansGaze"], ItemListKind.Whitelist, ["Amanamu's Gaze"], Game.PoE2),
            new("augment-shards", "Augment Shards", ["Items/SoulCores/AugmentAnoint"], ItemListKind.Whitelist, ["Raven-Touched Shard"], Game.PoE2),
            new("charms", "Charms", ["Items/Flasks/FourCharm"], ItemListKind.Blacklist, ["Thawing Charm", "Staunching Charm"], Game.PoE2, InitialSelectionFromId: "flasks"),
            new("essences", "Essences", ["Items/Currency/CurrencyLesserEssence", "Items/Currency/CurrencyEssence", "Items/Currency/CurrencyGreaterEssence", "Items/Currency/CurrencyPerfectEssence", "Items/Currency/CurrencyCorruptedEssence"], ItemListKind.Whitelist, ["Lesser Essence of the Body", "Greater Essence of Flames"], Game.PoE2, InitialSelectionFromId: "currency"),
            new("catalysts", "Catalysts", ["Items/Currency/CurrencyJewelleryQuality", "Items/Currency/CurrencyJewelQuality"], ItemListKind.Whitelist, ["Flesh Catalyst", "Refined Flesh Catalyst"], Game.PoE2, InitialSelectionFromId: "currency"),
            new("abyssal-bones", "Abyssal Bones", ["Items/Currency/AbyssalBenchTicket"], ItemListKind.Whitelist, ["Gnawed Jawbone", "Preserved Rib", "Ancient Collarbone"], Game.PoE2, InitialSelectionFromId: "currency"),
            new("expedition-materials", "Expedition Materials", ["Items/Currency/CurrencyVerisiumMetal", "Items/Currency/CurrencyVerisiumAlloy", "Items/Currency/CurrencyArcaneFlux", "Items/Currency/CurrencyRerollRemnant"], ItemListKind.Whitelist, ["Verisium", "Runic Alloy", "Blazing Flux", "Liquid Verisium"], Game.PoE2, InitialSelectionFromId: "currency"),
            new("verisium-sentries", "Verisium Sentries", ["Items/Sentinel/KalguurDrone"], ItemListKind.Whitelist, ["Verisium Sentry"], Game.PoE2),
            new("liquid-emotions", "Liquid Emotions", ["Items/Currency/DistilledEmotion"], ItemListKind.Whitelist, ["Liquid Despair", "Concentrated Liquid Fear"], Game.PoE2, InitialSelectionFromId: "currency"),
            new("trial-keys", "Trial Keys", ["Items/Sanctum/SanctumBronzeKey", "Items/Sanctum/SanctumSilverKey", "Items/Sanctum/SanctumGoldKey"], ItemListKind.Whitelist, ["Bronze Key", "Silver Key", "Gold Key"], Game.PoE2),
            new("memory-lines", "Memories", ["Items/MemoryLines/", "Items/Currency/MemoryLine/"], ItemListKind.Whitelist, ["Niko's Memory", "Alva's Memory"], Game.PoE1),
            new("map-fragments", "Map Fragments", ["Items/MapFragments/"], ItemListKind.Whitelist, ["Offering to the Goddess", "Sacrifice at Dusk"], PoE2MetadataIdentifiers: ["Items/MapFragments/CurrencyRitualBossFragment", "Items/MapFragments/CurrencyAfflictionFragment", "Items/MapFragments/CurrencyWildwoodFragment", "Items/MapFragments/RitualFragment", "Items/Pinnacle/", "Items/Currency/Ritual/RitualPinnacleKey", "Items/Currency/Breach/BreachPinnacleKey", "Items/Currency/Abyss/AbyssPinnacleKey", "Items/Currency/Delirium/DeliriumPinnacleKey", "Items/Currency/Expedition/ExpeditionPinnacleKey", "Items/Currency/Atlas/VaalAtlasKey", "Items/Ultimatum/TrialmasterKey"], PoE2DisplayName: "Endgame Fragments", PoE2ExampleItems: ["Head of the King", "Ancient Crisis Fragment", "Sacred Bloom"]),
            new("unique-fragments", "Item Fragments", ["Items/UniqueFragments/"], ItemListKind.Whitelist, ["Beachhead Weapon Pieces", "Atziri Vaal Aspects"], Game.PoE1),
            new("breachstones", "Breachstones", ["Items/Breach/Breachstone", "Items/Currency/Breach/"], ItemListKind.Whitelist, ["Chayula's Breachstone", "Xoph's Breachstone"], PoE2MetadataIdentifiers: ["Items/MapFragments/CurrencyBreachFragment"], PoE2ExampleItems: ["Breachstone"]),
            new("atlas-upgrade-items", "Atlas Upgrade Items", ["Items/AtlasUpgrades/"], ItemListKind.Whitelist, ["Voidstone"], Game.PoE1),
            new("vault-keys", "Vault Keys", ["VaultKey"], ItemListKind.Whitelist, ["Vaal Reliquary Key", "Decaying Reliquary Key"], PoE2MetadataIdentifiers: ["special:poe2-vault-key"], PoE2ExampleItems: ["Twilight Reliquary Key", "Azmeri Reliquary Key"]),

            new("divination-cards", "Divination Cards", ["Items/DivinationCards/"], ItemListKind.Whitelist, ["The Doctor", "The Apothecary"], Game.PoE1),
            new("incubators", "Incubators", ["Items/Incubator/", "Items/Currency/Incubation/"], ItemListKind.Whitelist, ["Skittering Incubator", "Diviner's Incubator"], Game.PoE1),
            new("resonators", "Resonators", ["Items/Resonators/", "Items/Delve/DelveStackableSocketableCurrencyReroll", "Items/Currency/Delve/Reroll"], ItemListKind.Whitelist, ["Primitive Chaotic Resonator", "Prime Chaotic Resonator"], Game.PoE1),
            new("fossils", "Fossils", ["Items/Fossils/", "Items/Currency/Delve/", "Items/Currency/CurrencyDelveCrafting"], ItemListKind.Whitelist, ["Jagged Fossil", "Faceted Fossil"], Game.PoE1),
            new("expedition-logbooks", "Expedition Logbooks", ["Items/Expedition/ExpeditionLogbook"], ItemListKind.Whitelist, ["Expedition Logbook", "Black Scythe Logbook"], PoE2MetadataIdentifiers: ["special:poe2-expedition-logbook"], PoE2ExampleItems: ["Expedition Logbook"]),
            new("tattoos", "Tattoos", ["Items/Tattoos/", "Items/Currency/Ancestors/"], ItemListKind.Whitelist, ["Tattoo of the Arohongui Warrior", "Tattoo of the Ramako Archer"], Game.PoE1),
            new("runegrafts", "Runegrafts", ["Items/Runegrafts/", "Items/Currency/Settlers/VillageRune", "Items/Currency/KalguuranRune"], ItemListKind.Whitelist, ["Bound Rune", "Life Rune"], Game.PoE1),
            new("omens", "Omens", ["Items/Omens/", "Items/Currency/Azmeri/VoodooOmens", "Items/Currency/AncestralOmen"], ItemListKind.Whitelist, ["Omen of Amelioration", "Omen of Fortune"], PoE2MetadataIdentifiers: ["Items/Omens/", "Items/Currency/Azmeri/VoodooOmens", "Items/Currency/AncestralOmen", "Items/Currency/Omen", "Items/Expedition/Expedition2LogbookSpecial", "Items/Expedition/Expedition2LogbookMedved", "Items/Expedition/Expedition2LogbookVorana", "Items/Expedition/Expedition2LogbookUhtred", "Items/Expedition/Expedition2LogbookOlroth"], PoE2ExampleItems: ["Omen of Sanctification", "Aldur's Saga"]),
            new("corpses", "Corpse Items", ["Items/Corpses/", "Items/Currency/Azmeri/", "Items/Currency/Necropolis/"], ItemListKind.Whitelist, ["Hyrri's Corpse", "Admiral Darnaw's Corpse"], Game.PoE1),
            new("wickerman-body-parts", "Wickerman Body Parts", ["Viscera/Viscera"], ItemListKind.Whitelist, ["Pocked Leg"], Game.PoE1),

            new("heist-blueprints", "Heist Blueprints", ["Items/Heist/HeistBlueprint", "Items/Currency/Heist/Blueprint"], ItemListKind.Whitelist, ["Blueprint: Smuggler's Den", "Blueprint: Tunnels"], Game.PoE1),
            new("heist-targets", "Heist Targets", ["Items/Heist/HeistFinalObjective"], ItemListKind.Whitelist, ["Urn of Farud", "Staff of the First Sin"], Game.PoE1),
            new("heist-brooches", "Heist Brooches", ["Items/Heist/HeistEquipmentReward"], ItemListKind.Whitelist, ["Steel Brooch", "Golden Brooch"], Game.PoE1),
            new("heist-cloaks", "Heist Cloaks", ["Items/Heist/HeistEquipmentUtility"], ItemListKind.Whitelist, ["Reinforced Cloak", "Whisper-woven Cloak"], Game.PoE1),
            new("heist-gear", "Heist Gear", ["Items/Heist/HeistEquipmentWeapon"], ItemListKind.Whitelist, ["Sharpening Stone", "Obsidian Sharpening Stone"], Game.PoE1),
            new("heist-tools", "Heist Tools", ["Items/Heist/HeistEquipment"], ItemListKind.Whitelist, ["Fine Lockpick", "Precise Lockpick"], Game.PoE1),
            new("trinkets", "Trinkets", ["Items/Trinkets/", "Items/Currency/Heist/LuckCharm"], ItemListKind.Whitelist, ["Thief's Trinket", "Polished Thief's Trinket"], Game.PoE1),

            new("relics", "Relics", ["Items/Relics/"], ItemListKind.Whitelist, ["Sanctified Relic", "The Original Sin"], PoE2ExampleItems: ["Urn Relic", "Amphora Relic"]),
            new("sanctum-research", "Sanctum Research", ["Items/Sanctum/ItemisedSanctum", "Items/Sanctum/SanctumKey", "Items/Currency/Sanctum/SanctumKey"], ItemListKind.Whitelist, ["Forbidden Tome", "Original Scripture"], PoE2MetadataIdentifiers: ["Items/Sanctum/SanctumKey", "Items/Sanctum/SanctumFloor"], PoE2DisplayName: "Trial Coins", PoE2ExampleItems: ["Djinn Barya"]),
            new("captured-souls", "Captured Souls", ["Items/PantheonSouls/", "Items/MapFragments/CurrencyFragmentPantheonFlask"], ItemListKind.Whitelist, ["Divine Vessel", "Captured Soul of Lunaris"], Game.PoE1),
            new("labyrinth-items", "Labyrinth Keys", ["Items/Labyrinth/"], ItemListKind.Whitelist, ["Silver Key", "Golden Key"], Game.PoE1),
            new("labyrinth-trinkets", "Labyrinth Trinkets", ["Items/Labyrinth/Trinket"], ItemListKind.Whitelist, ["Bane of the Loyal", "Cogs of Disruption"], Game.PoE1),

            new("fishing-rods", "Fishing Rods", ["Items/FishingRods/", "Items/Weapons/TwoHandWeapons/FishingRods/", "Items/Weapons/TwoHandWeapon/FishingRods/"], ItemListKind.Whitelist, ["Fishing Rod", "Reefbane"], Game.PoE1),
            new("gold", "Gold", ["Items/Gold/", "Items/Currency/GoldCoin"], ItemListKind.Blacklist, ["Gold"])
        ];

        private static readonly string[] PoE2CurrencyExceptions =
            All.AsValueEnumerable().Where(static category => category.Id != "currency" && category.IsAvailable(isPoE2: true))
                .SelectMany(static category => category.GetMetadataIdentifiers(isPoE2: true))
                .Where(static identifier => identifier.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        internal static bool IsPoE2GeneralCurrency(string metadataPath)
        {
            if (!metadataPath.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase))
                return false;
            foreach (string identifier in PoE2CurrencyExceptions)
                if (metadataPath.Contains(identifier, StringComparison.OrdinalIgnoreCase))
                    return false;
            return true;
        }

        public static readonly HashSet<string> DefaultWhitelistIds =
            All.AsValueEnumerable().Where(static x => x.DefaultList == ItemListKind.Whitelist).Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        public static readonly HashSet<string> DefaultBlacklistIds =
            All.AsValueEnumerable().Where(static x => x.DefaultList == ItemListKind.Blacklist).Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        public static readonly HashSet<string> AllIds =
            All.AsValueEnumerable().Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        public static bool TryGet(string id, out ItemCategoryDefinition category)
        {
            ItemCategoryDefinition? match = All.AsValueEnumerable().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            category = match ?? default!;
            return match != null;
        }
    }
}
