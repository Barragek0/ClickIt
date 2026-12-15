namespace ClickIt.UI.Settings.Panels
{
    internal sealed class ItemTypeFiltersPanelRenderer(ClickItSettings settings)
    {
        private readonly ClickItSettings _settings = settings;
        private HashSet<string> _sharedWhitelist = new(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _sharedBlacklist = new(StringComparer.OrdinalIgnoreCase);

        public void DrawPanel()
        {
            DrawControls();
            (HashSet<string> whitelist, HashSet<string> blacklist) = GetSelectionSnapshot();
            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "ItemTypeFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawItemTypeList("Click##ItemType", whitelist, blacklist, moveToWhitelist: false, textColor: SettingsUiPalette.WhitelistTextColor),
                drawRight: () => DrawItemTypeList("Don't Click##ItemType", blacklist, whitelist, moveToWhitelist: true, textColor: SettingsUiPalette.BlacklistTextColor));
        }

        private (HashSet<string> Whitelist, HashSet<string> Blacklist) GetSelectionSnapshot()
        {
            HashSet<string> whitelist;
            HashSet<string> blacklist;
            lock (_settings.ItemFilterSync)
            {
                SettingsDefaultsService.EnsureItemTypeFiltersInitialized(_settings);
                whitelist = new HashSet<string>(_settings.ItemTypeWhitelistIds, StringComparer.OrdinalIgnoreCase);
                blacklist = new HashSet<string>(_settings.ItemTypeBlacklistIds, StringComparer.OrdinalIgnoreCase);
            }
            return (whitelist, blacklist);
        }

        internal void DrawControls()
        {
            SettingsUiRenderHelpers.DrawInstructionText("Table rows with [v] next to them can be clicked to open subtype filter options.");
            ImGui.Spacing();

            SettingsUiRenderHelpers.DrawSearchBar("##ItemTypeSearch", "Clear##ItemTypeClear", ref _settings.UiState.ItemTypeSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##ItemTypeDefaults"))
            {
                SettingsDefaultsService.EnsureItemTypeFiltersInitialized(_settings);
                MechanicSettingsVisibility.ResetVisibleItemCategories(_settings);
            }

            ImGui.Spacing();
        }

        internal void PrepareSharedColumns()
            => (_sharedWhitelist, _sharedBlacklist) = GetSelectionSnapshot();

        internal void DrawSharedColumn(bool moveToWhitelist)
        {
            HashSet<string> whitelist = new(_sharedWhitelist, StringComparer.OrdinalIgnoreCase);
            HashSet<string> blacklist = new(_sharedBlacklist, StringComparer.OrdinalIgnoreCase);
            DrawItemTypeList(moveToWhitelist ? "Don't Click##ItemType" : "Click##ItemType",
                moveToWhitelist ? blacklist : whitelist, moveToWhitelist ? whitelist : blacklist, moveToWhitelist,
                moveToWhitelist ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor,
                moveToWhitelist ? ImGui.GetStyle().IndentSpacing : 0f, finishFrameOnMove: true);
        }

        private void DrawItemTypeList(string id, HashSet<string> sourceSet, HashSet<string> targetSet, bool moveToWhitelist, Vector4 textColor, float rightInset = 0f, bool finishFrameOnMove = false)
        {
            ImGui.PushID(id);

            bool hasEntries = false;
            foreach (ItemCategoryDefinition category in ItemCategoryCatalog.All)
            {
                if (!ShouldRenderItemTypeCategory(sourceSet, category))
                    continue;

                hasEntries = true;
                SettingsUiRenderHelpers.ExpandableTransferRowState rowState = DrawItemTypeRow(id, category, moveToWhitelist, textColor, rightInset);

                if (rowState.ArrowClicked)
                {
                    MoveItemTypeCategory(category.Id, moveToWhitelist);
                    sourceSet.Remove(category.Id);
                    targetSet.Add(category.Id);
                    _settings.UiState.ExpandedItemTypeRowKey = string.Empty;
                    if (!finishFrameOnMove)
                        break;
                    continue;
                }

                if (rowState.RowClicked && ClickItSettings.TryGetSubtypeDefinitions(category.Id, out _))
                    ToggleExpandedRow(id, category.Id);


                DrawItemTypeExamplesIfHovered(category, rowState.RowHovered);

                if (IsExpandedRow(id, category.Id))
                    DrawItemTypeSubtypePanel(id, category, isSourceWhitelist: !moveToWhitelist);

            }

            SettingsUiRenderHelpers.DrawNoEntriesPlaceholder(hasEntries);

            ImGui.PopID();
        }

        private bool ShouldRenderItemTypeCategory(HashSet<string> sourceSet, ItemCategoryDefinition category)
        {
            return MechanicSettingsVisibility.IsItemCategoryVisible(category.Id, MechanicSettingsVisibility.IsPoE2)
                && sourceSet.Contains(category.Id) && MatchesItemTypeSearch(category, _settings.UiState.ItemTypeSearchFilter);
        }

        private SettingsUiRenderHelpers.ExpandableTransferRowState DrawItemTypeRow(string id, ItemCategoryDefinition category, bool moveToWhitelist, Vector4 textColor, float rightInset)
        {
            string label = BuildItemTypeRowLabel(id, category);
            return SettingsUiRenderHelpers.DrawExpandableTransferListRow(
                $"Move_{id}_{category.Id}",
                label,
                ClickItSettings.TryGetSubtypeDefinitions(category.Id, out _) && IsExpandedRow(id, category.Id),
                moveToWhitelist,
                textColor,
                rightInset);
        }

        private static string BuildItemTypeRowLabel(string id, ItemCategoryDefinition category)
        {
            bool hasSubtypeMenu = ClickItSettings.TryGetSubtypeDefinitions(category.Id, out _);
            string submenuIndicator = hasSubtypeMenu ? " [v]" : string.Empty;
            return $"{category.GetDisplayName(MechanicSettingsVisibility.IsPoE2)}{submenuIndicator}##{id}_{category.Id}";
        }

        private static void DrawItemTypeExamplesIfHovered(ItemCategoryDefinition category, bool rowHovered)
        {
            IReadOnlyList<string> exampleItems = category.GetExampleItems(MechanicSettingsVisibility.IsPoE2);
            if (!rowHovered || exampleItems.Count == 0)
                return;


            string examples = string.Join(", ", exampleItems);
            SettingsUiRenderHelpers.DrawWrappedText($"Examples: {examples}", new Vector4(0.65f, 0.65f, 0.65f, 1f), 1f);
        }

        private void DrawItemTypeSubtypePanel(string listId, ItemCategoryDefinition category, bool isSourceWhitelist)
        {
            if (!ClickItSettings.TryGetSubtypeDefinitions(category.Id, out ClickItSettings.ItemSubtypeDefinition[] subtypeDefinitions))
                return;


            HashSet<string> selectedSubtypeIds = GetSubtypeSelectionSnapshot(isSourceWhitelist, category.Id);

            ImGui.Indent();
            SettingsUiRenderHelpers.DrawWrappedText(
                "Subtype filter: select subtypes to narrow this category. Example: choosing only Helmets means Body Armours/Gloves/Boots/Shields will be treated as being in the opposite list.",
                new Vector4(0.75f, 0.75f, 0.75f, 1f));

            bool hasActiveSelection = ClickItSettings.HasActiveSubtypeSelection(subtypeDefinitions, selectedSubtypeIds);
            foreach (ClickItSettings.ItemSubtypeDefinition subtype in subtypeDefinitions)
                DrawSubtypeCheckboxRow(listId, category.Id, isSourceWhitelist, hasActiveSelection, selectedSubtypeIds, subtype);


            ImGui.Unindent();
        }

        private void DrawSubtypeCheckboxRow(
            string listId,
            string categoryId,
            bool isSourceWhitelist,
            bool hasActiveSelection,
            HashSet<string> selectedSubtypeIds,
            ClickItSettings.ItemSubtypeDefinition subtype)
        {
            bool isSelected = selectedSubtypeIds.Contains(subtype.Id);
            bool subtypeIsWhitelistSide = hasActiveSelection
                ? (isSourceWhitelist ? isSelected : !isSelected)
                : isSourceWhitelist;
            Vector4 subtypeTextColor = subtypeIsWhitelistSide ? SettingsUiPalette.WhitelistTextColor : SettingsUiPalette.BlacklistTextColor;

            if (SettingsUiRenderHelpers.DrawCheckbox($"{subtype.DisplayName}##Subtype_{listId}_{categoryId}_{subtype.Id}", ref isSelected, subtypeTextColor))
            {
                lock (_settings.ItemFilterSync)
                {
                    Dictionary<string, HashSet<string>> selections = isSourceWhitelist ? _settings.ItemTypeWhitelistSubtypeIds : _settings.ItemTypeBlacklistSubtypeIds;
                    if (!selections.TryGetValue(categoryId, out HashSet<string>? current))
                        selections[categoryId] = current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (isSelected)
                        current.Add(subtype.Id);
                    else
                        current.Remove(subtype.Id);
                }
                if (isSelected)
                    selectedSubtypeIds.Add(subtype.Id);
                else
                    selectedSubtypeIds.Remove(subtype.Id);
            }


            if (ImGui.IsItemHovered())
            {
                string metadataPreview = string.Join("\n", subtype.GetMetadataIdentifiers(MechanicSettingsVisibility.IsPoE2));
                ImGui.SetTooltip(metadataPreview);
            }
        }

        private HashSet<string> GetSubtypeSelectionSnapshot(bool isWhitelist, string categoryId)
        {
            lock (_settings.ItemFilterSync)
            {
                Dictionary<string, HashSet<string>> source = isWhitelist ? _settings.ItemTypeWhitelistSubtypeIds : _settings.ItemTypeBlacklistSubtypeIds;
                if (!source.TryGetValue(categoryId, out HashSet<string>? subtypeSelection))
                    source[categoryId] = subtypeSelection = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                return new HashSet<string>(subtypeSelection, StringComparer.OrdinalIgnoreCase);
            }
        }

        private bool IsExpandedRow(string listId, string categoryId)
        {
            return string.Equals(_settings.UiState.ExpandedItemTypeRowKey, SettingsUiRenderHelpers.BuildExpandedRowKey(listId, categoryId), StringComparison.Ordinal);
        }

        private void ToggleExpandedRow(string listId, string categoryId)
        {
            _settings.UiState.ExpandedItemTypeRowKey = SettingsUiRenderHelpers.ToggleExpandedRowKey(_settings.UiState.ExpandedItemTypeRowKey, listId, categoryId);
        }

        private void MoveItemTypeCategory(string categoryId, bool moveToWhitelist)
        {
            lock (_settings.ItemFilterSync)
            {
                HashSet<string> sourceSet = moveToWhitelist ? _settings.ItemTypeBlacklistIds : _settings.ItemTypeWhitelistIds;
                HashSet<string> targetSet = moveToWhitelist ? _settings.ItemTypeWhitelistIds : _settings.ItemTypeBlacklistIds;
                Dictionary<string, HashSet<string>> sourceSubtypeDict = moveToWhitelist ? _settings.ItemTypeBlacklistSubtypeIds : _settings.ItemTypeWhitelistSubtypeIds;
                Dictionary<string, HashSet<string>> targetSubtypeDict = moveToWhitelist ? _settings.ItemTypeWhitelistSubtypeIds : _settings.ItemTypeBlacklistSubtypeIds;

                sourceSet.Remove(categoryId);
                targetSet.Add(categoryId);

                if (sourceSubtypeDict.TryGetValue(categoryId, out HashSet<string>? subtypeSelection))
                {
                    sourceSubtypeDict.Remove(categoryId);
                    targetSubtypeDict[categoryId] = new HashSet<string>(subtypeSelection, StringComparer.OrdinalIgnoreCase);
                }
                else
                    targetSubtypeDict.Remove(categoryId);
            }

        }

        private static bool MatchesItemTypeSearch(ItemCategoryDefinition category, string filter)
        {
            return SettingsUiRenderHelpers.MatchesSearch(
                filter,
                category.GetDisplayName(MechanicSettingsVisibility.IsPoE2),
                category.GetMetadataIdentifiers(MechanicSettingsVisibility.IsPoE2),
                category.Id);
        }
    }
}
