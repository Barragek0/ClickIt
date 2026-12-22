namespace ClickIt.UI.Settings.Panels
{
    internal sealed class ItemTypeFiltersPanelRenderer(ClickItSettings settings)
    {
        private const string ClickList = "Click##ItemType";
        private const string DontClickList = "Don't Click##ItemType";
        private string? _anchorCategoryId;
        private bool _anchorClick;
        private int _anchorSlot;

        internal readonly record struct SubtypeSides(
            ClickItSettings.ItemSubtypeDefinition[] Click, ClickItSettings.ItemSubtypeDefinition[] DontClick);

        private sealed record CategoryRow(ItemCategoryDefinition Category, bool ParentClicks, SubtypeSides Subtypes)
        {
            internal bool HasSubtypes => Subtypes.Click.Length > 0 || Subtypes.DontClick.Length > 0;
            internal bool AppearsOn(bool click) => ParentClicks == click || (click ? Subtypes.Click.Length : Subtypes.DontClick.Length) > 0;
        }

        public void DrawPanel()
        {
            DrawPriceThreshold();
            DrawControls();
            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "ItemTypeFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: static () => { },
                drawRight: static () => { },
                drawBody: () => DrawRows(embedded: false));
        }

        internal void DrawPriceThreshold() => PricingThresholdEditor.DrawPickup(settings);

        internal void DrawControls()
        {
            SettingsUiRenderHelpers.DrawInstructionText("Table rows with [v] next to them can be clicked to open subtype filter options.");
            ImGui.Spacing();
            SettingsUiRenderHelpers.DrawSearchBar("##ItemTypeSearch", "Clear##ItemTypeClear", ref settings.UiState.ItemTypeSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##ItemTypeDefaults"))
            {
                SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
                MechanicSettingsVisibility.ResetVisibleItemCategories(settings);
            }

            ImGui.Spacing();
        }

        internal (NumericsVector2 Min, NumericsVector2 Max) DrawRows(bool embedded)
        {
            List<CategoryRow> click = [];
            List<CategoryRow> dontClick = [];
            CategoryRow? expanded = null;
            bool anchorClick = settings.UiState.ExpandedItemTypeRowKey.StartsWith(ClickList + ":", StringComparison.Ordinal);
            string filter = settings.UiState.ItemTypeSearchFilter;
            lock (settings.ItemFilterSync)
            {
                SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
                foreach (ItemCategoryDefinition category in ItemCategoryCatalog.All)
                {
                    if (!category.IsAvailable(HostGame.IsPoE2))
                        continue;

                    bool parentClicks = settings.ItemTypeWhitelistIds.Contains(category.Id);
                    if (!parentClicks && !settings.ItemTypeBlacklistIds.Contains(category.Id))
                        continue;

                    SubtypeSides subtypes = new([], []);
                    bool hasSubtypes = ClickItSettings.TryGetSubtypeDefinitions(category.Id, out var definitions);
                    if (!MatchesItemTypeSearch(category, filter)
                        && (!hasSubtypes || !definitions.AsValueEnumerable().Any(subtype => MatchesSubtypeSearch(subtype, filter))))
                        continue;
                    if (hasSubtypes)
                        subtypes = SplitSubtypes(definitions, GetSubtypeSelections(parentClicks).GetValueOrDefault(category.Id), parentClicks);

                    CategoryRow row = new(category, parentClicks, subtypes);
                    if (row.AppearsOn(true))
                        click.Add(row);
                    if (row.AppearsOn(false))
                        dontClick.Add(row);
                    if (row.HasSubtypes && IsExpanded(category.Id))
                        expanded = row;
                }
            }

            NumericsVector2 min = default;
            NumericsVector2 max = default;
            if (expanded is null)
            {
                if (string.IsNullOrEmpty(settings.UiState.ExpandedItemTypeRowKey))
                    _anchorCategoryId = null;
                DrawPair(() => DrawCategories(click, 0, click.Count, true),
                    () => DrawCategories(dontClick, 0, dontClick.Count, false));
            }
            else
            {
                (int leftSplit, int rightSplit) = GetStableExpandedSplit(expanded.Category.Id, click.IndexOf(expanded), dontClick.IndexOf(expanded),
                    click.Count, dontClick.Count, anchorClick);
                click.Remove(expanded);
                dontClick.Remove(expanded);
                if (leftSplit > 0 || rightSplit > 0)
                    DrawPair(() => DrawCategories(click, 0, leftSplit, true),
                        () => DrawCategories(dontClick, 0, rightSplit, false));

                DrawPair(() => DrawCategory(expanded, true, true), () => DrawCategory(expanded, false, true));
                DrawPair(() => DrawSubtypes(expanded, true), () => DrawSubtypes(expanded, false));

                if (leftSplit < click.Count || rightSplit < dontClick.Count)
                    DrawPair(() => DrawCategories(click, leftSplit, click.Count, true),
                        () => DrawCategories(dontClick, rightSplit, dontClick.Count, false));
            }

            if (embedded)
            {
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                    max.Y = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y;
            }
            return (min, max);

            void DrawPair(Action left, Action right)
            {
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                {
                    if (embedded)
                    {
                        ImGui.Indent();
                        if (min == default)
                            min = ImGui.GetCursorScreenPos() - ImGui.GetStyle().CellPadding;
                    }
                    left();
                    if (embedded)
                        ImGui.Unindent();
                }

                if (ImGui.TableSetColumnIndex(1))
                {
                    if (embedded)
                        max.X = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X
                            - ImGui.GetStyle().IndentSpacing + ImGui.GetStyle().CellPadding.X;
                    right();
                }
            }

            void DrawCategories(List<CategoryRow> rows, int start, int end, bool clicks)
            {
                for (int i = start; i < end; i++)
                    DrawCategory(rows[i], clicks, false);
                if (expanded is null)
                    SettingsUiRenderHelpers.DrawNoEntriesPlaceholder(start < end);
            }

            void DrawCategory(CategoryRow row, bool clicks, bool isExpanded)
            {
                var (show, canTransfer) = SettingsUiRenderHelpers.GetExpandableTransferRowState(row.AppearsOn(clicks), isExpanded);
                if (!show)
                    return;

                string listId = clicks ? ClickList : DontClickList;
                string id = row.Category.Id;
                string name = row.Category.GetDisplayName(HostGame.IsPoE2);
                var state = SettingsUiRenderHelpers.DrawExpandableTransferListRow(
                    $"Move_{listId}_{id}", $"{name}{(row.HasSubtypes ? " [v]" : "")}##{listId}_{id}", isExpanded,
                    !clicks, GetColumnColor(clicks), RightInset(clicks), canTransfer);

                if (state.ArrowClicked)
                {
                    MoveItemTypeCategory(id, !clicks);
                    if (isExpanded)
                        settings.UiState.ExpandedItemTypeRowKey = SettingsUiRenderHelpers.BuildExpandedRowKey(clicks ? DontClickList : ClickList, id);
                }
                else if (state.RowClicked && row.HasSubtypes)
                {
                    if (isExpanded)
                        _anchorCategoryId = null;
                    settings.UiState.ExpandedItemTypeRowKey = isExpanded
                        ? string.Empty : SettingsUiRenderHelpers.BuildExpandedRowKey(listId, id);
                }

                var examples = row.Category.GetExampleItems(HostGame.IsPoE2);
                if (state.RowHovered && examples.Count > 0)
                    ImGui.SetTooltip($"Examples: {string.Join(", ", examples)}");
            }

            void DrawSubtypes(CategoryRow row, bool clicks)
            {
                ImGui.Indent();
                string listId = clicks ? ClickList : DontClickList;
                var subtypes = clicks ? row.Subtypes.Click : row.Subtypes.DontClick;
                bool showAll = MatchesItemTypeSearch(row.Category, filter);
                foreach (var subtype in subtypes)
                {
                    if (!showAll && !MatchesSubtypeSearch(subtype, filter))
                        continue;
                    if (SettingsUiRenderHelpers.DrawTransferListRow(
                        $"{listId}_{row.Category.Id}", subtype.Id, subtype.DisplayName, !clicks, GetColumnColor(clicks),
                        string.Join("\n", subtype.GetMetadataIdentifiers(HostGame.IsPoE2)), RightInset(clicks)))
                        MoveSubtype(row.Category.Id, subtype.Id, !clicks);
                }
                ImGui.Unindent();
            }

            float RightInset(bool clicks) => embedded && !clicks ? ImGui.GetStyle().IndentSpacing : 0f;
        }

        internal static (int Click, int DontClick) GetExpandedSplit(int clickIndex, int dontClickIndex,
            int clickCount, int dontClickCount, bool anchorClick, int? preservedSlot = null)
        {
            int preferred = anchorClick ? clickIndex : dontClickIndex;
            int alternate = anchorClick ? dontClickIndex : clickIndex;
            int slot = preservedSlot ?? (preferred >= 0 ? preferred : SystemMath.Max(0, alternate));
            return (SystemMath.Min(slot, clickCount - (clickIndex >= 0 ? 1 : 0)),
                SystemMath.Min(slot, dontClickCount - (dontClickIndex >= 0 ? 1 : 0)));
        }

        internal (int Click, int DontClick) GetStableExpandedSplit(string categoryId, int clickIndex, int dontClickIndex,
            int clickCount, int dontClickCount, bool currentClickColumn)
        {
            if (!string.Equals(_anchorCategoryId, categoryId, StringComparison.OrdinalIgnoreCase))
            {
                _anchorCategoryId = categoryId;
                _anchorClick = currentClickColumn;
                _anchorSlot = SystemMath.Max(0, _anchorClick ? clickIndex : dontClickIndex);
            }

            int currentIndex = _anchorClick ? clickIndex : dontClickIndex;
            if (currentIndex >= 0)
                _anchorSlot = currentIndex;
            return GetExpandedSplit(clickIndex, dontClickIndex, clickCount, dontClickCount, _anchorClick, _anchorSlot);
        }

        internal static SubtypeSides SplitSubtypes(ClickItSettings.ItemSubtypeDefinition[] definitions, HashSet<string>? selection, bool parentClicks)
        {
            if (selection == null || !ClickItSettings.HasActiveSubtypeSelection(definitions, selection))
                return parentClicks ? new(definitions, []) : new([], definitions);

            List<ClickItSettings.ItemSubtypeDefinition> click = [];
            List<ClickItSettings.ItemSubtypeDefinition> dontClick = [];
            foreach (var subtype in definitions)
                (selection.Contains(subtype.Id) == parentClicks ? click : dontClick).Add(subtype);
            return new([.. click], [.. dontClick]);
        }

        internal void MoveSubtype(string categoryId, string subtypeId, bool moveToClick)
        {
            if (!ClickItSettings.TryGetSubtypeDefinitions(categoryId, out var definitions)
                || !definitions.AsValueEnumerable().Any(subtype => StringComparer.OrdinalIgnoreCase.Equals(subtype.Id, subtypeId)))
                return;

            lock (settings.ItemFilterSync)
            {
                bool parentClicks = settings.ItemTypeWhitelistIds.Contains(categoryId);
                if (!parentClicks && !settings.ItemTypeBlacklistIds.Contains(categoryId))
                    return;

                var source = GetSubtypeSelections(parentClicks);
                if (!source.TryGetValue(categoryId, out var selection))
                    source[categoryId] = selection = new(StringComparer.OrdinalIgnoreCase);

                if (!ClickItSettings.HasActiveSubtypeSelection(definitions, selection))
                {
                    if (moveToClick == parentClicks)
                        return;
                    foreach (var subtype in definitions)
                        selection.Add(subtype.Id);
                }

                if (moveToClick == parentClicks)
                    selection.Add(subtypeId);
                else
                    selection.Remove(subtypeId);

                if (!ClickItSettings.HasActiveSubtypeSelection(definitions, selection))
                {
                    // An empty selection means the whole category is on its parent side.
                    // Move the parent when the last subtype leaves and retain explicit coverage.
                    foreach (var subtype in definitions)
                        selection.Add(subtype.Id);
                    SetCategorySide(categoryId, moveToClick, selection);
                    if (IsExpanded(categoryId))
                        settings.UiState.ExpandedItemTypeRowKey = SettingsUiRenderHelpers.BuildExpandedRowKey(moveToClick ? ClickList : DontClickList, categoryId);
                }
            }
        }

        private void MoveItemTypeCategory(string categoryId, bool moveToWhitelist)
        {
            lock (settings.ItemFilterSync)
            {
                bool parentClicks = settings.ItemTypeWhitelistIds.Contains(categoryId);
                var selection = GetSubtypeSelections(parentClicks).GetValueOrDefault(categoryId);
                if (selection != null && ClickItSettings.TryGetSubtypeDefinitions(categoryId, out var definitions)
                    && ClickItSettings.HasActiveSubtypeSelection(definitions, selection))
                {
                    foreach (var subtype in definitions)
                        selection.Add(subtype.Id);
                }
                SetCategorySide(categoryId, moveToWhitelist, selection);
            }
        }

        private void SetCategorySide(string categoryId, bool clicks, HashSet<string>? selection)
        {
            settings.ItemTypeWhitelistIds.Remove(categoryId);
            settings.ItemTypeBlacklistIds.Remove(categoryId);
            GetSubtypeSelections(true).Remove(categoryId);
            GetSubtypeSelections(false).Remove(categoryId);
            (clicks ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).Add(categoryId);
            if (selection != null)
                GetSubtypeSelections(clicks)[categoryId] = selection;
        }

        private Dictionary<string, HashSet<string>> GetSubtypeSelections(bool clicks)
            => clicks ? settings.ItemTypeWhitelistSubtypeIds : settings.ItemTypeBlacklistSubtypeIds;

        private bool IsExpanded(string categoryId)
            => settings.UiState.ExpandedItemTypeRowKey == SettingsUiRenderHelpers.BuildExpandedRowKey(ClickList, categoryId)
                || settings.UiState.ExpandedItemTypeRowKey == SettingsUiRenderHelpers.BuildExpandedRowKey(DontClickList, categoryId);

        private static Vector4 GetColumnColor(bool clicks)
            => clicks ? SettingsUiPalette.WhitelistTextColor : SettingsUiPalette.BlacklistTextColor;

        private static bool MatchesSubtypeSearch(ClickItSettings.ItemSubtypeDefinition subtype, string filter)
            => SettingsUiRenderHelpers.MatchesSearch(filter, subtype.DisplayName, subtype.GetMetadataIdentifiers(HostGame.IsPoE2), subtype.Id);

        private static bool MatchesItemTypeSearch(ItemCategoryDefinition category, string filter)
        {
            return SettingsUiRenderHelpers.MatchesSearch(
                filter,
                category.GetDisplayName(HostGame.IsPoE2),
                category.GetMetadataIdentifiers(HostGame.IsPoE2),
                category.Id);
        }
    }
}
