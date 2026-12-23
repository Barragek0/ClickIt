namespace ClickIt
{
    public partial class ClickItSettings
    {
        private static Dictionary<string, TEntry> BuildIdLookup<TEntry>(IEnumerable<TEntry> entries, Func<TEntry, string> idSelector)
        {
            return entries.AsValueEnumerable().ToDictionary(idSelector, static x => x, StringComparer.OrdinalIgnoreCase);
        }

        internal sealed record ItemSubtypeDefinition(string Id, string DisplayName, IReadOnlyList<string> MetadataIdentifiers,
            ItemCategoryCatalog.Game Availability = ItemCategoryCatalog.Game.Both,
            IReadOnlyList<string>? PoE2MetadataIdentifiers = null, string? Tooltip = null)
        {
            internal IReadOnlyList<string> GetMetadataIdentifiers(bool isPoE2)
                => isPoE2 && PoE2MetadataIdentifiers != null ? PoE2MetadataIdentifiers : MetadataIdentifiers;
        }

        internal static readonly Dictionary<string, ItemSubtypeDefinition[]> ItemSubtypeCatalog = new(StringComparer.OrdinalIgnoreCase)
        {
            [SalvageEquipment.CategoryId] = SalvageEquipment.Subtypes,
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
                new("shields", "Shields", ["Items/Armours/Shields/"], ItemCategoryCatalog.Game.PoE1),
                new("tower-shields", "Tower Shields", ["special:poe2-tower-shields"], ItemCategoryCatalog.Game.PoE2),
                new("targes", "Targes", ["Items/Armours/Shields/FourShieldStrDex"], ItemCategoryCatalog.Game.PoE2),
                new("bucklers", "Bucklers", ["Items/Armours/Shields/FourShieldDex"], ItemCategoryCatalog.Game.PoE2),
                new("crest-shields", "Crest Shields", ["Items/Armours/Shields/FourShieldStrInt"], ItemCategoryCatalog.Game.PoE2),
                new("foci", "Foci", ["Items/Armours/Focii/"], ItemCategoryCatalog.Game.PoE2)
            ],
            ["weapons"] =
            [
                new("one-hand-swords", "One-Hand Swords", ["Items/Weapons/OneHandWeapons/OneHandSwords/"]),
                new("two-hand-swords", "Two-Hand Swords", ["Items/Weapons/TwoHandWeapons/TwoHandSwords/", "Items/Weapons/TwoHandWeapon/TwoHandSwords/"]),
                new("one-hand-axes", "One-Hand Axes", ["Items/Weapons/OneHandWeapons/OneHandAxes/"], ItemCategoryCatalog.Game.PoE1),
                new("two-hand-axes", "Two-Hand Axes", ["Items/Weapons/TwoHandWeapons/TwoHandAxes/", "Items/Weapons/TwoHandWeapon/TwoHandAxes/"], ItemCategoryCatalog.Game.PoE1),
                new("one-hand-maces", "One-Hand Maces", ["Items/Weapons/OneHandWeapons/OneHandMaces/"]),
                new("sceptres", "Sceptres", ["Items/Weapons/OneHandWeapons/Sceptres/"]),
                new("two-hand-maces", "Two-Hand Maces", ["Items/Weapons/TwoHandWeapons/TwoHandMaces/", "Items/Weapons/TwoHandWeapon/TwoHandMaces/"]),
                new("bows", "Bows", ["Items/Weapons/TwoHandWeapons/Bows/", "Items/Weapons/TwoHandWeapon/Bows/"]),
                new("crossbows", "Crossbows", ["Items/Weapons/TwoHandWeapons/Crossbows/"], ItemCategoryCatalog.Game.PoE2),
                new("traps", "Traps", ["Items/Weapons/TwoHandWeapons/Traps/"], ItemCategoryCatalog.Game.PoE2),
                new("spears", "Spears", ["Items/Weapons/OneHandWeapons/OneHandSpears/"], ItemCategoryCatalog.Game.PoE2),
                new("flails", "Flails", ["Items/Weapons/OneHandWeapons/Flails/"], ItemCategoryCatalog.Game.Unavailable),
                new("wands", "Wands", ["Items/Weapons/OneHandWeapons/Wands/"]),
                new("daggers", "Daggers", ["Items/Weapons/OneHandWeapons/Daggers/"]),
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

        private static readonly string[] PoE2WeaponSubtypeOrder =
        [
            "one-hand-swords", "two-hand-swords", "one-hand-maces", "two-hand-maces",
            "daggers", "spears", "quarterstaves", "talisman-weapons",
            "bows", "crossbows", "traps",
            "wands", "staves", "sceptres"
        ];

        private static readonly Dictionary<string, ItemSubtypeDefinition[]> PoE1ItemSubtypes = BuildItemSubtypes(isPoE2: false);
        private static readonly Dictionary<string, ItemSubtypeDefinition[]> PoE2ItemSubtypes = BuildItemSubtypes(isPoE2: true);

        private static Dictionary<string, ItemSubtypeDefinition[]> BuildItemSubtypes(bool isPoE2)
        {
            var subtypes = ItemSubtypeCatalog.AsValueEnumerable().ToDictionary(static entry => entry.Key,
                entry => entry.Value.AsValueEnumerable().Where(subtype => ItemCategoryCatalog.IsAvailable(subtype.Availability, isPoE2)).ToArray(),
                StringComparer.OrdinalIgnoreCase);
            if (isPoE2)
                subtypes["weapons"] = [.. subtypes["weapons"].OrderBy(subtype =>
                {
                    int order = Array.IndexOf(PoE2WeaponSubtypeOrder, subtype.Id);
                    return order >= 0 ? order : int.MaxValue;
                })];
            return subtypes;
        }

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
            EssenceSuffixes.AsValueEnumerable().SelectMany(static suffix => new[]
            {
                $"Screaming Essence of {suffix}",
                $"Shrieking Essence of {suffix}",
                $"Deafening Essence of {suffix}"
            }).ToArray();

        private static readonly string[] PoE2EssenceSuffixes =
        [
            "Abrasion", "Alacrity", "Battle", "Command", "Electricity", "Enhancement", "Flames", "Grounding",
            "Haste", "Ice", "Insulation", "Opulence", "Ruin", "Seeking", "Sorcery", "Thawing",
            "the Body", "the Infinite", "the Mind"
        ];

        internal static readonly string[] PoE2EssenceAllNames =
            PoE2EssenceSuffixes.AsValueEnumerable().SelectMany(static suffix => new[]
            {
                $"Lesser Essence of {suffix}", $"Essence of {suffix}",
                $"Greater Essence of {suffix}", $"Perfect Essence of {suffix}"
            }).ToArray();

        internal static readonly string[] PoE2EssenceTableNames =
            PoE2EssenceSuffixes.AsValueEnumerable().SelectMany(static suffix => new[]
            {
                $"Essence of {suffix}", $"Greater Essence of {suffix}", $"Perfect Essence of {suffix}"
            }).ToArray();

        // Editable Forbidden Rites snapshot: favour inexpensive essences and protect valuable ones.
        // Prices and corruption outcomes vary, especially when an encounter has several essences.
        internal static readonly string[] PoE2DefaultCorruptEssences =
        [
            "Greater Essence of Battle", "Greater Essence of the Body", "Greater Essence of the Mind",
            "Greater Essence of Flames", "Greater Essence of Ice", "Greater Essence of Electricity",
            "Greater Essence of Sorcery", "Perfect Essence of Alacrity", "Perfect Essence of Grounding",
            "Perfect Essence of Ice", "Perfect Essence of Insulation", "Perfect Essence of the Mind"
        ];

        internal static string[] GetEssenceTableNames(bool isPoE2)
            => isPoE2 ? PoE2EssenceTableNames : EssenceAllTableNames;

        internal sealed record StrongboxFilterEntry(string Id, string DisplayName, string[] MetadataIdentifiers,
            ItemCategoryCatalog.Game Availability = ItemCategoryCatalog.Game.Both,
            string? PoE2DisplayName = null, string[]? PoE2MetadataIdentifiers = null, string Section = "Base")
        {
            internal bool IsAvailable(bool isPoE2) => ItemCategoryCatalog.IsAvailable(Availability, isPoE2)
                && (!isPoE2 || PoE2MetadataIdentifiers is { Length: > 0 });
            internal IEnumerable<string> GetMetadataIdentifiers(bool isPoE2)
                => isPoE2 ? PoE2MetadataIdentifiers ?? [] : MetadataIdentifiers;
            internal string GetDisplayName(bool isPoE2) => isPoE2 ? PoE2DisplayName ?? DisplayName : DisplayName;
        }

        internal static readonly StrongboxFilterEntry[] StrongboxTableEntries =
        [
            new("regular", "Regular (mixed loot)", ["special:regular-strongbox"], PoE2MetadataIdentifiers: ["special:regular-strongbox", "all:StrongBoxes|Strongbox|Basic"]),
            new("arcanist", "Arcanist (currency)", ["all:StrongBoxes|Arcanist"], ItemCategoryCatalog.Game.PoE1),
            new("armourer", "Armourer (armour)", ["all:StrongBoxes|Armory"], PoE2MetadataIdentifiers: ["all:StrongBoxes|Armourer|Strongbox"]),
            new("artisan", "Artisan (quality currency)", ["all:StrongBoxes|Artisan"], ItemCategoryCatalog.Game.PoE1),
            new("blacksmith", "Blacksmith (weapons)", ["all:StrongBoxes|Arsenal"], PoE2MetadataIdentifiers: ["all:StrongBoxes|Martial|Strongbox"]),
            new("cartographer", "Cartographer (maps)", ["all:StrongBoxes|Cartographer"], PoE2DisplayName: "Cartographer (waystones and tablets)", PoE2MetadataIdentifiers: ["all:StrongBoxes|Cartographer|Strongbox"]),
            new("diviner", "Diviner (divination cards)", ["all:StrongBoxes|Divination"], ItemCategoryCatalog.Game.PoE1),
            new("gemcutter", "Gemcutter (gems)", ["all:StrongBoxes|Gemcutter"], ItemCategoryCatalog.Game.PoE1),
            new("jeweller", "Jeweller (jewellery)", ["all:StrongBoxes|Jeweller"], PoE2MetadataIdentifiers: ["all:StrongBoxes|Jeweller|Strongbox"]),
            new("large", "Large (+ quantity)", ["all:StrongBoxes|Large"], PoE2MetadataIdentifiers: ["all:StrongBoxes|Large|Strongbox"]),
            new("ornate", "Ornate (+ rarity)", ["all:StrongBoxes|Ornate"], PoE2MetadataIdentifiers: ["all:StrongBoxes|Ornate|Strongbox"]),
            new("operative", "Operative (scarabs)", ["all:StrongBoxes|Scarab"], ItemCategoryCatalog.Game.PoE1),
            new("opalescent", "Opalescent (jewels)", ["all:StrongBox|Jewels"], ItemCategoryCatalog.Game.PoE1),
            new("unique-strongbox", "Unique (varies)", ["special:strongbox-unique"], PoE2MetadataIdentifiers: ["special:strongbox-unique"]),
            new("vaal-vessel", "Vaal Vessel (corrupted items)", ["all:StrongBoxes|Vaal"], ItemCategoryCatalog.Game.PoE1),
            new("arcane", "Arcane (caster weapons and foci)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:StrongBoxes|Caster|Strongbox"]),
            new("researcher", "Researcher's (currency)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:StrongBoxes|Research|Strongbox"]),
            new("solidified-corruption", "Solidified Corruption", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:StrongBoxes|Solidified|Corruption"]),
            new("abyssal-trove", "Trove (mixed loot)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:Chests|Abyss|AbyssStrongboxGeneric"], Section: "Abyss"),
            new("abyssal-coffer", "Coffer (currency)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:Chests|Abyss|AbyssStrongboxCurrency"], Section: "Abyss"),
            new("abyssal-arsenal", "Arsenal (weapons)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:Chests|Abyss|AbyssStrongboxWeapon"], Section: "Abyss"),
            new("abyssal-armoury", "Armoury (armour)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:Chests|Abyss|AbyssStrongboxArmour"], Section: "Abyss"),
            new("abyssal-cache", "Cache (jewellery and jewels)", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: ["all:Chests|Abyss|AbyssStrongboxJewellery"], Section: "Abyss"),
            new("campaign-act4", "Act 4", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: [MechanicIds.AbandonedPrisonStrongboxPath, MechanicIds.SolitaryConfinementStrongboxPath], Section: "Campaign"),
            new("campaign-act6", "Act 6", [], ItemCategoryCatalog.Game.PoE2, PoE2MetadataIdentifiers: [MechanicIds.NexusOfNightmareStrongboxPath], Section: "Campaign")
        ];

        internal static readonly Dictionary<string, StrongboxFilterEntry> StrongboxTableEntriesById =
            BuildIdLookup(StrongboxTableEntries, static x => x.Id);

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
            "opalescent",
            "campaign-act4",
            "campaign-act6"
        ];

    }
}
