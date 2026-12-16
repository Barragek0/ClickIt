namespace ClickIt.UI.Settings
{
    // Presentation only: hidden entries remain in the shared settings model.
    internal static class MechanicSettingsVisibility
    {
        private static readonly HashSet<string> PoE1OnlyGroups = new(StringComparer.OrdinalIgnoreCase)
        {
            "heist", "settlers", "delve", "altars"
        };

        internal static bool IsPoE2 => HostGame.IsPoE2;

        internal static bool IsVisible(MechanicToggleTableEntry entry, bool isPoE2)
        {
            if (!isPoE2)
                return MechanicPriorityCatalog.IsAvailable(entry.Id, isPoE2: false);

            return IsPriorityVisible(entry.Id, isPoE2)
                && !(entry.GroupId == "basic-chests" && entry.Id == MechanicIds.BasicChests)
                && !(entry.GroupId == "league-chests" && entry.Id == MechanicIds.LeagueChests)
                && (entry.GroupId == null || !PoE1OnlyGroups.Contains(entry.GroupId));
        }

        internal static bool IsPriorityVisible(string id, bool isPoE2)
            => MechanicPriorityCatalog.IsAvailable(id, isPoE2);

        internal static bool IsItemCategoryVisible(string id, bool isPoE2)
            => ItemCategoryCatalog.TryGet(id, out ItemCategoryDefinition category) && category.IsAvailable(isPoE2);

        internal static bool ShouldRenderItemsRow(ClickItSettings settings, bool moveToClick, string filter, bool isPoE2)
        {
            if (!SettingsUiRenderHelpers.MatchesSearch(filter, "Items"))
                return false;
            lock (settings.ItemFilterSync)
            {
                HashSet<string> source = moveToClick ? settings.ItemTypeBlacklistIds : settings.ItemTypeWhitelistIds;
                if (moveToClick ? !settings.ClickItems.Value : settings.ClickItems.Value)
                    return true;
                var opposite = moveToClick ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds;
                var oppositeSubtypes = moveToClick ? settings.ItemTypeWhitelistSubtypeIds : settings.ItemTypeBlacklistSubtypeIds;
                return ItemCategoryCatalog.All.AsValueEnumerable().Any(category => category.IsAvailable(isPoE2)
                    && (source.Contains(category.Id) || (opposite.Contains(category.Id)
                        && oppositeSubtypes.TryGetValue(category.Id, out var selected)
                        && ClickItSettings.TryGetSubtypeDefinitions(category.Id, isPoE2, out var definitions)
                        && ClickItSettings.HasActiveSubtypeSelection(definitions, selected)
                        && definitions.AsValueEnumerable().Any(subtype => !selected.Contains(subtype.Id)))));
            }
        }

        internal static void MoveVisibleItemCategories(ClickItSettings settings, bool moveToClick, bool isPoE2)
        {
            lock (settings.ItemFilterSync)
            {
                HashSet<string> source = moveToClick ? settings.ItemTypeBlacklistIds : settings.ItemTypeWhitelistIds;
                HashSet<string> target = moveToClick ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds;
                Dictionary<string, HashSet<string>> sourceSubtypes = moveToClick ? settings.ItemTypeBlacklistSubtypeIds : settings.ItemTypeWhitelistSubtypeIds;
                Dictionary<string, HashSet<string>> targetSubtypes = moveToClick ? settings.ItemTypeWhitelistSubtypeIds : settings.ItemTypeBlacklistSubtypeIds;
                foreach (ItemCategoryDefinition category in ItemCategoryCatalog.All)
                {
                    if (!category.IsAvailable(isPoE2))
                        continue;
                    if (target.Contains(category.Id) && targetSubtypes.TryGetValue(category.Id, out var targetSelection)
                        && ClickItSettings.TryGetSubtypeDefinitions(category.Id, isPoE2, out var targetDefinitions)
                        && ClickItSettings.HasActiveSubtypeSelection(targetDefinitions, targetSelection))
                    {
                        foreach (var subtype in targetDefinitions)
                            targetSelection.Add(subtype.Id);
                    }
                    if (!source.Remove(category.Id))
                        continue;
                    target.Add(category.Id);
                    if (sourceSubtypes.Remove(category.Id, out HashSet<string>? subtypes))
                    {
                        if (ClickItSettings.TryGetSubtypeDefinitions(category.Id, isPoE2, out var definitions)
                            && ClickItSettings.HasActiveSubtypeSelection(definitions, subtypes))
                        {
                            foreach (var subtype in definitions)
                                subtypes.Add(subtype.Id);
                        }
                        targetSubtypes[category.Id] = subtypes;
                    }
                    else
                        targetSubtypes.Remove(category.Id);
                }
                settings.ClickItems.Value = moveToClick;
            }
        }

        internal static bool IsStrongboxTypeVisible(string id, bool isPoE2)
            => ClickItSettings.StrongboxTableEntriesById.TryGetValue(id, out var entry)
                && entry.IsAvailable(isPoE2);

        internal static bool ShouldRenderStrongboxesRow(ClickItSettings settings, bool moveToClick, string filter, bool isPoE2)
        {
            if (!SettingsUiRenderHelpers.MatchesSearch(filter, "Strongboxes"))
                return false;
            lock (settings.StrongboxFilterSync)
            {
                HashSet<string> source = moveToClick ? settings.StrongboxDontClickIds : settings.StrongboxClickIds;
                return ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Any(entry => entry.IsAvailable(isPoE2) && source.Contains(entry.Id));
            }
        }

        internal static void MoveVisibleStrongboxTypes(ClickItSettings settings, bool moveToClick, bool isPoE2)
        {
            lock (settings.StrongboxFilterSync)
            {
                HashSet<string> source = moveToClick ? settings.StrongboxDontClickIds : settings.StrongboxClickIds;
                HashSet<string> target = moveToClick ? settings.StrongboxClickIds : settings.StrongboxDontClickIds;
                foreach (ClickItSettings.StrongboxFilterEntry entry in ClickItSettings.StrongboxTableEntries)
                    if (entry.IsAvailable(isPoE2) && source.Remove(entry.Id))
                        target.Add(entry.Id);
                settings.ClickStrongboxes.Value = moveToClick;
            }
        }

        internal static void ResetVisibleMechanicGroup(IReadOnlyList<MechanicToggleTableEntry> entries, string groupId, bool isPoE2)
        {
            foreach (MechanicToggleTableEntry entry in entries)
                if (string.Equals(entry.GroupId, groupId, StringComparison.OrdinalIgnoreCase) && IsVisible(entry, isPoE2))
                    entry.Node.Value = entry.DefaultEnabled;
        }

        internal static void ResetVisibleStrongboxTypes(ClickItSettings settings)
        {
            lock (settings.StrongboxFilterSync)
            {
                foreach (ClickItSettings.StrongboxFilterEntry entry in ClickItSettings.StrongboxTableEntries)
                {
                    if (!IsStrongboxTypeVisible(entry.Id, IsPoE2))
                        continue;
                    settings.StrongboxClickIds.Remove(entry.Id);
                    settings.StrongboxDontClickIds.Remove(entry.Id);
                    (ClickItSettings.StrongboxDefaultClickIds.AsValueEnumerable().Contains(entry.Id, StringComparer.OrdinalIgnoreCase)
                        ? settings.StrongboxClickIds : settings.StrongboxDontClickIds).Add(entry.Id);
                }
            }
        }

        internal static void ResetVisibleItemCategories(ClickItSettings settings)
        {
            lock (settings.ItemFilterSync)
            {
                foreach (ItemCategoryDefinition category in ItemCategoryCatalog.All)
                {
                    if (!category.IsAvailable(IsPoE2))
                        continue;
                    settings.ItemTypeWhitelistIds.Remove(category.Id);
                    settings.ItemTypeBlacklistIds.Remove(category.Id);
                    (category.DefaultList == ItemListKind.Whitelist ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).Add(category.Id);
                    settings.ItemTypeWhitelistSubtypeIds.Remove(category.Id);
                    settings.ItemTypeBlacklistSubtypeIds.Remove(category.Id);
                }
                settings.UiState.ExpandedItemTypeRowKey = string.Empty;
            }
        }

        internal static void ResetVisiblePriorities(ClickItSettings settings)
        {
            lock (settings.MechanicPrioritySync)
            {
                if (!IsPoE2)
                {
                    SettingsDefaultsService.ResetMechanicPriorityDefaults(settings);
                    return;
                }

                string[] visibleDefaults = MechanicPriorityCatalog.DefaultOrderIds
                    .AsValueEnumerable().Where(static id => IsPriorityVisible(id, isPoE2: true)).ToArray();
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
}
