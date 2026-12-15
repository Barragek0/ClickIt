namespace ClickIt.UI.Settings.Panels
{
    internal sealed class MechanicsTablePanelRenderer(
        ClickItSettings settings,
        MechanicsEmbeddedSettingsPanelRenderer embeddedSettingsPanelRenderer)
    {
        private readonly ClickItSettings _settings = settings;
        private readonly MechanicsEmbeddedSettingsPanelRenderer _embeddedSettingsPanelRenderer = embeddedSettingsPanelRenderer;
        private IReadOnlyList<MechanicToggleTableEntry>? _cachedEntries;
        private IReadOnlyList<MechanicToggleTableEntry>? _visibleEntries;
        private NumVector2 _basicChestOutlineMin;
        private NumVector2 _basicChestOutlineMax;
        private readonly List<float> _basicChestSeparators = [];
        private string? _pendingExpandedMechanicsRowId;

        private const string ClickMechanicsListId = "Click##Mechanics";
        private const string DontClickMechanicsListId = "DontClick##Mechanics";
        private const float ExpandedColumnWeight = 0.72f;
        private const float CollapsedColumnWeight = 0.28f;
        private readonly record struct MechanicsListRenderProgress(bool HasEntries, bool ShouldStopRendering);
        internal readonly record struct MechanicsLayoutRow(string Id, bool IsGroup);
        internal readonly record struct MechanicsColumnLayout(HashSet<MechanicsLayoutRow> Before, HashSet<MechanicsLayoutRow> After);

        private static readonly MechanicToggleGroupEntry[] MechanicToggleGroups =
        [
            new("heist", "Heist"),
            new("doors", "Doors"),
            new("league-chests", "League Mechanic Chests"),
            new("basic-chests", "Basic & Campaign Chests"),
            new("conquerors", "Conquerors"),
            new("expedition", "Expedition"),
            new("betrayal", "Betrayal"),
            new("blight", "Blight"),
            new("harvest", "Harvest"),
            new("simulacrum", "Simulacrum"),
            new("fates", "Fates"),
            new("ritual-altars", "Ritual"),
            new("settlers", "Settlers"),
            new("delve", "Delve"),
            new("ultimatum", HostGame.IsPoE2 ? "Trial of Chaos" : "Ultimatum"),
            new("altars", "Altars")
        ];

        private static readonly HashSet<string> ComplexMechanicRowIds = new(StringComparer.OrdinalIgnoreCase)
        {
            MechanicIds.Items,
            MechanicIds.Essences,
            MechanicIds.Strongboxes,
            MechanicIds.Harvest,
            MechanicIds.Simulacrum,
            MechanicIds.Conquerors,
            MechanicIds.SummoningCircles,
            MechanicIds.Blight,
            "heist",
            "doors",
            "basic-chests",
            "delve",
            "ultimatum",
            "altars"
        };

        public void Draw()
        {
            if (_pendingExpandedMechanicsRowId != null)
            {
                _settings.UiState.ExpandedMechanicsTableRowId = _pendingExpandedMechanicsRowId;
                _pendingExpandedMechanicsRowId = null;
            }
            SettingsUiRenderHelpers.DrawInstructionText("Table rows with [v] next to them can be clicked to open submenus.");

            ImGui.Spacing();

            SettingsUiRenderHelpers.DrawSearchBar("##MechanicsSearch", "Clear##MechanicsSearchClear", ref _settings.UiState.MechanicsSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##MechanicsResetDefaults"))
            {
                ResetMechanicsTableDefaults();
                _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
            }

            ImGui.Spacing();

            FocusedMechanicsColumn? focusedColumn = GetFocusedMechanicsColumn();
            if (focusedColumn is not null)
            {
                DrawFocusedMechanicsTable(focusedColumn.Value);
                return;
            }

            (float leftColumnWeight, float rightColumnWeight) = GetMechanicsTableColumnWeights();
            string? sharedRowId = GetSharedFilterRowId();
            if (sharedRowId is not null && !IsSharedFilterVisible(GetVisibleEntries(), sharedRowId, _settings.UiState.MechanicsSearchFilter))
                sharedRowId = null;
            bool sharedFilter = sharedRowId is not null;
            MechanicsColumnLayout clickLayout = default;
            MechanicsColumnLayout dontClickLayout = default;
            if (sharedFilter)
            {
                IReadOnlyList<MechanicToggleTableEntry> entries = GetVisibleEntries();
                bool anchorClick = _settings.UiState.ExpandedMechanicsTableRowId.StartsWith(ClickMechanicsListId + ":", StringComparison.Ordinal);
                MechanicsLayoutRow marker = new(sharedRowId!, sharedRowId == "basic-chests" || sharedRowId == "league-chests");
                (clickLayout, dontClickLayout) = PlanSharedMechanicLayout(
                    GetMechanicsLayoutRows(entries, false, marker), GetMechanicsLayoutRows(entries, true, marker), anchorClick, marker);
            }

            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "MechanicsFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawMechanicsTableList(ClickMechanicsListId, moveToClick: false, SettingsUiPalette.WhitelistTextColor, sharedFilter ? 1 : 0, sharedFilter ? clickLayout.Before : null),
                drawRight: () => DrawMechanicsTableList(DontClickMechanicsListId, moveToClick: true, SettingsUiPalette.BlacklistTextColor, sharedFilter ? 1 : 0, sharedFilter ? dontClickLayout.Before : null),
                leftColumnWeight: leftColumnWeight,
                rightColumnWeight: rightColumnWeight,
                drawMiddleRows: sharedFilter ? () => DrawSharedFilterTable(sharedRowId!) : null,
                drawLeftAfter: sharedFilter ? () => DrawMechanicsTableList(ClickMechanicsListId, false, SettingsUiPalette.WhitelistTextColor, 1, clickLayout.After) : null,
                drawRightAfter: sharedFilter ? () => DrawMechanicsTableList(DontClickMechanicsListId, true, SettingsUiPalette.BlacklistTextColor, 1, dontClickLayout.After) : null);

            if (sharedFilter && _basicChestOutlineMax.X > _basicChestOutlineMin.X && _basicChestOutlineMax.Y > _basicChestOutlineMin.Y)
            {
                ImGui.GetWindowDrawList().AddRect(_basicChestOutlineMin, _basicChestOutlineMax, ImGui.GetColorU32(ImGuiCol.TableBorderStrong));
                foreach (float y in _basicChestSeparators)
                    ImGui.GetWindowDrawList().AddLine(new NumVector2(_basicChestOutlineMin.X, y), new NumVector2(_basicChestOutlineMax.X, y), ImGui.GetColorU32(ImGuiCol.TableBorderStrong));
            }
        }

        private readonly record struct FocusedMechanicsColumn(string TableId, string Header, Vector4 Background, string ListId, bool MoveToClick, Vector4 TextColor);

        private void DrawFocusedMechanicsTable(FocusedMechanicsColumn focusedColumn)
        {
            SettingsUiRenderHelpers.DrawSingleTransferTable(
                tableId: focusedColumn.TableId,
                header: focusedColumn.Header,
                background: focusedColumn.Background,
                drawContent: () => DrawMechanicsTableList(focusedColumn.ListId, focusedColumn.MoveToClick, focusedColumn.TextColor));
        }

        private FocusedMechanicsColumn? GetFocusedMechanicsColumn()
        {
            if (!_settings.UiState.MechanicsAltarWeightTablesExpanded)
                return null;

            string expandedKey = _settings.UiState.ExpandedMechanicsTableRowId;
            if (string.IsNullOrWhiteSpace(expandedKey))
                return null;

            int separatorIndex = expandedKey.IndexOf(':');
            if (separatorIndex <= 0 || separatorIndex >= expandedKey.Length - 1)
                return null;

            string listId = expandedKey[..separatorIndex];
            string rowId = expandedKey[(separatorIndex + 1)..];
            if (!string.Equals(rowId, "altars", StringComparison.OrdinalIgnoreCase))
                return null;

            if (string.Equals(listId, ClickMechanicsListId, StringComparison.Ordinal))
                return new FocusedMechanicsColumn(
        "MechanicsFilterLists",
        "Click",
        new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
        ClickMechanicsListId,
        MoveToClick: false,
        SettingsUiPalette.WhitelistTextColor);


            if (string.Equals(listId, DontClickMechanicsListId, StringComparison.Ordinal))
                return new FocusedMechanicsColumn(
        "MechanicsFilterLists",
        "Don't Click",
        new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
        DontClickMechanicsListId,
        MoveToClick: true,
        SettingsUiPalette.BlacklistTextColor);


            return null;
        }

        private void DrawMechanicsTableList(string listId, bool moveToClick, Vector4 textColor, int segment = 0, HashSet<MechanicsLayoutRow>? rows = null)
        {
            ImGui.PushID(listId);

            IReadOnlyList<MechanicToggleTableEntry> entries = GetVisibleEntries();
            MechanicsListRenderProgress entryProgress = segment == 2 && rows is null ? default : DrawStandaloneMechanicEntries(listId, entries, moveToClick, textColor, rows);
            if (entryProgress.ShouldStopRendering)
            {
                ImGui.PopID();
                return;
            }

            MechanicsListRenderProgress groupProgress = DrawMechanicGroupRows(listId, entries, moveToClick, textColor, segment, rows);
            if (groupProgress.ShouldStopRendering)
            {
                ImGui.PopID();
                return;
            }

            if (segment == 0)
                SettingsUiRenderHelpers.DrawNoEntriesPlaceholder(entryProgress.HasEntries || groupProgress.HasEntries);

            ImGui.PopID();
        }

        private IReadOnlyList<MechanicToggleTableEntry> GetVisibleEntries()
        {
            IReadOnlyList<MechanicToggleTableEntry> entries = _settings.GetMechanicTableEntries();
            if (!ReferenceEquals(entries, _cachedEntries))
            {
                _cachedEntries = entries;
                _visibleEntries = entries.AsValueEnumerable().Where(static entry => MechanicSettingsVisibility.IsVisible(entry, MechanicSettingsVisibility.IsPoE2)).ToArray();
            }
            return _visibleEntries!;
        }

        private MechanicsListRenderProgress DrawStandaloneMechanicEntries(
            string listId,
            IReadOnlyList<MechanicToggleTableEntry> entries,
            bool moveToClick,
            Vector4 textColor,
            HashSet<MechanicsLayoutRow>? rows = null)
        {
            bool hasEntries = false;

            foreach (MechanicToggleTableEntry entry in entries)
            {
                if (!string.IsNullOrEmpty(entry.GroupId))
                    continue;
                if (rows is not null && !rows.Contains(new MechanicsLayoutRow(entry.Id, false)))
                    continue;
                if (!ShouldRenderStandaloneEntry(entry, moveToClick))
                    continue;

                hasEntries = true;
                if (TryDrawMechanicEntryWithSubmenu(listId, entry, moveToClick, textColor, out bool shouldStopRendering))
                {
                    if (shouldStopRendering)
                        return new MechanicsListRenderProgress(hasEntries, ShouldStopRendering: true);

                    continue;
                }

                bool arrowClicked = SettingsUiRenderHelpers.DrawTransferListRow(listId, entry.Id, entry.DisplayName, moveToClick, textColor);
                if (!arrowClicked)
                    continue;

                entry.Node.Value = moveToClick;
                _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                return new MechanicsListRenderProgress(hasEntries, ShouldStopRendering: true);
            }

            return new MechanicsListRenderProgress(hasEntries, ShouldStopRendering: false);
        }

        private MechanicsListRenderProgress DrawMechanicGroupRows(
            string listId,
            IReadOnlyList<MechanicToggleTableEntry> entries,
            bool moveToClick,
            Vector4 textColor,
            int segment = 0,
            HashSet<MechanicsLayoutRow>? rows = null)
        {
            bool hasEntries = false;

            foreach (MechanicToggleGroupEntry group in MechanicToggleGroups)
            {
                if (rows is null && !ShouldDrawMechanicGroupInSegment(group.Id, segment))
                    continue;
                if (rows is not null && !rows.Contains(new MechanicsLayoutRow(group.Id, true)))
                    continue;
                if (!ClickItSettings.ShouldRenderMechanicGroup(group, entries, moveToClick, _settings.UiState.MechanicsSearchFilter))
                    continue;

                hasEntries = true;
                SettingsUiRenderHelpers.ExpandableTransferRowState rowState = DrawMechanicGroupRow(listId, group, moveToClick, textColor);
                if (rowState.ArrowClicked)
                {
                    bool wasExpanded = IsExpandedMechanicTableRow(listId, group.Id);
                    ClickItSettings.SetMechanicGroupState(group.Id, entries, moveToClick);
                    if (wasExpanded)
                        _pendingExpandedMechanicsRowId = SettingsUiRenderHelpers.BuildExpandedRowKey(
                            moveToClick ? ClickMechanicsListId : DontClickMechanicsListId, group.Id);
                    else
                        _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                    return new MechanicsListRenderProgress(hasEntries, ShouldStopRendering: true);
                }

                if (rowState.RowClicked)
                    ToggleExpandedMechanicTableRow(listId, group.Id);

                if (IsExpandedMechanicTableRow(listId, group.Id) && group.Id != "league-chests" && !(HostGame.IsPoE2 && group.Id == "basic-chests"))
                    DrawMechanicGroupSubmenu(listId, group, entries);
            }

            return new MechanicsListRenderProgress(hasEntries, ShouldStopRendering: false);
        }

        private static bool ShouldDrawMechanicGroupInSegment(string groupId, int segment)
        {
            bool isBasicChests = string.Equals(groupId, "basic-chests", StringComparison.OrdinalIgnoreCase);
            return segment == 0 || (segment == 1 ? !isBasicChests : isBasicChests);
        }

        private List<MechanicsLayoutRow> GetMechanicsLayoutRows(IReadOnlyList<MechanicToggleTableEntry> entries, bool moveToClick, MechanicsLayoutRow marker)
        {
            List<MechanicsLayoutRow> rows = [];
            foreach (MechanicToggleTableEntry entry in entries)
                if (string.IsNullOrEmpty(entry.GroupId) && (new MechanicsLayoutRow(entry.Id, false) == marker || ShouldRenderStandaloneEntry(entry, moveToClick)))
                    rows.Add(new MechanicsLayoutRow(entry.Id, false));

            foreach (MechanicToggleGroupEntry group in MechanicToggleGroups)
                if (new MechanicsLayoutRow(group.Id, true) == marker || ClickItSettings.ShouldRenderMechanicGroup(group, entries, moveToClick, _settings.UiState.MechanicsSearchFilter))
                    rows.Add(new MechanicsLayoutRow(group.Id, true));
            return rows;
        }

        private bool ShouldRenderStandaloneEntry(MechanicToggleTableEntry entry, bool moveToClick)
            => entry.Id == MechanicIds.Items
                ? MechanicSettingsVisibility.ShouldRenderItemsRow(_settings, moveToClick, _settings.UiState.MechanicsSearchFilter, HostGame.IsPoE2)
                : entry.Id == MechanicIds.Strongboxes
                ? MechanicSettingsVisibility.ShouldRenderStrongboxesRow(_settings, moveToClick, _settings.UiState.MechanicsSearchFilter, HostGame.IsPoE2)
                : ClickItSettings.ShouldRenderMechanicEntry(entry, moveToClick, _settings.UiState.MechanicsSearchFilter);

        internal static (MechanicsColumnLayout Click, MechanicsColumnLayout DontClick) PlanSharedMechanicLayout(
            IReadOnlyList<MechanicsLayoutRow> clickRows, IReadOnlyList<MechanicsLayoutRow> dontClickRows, bool anchorClick, MechanicsLayoutRow marker)
        {
            IReadOnlyList<MechanicsLayoutRow> anchor = anchorClick ? clickRows : dontClickRows;
            int anchorSlot = 0;
            while (anchorSlot < anchor.Count && anchor[anchorSlot] != marker)
                anchorSlot++;

            return (SplitSharedMechanicRows(clickRows, marker, anchorSlot), SplitSharedMechanicRows(dontClickRows, marker, anchorSlot));
        }

        private static MechanicsColumnLayout SplitSharedMechanicRows(IReadOnlyList<MechanicsLayoutRow> rows, MechanicsLayoutRow marker, int anchorSlot)
        {
            HashSet<MechanicsLayoutRow> before = [];
            HashSet<MechanicsLayoutRow> after = [];
            int position = 0;
            foreach (MechanicsLayoutRow row in rows)
            {
                if (row == marker)
                    continue;
                (position++ < anchorSlot ? before : after).Add(row);
            }
            return new MechanicsColumnLayout(before, after);
        }

        private bool TryDrawMechanicEntryWithSubmenu(string listId, MechanicToggleTableEntry entry, bool moveToClick, Vector4 textColor, out bool shouldStopRendering)
        {
            shouldStopRendering = false;

            if (!HasMechanicEntrySubmenu(entry.Id))
                return false;

            SettingsUiRenderHelpers.ExpandableTransferRowState rowState = DrawMechanicEntryRow(listId, entry, moveToClick, textColor);
            if (rowState.ArrowClicked)
            {
                bool wasExpanded = IsExpandedMechanicTableRow(listId, entry.Id);
                if (entry.Id == MechanicIds.Items)
                    MechanicSettingsVisibility.MoveVisibleItemCategories(_settings, moveToClick, HostGame.IsPoE2);
                else if (entry.Id == MechanicIds.Strongboxes)
                    MechanicSettingsVisibility.MoveVisibleStrongboxTypes(_settings, moveToClick, HostGame.IsPoE2);
                else
                    entry.Node.Value = moveToClick;
                if (wasExpanded)
                    _pendingExpandedMechanicsRowId = SettingsUiRenderHelpers.BuildExpandedRowKey(
                        moveToClick ? ClickMechanicsListId : DontClickMechanicsListId, entry.Id);
                else
                    _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                shouldStopRendering = true;
                return true;
            }

            if (rowState.RowClicked)
                ToggleExpandedMechanicTableRow(listId, entry.Id);


            if (IsExpandedMechanicTableRow(listId, entry.Id) && entry.Id != MechanicIds.Items && entry.Id != MechanicIds.Strongboxes)
            {
                bool previousValue = entry.Node.Value;
                DrawMechanicEntrySubmenu(entry.Id);
                if (entry.Id == MechanicIds.SummoningCircles && previousValue != entry.Node.Value)
                    _pendingExpandedMechanicsRowId = SettingsUiRenderHelpers.BuildExpandedRowKey(
                        entry.Node.Value ? ClickMechanicsListId : DontClickMechanicsListId, entry.Id);
            }


            return true;
        }

        private SettingsUiRenderHelpers.ExpandableTransferRowState DrawMechanicEntryRow(string listId, MechanicToggleTableEntry entry, bool moveToClick, Vector4 textColor)
        {
            string label = $"{entry.DisplayName} [v]##{listId}_{entry.Id}";
            return SettingsUiRenderHelpers.DrawExpandableTransferListRow(
                $"Move_{listId}_{entry.Id}",
                label,
                IsExpandedMechanicTableRow(listId, entry.Id),
                moveToClick,
                textColor);
        }

        private SettingsUiRenderHelpers.ExpandableTransferRowState DrawMechanicGroupRow(string listId, MechanicToggleGroupEntry group, bool moveToClick, Vector4 textColor)
        {
            string label = $"{group.DisplayName} [v]##{listId}_{group.Id}";
            return SettingsUiRenderHelpers.DrawExpandableTransferListRow(
                $"MoveGroup_{listId}_{group.Id}",
                label,
                IsExpandedMechanicTableRow(listId, group.Id),
                moveToClick,
                textColor);
        }

        private void DrawMechanicGroupSubmenu(string listId, MechanicToggleGroupEntry group, IReadOnlyList<MechanicToggleTableEntry> entries)
        {
            ImGui.Indent();

            List<MechanicToggleTableEntry> groupedEntries = CollectMechanicGroupEntries(entries, group.Id, out bool hasSubgroups);
            if (hasSubgroups)
            {
                DrawGroupedMechanicSubmenu(listId, group, groupedEntries);
                _embeddedSettingsPanelRenderer.DrawMechanicGroupExtraSettings(group.Id);
                QueueExpandedGroupMoveIfNeeded(listId, group, entries);
                ImGui.Unindent();
                return;
            }

            foreach (MechanicToggleTableEntry entry in entries)
            {
                if (!string.Equals(entry.GroupId, group.Id, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, entry.DisplayName, group.DisplayName))
                    continue;

                DrawMechanicSubmenuCheckbox(listId, group.Id, entry);
                if (HostGame.IsPoE2 && entry.Node.Value && string.Equals(entry.Id, MechanicIds.UltimatumInitialOverlay, StringComparison.OrdinalIgnoreCase))
                {
                    ImGui.Indent();
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                        "Don't Click if there are Reward-Dependent Wagers##UltimatumProtectRewards",
                        _settings.ProtectUltimatumRewardsFromWagers,
                        "Do not select any modifier if Wager of Rarity, Rerolling, the Present, or the Future is offered. These wagers depend on previous choices or pending rewards.");
                    ImGui.Unindent();
                }
            }

            _embeddedSettingsPanelRenderer.DrawMechanicGroupExtraSettings(group.Id);

            if (group.Id is "harvest" or "simulacrum" or "blight" or "fates")
                _embeddedSettingsPanelRenderer.DrawMechanicEntrySubmenu(group.Id);

            QueueExpandedGroupMoveIfNeeded(listId, group, entries);
            ImGui.Unindent();
        }

        private void QueueExpandedGroupMoveIfNeeded(string listId, MechanicToggleGroupEntry group, IReadOnlyList<MechanicToggleTableEntry> entries)
        {
            bool sourceIsDontClick = string.Equals(listId, DontClickMechanicsListId, StringComparison.Ordinal);
            string filter = _settings.UiState.MechanicsSearchFilter;
            bool sourceVisible = ClickItSettings.ShouldRenderMechanicGroup(group, entries, sourceIsDontClick, filter);
            bool destinationVisible = ClickItSettings.ShouldRenderMechanicGroup(group, entries, !sourceIsDontClick, filter);
            _pendingExpandedMechanicsRowId = ResolveExpandedGroupMove(
                _settings.UiState.ExpandedMechanicsTableRowId, listId, group.Id, sourceVisible, destinationVisible);
        }

        internal static string? ResolveExpandedGroupMove(string expandedKey, string sourceListId, string groupId, bool sourceVisible, bool destinationVisible)
        {
            if (sourceVisible || !destinationVisible
                || !string.Equals(expandedKey, SettingsUiRenderHelpers.BuildExpandedRowKey(sourceListId, groupId), StringComparison.Ordinal))
                return null;
            string destination = string.Equals(sourceListId, ClickMechanicsListId, StringComparison.Ordinal)
                ? DontClickMechanicsListId : ClickMechanicsListId;
            return SettingsUiRenderHelpers.BuildExpandedRowKey(destination, groupId);
        }

        private bool IsSharedBasicChestsExpanded()
            => HostGame.IsPoE2 && (IsExpandedMechanicTableRow(ClickMechanicsListId, "basic-chests")
                || IsExpandedMechanicTableRow(DontClickMechanicsListId, "basic-chests"));

        private string? GetSharedFilterRowId()
        {
            if (IsSharedBasicChestsExpanded())
                return "basic-chests";
            if (IsExpandedMechanicTableRow(ClickMechanicsListId, "league-chests") || IsExpandedMechanicTableRow(DontClickMechanicsListId, "league-chests"))
                return "league-chests";
            foreach (string id in new[] { MechanicIds.Items, MechanicIds.Strongboxes })
                if (IsExpandedMechanicTableRow(ClickMechanicsListId, id) || IsExpandedMechanicTableRow(DontClickMechanicsListId, id))
                    return id;
            return null;
        }

        internal static bool IsSharedFilterVisible(IReadOnlyList<MechanicToggleTableEntry> entries, string rowId, string filter)
        {
            MechanicToggleGroupEntry? group = MechanicToggleGroups.AsValueEnumerable().FirstOrDefault(item => item.Id == rowId);
            if (group is not null)
                return ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, filter)
                    || ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, filter);

            MechanicToggleTableEntry? entry = entries.FirstOrDefault(item => item.Id == rowId && string.IsNullOrEmpty(item.GroupId));
            return entry is not null && (ClickItSettings.ShouldRenderMechanicEntry(entry, false, filter)
                || ClickItSettings.ShouldRenderMechanicEntry(entry, true, filter));
        }

        private void DrawSharedFilterTable(string rowId)
        {
            if (rowId is "basic-chests" or "league-chests")
            {
                DrawChestTransferTable(rowId);
                return;
            }

            _basicChestOutlineMin = default;
            _basicChestOutlineMax = default;
            _basicChestSeparators.Clear();
            HashSet<MechanicsLayoutRow> row = [new MechanicsLayoutRow(rowId, false)];
            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
                DrawMechanicsTableList(ClickMechanicsListId, false, SettingsUiPalette.WhitelistTextColor, 2, row);
            if (ImGui.TableSetColumnIndex(1))
                DrawMechanicsTableList(DontClickMechanicsListId, true, SettingsUiPalette.BlacklistTextColor, 2, row);

            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
            {
                ImGui.Indent();
                _embeddedSettingsPanelRenderer.DrawSharedFilterControls(rowId);
                ImGui.Unindent();
            }

            _embeddedSettingsPanelRenderer.PrepareSharedFilterColumns(rowId);
            if (rowId == MechanicIds.Strongboxes)
            {
                bool firstSection = true;
                foreach (string section in _embeddedSettingsPanelRenderer.GetStrongboxSections())
                {
                    ImGui.TableNextRow();
                    if (ImGui.TableSetColumnIndex(0))
                    {
                        if (!firstSection)
                            _basicChestSeparators.Add(ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y);
                        DrawBasicChestSectionHeader(section, false, firstSection);
                    }
                    if (ImGui.TableSetColumnIndex(1))
                        DrawBasicChestSectionHeader(section, true, firstSection);
                    firstSection = false;
                    ImGui.TableNextRow();
                    if (ImGui.TableSetColumnIndex(0))
                    {
                        ImGui.Indent();
                        _embeddedSettingsPanelRenderer.DrawStrongboxSection(section, false);
                        ImGui.Unindent();
                    }
                    if (ImGui.TableSetColumnIndex(1))
                        _embeddedSettingsPanelRenderer.DrawStrongboxSection(section, true);
                }
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                    _basicChestOutlineMax.Y = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y;
                return;
            }
            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
            {
                ImGui.Indent();
                NumVector2 pos = ImGui.GetCursorScreenPos();
                _basicChestOutlineMin = new NumVector2(pos.X - ImGui.GetStyle().CellPadding.X, pos.Y - ImGui.GetStyle().CellPadding.Y);
                _embeddedSettingsPanelRenderer.DrawSharedFilterColumn(rowId, false);
                ImGui.Unindent();
            }
            if (ImGui.TableSetColumnIndex(1))
            {
                NumVector2 pos = ImGui.GetCursorScreenPos();
                _basicChestOutlineMax.X = pos.X + ImGui.GetContentRegionAvail().X - ImGui.GetStyle().IndentSpacing + ImGui.GetStyle().CellPadding.X;
                _embeddedSettingsPanelRenderer.DrawSharedFilterColumn(rowId, true);
            }
            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
                _basicChestOutlineMax.Y = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y;
        }

        private void DrawChestTransferTable(string groupId)
        {
            _basicChestOutlineMin = default;
            _basicChestOutlineMax = default;
            _basicChestSeparators.Clear();
            List<MechanicToggleTableEntry> groupEntries = CollectMechanicGroupEntries(GetVisibleEntries(), groupId, out _);
            bool basic = groupId == "basic-chests";
            string otherName = basic ? "Other Basic Chests" : "Other League Mechanic Chests";
            string groupName = basic ? "Basic & Campaign Chests" : "League Mechanic Chests";

            HashSet<MechanicsLayoutRow> row = [new MechanicsLayoutRow(groupId, true)];
            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
                DrawMechanicsTableList(ClickMechanicsListId, false, SettingsUiPalette.WhitelistTextColor, 2, row);
            if (ImGui.TableSetColumnIndex(1))
                DrawMechanicsTableList(DontClickMechanicsListId, true, SettingsUiPalette.BlacklistTextColor, 2, row);

            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
            {
                ImGui.Indent();
                if (basic)
                    DrawChestFilterControls(groupId, ref _settings.UiState.BasicChestSearchFilter);
                else
                    DrawChestFilterControls(groupId, ref _settings.UiState.LeagueChestSearchFilter);
                ImGui.Unindent();
            }

            string filter = _settings.UiState.MechanicsSearchFilter;
            string chestFilter = basic ? _settings.UiState.BasicChestSearchFilter : _settings.UiState.LeagueChestSearchFilter;
            var sections = BuildChestSections(groupEntries, otherName, groupName, filter, chestFilter);

            bool firstSection = true;
            foreach (var section in sections)
            {
                // Capture both sides before drawing either column so a transferred entry appears once per frame.
                (MechanicToggleTableEntry[] click, MechanicToggleTableEntry[] dontClick) = SplitChestSectionEntries(section.Entries);
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                {
                    if (!firstSection)
                        _basicChestSeparators.Add(ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y);
                    DrawBasicChestSectionHeader(section.Name, false, firstSection);
                }
                if (ImGui.TableSetColumnIndex(1))
                    DrawBasicChestSectionHeader(section.Name, true, firstSection);
                firstSection = false;

                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                {
                    ImGui.Indent();
                    DrawBasicChestTransferColumn(click, false);
                    ImGui.Unindent();
                }
                if (ImGui.TableSetColumnIndex(1))
                    DrawBasicChestTransferColumn(dontClick, true);
            }

            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
            {
                _basicChestOutlineMax.Y = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y;
                ImGui.Indent();
                _embeddedSettingsPanelRenderer.DrawMechanicGroupExtraSettings(groupId);
                ImGui.Unindent();
            }
        }

        internal static (string Name, MechanicToggleTableEntry[] Entries)[] BuildChestSections(
            List<MechanicToggleTableEntry> groupEntries, string otherName, string groupName, string filter, string chestFilter)
        {
            string[] subgroups = [.. GetOrderedSubgroupNames(groupEntries), otherName];
            return subgroups.AsValueEnumerable().Select(name => (Name: name, Entries: groupEntries.AsValueEnumerable().Where(entry =>
                (name == otherName ? string.IsNullOrWhiteSpace(entry.Subgroup) : string.Equals(entry.Subgroup, name, StringComparison.OrdinalIgnoreCase))
                && SettingsUiRenderHelpers.MatchesSearch(filter, groupName, name, entry.DisplayName)
                && SettingsUiRenderHelpers.MatchesSearch(chestFilter, groupName, name, entry.DisplayName)).ToArray()))
                .Where(static section => section.Entries.Length > 0).ToArray();
        }

        internal static (MechanicToggleTableEntry[] Click, MechanicToggleTableEntry[] DontClick) SplitChestSectionEntries(
            MechanicToggleTableEntry[] entries)
            => (entries.AsValueEnumerable().Where(static entry => entry.Node.Value).ToArray(),
                entries.AsValueEnumerable().Where(static entry => !entry.Node.Value).ToArray());

        private void DrawChestFilterControls(string groupId, ref string filter)
        {
            SettingsUiRenderHelpers.DrawSearchBar($"##{groupId}Search", $"Clear##{groupId}SearchClear", ref filter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton($"Reset Defaults##{groupId}Reset"))
                MechanicSettingsVisibility.ResetVisibleMechanicGroup(_settings.GetMechanicTableEntries(), groupId, HostGame.IsPoE2);
            ImGui.Spacing();
        }

        private void DrawBasicChestSectionHeader(string name, bool rightColumn, bool firstSection)
        {
            float inset = ImGui.GetStyle().IndentSpacing;
            if (!rightColumn)
                ImGui.Indent(inset);

            NumVector2 position = ImGui.GetCursorScreenPos();
            NumVector2 padding = ImGui.GetStyle().CellPadding;
            NumVector2 start = new(position.X - padding.X, position.Y - padding.Y);
            NumVector2 end = new(position.X + ImGui.GetContentRegionAvail().X - (rightColumn ? inset : 0f) + padding.X,
                position.Y + ImGui.GetTextLineHeight() + padding.Y);
            ImGui.GetWindowDrawList().AddRectFilled(start, end, ImGui.GetColorU32(new Vector4(0.17f, 0.17f, 0.17f, 1f)));
            if (firstSection)
            {
                if (rightColumn)
                    _basicChestOutlineMax.X = end.X;
                else
                    _basicChestOutlineMin = start;
            }
            if (!rightColumn)
            {
                ImGui.TextUnformatted(name);
                ImGui.Unindent(inset);
            }
        }

        private static void DrawBasicChestTransferColumn(IReadOnlyList<MechanicToggleTableEntry> entries, bool moveToClick)
        {
            string listId = moveToClick ? "BasicChestDontClick" : "BasicChestClick";
            foreach (MechanicToggleTableEntry entry in entries)
            {
                if (SettingsUiRenderHelpers.DrawTransferListRow(listId, entry.Id, entry.DisplayName, moveToClick,
                    moveToClick ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor, entry.Tooltip,
                    moveToClick ? ImGui.GetStyle().IndentSpacing : 0f))
                    entry.Node.Value = moveToClick;
            }
        }

        private void DrawGroupedMechanicSubmenu(string listId, MechanicToggleGroupEntry group, List<MechanicToggleTableEntry> entries)
        {
            DrawMechanicSubgroups(
                listId,
                group.Id,
                group.DisplayName,
                entries,
                subgroupName => _embeddedSettingsPanelRenderer.DrawMechanicSubgroupExtraSettings(group.Id, subgroupName));
        }

        private void DrawMechanicSubgroups(
            string listId,
            string groupId,
            string groupDisplayName,
            List<MechanicToggleTableEntry> entries,
            Action<string>? drawSubgroupExtraSettings = null)
        {
            string[] subgroupNames = GetOrderedSubgroupNames(entries);
            bool searchIsEmpty = string.IsNullOrWhiteSpace(_settings.UiState.MechanicsSearchFilter);

            foreach (string subgroupName in subgroupNames)
            {
                MechanicToggleTableEntry[] subgroupEntries = GetSubgroupEntries(entries, subgroupName);
                if (!TryBeginMechanicSubgroupTree(listId, groupId, subgroupName, subgroupEntries, searchIsEmpty, out bool subgroupMatchesSearch))
                    continue;

                DrawMechanicSubgroupEntries(listId, groupId, subgroupEntries, searchIsEmpty, subgroupMatchesSearch);
                drawSubgroupExtraSettings?.Invoke(subgroupName);
                ImGui.TreePop();
            }

            DrawUngroupedMechanicEntries(listId, groupId, groupDisplayName, entries, searchIsEmpty);
        }

        private static List<MechanicToggleTableEntry> CollectMechanicGroupEntries(
            IReadOnlyList<MechanicToggleTableEntry> entries,
            string groupId,
            out bool hasSubgroups)
        {
            List<MechanicToggleTableEntry> groupedEntries = [];
            hasSubgroups = false;

            for (int i = 0; i < entries.Count; i++)
            {
                MechanicToggleTableEntry entry = entries[i];
                if (!string.Equals(entry.GroupId, groupId, StringComparison.OrdinalIgnoreCase))
                    continue;

                groupedEntries.Add(entry);
                if (!hasSubgroups && !string.IsNullOrWhiteSpace(entry.Subgroup))
                    hasSubgroups = true;
            }

            return groupedEntries;
        }

        private static string[] GetOrderedSubgroupNames(List<MechanicToggleTableEntry> entries)
            => entries.AsValueEnumerable().Select(static entry => entry.Subgroup)
                .Where(static name => !string.IsNullOrWhiteSpace(name))
                .Select(static name => name!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        private static MechanicToggleTableEntry[] GetSubgroupEntries(List<MechanicToggleTableEntry> entries, string subgroupName)
            => entries.AsValueEnumerable().Where(entry => string.Equals(entry.Subgroup, subgroupName, StringComparison.OrdinalIgnoreCase)).ToArray();

        private bool TryBeginMechanicSubgroupTree(
            string listId,
            string groupId,
            string subgroupName,
            MechanicToggleTableEntry[] subgroupEntries,
            bool searchIsEmpty,
            out bool subgroupMatchesSearch)
        {
            subgroupMatchesSearch = SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, subgroupName);
            bool hasEntryMatch = HasMechanicSubgroupEntryMatch(subgroupEntries);
            if (!searchIsEmpty && !subgroupMatchesSearch && !hasEntryMatch)
                return false;

            return ImGui.TreeNodeEx($"{subgroupName}##MechanicSubmenu_{listId}_{groupId}_{subgroupName}", ImGuiTreeNodeFlags.DefaultOpen);
        }

        private bool HasMechanicSubgroupEntryMatch(MechanicToggleTableEntry[] subgroupEntries)
        {
            for (int i = 0; i < subgroupEntries.Length; i++)
                if (SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, subgroupEntries[i].DisplayName))
                    return true;


            return false;
        }

        private void DrawMechanicSubgroupEntries(
            string listId,
            string groupId,
            MechanicToggleTableEntry[] subgroupEntries,
            bool searchIsEmpty,
            bool subgroupMatchesSearch)
        {
            bool hasFallback = false;
            for (int i = 0; i < subgroupEntries.Length; i++)
            {
                MechanicToggleTableEntry entry = subgroupEntries[i];
                if (!searchIsEmpty && !subgroupMatchesSearch && !SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, entry.DisplayName))
                    continue;
                if (entry.IsFallback)
                {
                    hasFallback = true;
                    continue;
                }
                DrawMechanicSubmenuCheckbox(listId, groupId, entry);
            }

            if (!hasFallback)
                return;

            bool fallbackOpen = ImGui.TreeNodeEx($"Fallbacks##MechanicFallbacks_{listId}_{groupId}", ImGuiTreeNodeFlags.None);
            SettingsUiRenderHelpers.DrawInlineTooltip("Delve chests can have many different names and metadata paths, and adding every single one would be impractical and unnecessary.\n\nThese options catch matching chest types not covered by the primary options above.\n\nPrimary options above are always checked first.");
            if (!fallbackOpen)
                return;

            for (int i = 0; i < subgroupEntries.Length; i++)
            {
                MechanicToggleTableEntry entry = subgroupEntries[i];
                if (entry.IsFallback && (searchIsEmpty || subgroupMatchesSearch || SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, entry.DisplayName)))
                    DrawMechanicSubmenuCheckbox(listId, groupId, entry);
            }
            ImGui.TreePop();
        }

        private void DrawUngroupedMechanicEntries(
            string listId,
            string groupId,
            string groupDisplayName,
            IReadOnlyList<MechanicToggleTableEntry> entries,
            bool searchIsEmpty)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                MechanicToggleTableEntry entry = entries[i];
                if (!string.IsNullOrWhiteSpace(entry.Subgroup))
                    continue;

                if (!searchIsEmpty
                    && !SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, entry.DisplayName)
                    && !SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicsSearchFilter, groupDisplayName))
                    continue;


                DrawMechanicSubmenuCheckbox(listId, groupId, entry);
            }
        }

        private static void DrawMechanicSubmenuCheckbox(string listId, string groupId, MechanicToggleTableEntry entry)
        {
            bool enabled = entry.Node.Value;
            Vector4 rowColor = enabled ? SettingsUiPalette.WhitelistTextColor : SettingsUiPalette.BlacklistTextColor;
            if (SettingsUiRenderHelpers.DrawCheckbox($"{entry.DisplayName}##MechanicSubmenu_{listId}_{groupId}_{entry.Id}", ref enabled, rowColor))
                entry.Node.Value = enabled;


            if (!string.IsNullOrWhiteSpace(entry.Tooltip))
                SettingsUiRenderHelpers.DrawInlineTooltip(entry.Tooltip);
            if (string.Equals(entry.Id, MechanicIds.HeistHazards, StringComparison.OrdinalIgnoreCase))
                SettingsUiRenderHelpers.DrawInlineTooltip("Hazards are objects that block your path and must be destroyed to get past.");

        }

        private void ResetMechanicsTableDefaults()
        {
            foreach (MechanicToggleTableEntry entry in GetVisibleEntries())
                entry.Node.Value = entry.DefaultEnabled;

        }

        private static bool HasMechanicEntrySubmenu(string entryId)
            => string.Equals(entryId, MechanicIds.Items, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entryId, MechanicIds.Essences, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entryId, MechanicIds.Strongboxes, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entryId, MechanicIds.SummoningCircles, StringComparison.OrdinalIgnoreCase);

        private void DrawMechanicEntrySubmenu(string entryId)
            => _embeddedSettingsPanelRenderer.DrawMechanicEntrySubmenu(entryId);

        private (float LeftColumnWeight, float RightColumnWeight) GetMechanicsTableColumnWeights()
        {
            string expandedKey = _settings.UiState.ExpandedMechanicsTableRowId;
            if (string.IsNullOrWhiteSpace(expandedKey))
                return (0.5f, 0.5f);

            int separatorIndex = expandedKey.IndexOf(':');
            if (separatorIndex <= 0 || separatorIndex >= expandedKey.Length - 1)
                return (0.5f, 0.5f);

            string listId = expandedKey[..separatorIndex];
            string rowId = expandedKey[(separatorIndex + 1)..];
            if ((HostGame.IsPoE2 && rowId == "basic-chests") || rowId == "league-chests"
                || rowId == MechanicIds.Items || rowId == MechanicIds.Strongboxes)
                return (0.5f, 0.5f);
            if (!ComplexMechanicRowIds.Contains(rowId))
                return (0.5f, 0.5f);

            if (string.Equals(rowId, "altars", StringComparison.OrdinalIgnoreCase)
                && _settings.UiState.MechanicsAltarWeightTablesExpanded)
            {
                if (string.Equals(listId, ClickMechanicsListId, StringComparison.Ordinal))
                    return (1f, 0f);

                if (string.Equals(listId, DontClickMechanicsListId, StringComparison.Ordinal))
                    return (0f, 1f);
            }

            if (string.Equals(listId, ClickMechanicsListId, StringComparison.Ordinal))
                return (ExpandedColumnWeight, CollapsedColumnWeight);

            if (string.Equals(listId, DontClickMechanicsListId, StringComparison.Ordinal))
                return (CollapsedColumnWeight, ExpandedColumnWeight);

            return (0.5f, 0.5f);
        }

        private bool IsExpandedMechanicTableRow(string listId, string rowId)
            => string.Equals(_settings.UiState.ExpandedMechanicsTableRowId, SettingsUiRenderHelpers.BuildExpandedRowKey(listId, rowId), StringComparison.Ordinal)
                || (IsSharedExpandedRow(rowId) && _settings.UiState.ExpandedMechanicsTableRowId.EndsWith(":" + rowId, StringComparison.Ordinal));

        private static bool IsSharedExpandedRow(string rowId)
            => rowId is "items" or "strongboxes" or "league-chests" || (HostGame.IsPoE2 && rowId == "basic-chests");

        private void ToggleExpandedMechanicTableRow(string listId, string rowId)
        {
            if (IsSharedExpandedRow(rowId) && IsExpandedMechanicTableRow(listId, rowId))
            {
                _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                return;
            }
            _settings.UiState.ExpandedMechanicsTableRowId = SettingsUiRenderHelpers.ToggleExpandedRowKey(_settings.UiState.ExpandedMechanicsTableRowId, listId, rowId);
        }

    }
}
