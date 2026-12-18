namespace ClickIt.Core.Settings.Defaults
{
    internal sealed class SettingsDefaultsService
    {
        internal static void ResetHarvestTargetDefaults(ClickItSettings settings)
        {
            settings.HarvestRerollAndTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            settings.HarvestTargetStackedDecks.Value = true;
            settings.HarvestTargetThreads.Value = true;
            settings.HarvestTargetCurrencyItems.Value = false;
            settings.HarvestTargetUniqueItems.Value = false;
            settings.HarvestTargetDuplicatedItems.Value = true;
            settings.HarvestTargetAdditionalRareTier3SacredFauna.Value = false;
            settings.HarvestTargetLifeforceQuantity.Value = true;
            settings.HarvestTargetRareFaunaChance.Value = false;
            settings.HarvestMinStackedDecks.Value = 1;
            settings.HarvestMinThreads.Value = 1;
            settings.HarvestMinCurrencyItems.Value = 4;
            settings.HarvestMinAdditionalRareTier3SacredFauna.Value = 4;
            settings.HarvestMinLifeforceQuantity.Value = 100;
            settings.HarvestMinRareFaunaChance.Value = 100;
        }

        public void Apply(ClickItSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            EnsureItemTypeFiltersInitialized(settings);
            EnsureMechanicPrioritiesInitialized(settings);
            EnsureEssenceCorruptionFiltersInitialized(settings);
            EnsureStrongboxFiltersInitialized(settings);
            settings.EnsureUltimatumModifiersInitialized();
            settings.EnsureUltimatumTakeRewardModifiersInitialized();
        }

        internal static void EnsureItemTypeFiltersInitialized(ClickItSettings settings)
        {
            lock (settings.ItemFilterSync)
            {
                settings.ItemTypeWhitelistIds ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                settings.ItemTypeBlacklistIds ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                settings.ItemTypeWhitelistSubtypeIds ??= new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                settings.ItemTypeBlacklistSubtypeIds ??= new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

                if (settings.ItemTypeWhitelistIds.Count == 0 && settings.ItemTypeBlacklistIds.Count == 0)
                {
                    ResetItemTypeFilterDefaults(settings);
                    settings.ItemTypeBlacklistSubtypeIds["jewels"] = new HashSet<string>(["regular-jewels", "abyss-jewels"], StringComparer.OrdinalIgnoreCase);
                    return;
                }

                settings.ItemTypeWhitelistIds.RemoveWhere(x => !ItemCategoryCatalog.AllIds.Contains(x));
                settings.ItemTypeBlacklistIds.RemoveWhere(x => !ItemCategoryCatalog.AllIds.Contains(x));

                foreach (string id in settings.ItemTypeWhitelistIds.AsValueEnumerable().ToArray())
                    settings.ItemTypeBlacklistIds.Remove(id);


                EnsureMissingItemTypeCategoriesAreAssignedToDefaultList(settings);

                SanitizeSubtypeDictionary(settings.ItemTypeWhitelistSubtypeIds, settings.ItemTypeWhitelistIds);
                SanitizeSubtypeDictionary(settings.ItemTypeBlacklistSubtypeIds, settings.ItemTypeBlacklistIds);

                if (HostGame.IsPoE2 && settings.PoE2EquipmentFilterVersion < 1)
                {
                    MigratePoE2EquipmentSubtypeSelections(settings.ItemTypeWhitelistSubtypeIds);
                    MigratePoE2EquipmentSubtypeSelections(settings.ItemTypeBlacklistSubtypeIds);
                    settings.PoE2EquipmentFilterVersion = 1;
                }
            }
        }

        internal static void ResetItemTypeFilterDefaults(ClickItSettings settings)
        {
            lock (settings.ItemFilterSync)
            {
                settings.ItemTypeWhitelistIds = new HashSet<string>(ItemCategoryCatalog.DefaultWhitelistIds, StringComparer.OrdinalIgnoreCase);
                settings.ItemTypeBlacklistIds = new HashSet<string>(ItemCategoryCatalog.DefaultBlacklistIds, StringComparer.OrdinalIgnoreCase);
                settings.ItemTypeWhitelistSubtypeIds.Clear();
                settings.ItemTypeBlacklistSubtypeIds.Clear();
                if (HostGame.IsPoE2)
                    settings.PoE2EquipmentFilterVersion = 1;
                settings.UiState.ExpandedItemTypeRowKey = string.Empty;
            }
        }

        private static void MigratePoE2EquipmentSubtypeSelections(Dictionary<string, HashSet<string>> selections)
        {
            if (selections.TryGetValue("armour", out var armour) && armour.Contains("shields"))
                armour.UnionWith(["tower-shields", "targes", "bucklers", "crest-shields"]);

            // A saved selection containing every old weapon subtype was a whole-category choice.
            if (selections.TryGetValue("weapons", out var weapons) && weapons.IsSupersetOf(
                ["one-hand-maces", "two-hand-maces", "sceptres", "bows", "crossbows", "spears", "wands", "staves", "quarterstaves", "talisman-weapons"]))
                weapons.UnionWith(["one-hand-swords", "two-hand-swords", "daggers", "traps"]);
        }

        internal static void EnsureEssenceCorruptionFiltersInitialized(ClickItSettings settings)
        {
            lock (settings.EssenceFilterSync)
            {
                settings.EssenceCorruptNames ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                settings.EssenceDontCorruptNames ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (settings.EssenceCorruptNames.Count == 0 && settings.EssenceDontCorruptNames.Count == 0)
                {
                    ResetEssenceCorruptionDefaults(settings);
                    return;
                }

                if (HostGame.IsPoE2 && settings.PoE2EssenceDefaultsVersion < 2)
                    ResetEssenceCorruptionDefaults(settings);

                HashSet<string> allowed = new(ClickItSettings.EssenceAllTableNames, StringComparer.OrdinalIgnoreCase);
                allowed.UnionWith(ClickItSettings.PoE2EssenceAllNames);
                SanitizeMutuallyExclusiveSets(settings.EssenceCorruptNames, settings.EssenceDontCorruptNames, allowed,
                    ClickItSettings.GetEssenceTableNames(HostGame.IsPoE2));
            }
        }

        internal static void ResetEssenceCorruptionDefaults(ClickItSettings settings)
        {
            lock (settings.EssenceFilterSync)
            {
                if (HostGame.IsPoE2)
                {
                    HashSet<string> visible = new(ClickItSettings.PoE2EssenceTableNames, StringComparer.OrdinalIgnoreCase);
                    settings.EssenceCorruptNames ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    settings.EssenceDontCorruptNames ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    settings.EssenceCorruptNames.ExceptWith(visible);
                    settings.EssenceDontCorruptNames.ExceptWith(visible);
                    settings.EssenceCorruptNames.UnionWith(ClickItSettings.PoE2DefaultCorruptEssences);
                    visible.ExceptWith(ClickItSettings.PoE2DefaultCorruptEssences);
                    settings.EssenceDontCorruptNames.UnionWith(visible);
                    settings.PoE2EssenceDefaultsVersion = 2;
                    return;
                }
                settings.EssenceCorruptNames = BuildDefaultCorruptEssenceNames();
                settings.EssenceDontCorruptNames = BuildDefaultDontCorruptEssenceNames();
            }
        }

        internal static void EnsureMechanicPrioritiesInitialized(ClickItSettings settings)
        {
            lock (settings.MechanicPrioritySync)
            {
                settings.MechanicPriorityOrder ??= [];
                settings.MechanicPriorityIgnoreDistanceIds ??= new HashSet<string>(ClickItSettings.PriorityComparer);
                settings.MechanicPriorityIgnoreDistanceWithinById ??= new Dictionary<string, int>(ClickItSettings.PriorityComparer);

                MechanicPriorityLegacyNormalizer.Normalize(settings);

                HashSet<string> valid = new(MechanicPriorityCatalog.Ids, ClickItSettings.PriorityComparer);

                bool applyDefaultIgnoreDistance = settings.MechanicPriorityIgnoreDistanceIds.Count == 0;
                settings.MechanicPriorityOrder = BuildSanitizedMechanicPriorityOrder(settings, valid);
                SanitizeMechanicIgnoreDistance(settings, valid, applyDefaultIgnoreDistance);
                SanitizeMechanicIgnoreDistanceWithin(settings, valid);
            }
        }

        internal static void ResetMechanicPriorityDefaults(ClickItSettings settings)
        {
            lock (settings.MechanicPrioritySync)
            {
                settings.MechanicPriorityOrder = [.. MechanicPriorityCatalog.DefaultOrderIds];
                settings.MechanicPriorityIgnoreDistanceIds = new HashSet<string>(ClickItSettings.PriorityComparer)
            {
                MechanicIds.Shrines
            };
                settings.MechanicPriorityIgnoreDistanceWithinById = MechanicPriorityCatalog.Ids
                    .AsValueEnumerable().ToDictionary(static x => x, static _ => ClickItSettings.MechanicIgnoreDistanceWithinDefault, ClickItSettings.PriorityComparer);
            }
        }

        internal static void EnsureStrongboxFiltersInitialized(ClickItSettings settings)
        {
            lock (settings.StrongboxFilterSync)
            {
                settings.StrongboxClickIds ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                settings.StrongboxDontClickIds ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (settings.StrongboxClickIds.Count == 0 && settings.StrongboxDontClickIds.Count == 0)
                {
                    ResetStrongboxFilterDefaults(settings);
                    return;
                }

                foreach (string id in new[] { "campaign-act4", "campaign-act6" })
                    if (!settings.StrongboxClickIds.Contains(id) && !settings.StrongboxDontClickIds.Contains(id))
                        settings.StrongboxClickIds.Add(id);

                HashSet<string> allowed = ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                SanitizeMutuallyExclusiveSets(
                    settings.StrongboxClickIds,
                    settings.StrongboxDontClickIds,
                    allowed,
                    ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Select(static x => x.Id).ToArray());
            }
        }

        internal static void ResetStrongboxFilterDefaults(ClickItSettings settings)
        {
            lock (settings.StrongboxFilterSync)
            {
                settings.StrongboxClickIds = BuildDefaultClickStrongboxIds();
                settings.StrongboxDontClickIds = BuildDefaultDontClickStrongboxIds();
            }
        }

        internal static ClickItSettings.StrongboxFilterEntry? TryGetStrongboxFilterById(string id)
            => ClickItSettings.StrongboxTableEntriesById.TryGetValue(id, out ClickItSettings.StrongboxFilterEntry? entry)
                ? entry
                : null;

        private static void EnsureMissingItemTypeCategoriesAreAssignedToDefaultList(ClickItSettings settings)
        {
            for (int i = 0; i < ItemCategoryCatalog.All.Length; i++)
            {
                ItemCategoryDefinition category = ItemCategoryCatalog.All[i];
                if (settings.ItemTypeWhitelistIds.Contains(category.Id) || settings.ItemTypeBlacklistIds.Contains(category.Id))
                    continue;

                bool? inheritedWhitelist = category.InitialSelectionFromId is { } parentId
                    ? settings.ItemTypeWhitelistIds.Contains(parentId) ? true
                        : settings.ItemTypeBlacklistIds.Contains(parentId) ? false : null
                    : null;
                if (inheritedWhitelist ?? category.DefaultList == ItemListKind.Whitelist)
                    settings.ItemTypeWhitelistIds.Add(category.Id);

                else
                    settings.ItemTypeBlacklistIds.Add(category.Id);

            }
        }

        private static void SanitizeSubtypeDictionary(Dictionary<string, HashSet<string>> subtypeSelections, HashSet<string> parentCategoryIds)
        {
            string[] invalidParentIds = subtypeSelections.Keys.AsValueEnumerable().Where(id => !parentCategoryIds.Contains(id) || !ClickItSettings.ItemSubtypeCatalog.ContainsKey(id)).ToArray();

            foreach (string invalidParentId in invalidParentIds)
                subtypeSelections.Remove(invalidParentId);


            foreach ((string parentId, HashSet<string> selectedSubtypes) in subtypeSelections.AsValueEnumerable().ToArray())
            {
                if (!ClickItSettings.ItemSubtypeCatalog.TryGetValue(parentId, out ClickItSettings.ItemSubtypeDefinition[]? subtypeDefinitions))
                {
                    subtypeSelections.Remove(parentId);
                    continue;
                }

                HashSet<string> validSubtypeIds = subtypeDefinitions.AsValueEnumerable().Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                selectedSubtypes.RemoveWhere(id => !validSubtypeIds.Contains(id));
            }
        }

        private static HashSet<string> BuildDefaultCorruptEssenceNames()
        {
            return ClickItSettings.EssenceAllTableNames.AsValueEnumerable()
                .Where(name => ClickItSettings.EssenceMedsSuffixes.AsValueEnumerable().Any(meds => name.EndsWith($"of {meds}", StringComparison.OrdinalIgnoreCase)))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private static HashSet<string> BuildDefaultDontCorruptEssenceNames()
        {
            HashSet<string> defaults = new(ClickItSettings.EssenceAllTableNames, StringComparer.OrdinalIgnoreCase);
            defaults.RemoveWhere(name => ClickItSettings.EssenceMedsSuffixes.AsValueEnumerable().Any(meds => name.EndsWith($"of {meds}", StringComparison.OrdinalIgnoreCase)));
            return defaults;
        }

        private static HashSet<string> BuildDefaultClickStrongboxIds()
            => new(ClickItSettings.StrongboxDefaultClickIds, StringComparer.OrdinalIgnoreCase);

        private static HashSet<string> BuildDefaultDontClickStrongboxIds()
        {
            HashSet<string> defaults = ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Select(static x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            defaults.ExceptWith(ClickItSettings.StrongboxDefaultClickIds);
            return defaults;
        }

        internal static void SanitizeMutuallyExclusiveSets(
            HashSet<string> primarySet,
            HashSet<string> secondarySet,
            HashSet<string> allowedValues,
            IEnumerable<string> canonicalOrder)
        {
            primarySet.RemoveWhere(x => !allowedValues.Contains(x));
            secondarySet.RemoveWhere(x => !allowedValues.Contains(x));

            foreach (string value in primarySet.AsValueEnumerable().ToArray())
                secondarySet.Remove(value);


            foreach (string value in canonicalOrder)
                if (!primarySet.Contains(value) && !secondarySet.Contains(value))
                    secondarySet.Add(value);


        }

        private static List<string> BuildSanitizedMechanicPriorityOrder(ClickItSettings settings, HashSet<string> validMechanicIds)
        {
            List<string> sanitizedOrder = new(MechanicPriorityCatalog.Entries.Length);
            HashSet<string> seen = new(ClickItSettings.PriorityComparer);

            AddValidUniqueMechanicIds(settings.MechanicPriorityOrder, validMechanicIds, seen, sanitizedOrder);
            AddValidUniqueMechanicIds(MechanicPriorityCatalog.DefaultOrderIds, validMechanicIds, seen, sanitizedOrder);

            foreach (MechanicPriorityEntry entry in MechanicPriorityCatalog.Entries)
                if (seen.Add(entry.Id))
                    sanitizedOrder.Add(entry.Id);


            return sanitizedOrder;
        }

        private static void AddValidUniqueMechanicIds(IEnumerable<string> sourceIds, HashSet<string> validMechanicIds, HashSet<string> seen, List<string> destination)
        {
            foreach (string mechanicId in sourceIds)
                foreach (string normalizedMechanicId in MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(mechanicId))
                {
                    if (string.IsNullOrWhiteSpace(normalizedMechanicId))
                        continue;
                    if (!validMechanicIds.Contains(normalizedMechanicId))
                        continue;
                    if (!seen.Add(normalizedMechanicId))
                        continue;

                    destination.Add(normalizedMechanicId);
                }

        }

        private static void SanitizeMechanicIgnoreDistance(ClickItSettings settings, HashSet<string> validMechanicIds, bool applyDefaultIgnoreDistance)
        {
            settings.MechanicPriorityIgnoreDistanceIds.RemoveWhere(id => string.IsNullOrWhiteSpace(id) || !validMechanicIds.Contains(id));
            if (applyDefaultIgnoreDistance)
                settings.MechanicPriorityIgnoreDistanceIds.Add(MechanicIds.Shrines);
        }

        private static void SanitizeMechanicIgnoreDistanceWithin(ClickItSettings settings, HashSet<string> validMechanicIds)
        {
            string[] invalidKeys = settings.MechanicPriorityIgnoreDistanceWithinById.Keys.AsValueEnumerable().Where(id => string.IsNullOrWhiteSpace(id) || !validMechanicIds.Contains(id)).ToArray();

            foreach (string invalidKey in invalidKeys)
                settings.MechanicPriorityIgnoreDistanceWithinById.Remove(invalidKey);


            foreach (string mechanicId in validMechanicIds)
            {
                if (!settings.MechanicPriorityIgnoreDistanceWithinById.TryGetValue(mechanicId, out int value))
                {
                    settings.MechanicPriorityIgnoreDistanceWithinById[mechanicId] = ClickItSettings.MechanicIgnoreDistanceWithinDefault;
                    continue;
                }

                settings.MechanicPriorityIgnoreDistanceWithinById[mechanicId] = SystemMath.Clamp(
                    value,
                    ClickItSettings.MechanicIgnoreDistanceWithinMin,
                    ClickItSettings.MechanicIgnoreDistanceWithinMax);
            }
        }
    }
}
