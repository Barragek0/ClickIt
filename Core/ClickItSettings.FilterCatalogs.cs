namespace ClickIt
{
    public partial class ClickItSettings
    {
        private static Dictionary<string, TEntry> BuildIdLookup<TEntry>(IEnumerable<TEntry> entries, Func<TEntry, string> idSelector)
        {
            return entries.ToDictionary(idSelector, static x => x, StringComparer.OrdinalIgnoreCase);
        }

        internal sealed record ItemSubtypeDefinition(string Id, string DisplayName, IReadOnlyList<string> MetadataIdentifiers,
            ItemCategoryCatalog.Game Availability = ItemCategoryCatalog.Game.Both,
            IReadOnlyList<string>? PoE2MetadataIdentifiers = null)
        {
            internal IReadOnlyList<string> GetMetadataIdentifiers(bool isPoE2)
                => isPoE2 && PoE2MetadataIdentifiers != null ? PoE2MetadataIdentifiers : MetadataIdentifiers;
        }

        internal static readonly Dictionary<string, ItemSubtypeDefinition[]> ItemSubtypeCatalog = new(StringComparer.OrdinalIgnoreCase)
        {
            ["jewels"] =
            [
                new("regular-jewels", "Jewels", ["special:jewels-regular"]),
                new("abyss-jewels", "Abyss Jewels", ["Items/Jewels/JewelAbyss"], ItemCategoryCatalog.Game.PoE1),
                new("cluster-jewels", "Cluster Jewels", ["Items/Jewels/JewelPassiveTreeExpansion"], ItemCategoryCatalog.Game.PoE1)
            ],
            ["armour"] =
            [
                new("helmets", "Helmets", ["Items/Armours/Helmets/"]),
                new("body-armours", "Body Armours", ["Items/Armours/BodyArmours/"]),
                new("gloves", "Gloves", ["Items/Armours/Gloves/"]),
                new("boots", "Boots", ["Items/Armours/Boots/"]),
                new("shields", "Shields", ["Items/Armours/Shields/"]),
                new("foci", "Foci", ["Items/Armours/Focii/"], ItemCategoryCatalog.Game.PoE2)
            ],
            ["weapons"] =
            [
                new("one-hand-swords", "One-Hand Swords", ["Items/Weapons/OneHandWeapons/OneHandSwords/"], ItemCategoryCatalog.Game.PoE1),
                new("two-hand-swords", "Two-Hand Swords", ["Items/Weapons/TwoHandWeapons/TwoHandSwords/", "Items/Weapons/TwoHandWeapon/TwoHandSwords/"], ItemCategoryCatalog.Game.PoE1),
                new("one-hand-axes", "One-Hand Axes", ["Items/Weapons/OneHandWeapons/OneHandAxes/"], ItemCategoryCatalog.Game.PoE1),
                new("two-hand-axes", "Two-Hand Axes", ["Items/Weapons/TwoHandWeapons/TwoHandAxes/", "Items/Weapons/TwoHandWeapon/TwoHandAxes/"], ItemCategoryCatalog.Game.PoE1),
                new("one-hand-maces", "One-Hand Maces", ["Items/Weapons/OneHandWeapons/OneHandMaces/"]),
                new("sceptres", "Sceptres", ["Items/Weapons/OneHandWeapons/Sceptres/"]),
                new("two-hand-maces", "Two-Hand Maces", ["Items/Weapons/TwoHandWeapons/TwoHandMaces/", "Items/Weapons/TwoHandWeapon/TwoHandMaces/"]),
                new("bows", "Bows", ["Items/Weapons/TwoHandWeapons/Bows/", "Items/Weapons/TwoHandWeapon/Bows/"]),
                new("crossbows", "Crossbows", ["Items/Weapons/TwoHandWeapons/Crossbows/"], ItemCategoryCatalog.Game.PoE2),
                new("spears", "Spears", ["Items/Weapons/OneHandWeapons/OneHandSpears/"], ItemCategoryCatalog.Game.PoE2),
                new("flails", "Flails", ["Items/Weapons/OneHandWeapons/Flails/"], ItemCategoryCatalog.Game.Unavailable),
                new("wands", "Wands", ["Items/Weapons/OneHandWeapons/Wands/"]),
                new("daggers", "Daggers", ["Items/Weapons/OneHandWeapons/Daggers/"], ItemCategoryCatalog.Game.PoE1),
                new("rune-daggers", "Rune Daggers", ["Items/Weapons/OneHandWeapons/RuneDaggers/"], ItemCategoryCatalog.Game.PoE1),
                new("claws", "Claws", ["Items/Weapons/OneHandWeapons/Claws/"], ItemCategoryCatalog.Game.PoE1),
                new("staves", "Staves", ["Items/Weapons/TwoHandWeapons/Staves/", "Items/Weapons/TwoHandWeapon/Staves/"], PoE2MetadataIdentifiers: ["Items/Weapons/TwoHandWeapons/Staves/FourStaff"]),
                new("quarterstaves", "Quarterstaves", ["Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff"], ItemCategoryCatalog.Game.PoE2),
                new("talisman-weapons", "Talismans", ["Items/Weapons/TwoHandWeapons/Talismans/"], ItemCategoryCatalog.Game.PoE2),
                new("warstaves", "Warstaves", ["Items/Weapons/TwoHandWeapons/Warstaves/", "Items/Weapons/TwoHandWeapon/Warstaves/"], ItemCategoryCatalog.Game.PoE1)
            ],
            ["flasks"] =
            [
                new("life", "Life Flasks", ["Items/Flasks/FlaskLife"], PoE2MetadataIdentifiers: ["Items/Flasks/FourFlaskLife"]),
                new("mana", "Mana Flasks", ["Items/Flasks/FlaskMana"], PoE2MetadataIdentifiers: ["Items/Flasks/FourFlaskMana"]),
                new("hybrid", "Hybrid Flasks", ["Items/Flasks/FlaskHybrid"], ItemCategoryCatalog.Game.PoE1),
                new("utility", "Utility Flasks", ["Items/Flasks/FlaskUtility"], ItemCategoryCatalog.Game.PoE1)
            ],
            ["wombgifts"] =
            [
                new("mysterious-wombgift", "Mysterious Wombgift", ["special:mysterious-wombgift-label"], ItemCategoryCatalog.Game.PoE1),
                new("provisioning-wombgift", "Provisioning Wombgift", ["Chayula/EquipmentFruit"], ItemCategoryCatalog.Game.PoE1),
                new("lavish-wombgift", "Lavish Wombgift", ["Chayula/CurrencyFruit"], PoE2MetadataIdentifiers: ["Items/Brequel/FruitCurrency"]),
                new("ancient-wombgift", "Ancient Wombgift", ["Chayula/UniqueItemFruit"], ItemCategoryCatalog.Game.PoE1),
                new("ornate-wombgift", "Ornate Wombgift", ["Items/Brequel/FruitAmulet"], ItemCategoryCatalog.Game.PoE2),
                new("banded-wombgift", "Banded Wombgift", ["Items/Brequel/FruitBelt"], ItemCategoryCatalog.Game.PoE2),
                new("signet-wombgift", "Signet Wombgift", ["Items/Brequel/FruitRing"], ItemCategoryCatalog.Game.PoE2),
                new("revelatory-wombgift", "Revelatory Wombgift", ["Items/Brequel/FruitBreachstone"], ItemCategoryCatalog.Game.PoE2)
            ]
        };

        private static readonly Dictionary<string, ItemSubtypeDefinition[]> PoE1ItemSubtypes = BuildItemSubtypes(isPoE2: false);
        private static readonly Dictionary<string, ItemSubtypeDefinition[]> PoE2ItemSubtypes = BuildItemSubtypes(isPoE2: true);

        private static Dictionary<string, ItemSubtypeDefinition[]> BuildItemSubtypes(bool isPoE2)
            => ItemSubtypeCatalog.ToDictionary(static entry => entry.Key,
                entry => entry.Value.Where(subtype => ItemCategoryCatalog.IsAvailable(subtype.Availability, isPoE2)).ToArray(),
                StringComparer.OrdinalIgnoreCase);

        private static readonly string[] EssenceSuffixes =
        [
            "Greed", "Contempt", "Hatred", "Woe",
            "Fear", "Anger", "Torment", "Sorrow",
            "Rage", "Suffering", "Wrath", "Doubt",
            "Loathing", "Zeal", "Anguish", "Spite",
            "Scorn", "Envy", "Misery", "Dread"
        ];

        internal static readonly HashSet<string> EssenceMedsSuffixes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Misery", "Envy", "Dread", "Scorn"
        };

        internal static readonly string[] EssenceAllTableNames =
            [.. EssenceSuffixes.SelectMany(suffix => new[]
            {
                $"Screaming Essence of {suffix}",
                $"Shrieking Essence of {suffix}",
                $"Deafening Essence of {suffix}"
            })];

        private static readonly string[] PoE2EssenceSuffixes =
        [
            "Abrasion", "Alacrity", "Battle", "Command", "Electricity", "Enhancement", "Flames", "Grounding",
            "Haste", "Ice", "Insulation", "Opulence", "Ruin", "Seeking", "Sorcery", "Thawing",
            "the Body", "the Infinite", "the Mind"
        ];

        internal static readonly string[] PoE2EssenceAllNames =
            [.. PoE2EssenceSuffixes.SelectMany(static suffix => new[]
            {
                $"Lesser Essence of {suffix}", $"Essence of {suffix}",
                $"Greater Essence of {suffix}", $"Perfect Essence of {suffix}"
            }), "Essence of Delirium", "Essence of Horror", "Essence of Hysteria", "Essence of Insanity",
                "Essence of the Abyss", "Essence of the Breach"];

        internal static readonly string[] PoE2EssenceTableNames =
            [.. PoE2EssenceAllNames.Where(static name => !name.StartsWith("Lesser ", StringComparison.OrdinalIgnoreCase))];

        // A conservative, editable snapshot: low-value Greaters and the cheapest Perfect from the
        // Forbidden Rites market. Prices, encounter contents and corruption outcomes can change.
        internal static readonly string[] PoE2DefaultCorruptEssences =
        [
            "Greater Essence of Battle", "Greater Essence of the Body", "Greater Essence of the Mind",
            "Greater Essence of Flames", "Greater Essence of Ice", "Greater Essence of Electricity",
            "Greater Essence of Sorcery", "Perfect Essence of Insulation"
        ];

        internal static string[] GetEssenceTableNames(bool isPoE2)
            => isPoE2 ? PoE2EssenceTableNames : EssenceAllTableNames;

        internal sealed record StrongboxFilterEntry(string Id, string DisplayName, string[] MetadataIdentifiers,
            ItemCategoryCatalog.Game Availability = ItemCategoryCatalog.Game.Both, string? PoE2Name = null,
            string? PoE2DisplayName = null, string[]? PoE2MetadataIdentifiers = null, string? PoE2InferredPathStem = null)
        {
            internal bool IsAvailable(bool isPoE2) => ItemCategoryCatalog.IsAvailable(Availability, isPoE2);
            internal IEnumerable<string> GetMetadataIdentifiers(bool isPoE2)
            {
                if (!isPoE2 || PoE2Name == null)
                    return MetadataIdentifiers;

                // Only the explicitly listed paths are observed. The three exact-segment
                // candidates extrapolate the two observed PoE2 names and are not confirmed.
                string[] inferred = PoE2InferredPathStem == null ? [] :
                    ["StrongBoxes/" + PoE2InferredPathStem + "Strongbox",
                     "StrongBoxes/" + PoE2InferredPathStem + "StrongboxLow",
                     "StrongBoxes/" + PoE2InferredPathStem + "StrongboxHigh"];
                return [.. PoE2MetadataIdentifiers ?? [], .. inferred, "special:strongbox-name:" + PoE2Name];
            }
            internal string GetDisplayName(bool isPoE2) => isPoE2 ? PoE2DisplayName ?? DisplayName : DisplayName;
        }

        internal static readonly StrongboxFilterEntry[] StrongboxTableEntries =
        [
            new("regular", "Regular Strongbox (mixed loot)", ["StrongBoxes/Strongbox", "StrongBoxes/StrongboxHardMode"], PoE2Name: "Strongbox", PoE2InferredPathStem: ""),
            new("arcanist", "Arcanist Strongbox (currency)", ["StrongBoxes/Arcanist", "StrongBoxes/ArcanistHardMode", "StrongBoxes/ArcanistProphecy"], ItemCategoryCatalog.Game.PoE1),
            new("armourer", "Armourer Strongbox (armour)", ["StrongBoxes/Armory", "StrongBoxes/ArmoryHardMode"], PoE2Name: "Armourer's Strongbox", PoE2InferredPathStem: "Armourer"),
            new("artisan", "Artisan Strongbox (quality currency)", ["StrongBoxes/Artisan", "StrongBoxes/ArtisanHardMode"], ItemCategoryCatalog.Game.PoE1),
            new("blacksmith", "Blacksmith Strongbox (weapons)", ["StrongBoxes/Arsenal", "StrongBoxes/ArsenalHardMode"], PoE2Name: "Blacksmith's Strongbox", PoE2InferredPathStem: "Blacksmith"),
            new("cartographer", "Cartographer Strongbox (maps)", ["StrongBoxes/Cartographer", "StrongBoxes/CartographerLowMaps", "StrongBoxes/CartographerMidMaps", "StrongBoxes/CartographerHighMaps", "StrongBoxes/CartographerEndMaps", "StrongBoxes/CartographerSafehouse", "StrongBoxes/CartographerHardMode", "StrongBoxes/CartographerLowMapsHardMode", "StrongBoxes/CartographerMidMapsHardMode", "StrongBoxes/CartographerHighMapsHardMode", "StrongBoxes/CartographerEndMapsHardMode"], PoE2Name: "Cartographer's Strongbox", PoE2DisplayName: "Cartographer Strongbox (waystones and tablets)", PoE2InferredPathStem: "Cartographer"),
            new("diviner", "Diviner Strongbox (divination cards)", ["StrongBoxes/StrongboxDivination", "StrongBoxes/StrongboxDivinationShaper"], ItemCategoryCatalog.Game.PoE1),
            new("gemcutter", "Gemcutter Strongbox (gems)", ["StrongBoxes/Gemcutter", "StrongBoxes/GemcutterHardMode", "StrongBoxes/GemcutterGrandmaster"], ItemCategoryCatalog.Game.PoE1),
            new("jeweller", "Jeweller Strongbox (jewellery)", ["StrongBoxes/Jeweller", "StrongBoxes/JewellerHardMode"], PoE2Name: "Jeweller's Strongbox", PoE2InferredPathStem: "Jeweller"),
            new("large", "Large Strongbox (+ quantity)", ["StrongBoxes/Large", "StrongBoxes/LargeHardMode", "StrongBoxes/LargeGrandmaster"], PoE2Name: "Large Strongbox", PoE2MetadataIdentifiers: ["StrongBoxes/LargeStrongboxHigh"], PoE2InferredPathStem: "Large"),
            new("ornate", "Ornate Strongbox (+ rarity)", ["StrongBoxes/Ornate", "StrongBoxes/OrnateHardMode", "StrongBoxes/OrnateGrandmaster"], PoE2Name: "Ornate Strongbox", PoE2InferredPathStem: "Ornate"),
            new("operative", "Operative Strongbox (scarabs)", ["StrongBoxes/StrongboxScarab", "StrongBoxes/StrongboxScarabHardMode"], ItemCategoryCatalog.Game.PoE1),
            new("opalescent", "Opalescent Strongbox (jewels)", ["StrongBox/StrongboxJewels", "StrongBoxes/StrongboxJewels", "StrongBoxes/StrongboxJewelsHardMode"], ItemCategoryCatalog.Game.PoE1),
            new("unique-strongbox", "Unique Strongboxes (varies)", ["special:strongbox-unique"]),
            new("vaal-vessel", "Vaal Vessel (corrupted items)", ["StrongBoxes/VaalTempleChest", "StrongBoxes/VaalEmpoweredChest", "StrongBoxes/VaultsOfAtziriUniqueChest"], ItemCategoryCatalog.Game.PoE1),
            new("arcane", "Arcane Strongbox (caster weapons and foci)", [], ItemCategoryCatalog.Game.PoE2, "Arcane Strongbox", PoE2InferredPathStem: "Arcane"),
            new("researcher", "Researcher's Strongbox (currency)", [], ItemCategoryCatalog.Game.PoE2, "Researcher's Strongbox", PoE2MetadataIdentifiers: ["StrongBoxes/ResearchStrongboxHigh"], PoE2InferredPathStem: "Research"),
            new("solidified-corruption", "Solidified Corruption", [], ItemCategoryCatalog.Game.PoE2, "Solidified Corruption", PoE2InferredPathStem: "SolidifiedCorruption"),
            new("abyssal-trove", "Abyssal Trove Strongbox (mixed loot)", [], ItemCategoryCatalog.Game.PoE2, "Abyssal Trove Strongbox", PoE2InferredPathStem: "AbyssalTrove"),
            new("abyssal-coffer", "Abyssal Coffer Strongbox (currency)", [], ItemCategoryCatalog.Game.PoE2, "Abyssal Coffer Strongbox", PoE2InferredPathStem: "AbyssalCoffer"),
            new("abyssal-arsenal", "Abyssal Arsenal Strongbox (weapons)", [], ItemCategoryCatalog.Game.PoE2, "Abyssal Arsenal Strongbox", PoE2InferredPathStem: "AbyssalArsenal"),
            new("abyssal-armoury", "Abyssal Armoury Strongbox (armour)", [], ItemCategoryCatalog.Game.PoE2, "Abyssal Armoury Strongbox", PoE2InferredPathStem: "AbyssalArmoury"),
            new("abyssal-cache", "Abyssal Cache Strongbox (jewellery and jewels)", [], ItemCategoryCatalog.Game.PoE2, "Abyssal Cache Strongbox", PoE2InferredPathStem: "AbyssalCache")
        ];

        internal static readonly Dictionary<string, StrongboxFilterEntry> StrongboxTableEntriesById =
            BuildIdLookup(StrongboxTableEntries, static x => x.Id);

        internal static readonly HashSet<string> PoE2UniqueStrongboxNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Ixchel's Torment", "Ogham's Legacy", "Ventor's Contraption", "The Rain Festival Beetle",
            "For Utopia", "Legacy of the Order"
        };

        internal static readonly string[] StrongboxDefaultClickIds =
        [
            "regular",
            "arcanist",
            "armourer",
            "artisan",
            "blacksmith",
            "cartographer",
            "diviner",
            "gemcutter",
            "jeweller",
            "large",
            "ornate",
            "operative",
            "opalescent"
        ];

    }
}
