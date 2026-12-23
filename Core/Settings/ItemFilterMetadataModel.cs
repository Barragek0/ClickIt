namespace ClickIt
{
    public partial class ClickItSettings
    {
        internal object ItemFilterSync { get; } = new();
        internal object StrongboxFilterSync { get; } = new();
        internal object EssenceFilterSync { get; } = new();

        public IReadOnlyList<string> GetCorruptEssenceNames()
            => GetEssenceCorruptionSelections().Corrupt;

        internal (IReadOnlyList<string> Corrupt, IReadOnlyList<string> DontCorrupt) GetEssenceCorruptionSelections()
        {
            lock (EssenceFilterSync)
            {
                SettingsDefaultsService.EnsureEssenceCorruptionFiltersInitialized(this);
                HashSet<string> allowed = new(GetEssenceTableNames(HostGame.IsPoE2), StringComparer.OrdinalIgnoreCase);
                return (EssenceCorruptNames.AsValueEnumerable().Where(name => !string.IsNullOrWhiteSpace(name)
                        && allowed.Contains(name)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                    EssenceDontCorruptNames.AsValueEnumerable().Where(name => !string.IsNullOrWhiteSpace(name)
                        && allowed.Contains(name)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
            }
        }

        public IReadOnlyList<string> GetStrongboxClickMetadataIdentifiers()
            => GetStrongboxMetadataIdentifiers().Click;

        public IReadOnlyList<string> GetStrongboxDontClickMetadataIdentifiers()
            => GetStrongboxMetadataIdentifiers().DontClick;

        internal (IReadOnlyList<string> Click, IReadOnlyList<string> DontClick) GetStrongboxMetadataIdentifiers()
        {
            lock (StrongboxFilterSync)
            {
                SettingsDefaultsService.EnsureStrongboxFiltersInitialized(this);
                RefreshStrongboxMetadataSnapshotsIfNeeded();
                return (TransientState.RuntimeCache.StrongboxClickMetadataSnapshot,
                    TransientState.RuntimeCache.StrongboxDontClickMetadataSnapshot);
            }
        }

        public IReadOnlyList<string> GetItemTypeWhitelistMetadataIdentifiers()
            => GetItemTypeMetadataIdentifiers().Whitelist;

        public IReadOnlyList<string> GetItemTypeBlacklistMetadataIdentifiers()
            => GetItemTypeMetadataIdentifiers().Blacklist;

        internal (IReadOnlyList<string> Whitelist, IReadOnlyList<string> Blacklist) GetItemTypeMetadataIdentifiers()
        {
            lock (ItemFilterSync)
            {
                SettingsDefaultsService.EnsureItemTypeFiltersInitialized(this);
                RefreshItemTypeMetadataSnapshotsIfNeeded();
                return (TransientState.RuntimeCache.ItemTypeWhitelistMetadataSnapshot,
                    TransientState.RuntimeCache.ItemTypeBlacklistMetadataSnapshot);
            }
        }

        internal static bool HasActiveSubtypeSelection(ItemSubtypeDefinition[] definitions, HashSet<string> selectedIds)
            => definitions.AsValueEnumerable().Any(subtype => selectedIds.Contains(subtype.Id));

        internal static bool TryGetSubtypeDefinitions(string categoryId, out ItemSubtypeDefinition[] definitions)
            => TryGetSubtypeDefinitions(categoryId, HostGame.IsPoE2, out definitions);

        internal static bool TryGetSubtypeDefinitions(string categoryId, bool isPoE2, out ItemSubtypeDefinition[] definitions)
        {
            if (isPoE2 && string.Equals(categoryId, "jewels", StringComparison.OrdinalIgnoreCase))
            {
                definitions = [];
                return false;
            }
            return (isPoE2 ? PoE2ItemSubtypes : PoE1ItemSubtypes).TryGetValue(categoryId, out definitions!)
                && definitions.Length > 0;
        }

        private void RefreshStrongboxMetadataSnapshotsIfNeeded()
        {
            ClickItSettingsRuntimeCacheState runtimeCache = TransientState.RuntimeCache;
            int signature = ComputeStrongboxMetadataSignature();
            int currentSignature = runtimeCache.StrongboxMetadataSnapshotSignature;
            bool snapshotChanged = MetadataSnapshotCache.RefreshPair(
                ref currentSignature,
                signature,
                () => BuildStrongboxMetadataIdentifiers(StrongboxClickIds),
                () => BuildStrongboxMetadataIdentifiers(StrongboxDontClickIds),
                out string[] clickSnapshot,
                out string[] dontClickSnapshot);
            runtimeCache.StrongboxMetadataSnapshotSignature = currentSignature;

            if (snapshotChanged)
            {
                runtimeCache.StrongboxClickMetadataSnapshot = clickSnapshot;
                runtimeCache.StrongboxDontClickMetadataSnapshot = dontClickSnapshot;
            }
        }

        private int ComputeStrongboxMetadataSignature()
        {
            int clickHash = ComputeCaseInsensitiveSetHash(StrongboxClickIds);
            int dontClickHash = ComputeCaseInsensitiveSetHash(StrongboxDontClickIds);
            return HashCode.Combine(StrongboxClickIds.Count, clickHash, StrongboxDontClickIds.Count, dontClickHash);
        }

        private static int ComputeCaseInsensitiveSetHash(IEnumerable<string> values)
        {
            int hash = 0;
            foreach (string value in values)
                hash ^= StringComparer.OrdinalIgnoreCase.GetHashCode(value ?? string.Empty);
            return hash;
        }

        private static string[] BuildStrongboxMetadataIdentifiers(HashSet<string> strongboxIds)
            => strongboxIds.AsValueEnumerable().Select(SettingsDefaultsService.TryGetStrongboxFilterById)
                .Where(static entry => entry != null && (!HostGame.IsPoE2 || entry.IsAvailable(isPoE2: true)))
                .SelectMany(static entry => entry!.GetMetadataIdentifiers(HostGame.IsPoE2))
                .Where(static identifier => !string.IsNullOrWhiteSpace(identifier))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        private void RefreshItemTypeMetadataSnapshotsIfNeeded()
        {
            ClickItSettingsRuntimeCacheState runtimeCache = TransientState.RuntimeCache;
            int signature = ComputeItemTypeMetadataSignature();
            int currentSignature = runtimeCache.ItemTypeMetadataSnapshotSignature;
            bool snapshotChanged = MetadataSnapshotCache.RefreshPair(
                ref currentSignature,
                signature,
                () => BuildItemTypeMetadataIdentifiers(
                    primaryIds: ItemTypeWhitelistIds,
                    primaryIsWhitelist: true,
                    oppositeIds: ItemTypeBlacklistIds,
                    oppositeIsWhitelist: false),
                () => BuildItemTypeMetadataIdentifiers(
                    primaryIds: ItemTypeBlacklistIds,
                    primaryIsWhitelist: false,
                    oppositeIds: ItemTypeWhitelistIds,
                    oppositeIsWhitelist: true),
                out string[] whitelistSnapshot,
                out string[] blacklistSnapshot);
            runtimeCache.ItemTypeMetadataSnapshotSignature = currentSignature;

            if (snapshotChanged)
            {
                runtimeCache.ItemTypeWhitelistMetadataSnapshot = whitelistSnapshot;
                runtimeCache.ItemTypeBlacklistMetadataSnapshot = blacklistSnapshot;
            }
        }

        private int ComputeItemTypeMetadataSignature()
        {
            int whitelistHash = ComputeCaseInsensitiveSetHash(ItemTypeWhitelistIds);
            int blacklistHash = ComputeCaseInsensitiveSetHash(ItemTypeBlacklistIds);
            int whitelistSubtypeHash = ComputeSubtypeDictionaryHash(ItemTypeWhitelistSubtypeIds);
            int blacklistSubtypeHash = ComputeSubtypeDictionaryHash(ItemTypeBlacklistSubtypeIds);

            return HashCode.Combine(
                ItemTypeWhitelistIds.Count,
                ItemTypeBlacklistIds.Count,
                ItemTypeWhitelistSubtypeIds.Count,
                ItemTypeBlacklistSubtypeIds.Count,
                whitelistHash,
                blacklistHash,
                whitelistSubtypeHash,
                blacklistSubtypeHash);
        }

        private static int ComputeSubtypeDictionaryHash(Dictionary<string, HashSet<string>> source)
        {
            int hash = 0;
            foreach ((string key, HashSet<string> values) in source)
            {
                int entryHash = StringComparer.OrdinalIgnoreCase.GetHashCode(key ?? string.Empty);
                IEnumerable<string> entries = values;
                entryHash = HashCode.Combine(entryHash, values.Count, ComputeCaseInsensitiveSetHash(entries));
                hash ^= entryHash;
            }

            return hash;
        }

        private string[] BuildItemTypeMetadataIdentifiers(
            HashSet<string> primaryIds,
            bool primaryIsWhitelist,
            HashSet<string> oppositeIds,
            bool oppositeIsWhitelist)
        {
            HashSet<string> metadataIdentifiers = new(StringComparer.OrdinalIgnoreCase);

            AddEffectiveMetadataIdentifiers(metadataIdentifiers, primaryIds, primaryIsWhitelist, includeOppositeSubtypeSelections: false);
            AddEffectiveMetadataIdentifiers(metadataIdentifiers, oppositeIds, oppositeIsWhitelist, includeOppositeSubtypeSelections: true);

            return [.. metadataIdentifiers];
        }

        private void AddEffectiveMetadataIdentifiers(
            HashSet<string> target,
            HashSet<string> categoryIds,
            bool isWhitelist,
            bool includeOppositeSubtypeSelections)
        {
            foreach (string categoryId in categoryIds)
            {
                foreach (string metadataIdentifier in GetEffectiveMetadataIdentifiers(categoryId, isWhitelist, includeOppositeSubtypeSelections))
                {
                    if (!string.IsNullOrWhiteSpace(metadataIdentifier))
                    {
                        target.Add(metadataIdentifier);
                    }
                }
            }
        }

        private IEnumerable<string> GetEffectiveMetadataIdentifiers(string categoryId, bool isWhitelist, bool includeOppositeSubtypeSelections)
        {
            if (!ItemCategoryCatalog.TryGet(categoryId, out ItemCategoryDefinition? category) || !category.IsAvailable(HostGame.IsPoE2))
            {
                return [];
            }

            // The Don't Click side disables salvage pickup without vetoing ordinary item categories.
            if (category.Id == SalvageEquipment.CategoryId && isWhitelist == includeOppositeSubtypeSelections)
                return [];

            if (!TryGetSubtypeDefinitions(categoryId, out ItemSubtypeDefinition[] subtypeDefinitions))
            {
                if (includeOppositeSubtypeSelections)
                {
                    return [];
                }

                return category.GetMetadataIdentifiers(HostGame.IsPoE2);
            }

            Dictionary<string, HashSet<string>> subtypeConfig = isWhitelist ? ItemTypeWhitelistSubtypeIds : ItemTypeBlacklistSubtypeIds;
            if (!subtypeConfig.TryGetValue(categoryId, out HashSet<string>? selectedSubtypeIds)
                || !HasActiveSubtypeSelection(subtypeDefinitions, selectedSubtypeIds))
            {
                if (includeOppositeSubtypeSelections)
                {
                    return [];
                }

                return category.GetMetadataIdentifiers(HostGame.IsPoE2);
            }

            HashSet<string> metadataIdentifiers = new(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < subtypeDefinitions.Length; i++)
            {
                ItemSubtypeDefinition subtypeDefinition = subtypeDefinitions[i];
                bool includeSubtype = includeOppositeSubtypeSelections
                    ? !selectedSubtypeIds.Contains(subtypeDefinition.Id)
                    : selectedSubtypeIds.Contains(subtypeDefinition.Id);
                if (!includeSubtype)
                    continue;

                IReadOnlyList<string> subtypeMetadataIdentifiers = subtypeDefinition.GetMetadataIdentifiers(HostGame.IsPoE2);
                for (int j = 0; j < subtypeMetadataIdentifiers.Count; j++)
                {
                    string metadataIdentifier = subtypeMetadataIdentifiers[j];
                    if (!string.IsNullOrWhiteSpace(metadataIdentifier))
                    {
                        metadataIdentifiers.Add(metadataIdentifier);
                    }
                }
            }

            return [.. metadataIdentifiers];
        }
    }
}
