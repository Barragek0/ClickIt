namespace ClickIt.UI.Settings
{
    // Presentation only: hidden entries remain in the shared settings model.
    internal static class MechanicSettingsVisibility
    {
        // These IDs describe PoE1-specific encounters, not every encounter sharing a name.
        private static readonly HashSet<string> PoE1OnlyMechanics = new(StringComparer.OrdinalIgnoreCase)
        {
            MechanicIds.Blight, MechanicIds.BlightCyst, MechanicIds.LabyrinthTrials,
            MechanicIds.Betrayal, MechanicIds.LegionPillars, MechanicIds.Sentinel,
            MechanicIds.Fates, MechanicIds.Memories, MechanicIds.Harvest,
            MechanicIds.AltarsSearingExarch, MechanicIds.AltarsEaterOfWorlds,
            MechanicIds.LostShipment, MechanicIds.SettlersCrimsonIron, MechanicIds.SettlersCopper,
            MechanicIds.SettlersPetrifiedWood, MechanicIds.SettlersBismuth,
            MechanicIds.SettlersHourglass, MechanicIds.SettlersVerisium,
            MechanicIds.DelveSulphiteVeins, MechanicIds.DelveAzuriteVeins,
            MechanicIds.DelveAzuriteOnGround, MechanicIds.DelveEncounterInitiators, MechanicIds.DelveCrawler
        };

        private static readonly HashSet<string> PoE1OnlyGroups = new(StringComparer.OrdinalIgnoreCase)
        {
            "heist", "settlers", "delve", "altars"
        };

        private static readonly HashSet<string> PoE1OnlyLeagueChestGroups = new(StringComparer.OrdinalIgnoreCase)
        {
            "Mirage", "Blight", "Legion", "Delve", "Synthesis", "Allflame"
        };

        private static readonly HashSet<string> PoE1OnlyItemCategories = new(StringComparer.OrdinalIgnoreCase)
        {
            "scarabs", "heist-contracts", "heist-quest-contracts", "rogue-markers",
            "stone-of-passage", "charts", "memory-lines", "divination-cards", "incubators",
            "resonators", "fossils", "tattoos", "runegrafts", "corpses", "wickerman-body-parts",
            "heist-blueprints", "heist-targets", "heist-brooches", "heist-cloaks", "heist-gear",
            "heist-tools", "captured-souls", "labyrinth-items", "labyrinth-trinkets", "fishing-rods"
        };

        private static readonly HashSet<string> PoE1OnlyStrongboxTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "arcanist", "artisan", "diviner", "gemcutter", "operative", "opalescent", "vaal-vessel"
        };
        internal static bool IsPoE2 => HostGame.IsPoE2;

        internal static bool IsVisible(MechanicToggleTableEntry entry, bool isPoE2)
        {
            if (!isPoE2)
                return true;

            return IsPriorityVisible(entry.Id, isPoE2)
                && (entry.GroupId == null || !PoE1OnlyGroups.Contains(entry.GroupId))
                && !(string.Equals(entry.GroupId, "league-chests", StringComparison.OrdinalIgnoreCase)
                    && entry.Subgroup != null && PoE1OnlyLeagueChestGroups.Contains(entry.Subgroup));
        }

        internal static bool IsPriorityVisible(string id, bool isPoE2)
            => !isPoE2 || !PoE1OnlyMechanics.Contains(id);

        internal static bool IsItemCategoryVisible(string id, bool isPoE2)
            => !isPoE2 || !PoE1OnlyItemCategories.Contains(id);

        internal static bool IsStrongboxTypeVisible(string id, bool isPoE2)
            => !isPoE2 || !PoE1OnlyStrongboxTypes.Contains(id);

        internal static bool HasEssenceCorruptionSettings(bool isPoE2) => !isPoE2;

        internal static void ResetVisibleStrongboxTypes(ClickItSettings settings)
        {
            if (!IsPoE2)
            {
                SettingsDefaultsService.ResetStrongboxFilterDefaults(settings);
                return;
            }

            foreach (ClickItSettings.StrongboxFilterEntry entry in ClickItSettings.StrongboxTableEntries)
            {
                if (!IsStrongboxTypeVisible(entry.Id, isPoE2: true))
                    continue;
                settings.StrongboxClickIds.Remove(entry.Id);
                settings.StrongboxDontClickIds.Remove(entry.Id);
                (ClickItSettings.StrongboxDefaultClickIds.Contains(entry.Id, StringComparer.OrdinalIgnoreCase)
                    ? settings.StrongboxClickIds : settings.StrongboxDontClickIds).Add(entry.Id);
            }
        }

        internal static void ResetVisibleItemCategories(ClickItSettings settings)
        {
            if (!IsPoE2)
            {
                SettingsDefaultsService.ResetItemTypeFilterDefaults(settings);
                return;
            }

            foreach (ItemCategoryDefinition category in ItemCategoryCatalog.All)
            {
                if (!IsItemCategoryVisible(category.Id, isPoE2: true))
                    continue;
                settings.ItemTypeWhitelistIds.Remove(category.Id);
                settings.ItemTypeBlacklistIds.Remove(category.Id);
                (category.DefaultList == ItemListKind.Whitelist ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).Add(category.Id);
                settings.ItemTypeWhitelistSubtypeIds.Remove(category.Id);
                settings.ItemTypeBlacklistSubtypeIds.Remove(category.Id);
            }
            settings.UiState.ExpandedItemTypeRowKey = string.Empty;
        }

        internal static void ResetVisiblePriorities(ClickItSettings settings)
        {
            if (!IsPoE2)
            {
                SettingsDefaultsService.ResetMechanicPriorityDefaults(settings);
                return;
            }

            string[] visibleDefaults = MechanicPriorityCatalog.DefaultOrderIds
                .Where(static id => IsPriorityVisible(id, isPoE2: true)).ToArray();
            int next = 0;
            for (int i = 0; i < settings.MechanicPriorityOrder.Count; i++)
                if (IsPriorityVisible(settings.MechanicPriorityOrder[i], isPoE2: true))
                    settings.MechanicPriorityOrder[i] = visibleDefaults[next++];

            foreach (string id in visibleDefaults)
            {
                settings.MechanicPriorityIgnoreDistanceIds.Remove(id);
                settings.MechanicPriorityIgnoreDistanceWithinById[id] = ClickItSettings.MechanicIgnoreDistanceWithinDefault;
            }
            settings.MechanicPriorityIgnoreDistanceIds.Add(MechanicIds.Shrines);
        }
    }
}
