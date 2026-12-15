namespace ClickIt.Features.Mechanics
{
    internal static class UltimatumModifiersConstants
    {
        private static readonly KeyValuePair<string, int>[] TieredModifierMaxTiers =
        [
            new("Blistering Cold", 4),
            new("Raging Dead", 4),
            new("Restless Ground", 4),
            new("Blood Altar", 2),
            new("Quicksand", 4),
            new("Razor Dance", 4),
            new("Choking Miasma", 4),
            new("Stormcaller Runes", 4),
            new("Reduced Recovery", 2),
            new("Ruin", 4),
            new("Stalking Ruin", 4)
        ];

        private static readonly string[] TierSuffixes = ["I", "II", "III", "IV"];
        private static readonly HashSet<string> HideBaseNameInStagedTable = new(StringComparer.OrdinalIgnoreCase)
        {
            "Ruin",
            "Stalking Ruin"
        };

        private static readonly string[] PoE1ModifierNames =
        [
            "Resistant Monsters",
            "Shielding Monsters",
            "Impenetrable Monsters",
            "Dexterous Monsters",
            "Unstoppable Monsters",
            "Waning Spirit",
            "Unlucky Criticals",
            "Ailment and Curse Reflection",
            "Lessened Reach",
            "Buffs Expire Faster",
            "Siphoned Charges",
            "Totem of Costly Might",
            "Totem of Costly Potency",

            "Prismatic Monsters",
            "Profane Monsters",
            "Lethal Rare Monsters",
            "Shattered Shield",
            "Overwhelming Monsters",
            "Precise Monsters",
            "Putrid Monsters",
            "Siphoning Monsters",
            "Raging Dead",
            "Blistering Cold",
            "Restless Ground",
            "Blood Altar",
            "Quicksand",
            "Razor Dance",
            "Choking Miasma",

            "Escalating Monster Speed",
            "Escalating Damage Taken",
            "Hindering Flasks",
            "Less Cooldown recovery",
            "Lightning Damage from Mana Costs",
            "Reduced Recovery",
            "Drought",
            "Limited Arena",
            "Treacherous Auras",
            "Occasional Impotence",

            "Stormcaller Runes",
            "Deadly Monsters",
            "Impurity",

            "Ruin",
            "Stalking Ruin"
        ];

        private static readonly (string Name, int Tiers)[] PoE2Modifiers =
        [
            ("Reduced Recovery", 5), ("Lessened Reach", 5), ("Time Paradox", 3), ("Damaged Defences", 5),
            ("Reduced Resistances", 5), ("Drought", 5), ("Escalating Damage Taken", 3), ("Occasional Impotence", 1),
            ("Monster Speed", 3), ("Prismatic Monsters", 5), ("Chaotic Monsters", 5), ("Deadly Monsters", 5),
            ("Toxic Monsters", 5), ("Resistant Monsters", 5), ("Unstoppable Monsters", 3), ("Shielding Monsters", 5),
            ("Volatile Fiends", 5), ("Enraged Bosses", 3), ("Lethal Rare Monsters", 3), ("Temple Traps", 2),
            ("Random Projectiles", 1), ("Stormcaller Runes", 3), ("Impending Doom", 2), ("Blood Globules", 2),
            ("Vaal Omnitect", 3), ("Pyramid Beams", 2), ("Petrification Statues", 3), ("Stalking Shade", 3),
            ("Burning Turrets", 3), ("Shocking Turrets", 3), ("Heart Tethers", 3), ("Blood Mist", 1), ("Entangling Monsters", 1),
            ("Wager of Rarity", 1), ("Wager of Rerolling", 1), ("Wager of Danger", 1), ("Wager of the Present", 1),
            ("Wager of the Future", 1), ("Wager of Upgrades", 1), ("Wager of Chaos", 1), ("Wager of Mystery", 1), ("Wager of Ruin", 1)
        ];
        internal static readonly string[] PoE2DefaultPriority =
        [
            "Wager of Rarity", "Wager of Rerolling", "Lessened Reach", "Shielding Monsters", "Resistant Monsters",
            "Unstoppable Monsters", "Enraged Bosses", "Lethal Rare Monsters", "Temple Traps", "Blood Globules",
            "Volatile Fiends", "Toxic Monsters", "Prismatic Monsters", "Deadly Monsters", "Time Paradox", "Monster Speed",
            "Burning Turrets", "Shocking Turrets", "Entangling Monsters", "Drought", "Occasional Impotence",
            "Random Projectiles", "Wager of Danger", "Wager of the Present", "Wager of the Future", "Wager of Upgrades",
            "Wager of Chaos", "Pyramid Beams", "Heart Tethers", "Stormcaller Runes", "Vaal Omnitect", "Impending Doom",
            "Chaotic Monsters", "Reduced Recovery", "Damaged Defences", "Reduced Resistances", "Escalating Damage Taken",
            "Petrification Statues", "Blood Mist", "Stalking Shade", "Wager of Mystery", "Wager of Ruin"
        ];
        private static readonly HashSet<string> PoE2ModifierNames = PoE2Modifiers.AsValueEnumerable().Select(static item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        private static readonly IReadOnlyDictionary<string, string> PoE2Descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Reduced Recovery"] = "Reduces life, mana and energy shield recovery.",
            ["Lessened Reach"] = "Reduces area of effect and projectile speed.",
            ["Time Paradox"] = "Buffs expire faster and debuffs expire slower.",
            ["Damaged Defences"] = "Reduces armour, evasion and energy shield.",
            ["Reduced Resistances"] = "Reduces elemental resistances and, at higher tiers, maximum resistances.",
            ["Drought"] = "Reduces flask and charm charges gained from monsters.",
            ["Escalating Damage Taken"] = "Damage taken increases over time in each room.",
            ["Occasional Impotence"] = "You and your minions periodically deal no damage.",
            ["Monster Speed"] = "Monsters move and use skills faster.",
            ["Prismatic Monsters"] = "Monsters gain extra elemental damage.",
            ["Chaotic Monsters"] = "Monsters gain extra chaos damage.",
            ["Deadly Monsters"] = "Monsters gain increased critical hit chance.",
            ["Toxic Monsters"] = "Monsters can inflict bleeding and poison.",
            ["Resistant Monsters"] = "Monsters gain resistances.",
            ["Unstoppable Monsters"] = "Monsters resist slowing and stunning.",
            ["Shielding Monsters"] = "Monsters gain extra maximum energy shield based on their life.",
            ["Volatile Fiends"] = "Monsters can release volatiles on death.",
            ["Enraged Bosses"] = "Bosses gain toughness and damage.",
            ["Lethal Rare Monsters"] = "Increases rare monsters and can add a rare modifier.",
            ["Temple Traps"] = "Physical spike traps appear in the arena.",
            ["Random Projectiles"] = "Your projectiles travel in random directions.",
            ["Stormcaller Runes"] = "Runes call lightning storms when occupied.",
            ["Impending Doom"] = "Expanding rings explode for physical damage.",
            ["Blood Globules"] = "Tracking blood globules deal physical damage.",
            ["Vaal Omnitect"] = "A Vaal machine attacks nearby players.",
            ["Pyramid Beams"] = "Rotating beams inflict corrupted blood.",
            ["Petrification Statues"] = "Statues petrify players in their gaze.",
            ["Stalking Shade"] = "An invulnerable shade applies Ruin.",
            ["Burning Turrets"] = "Turrets fire projectiles.",
            ["Shocking Turrets"] = "Turrets fire lightning projectiles.",
            ["Heart Tethers"] = "Heart tethers slow players and punish breaking them.",
            ["Blood Mist"] = "Monsters inside the mist are immune to damage.",
            ["Entangling Monsters"] = "Monster hits inflict grasping vines.",
            ["Wager of Rarity"] = "Destroys pending rewards in exchange for increased item rarity.",
            ["Wager of Rerolling"] = "Upgrades previous modifiers and rerolls pending rewards.",
            ["Wager of Danger"] = "Boss-room modifiers are offered at maximum tier for an additional reward.",
            ["Wager of the Present"] = "Upgrades previously chosen modifiers and doubles pending currency rewards.",
            ["Wager of the Future"] = "Upgrades offered modifiers and doubles offered currency rewards.",
            ["Wager of Upgrades"] = "Choosing a modifier upgrades a previous modifier in exchange for increased rewards.",
            ["Wager of Chaos"] = "Upgrades previous modifiers in exchange for additional room rewards.",
            ["Wager of Mystery"] = "Hides offered modifiers in exchange for lucky rewards.",
            ["Wager of Ruin"] = "Sets Ruin to five and summons a Ruin-inflicting shade for an additional reward."
        };
        public static readonly string[] AllModifierNames = HostGame.IsPoE2
            ? PoE1ModifierNames.AsValueEnumerable().Concat(PoE2Modifiers.AsValueEnumerable().Select(static item => item.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : PoE1ModifierNames;
        public static readonly string[] AllModifierNamesWithStages = BuildAllModifierNamesWithStages();

        internal static bool IsModifierAvailable(string name)
            => !HostGame.IsPoE2 || PoE2ModifierNames.Contains(name);

        public static readonly IReadOnlyDictionary<string, string> ModifierDescriptions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Ailment and Curse Reflection"] = "Your curses and non-damaging ailments bounce back to you.",
                ["Blistering Cold"] = "Cold bombs pop around you and can chill or freeze at higher tiers.",
                ["Blood Altar"] = "A blood ring around the altar deals heavy physical damage over time.",
                ["Buffs Expire Faster"] = "Your buffs run out very quickly.",
                ["Choking Miasma"] = "A chaos damage cloud follows you and gets faster at higher tiers.",
                ["Deadly Monsters"] = "Every monster hit is a crit, so big damage spikes happen much more often.",
                ["Dexterous Monsters"] = "Monsters get huge evasion and spell suppression.",
                ["Drought"] = "You cannot gain flask charges.",
                ["Escalating Damage Taken"] = "You take more and more damage the longer the round goes.",
                ["Escalating Monster Speed"] = "Monsters speed up over time while they stay alive.",
                ["Hindering Flasks"] = "Using a flask heavily slows you for a short time.",
                ["Impenetrable Monsters"] = "Your elemental penetration does not work on monsters.",
                ["Impurity"] = "You lose maximum resistances.",
                ["Less Cooldown recovery"] = "Your cooldowns recharge much slower.",
                ["Lessened Reach"] = "You lose a lot of area and projectile speed.",
                ["Lightning Damage from Mana Costs"] = "Spending mana shocks you with lightning damage.",
                ["Lethal Rare Monsters"] = "Rare monsters roll extra mods and become much scarier.",
                ["Limited Arena"] = "The fight area becomes much smaller.",
                ["Occasional Impotence"] = "Every few seconds, you and your minions deal no damage.",
                ["Overwhelming Monsters"] = "Monsters ignore your physical damage reduction.",
                ["Precise Monsters"] = "Monster hits cannot be evaded.",
                ["Prismatic Monsters"] = "Monsters gain lots of extra elemental damage.",
                ["Profane Monsters"] = "Monsters gain a big chunk of extra chaos damage.",
                ["Putrid Monsters"] = "Monsters poison and bleed on hit.",
                ["Raging Dead"] = "Skulls chase you and spit fire when they get close.",
                ["Razor Dance"] = "Blades fly at you and stack Corrupted Blood.",
                ["Reduced Recovery"] = "Your life, mana, and energy shield recovery are heavily reduced.",
                ["Resistant Monsters"] = "Monsters have much higher elemental resistances.",
                ["Restless Ground"] = "Unhallowed ground patches spawn, hinder you, and can add Ruin at high tier.",
                ["Ruin"] = "Special monster attacks apply Ruin; at 7 Ruin you instantly fail.",
                ["Shattered Shield"] = "You cannot block.",
                ["Shielding Monsters"] = "Monsters get a high chance to block attacks and spells.",
                ["Siphoned Charges"] = "You lose charges every second while monsters gain charges on hit.",
                ["Siphoning Monsters"] = "Monster hits drain your mana and energy shield.",
                ["Stalking Ruin"] = "An invulnerable shade hunts you and applies Ruin; at 7 Ruin you fail.",
                ["Stormcaller Runes"] = "Standing in runes calls deadly lightning storms.",
                ["Totem of Costly Might"] = "An invulnerable totem speeds everything up and boosts physical damage.",
                ["Totem of Costly Potency"] = "An invulnerable totem speeds everything up and boosts elemental damage.",
                ["Treacherous Auras"] = "Your ally auras also buff enemies.",
                ["Unlucky Criticals"] = "Your crit chance becomes unlucky and your crit damage is reduced.",
                ["Unstoppable Monsters"] = "Monsters cannot be slowed or stunned.",
                ["Waning Spirit"] = "Your non-curse aura effect is cut in half.",
                ["Quicksand"] = "Large quicksand pools keep spawning and slow you hard."
            };

        public static string GetDescription(string modifierName)
        {
            if (HostGame.IsPoE2)
            {
                return PoE2Descriptions.TryGetValue(modifierName, out string? poe2Description) ? poe2Description : string.Empty;
            }
            if (ModifierDescriptions.TryGetValue(modifierName, out string? description))
                return description;

            if (TryGetTieredModifierBaseName(modifierName, out string baseModifierName, out string tierSuffix)
                && ModifierDescriptions.TryGetValue(baseModifierName, out string? baseDescription)
                && !string.IsNullOrWhiteSpace(baseDescription))
            {
                return $"{baseDescription} (Tier {tierSuffix})";
            }

            return modifierName;
        }

        private static string[] BuildAllModifierNamesWithStages()
        {
            List<string> ordered = new(AllModifierNames.Length + 64);
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < AllModifierNames.Length; i++)
            {
                string name = AllModifierNames[i];
                if (HideBaseNameInStagedTable.Contains(name))
                    continue;

                if (seen.Add(name))
                    ordered.Add(name);
            }

            for (int i = 0; i < TieredModifierMaxTiers.Length; i++)
            {
                string baseName = TieredModifierMaxTiers[i].Key;
                int maxTier = SystemMath.Clamp(TieredModifierMaxTiers[i].Value, 1, TierSuffixes.Length);
                for (int t = 0; t < maxTier; t++)
                {
                    string stagedName = $"{baseName} {TierSuffixes[t]}";
                    if (seen.Add(stagedName))
                        ordered.Add(stagedName);
                }
            }

            if (HostGame.IsPoE2)
            {
                string[] suffixes = ["II", "III", "IV", "V"];
                foreach ((string name, int tiers) in PoE2Modifiers)
                    for (int i = 0; i < tiers - 1; i++)
                        if (seen.Add($"{name} {suffixes[i]}"))
                            ordered.Add($"{name} {suffixes[i]}");
            }

            return [.. ordered];
        }

        private static bool TryGetTieredModifierBaseName(string modifierName, out string baseModifierName, out string tierSuffix)
        {
            baseModifierName = string.Empty;
            tierSuffix = string.Empty;

            if (string.IsNullOrWhiteSpace(modifierName))
                return false;

            string trimmed = modifierName.Trim();
            string? suffix = TierSuffixes.AsValueEnumerable().FirstOrDefault(candidate =>
                trimmed.Length > candidate.Length && trimmed[trimmed.Length - candidate.Length - 1] == ' '
                && trimmed.EndsWith(candidate, StringComparison.OrdinalIgnoreCase));
            if (suffix == null)
                return false;
            string candidateBase = trimmed[..^(suffix.Length + 1)].Trim();
            if (candidateBase.Length == 0)
                return false;
            baseModifierName = candidateBase;
            tierSuffix = suffix;
            return true;
        }

        public static Vector4 GetPriorityGradientColor(int index, int totalCount, float alpha = 1f)
        {
            alpha = SystemMath.Clamp(alpha, 0f, 1f);
            if (totalCount <= 1)
                return new Vector4(0.95f, 0.95f, 0.25f, alpha);

            float t = SystemMath.Clamp(index / (float)(totalCount - 1), 0f, 1f);

            float r = 0.25f + (0.70f * t);
            float g = 1.00f - (0.72f * t);
            float b = 0.20f - (0.12f * t);

            return new Vector4(r, g, b, alpha);
        }
    }
}
