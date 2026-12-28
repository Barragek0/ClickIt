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
        // Read once per draw, so that the table keeps one shape while it is being drawn.
        private bool _essenceHelperRows;
        private bool _visibleEntriesHaveEssenceHelperRows;
        private NumericsVector2 _basicChestOutlineMin;
        private NumericsVector2 _basicChestOutlineMax;
        private readonly List<float> _basicChestSeparators = [];
        private string? _pendingExpandedMechanicsRowId;
        private string? _sharedLayoutAnchorRowId;
        private bool _sharedLayoutAnchorClick;
        private (string Id, bool Enabled, bool IsGroup)? _pendingTransfer;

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
            new(MechanicIds.SummoningCircles, "Summoning Circles"),
            new("conquerors", "Conquerors"),
            new("expedition", "Expedition"),
            new("miscellaneous", "Miscellaneous"),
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

        // Essences is a plain row, except while the EssenceHelper bridge replaces it with one row per action.
        private static readonly MechanicToggleGroupEntry[] MechanicToggleGroupsWithEssences =
            [new(MechanicIds.Essences, "Essences"), .. MechanicToggleGroups];

        private static MechanicToggleGroupEntry[] GetMechanicGroups(IReadOnlyList<MechanicToggleTableEntry> entries)
            => entries.Any(static entry => entry.GroupId == MechanicIds.Essences)
                ? MechanicToggleGroupsWithEssences : MechanicToggleGroups;

        private static MechanicToggleTableEntry[] CreateEssenceHelperEntries(ClickItSettings settings) =>
        [
            new("essence-helper-exalt", "Exalt Monolith", settings.EssenceHelperExalt, MechanicIds.Essences, true,
                Tooltip: "Use an Exalted Orb when EssenceHelper says so. When this is off, those essences are left to you.\n\nTo never get this advice, turn on Corrupt only in EssenceHelper."),
            new("essence-helper-corrupt", "Vaal Monolith", settings.EssenceHelperCorrupt, MechanicIds.Essences, true,
                Tooltip: "Use a Vaal Orb when EssenceHelper says so. When this is off, those essences are left to you."),
            new("essence-helper-release", "Release Monster", settings.EssenceHelperRelease, MechanicIds.Essences, true,
                Tooltip: "Release the monster once EssenceHelper says no orb is worth using. When this is off, those essences are left to you.")
        ];

        public void Draw()
        {
            if (_pendingExpandedMechanicsRowId != null)
            {
                _settings.UiState.ExpandedMechanicsTableRowId = _pendingExpandedMechanicsRowId;
                _pendingExpandedMechanicsRowId = null;
            }
            UpdateEssenceHelperRows();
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
                ApplyPendingTransfer();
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
                MechanicsLayoutRow marker = new(sharedRowId!, IsMechanicGroup(sharedRowId!));
                if (marker.Id == MechanicIds.Essences && !marker.IsGroup)
                {
                    _sharedLayoutAnchorRowId = null;
                    var entry = entries.AsValueEnumerable().First(entry => entry.Id == marker.Id);
                    if (!ShouldRenderStandaloneEntry(entry, !anchorClick) && ShouldRenderStandaloneEntry(entry, anchorClick))
                        anchorClick = !anchorClick;
                }
                else
                    anchorClick = GetSharedLayoutAnchor(sharedRowId!, anchorClick);
                (clickLayout, dontClickLayout) = PlanSharedMechanicLayout(
                    GetMechanicsLayoutRows(entries, false, marker), GetMechanicsLayoutRows(entries, true, marker), anchorClick, marker);
            }
            else if (GetSharedFilterRowId() == null)
                _sharedLayoutAnchorRowId = null;

            _basicChestOutlineMin = default;
            _basicChestOutlineMax = default;
            _basicChestSeparators.Clear();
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
            ApplyPendingTransfer();

            if (sharedFilter && _basicChestOutlineMax.X > _basicChestOutlineMin.X && _basicChestOutlineMax.Y > _basicChestOutlineMin.Y)
            {
                ImGui.GetWindowDrawList().AddRect(_basicChestOutlineMin, _basicChestOutlineMax, ImGui.GetColorU32(ImGuiCol.TableBorderStrong));
                foreach (float y in _basicChestSeparators)
                    ImGui.GetWindowDrawList().AddLine(new NumericsVector2(_basicChestOutlineMin.X, y), new NumericsVector2(_basicChestOutlineMax.X, y), ImGui.GetColorU32(ImGuiCol.TableBorderStrong));
            }
        }

        private void UpdateEssenceHelperRows()
        {
            bool enabled = EssenceHelperBridge.IsEnabled(_settings);
            // The group can be expanded from either column. The plain row is in only one of them.
            if (_essenceHelperRows && !enabled && GetSharedFilterRowId() == MechanicIds.Essences)
                _settings.UiState.ExpandedMechanicsTableRowId = SettingsUiRenderHelpers.BuildExpandedRowKey(
                    _settings.ClickEssences.Value ? ClickMechanicsListId : DontClickMechanicsListId, MechanicIds.Essences);
            _essenceHelperRows = enabled;
        }

        private void ApplyPendingTransfer()
        {
            if (_pendingTransfer is not { } transfer)
                return;
            _pendingTransfer = null;
            if (transfer.IsGroup)
                ClickItSettings.SetMechanicGroupState(transfer.Id, GetVisibleEntries(), transfer.Enabled);
            else if (transfer.Id == MechanicIds.Items)
                MechanicSettingsVisibility.MoveVisibleItemCategories(_settings, transfer.Enabled, HostGame.IsPoE2);
            else if (transfer.Id == MechanicIds.Strongboxes)
                MechanicSettingsVisibility.MoveVisibleStrongboxTypes(_settings, transfer.Enabled, HostGame.IsPoE2);
            else
                _settings.ClickEssences.Value = transfer.Enabled;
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
            MechanicsListRenderProgress entryProgress = DrawStandaloneMechanicEntries(listId, entries, moveToClick, textColor, segment, rows);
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
            if (!ReferenceEquals(entries, _cachedEntries) || _visibleEntriesHaveEssenceHelperRows != _essenceHelperRows)
            {
                _cachedEntries = entries;
                _visibleEntriesHaveEssenceHelperRows = _essenceHelperRows;
                MechanicToggleTableEntry[] visible = entries.AsValueEnumerable().Where(static entry => MechanicSettingsVisibility.IsVisible(entry, MechanicSettingsVisibility.IsPoE2)).ToArray();
                _visibleEntries = _essenceHelperRows
                    ? [.. visible.Where(static entry => entry.Id != MechanicIds.Essences), .. CreateEssenceHelperEntries(_settings)]
                    : visible;
            }
            return _visibleEntries!;
        }

        private MechanicsListRenderProgress DrawStandaloneMechanicEntries(
            string listId,
            IReadOnlyList<MechanicToggleTableEntry> entries,
            bool moveToClick,
            Vector4 textColor,
            int segment,
            HashSet<MechanicsLayoutRow>? rows = null)
        {
            bool hasEntries = false;

            foreach (MechanicToggleTableEntry entry in entries)
            {
                if (!string.IsNullOrEmpty(entry.GroupId))
                    continue;
                if (rows is not null && !rows.Contains(new MechanicsLayoutRow(entry.Id, false)))
                    continue;
                var (show, canTransfer) = SettingsUiRenderHelpers.GetExpandableTransferRowState(
                    ShouldRenderStandaloneEntry(entry, moveToClick), segment == 2);
                if (!show)
                    continue;

                hasEntries = true;
                if (TryDrawMechanicEntryWithSubmenu(listId, entry, moveToClick, textColor, canTransfer))
                    continue;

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

            foreach (MechanicToggleGroupEntry group in GetMechanicGroups(entries))
            {
                if (rows is not null && !rows.Contains(new MechanicsLayoutRow(group.Id, true)))
                    continue;
                var (show, canTransfer) = SettingsUiRenderHelpers.GetExpandableTransferRowState(
                    ClickItSettings.ShouldRenderMechanicGroup(group, entries, moveToClick, _settings.UiState.MechanicsSearchFilter), segment == 2);
                if (!show)
                    continue;

                hasEntries = true;
                SettingsUiRenderHelpers.ExpandableTransferRowState rowState = DrawMechanicGroupRow(listId, group, moveToClick, textColor, canTransfer);
                if (rowState.ArrowClicked)
                {
                    bool wasExpanded = IsExpandedMechanicTableRow(listId, group.Id);
                    _pendingTransfer = (group.Id, moveToClick, IsGroup: true);
                    if (wasExpanded)
                        _pendingExpandedMechanicsRowId = SettingsUiRenderHelpers.BuildExpandedRowKey(
                            moveToClick ? ClickMechanicsListId : DontClickMechanicsListId, group.Id);
                    else
                        _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                    continue;
                }

                if (rowState.RowClicked)
                    ToggleExpandedMechanicTableRow(listId, group.Id);

                if (segment == 0 && group.Id == "altars" && _settings.UiState.MechanicsAltarWeightTablesExpanded
                    && IsExpandedMechanicTableRow(listId, group.Id))
                {
                    ImGui.Indent();
                    _embeddedSettingsPanelRenderer.DrawMechanicGroupExtraSettings(group.Id);
                    ImGui.Unindent();
                }
            }

            return new MechanicsListRenderProgress(hasEntries, ShouldStopRendering: false);
        }

        private List<MechanicsLayoutRow> GetMechanicsLayoutRows(IReadOnlyList<MechanicToggleTableEntry> entries, bool moveToClick, MechanicsLayoutRow marker)
        {
            List<MechanicsLayoutRow> rows = [];
            foreach (MechanicToggleTableEntry entry in entries)
                if (string.IsNullOrEmpty(entry.GroupId) && (new MechanicsLayoutRow(entry.Id, false) == marker || ShouldRenderStandaloneEntry(entry, moveToClick)))
                    rows.Add(new MechanicsLayoutRow(entry.Id, false));

            foreach (MechanicToggleGroupEntry group in GetMechanicGroups(entries))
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

        internal bool GetSharedLayoutAnchor(string rowId, bool currentClickColumn)
        {
            if (!string.Equals(_sharedLayoutAnchorRowId, rowId, StringComparison.Ordinal))
            {
                _sharedLayoutAnchorRowId = rowId;
                _sharedLayoutAnchorClick = currentClickColumn;
            }
            return _sharedLayoutAnchorClick;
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

        private bool TryDrawMechanicEntryWithSubmenu(string listId, MechanicToggleTableEntry entry, bool moveToClick, Vector4 textColor, bool canTransfer)
        {
            if (!HasMechanicEntrySubmenu(entry.Id))
                return false;

            SettingsUiRenderHelpers.ExpandableTransferRowState rowState = DrawMechanicEntryRow(listId, entry, moveToClick, textColor, canTransfer);
            if (rowState.ArrowClicked)
            {
                bool wasExpanded = IsExpandedMechanicTableRow(listId, entry.Id);
                _pendingTransfer = (entry.Id, moveToClick, IsGroup: false);
                if (wasExpanded)
                    _pendingExpandedMechanicsRowId = SettingsUiRenderHelpers.BuildExpandedRowKey(
                        moveToClick ? ClickMechanicsListId : DontClickMechanicsListId, entry.Id);
                else
                    _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                return true;
            }

            if (rowState.RowClicked)
                ToggleExpandedMechanicTableRow(listId, entry.Id);


            return true;
        }

        private SettingsUiRenderHelpers.ExpandableTransferRowState DrawMechanicEntryRow(string listId, MechanicToggleTableEntry entry, bool moveToClick, Vector4 textColor, bool canTransfer)
        {
            string label = $"{entry.DisplayName} [v]##{listId}_{entry.Id}";
            return SettingsUiRenderHelpers.DrawExpandableTransferListRow(
                $"Move_{listId}_{entry.Id}",
                label,
                IsExpandedMechanicTableRow(listId, entry.Id),
                moveToClick,
                textColor,
                canTransfer: canTransfer);
        }

        private SettingsUiRenderHelpers.ExpandableTransferRowState DrawMechanicGroupRow(string listId, MechanicToggleGroupEntry group, bool moveToClick, Vector4 textColor, bool canTransfer)
        {
            string label = $"{group.DisplayName} [v]##{listId}_{group.Id}";
            return SettingsUiRenderHelpers.DrawExpandableTransferListRow(
                $"MoveGroup_{listId}_{group.Id}",
                label,
                IsExpandedMechanicTableRow(listId, group.Id),
                moveToClick,
                textColor,
                canTransfer: canTransfer);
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

        private string? GetSharedFilterRowId()
        {
            string expandedKey = _settings.UiState.ExpandedMechanicsTableRowId;
            int separator = expandedKey.IndexOf(':');
            if (separator < 0)
                return null;
            string rowId = expandedKey[(separator + 1)..];
            return IsSharedExpandedRow(rowId) ? rowId : null;
        }

        private bool IsMechanicGroup(string rowId)
            => GetMechanicGroups(GetVisibleEntries()).AsValueEnumerable().Any(group => group.Id == rowId);

        internal static bool IsSharedFilterVisible(IReadOnlyList<MechanicToggleTableEntry> entries, string rowId, string filter)
        {
            MechanicToggleGroupEntry? group = GetMechanicGroups(entries).AsValueEnumerable().FirstOrDefault(item => item.Id == rowId);
            if (group is not null)
                return ClickItSettings.ShouldRenderMechanicGroup(group, entries, false, filter)
                    || ClickItSettings.ShouldRenderMechanicGroup(group, entries, true, filter);

            MechanicToggleTableEntry? entry = entries.FirstOrDefault(item => item.Id == rowId && string.IsNullOrEmpty(item.GroupId));
            return entry is not null && (ClickItSettings.ShouldRenderMechanicEntry(entry, false, filter)
                || ClickItSettings.ShouldRenderMechanicEntry(entry, true, filter));
        }

        private void DrawSharedPriceThreshold(bool essence, int column)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(1);
            float right = ImGui.GetWindowDrawList().GetClipRectMax().X;
            if (!ImGui.TableSetColumnIndex(column))
                return;

            var drawList = ImGui.GetWindowDrawList();
            NumericsVector2 max = drawList.GetClipRectMax();
            max.X = SystemMath.Max(max.X, right);
            // This row has one editor and no right-column content. Allow its controls to span both cells.
            ImGui.PushClipRect(drawList.GetClipRectMin(), max, false);
            ImGui.Indent();
            try
            {
                if (essence)
                    _embeddedSettingsPanelRenderer.DrawEssencePriceThreshold();
                else
                    _embeddedSettingsPanelRenderer.DrawItemPriceThreshold();
            }
            finally
            {
                ImGui.Unindent();
                ImGui.PopClipRect();
            }
        }

        private void DrawSharedFilterTable(string rowId)
        {
            if (IsMechanicGroup(rowId))
            {
                DrawMechanicActionTable(rowId);
                return;
            }

            HashSet<MechanicsLayoutRow> row = [new MechanicsLayoutRow(rowId, false)];
            ImGui.TableNextRow();
            if (ImGui.TableSetColumnIndex(0))
                DrawMechanicsTableList(ClickMechanicsListId, false, SettingsUiPalette.WhitelistTextColor, 2, row);
            if (ImGui.TableSetColumnIndex(1))
                DrawMechanicsTableList(DontClickMechanicsListId, true, SettingsUiPalette.BlacklistTextColor, 2, row);

            bool essence = rowId == MechanicIds.Essences;
            int column = essence && !_settings.ClickEssences.Value ? 1 : 0;
            if (essence || rowId == MechanicIds.Items)
                DrawSharedPriceThreshold(essence, column);

            ImGui.TableNextRow();
            if (essence)
            {
                if (ImGui.TableSetColumnIndex(column))
                    _embeddedSettingsPanelRenderer.DrawMechanicEntrySubmenu(rowId);
                return;
            }

            if (ImGui.TableSetColumnIndex(0))
            {
                ImGui.Indent();
                _embeddedSettingsPanelRenderer.DrawSharedFilterControls(rowId);
                ImGui.Unindent();
            }

            if (rowId == MechanicIds.Items)
            {
                (_basicChestOutlineMin, _basicChestOutlineMax) = _embeddedSettingsPanelRenderer.DrawSharedItemRows();
                return;
            }

            _embeddedSettingsPanelRenderer.PrepareSharedStrongboxColumns();
            bool firstSection = true;
            foreach (string section in _embeddedSettingsPanelRenderer.GetStrongboxSections())
            {
                ImGui.TableNextRow();
                if (firstSection)
                    (_basicChestOutlineMin, _basicChestOutlineMax.X) = SettingsUiRenderHelpers.GetInsetTransferRowBounds();
                bool drawLeftHeader = ImGui.TableSetColumnIndex(0);
                if (!firstSection)
                    _basicChestSeparators.Add(ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y);
                if (drawLeftHeader)
                    DrawBasicChestSectionHeader(section, false);
                if (ImGui.TableSetColumnIndex(1))
                    DrawBasicChestSectionHeader(section, true);
                firstSection = false;
                _embeddedSettingsPanelRenderer.DrawStrongboxSection(section);
            }
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            _basicChestOutlineMax.Y = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y;
        }

        private void DrawMechanicActionTable(string groupId)
        {
            IReadOnlyList<MechanicToggleTableEntry> entries = GetVisibleEntries();
            var group = GetMechanicGroups(entries).AsValueEnumerable().First(entry => entry.Id == groupId);
            List<MechanicToggleTableEntry> groupEntries = CollectMechanicGroupEntries(entries, groupId);
            bool basic = groupId == "basic-chests";
            bool league = groupId == "league-chests";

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
                if (groupId == MechanicIds.Essences)
                    _embeddedSettingsPanelRenderer.DrawEssenceHelperSettings();
                if (basic)
                    DrawChestFilterControls(groupId, ref _settings.UiState.BasicChestSearchFilter);
                else if (league)
                    DrawChestFilterControls(groupId, ref _settings.UiState.LeagueChestSearchFilter);
                else if (SettingsUiRenderHelpers.DrawResetDefaultsButton($"Reset Defaults##{groupId}Reset"))
                    MechanicSettingsVisibility.ResetVisibleMechanicGroup(entries, groupId, HostGame.IsPoE2);
                ImGui.Unindent();
            }

            string filter = _settings.UiState.MechanicsSearchFilter;
            string chestFilter = basic ? _settings.UiState.BasicChestSearchFilter : _settings.UiState.LeagueChestSearchFilter;
            var sections = basic || league
                ? BuildChestSections(groupEntries, basic ? "Other Basic Chests" : "Other League Mechanic Chests", group.DisplayName, filter, chestFilter)
                : BuildMechanicActionSections(group, groupEntries, filter);

            bool firstSection = true;
            foreach (var section in sections)
            {
                // Capture both sides before drawing either column so a transferred entry appears once per frame.
                (MechanicToggleTableEntry[] click, MechanicToggleTableEntry[] dontClick) = SplitChestSectionEntries(section.Entries);
                var child = GetDependentAction(_settings, groupId, section.Entries);
                bool childEnabled = child?.Node.Value == true;
                ImGui.TableNextRow();
                if (firstSection)
                    (_basicChestOutlineMin, _basicChestOutlineMax.X) = SettingsUiRenderHelpers.GetInsetTransferRowBounds();
                if (section.Name.Length > 0)
                {
                    bool drawLeftHeader = ImGui.TableSetColumnIndex(0);
                    if (!firstSection)
                        _basicChestSeparators.Add(ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y);
                    if (drawLeftHeader)
                        DrawBasicChestSectionHeader(section.Name, false);
                    if (ImGui.TableSetColumnIndex(1))
                        DrawBasicChestSectionHeader(section.Name, true);
                    ImGui.TableNextRow();
                }

                if (ImGui.TableSetColumnIndex(0))
                {
                    ImGui.Indent();
                    DrawActionTransferColumn(groupId, click, false);
                    DrawDependentAction(groupId, child, childEnabled, false);
                    if (groupId == "heist")
                        _embeddedSettingsPanelRenderer.DrawMechanicSubgroupExtraSettings(groupId, section.Name);
                    if (groupId == "harvest" && click.AsValueEnumerable().Any(entry => entry.Id == MechanicIds.Harvest))
                        _embeddedSettingsPanelRenderer.DrawMechanicEntrySubmenu(groupId);
                    ImGui.Unindent();
                }
                if (ImGui.TableSetColumnIndex(1))
                {
                    DrawActionTransferColumn(groupId, dontClick, true);
                    DrawDependentAction(groupId, child, childEnabled, true);
                }
                firstSection = false;
            }

            if (HostGame.IsPoE2 && groupId == "simulacrum")
            {
                (string Name, string Tooltip)[] choices =
                [
                    ("Apex Predators", "Adds an extra boss to all remaining waves. Generally the best choice for loot, but more difficult than Pure Emotions. Choose it if your build can handle the additional bosses."),
                    ("Pure Emotions", "Adds extra monster packs to all remaining waves. Generally the best overall choice, providing more loot with a relatively small increase in difficulty."),
                    ("Escalating Threats", "Adds an area modifier to all remaining waves. It can provide good loot, but can be extremely dangerous and is generally the least desirable choice.")
                ];
                int selected = _settings.SimulacrumEscalationChoice.Value;
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                    DrawBasicChestSectionHeader("Escalation Choice", false);
                if (ImGui.TableSetColumnIndex(1))
                    DrawBasicChestSectionHeader("Escalation Choice", true);
                for (int i = 0; i < choices.Length; i++)
                {
                    int choice = i + 1;
                    bool enabled = selected == choice;
                    ImGui.TableNextRow();
                    if (ImGui.TableSetColumnIndex(enabled ? 0 : 1))
                    {
                        if (enabled)
                            ImGui.Indent();
                        if (SettingsUiRenderHelpers.DrawTransferListRow("SimulacrumEscalation", choice.ToString(), choices[i].Name, !enabled,
                            enabled ? SettingsUiPalette.WhitelistTextColor : SettingsUiPalette.BlacklistTextColor,
                            tooltip: choices[i].Tooltip,
                            rightInset: enabled ? 0f : ImGui.GetStyle().IndentSpacing))
                            _settings.SimulacrumEscalationChoice.Value = enabled ? 0 : choice;
                        if (enabled)
                            ImGui.Unindent();
                    }
                }
            }

            ImGui.TableNextRow();
            bool drawSettings = ImGui.TableSetColumnIndex(0);
            _basicChestOutlineMax.Y = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().CellPadding.Y;
            if (drawSettings)
            {
                ImGui.Indent();
                _embeddedSettingsPanelRenderer.DrawMechanicGroupExtraSettings(groupId);
                if (HostGame.IsPoE2 && groupId == "ritual-altars")
                {
                    PricingPreferences preferences = _settings.Pricing;
                    bool showPrices = preferences.RitualShowPriceOverlay;
                    if (ImGui.Checkbox("Show Price Overlay##Ritual", ref showPrices))
                        preferences = preferences with { RitualShowPriceOverlay = showPrices };
                    if (showPrices)
                    {
                        ImGui.Indent();
                        preferences = preferences with
                        {
                            RitualGoodValue = PricingThresholdEditor.DrawGoodValue("Good Item Value",
                            preferences.RitualGoodValue, _settings.UiState.RitualGoodValueEdit,
                            "Items below this value remain red to orange. More valuable items progress towards green.\nSelecting Chaos or Exalted also sets the display currency for prices below 1 Divine.")
                        };
                        ImGui.Unindent();
                    }
                    bool deferAllTribute = preferences.RitualDeferAllTributeToKing;
                    if (ImGui.Checkbox("Defer All Tribute to the King##Ritual", ref deferAllTribute))
                        preferences = preferences with { RitualDeferAllTributeToKing = deferAllTribute };
                    SettingsUiRenderHelpers.DrawInlineTooltip("Offer all Tribute once the altars are complete. This skips buying, deferring, and rerolling Favours.");
                    if (!deferAllTribute)
                    {
                        ImGui.Indent();
                        var (deferAndBuy, deferAndBuyEnabled) = PricingThresholdEditor.DrawRitualThreshold("Defer & Buy Items Worth More than",
                            preferences.RitualDeferAndBuy, preferences.RitualDeferAndBuy.Enabled, _settings.UiState.RitualDeferAndBuyEdit,
                            "Hold the click key in Favours after completing all altars.\nOnly favours with a confirmed market price above this value qualify.\nBuy when Tribute covers the purchase and the other qualifying rewards.\nWith an affordable reroll available, defer favours above the Tribute cutoff below.");
                        if (deferAndBuy.Enabled != deferAndBuyEnabled)
                            deferAndBuy = deferAndBuy with { Enabled = deferAndBuyEnabled };
                        preferences = preferences with { RitualDeferAndBuy = deferAndBuy };
                        ImGui.BeginDisabled(!preferences.RitualDeferAndBuy.Enabled);
                        bool ignoreUnpricedItems = preferences.RitualIgnoreItemsWithoutPriceData;
                        if (ImGui.Checkbox("Ignore Items that have no Pricing Data##Ritual", ref ignoreUnpricedItems))
                            preferences = preferences with { RitualIgnoreItemsWithoutPriceData = ignoreUnpricedItems };
                        SettingsUiRenderHelpers.DrawInlineTooltip("Some items, especially those added in a new patch, may have no price on any source.\nSkipping them is recommended to keep Ritual automation running.\nTurn this off to pause and check the price yourself before rerolling.");
                        bool onlyOmens = preferences.RitualOnlyBuyOmens;
                        if (ImGui.Checkbox("Only Buy Omens##Ritual", ref onlyOmens))
                            preferences = preferences with { RitualOnlyBuyOmens = onlyOmens };
                        SettingsUiRenderHelpers.DrawInlineTooltip("Only buy or defer Omens. Pause for manual review when a Unique exceeds the Defer & Buy value.");
                        bool reroll = preferences.RitualRerollAfterProcessing;
                        if (ImGui.Checkbox("Reroll after Deferring and Buying##Ritual", ref reroll))
                            preferences = preferences with { RitualRerollAfterProcessing = reroll };
                        SettingsUiRenderHelpers.DrawInlineTooltip("Reroll after qualifying favours have been bought or deferred,\nwhile rerolls remain and the current reroll is affordable.");
                        ImGui.BeginDisabled(!reroll);
                        int purchaseLimit = preferences.RitualPurchaseLimit;
                        ImGui.AlignTextToFramePadding();
                        ImGui.TextUnformatted("Defer Items Costing More than");
                        ImGui.SameLine();
                        ImGui.SetNextItemWidth(120f);
                        if (ImGui.SliderInt("##RitualPurchaseLimit", ref purchaseLimit, PricingPreferences.MinimumRitualPurchaseLimit,
                                PricingPreferences.MaximumRitualPurchaseLimit, "%d Tribute"))
                            preferences = preferences with { RitualPurchaseLimit = purchaseLimit };
                        SettingsUiRenderHelpers.DrawInlineTooltip("Defer qualifying favours costing more than this amount.\nApplies only when rerolling is enabled and you can afford a remaining reroll.\nFavours at or below this amount are still eligible to buy.");
                        ImGui.EndDisabled();
                        bool offerTribute = preferences.RitualOfferLeftoverTribute;
                        if (ImGui.Checkbox("Offer Leftover Tribute to the King##Ritual", ref offerTribute))
                            preferences = preferences with { RitualOfferLeftoverTribute = offerTribute };
                        SettingsUiRenderHelpers.DrawInlineTooltip("Offer leftover Tribute after buying and deferring.\nWith rerolling enabled, wait until rerolls run out or become unaffordable.");
                        ImGui.EndDisabled();
                        ImGui.Unindent();
                    }
                    ImGui.BeginDisabled(!preferences.RitualAutomationEnabled);
                    var (reviewValue, pauseForHighValue) = PricingThresholdEditor.DrawRitualThreshold("Pause for Items Worth at Least",
                        preferences.RitualReviewValue, preferences.RitualPauseForHighValueItems, _settings.UiState.RitualReviewValueEdit,
                        "Pause for manual review when a favour reaches this value.\nMageblood, Temporalis, Mirror of Kalandra and Headhunter always pause automation.",
                        PricingPreferences.MaximumRitualReviewValue);
                    preferences = preferences with { RitualReviewValue = reviewValue, RitualPauseForHighValueItems = pauseForHighValue };
                    bool closeFavours = preferences.RitualCloseFavoursAfterProcessing;
                    if (ImGui.Checkbox("Close Favours Window after Completing Automation##Ritual", ref closeFavours))
                        preferences = preferences with { RitualCloseFavoursAfterProcessing = closeFavours };
                    SettingsUiRenderHelpers.DrawInlineTooltip("Close Favours after automation finishes, including any enabled rerolls\nand leftover Tribute offering the game allows.");
                    if (closeFavours)
                    {
                        ImGui.Indent();
                        bool showCurrency = preferences.RitualShowCurrencyMade;
                        if (ImGui.Checkbox("Show Currency Made from Ritual after Closing the Window##Ritual", ref showCurrency))
                            preferences = preferences with { RitualShowCurrencyMade = showCurrency };
                        if (_settings.ClickRitualCompleted.Value)
                        {
                            bool skip = preferences.RitualSkipCompletedAltarsAfterClosing;
                            if (ImGui.Checkbox("Don't Click Completed Altars after Closing the Favours Window##Ritual", ref skip))
                                preferences = preferences with { RitualSkipCompletedAltarsAfterClosing = skip };
                            SettingsUiRenderHelpers.DrawInlineTooltip("After automation closes Favours, skip completed altars in this area until you leave.");
                        }
                        ImGui.Unindent();
                    }
                    int delay = preferences.RitualActionDelayMs;
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted("Delay after Each Ritual Action");
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(120f);
                    if (ImGui.SliderInt("##RitualActionDelay", ref delay, 0, PricingPreferences.MaximumRitualDelayMs, "%d ms"))
                        preferences = preferences with { RitualActionDelayMs = delay };
                    SettingsUiRenderHelpers.DrawInlineTooltip("Minimum time between successful automated clicks in the Favours window.");
                    ImGui.EndDisabled();
                    if (preferences != _settings.Pricing)
                        _settings.Pricing = preferences;
                }
                if (HostGame.IsPoE2 && groupId == "expedition")
                {
                    bool showPrices = _settings.Pricing.ExpeditionShowPriceOverlay;
                    if (ImGui.Checkbox("Show Price Overlay##Expedition", ref showPrices))
                        _settings.Pricing = _settings.Pricing with { ExpeditionShowPriceOverlay = showPrices };
                    if (showPrices)
                    {
                        ImGui.Indent();
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Expedition UI##ExpeditionPrice", _settings.ExpeditionPriceInWindow,
                            "Show prices beside reward rows and outline the highest-priced row in the Expedition window.");
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Minimap##ExpeditionPrice", _settings.ExpeditionPriceOnMinimap,
                            "Show the best reward's price below each remnant icon on the minimap and full map.");
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Remnants##ExpeditionPrice", _settings.ExpeditionPriceOnRemnants,
                            "Show the best reward and its price beneath each remnant in the world.");
                        ImGui.Unindent();
                    }
                    bool planRoute = _settings.Pricing.ExpeditionPlanValuableRoute;
                    if (showPrices || planRoute)
                    {
                        ImGui.Indent();
                        PricingPreferences preferences = _settings.Pricing;
                        PricingThresholdSettings good = PricingThresholdEditor.DrawGoodValue("Good Remnant Value",
                            preferences.ExpeditionGoodValue, _settings.UiState.ExpeditionGoodValueEdit);
                        if (good != preferences.ExpeditionGoodValue)
                            _settings.Pricing = preferences with { ExpeditionGoodValue = good };
                        ImGui.Unindent();
                    }
                    if (ImGui.Checkbox("Plan Route through Valuable Remnants##Expedition", ref planRoute))
                        _settings.Pricing = _settings.Pricing with { ExpeditionPlanValuableRoute = planRoute };
                    SettingsUiRenderHelpers.DrawInlineTooltip("Show a proposed route through discovered remnants meeting Good Remnant Value.\n\nThis route prioritises a path through the most valuable remnants, aiming for the highest total value while minimizing travel distance.");
                    if (_settings.ClickExpeditionRemnants.Value)
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Pathfind to Remnants##Expedition", _settings.ClickExpeditionPathfindToRemnants,
                            "While holding the click key, walk to standalone remnants and valuable remnants covered by placed explosives when they cannot be reached directly.");
                    if (planRoute)
                    {
                        ImGui.Indent();
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Show Explosive Overlay##Expedition", _settings.ExpeditionShowExplosiveOverlay,
                            "Show planned explosive placements on the selected surfaces.");
                        if (_settings.ExpeditionShowExplosiveOverlay.Value)
                        {
                            ImGui.Indent();
                            SettingsUiRenderHelpers.DrawToggleNodeControl("World##ExpeditionExplosives", _settings.ExpeditionExplosivesInWorld,
                                "Show the planned explosive circles, connecting lines, and placement numbers in the world.");
                            SettingsUiRenderHelpers.DrawToggleNodeControl("Minimap##ExpeditionExplosives", _settings.ExpeditionExplosivesOnMinimap,
                                "Show the planned explosive circles, connecting lines, and placement numbers on the minimap and full map.");
                            ImGui.Unindent();
                        }
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Place Explosives##Expedition", _settings.ClickExpeditionPlaceExplosives,
                            "While holding the click key, place the planned explosives after the game confirms each landing is valid.");
#if CLICKIT_POE2
                        if (_settings.ClickExpeditionPlaceExplosives.Value || _settings.ClickExpeditionDetonator.Value)
                        {
                            ImGui.Indent();
                            SettingsUiRenderHelpers.DrawHotkeyNodeControl(_settings.ExpeditionPlacementKey, "Explosive Placement Key##Expedition",
                                "Must match the game's Toggle Explosive Placement key. ClickIt uses it to enter and leave placement mode.");
                            ImGui.Unindent();
                        }
#endif
                        SettingsUiRenderHelpers.DrawToggleNodeControl("Pathfind to and Click the Detonator##Expedition", _settings.ClickExpeditionDetonator,
                            "Return to and click the detonator while holding the click key after the planned blasts and covered valuable rewards are confirmed. Unused explosives can remain.");
                        ImGui.Unindent();
                    }
                }
                if (groupId is "simulacrum" or "blight")
                    _embeddedSettingsPanelRenderer.DrawMechanicEntrySubmenu(groupId);
                ImGui.Unindent();
            }

            string anchor = _settings.UiState.ExpandedMechanicsTableRowId.StartsWith(ClickMechanicsListId + ":", StringComparison.Ordinal)
                ? ClickMechanicsListId : DontClickMechanicsListId;
            if (_pendingExpandedMechanicsRowId == null)
                QueueExpandedGroupMoveIfNeeded(anchor, group, entries);
        }

        internal static (string Name, MechanicToggleTableEntry[] Entries)[] BuildMechanicActionSections(
            MechanicToggleGroupEntry group, List<MechanicToggleTableEntry> entries, string filter)
        {
            bool Matches(MechanicToggleTableEntry entry)
                => SettingsUiRenderHelpers.MatchesSearch(filter, group.DisplayName, entry.DisplayName, entry.Subgroup);

            List<(string Name, MechanicToggleTableEntry[] Entries)> sections = [];
            foreach (string name in GetOrderedSubgroupNames(entries))
            {
                var actions = GetSubgroupEntries(entries, name).AsValueEnumerable().Where(Matches).ToArray();
                if (actions.Length > 0)
                    sections.Add((name, actions));
            }

            if (group.Id == "harvest")
            {
                var trees = entries.AsValueEnumerable().Where(entry => entry.Id == MechanicIds.Harvest && Matches(entry)).ToArray();
                if (trees.Length > 0)
                    sections.Add((string.Empty, trees));
                var other = entries.AsValueEnumerable().Where(entry => entry.Id != MechanicIds.Harvest
                    && string.IsNullOrWhiteSpace(entry.Subgroup) && Matches(entry)).ToArray();
                if (other.Length > 0)
                    sections.Add((string.Empty, other));
            }
            else
            {
                var actions = entries.AsValueEnumerable().Where(entry => string.IsNullOrWhiteSpace(entry.Subgroup) && Matches(entry)).ToArray();
                if (actions.Length > 0)
                    sections.Add((string.Empty, actions));
            }
            return [.. sections];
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

        private static void DrawBasicChestSectionHeader(string name, bool rightColumn)
        {
            float inset = ImGui.GetStyle().IndentSpacing;
            if (!rightColumn)
                ImGui.Indent(inset);

            NumericsVector2 position = ImGui.GetCursorScreenPos();
            NumericsVector2 padding = ImGui.GetStyle().CellPadding;
            NumericsVector2 start = new(position.X - padding.X, position.Y - padding.Y);
            NumericsVector2 end = new(position.X + ImGui.GetContentRegionAvail().X - (rightColumn ? inset : 0f) + padding.X,
                position.Y + ImGui.GetTextLineHeight() + padding.Y);
            ImGui.GetWindowDrawList().AddRectFilled(start, end, ImGui.GetColorU32(new Vector4(0.17f, 0.17f, 0.17f, 1f)));
            if (!rightColumn)
            {
                ImGui.TextUnformatted(name);
                ImGui.Unindent(inset);
            }
        }

        private void DrawActionTransferColumn(string groupId, IReadOnlyList<MechanicToggleTableEntry> entries, bool moveToClick)
        {
            string listId = $"{groupId}_{(moveToClick ? DontClickMechanicsListId : ClickMechanicsListId)}";
            foreach (MechanicToggleTableEntry entry in entries)
            {
                if (SettingsUiRenderHelpers.DrawTransferListRow(listId, entry.Id, entry.DisplayName, moveToClick,
                    moveToClick ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor, entry.Tooltip,
                    moveToClick ? ImGui.GetStyle().IndentSpacing : 0f,
                    HostGame.IsPoE2 && entry.Id == MechanicIds.ExpeditionRemnants ? _settings.ExpeditionRemnantsGoodValueOnly : null,
                    "Only click or pathfind to remnants whose best reward exceeds Good Remnant Value. Unpriced rewards and missing exchange rates are skipped."))
                    entry.Node.Value = moveToClick;
                if (!moveToClick && HostGame.IsPoE2 && entry.Id == MechanicIds.UltimatumInitialOverlay && entry.Node.Value)
                {
                    ImGui.Indent();
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                        "Don't Click if there are Reward-Dependent Wagers##UltimatumProtectRewards",
                        _settings.ProtectUltimatumRewardsFromWagers,
                        "Do not select any modifier if Wager of Rarity, Rerolling, the Present, or the Future is offered. These wagers depend on previous choices or pending rewards.");
                    ImGui.Unindent();
                }
            }
        }

        internal sealed record DependentAction(string Id, string Label, ToggleNode Node, bool Available, string Tooltip);

        internal static DependentAction? GetDependentAction(ClickItSettings settings, string groupId, IReadOnlyList<MechanicToggleTableEntry> entries)
        {
            if (groupId == MechanicIds.SummoningCircles && settings.ClickSummoningCircles.Value
                && entries.Any(entry => entry.Id == MechanicIds.SummoningCircles))
                return new("summoning-circle-runes", "Runes", settings.ClickSummoningCircleRunes, true,
                    "Click runes that modify Summoning Circles, such as granting an additional use.");
            if (groupId == "expedition" && settings.ClickExpeditionRemnants.Value
                && entries.Any(entry => entry.Id == MechanicIds.ExpeditionRemnants))
                return new("expedition-most-valuable-remnant-option", "Most Valuable Remnant Option",
                    settings.ClickExpeditionMostValuableRemnantOption, true,
                    "Select the highest-priced option in an open remnant window while the click key is held, even with Show Price Overlay off. This includes windows opened by explosives.");
            if (groupId == MechanicIds.Fates && settings.ClickFates.Value
                && entries.Any(entry => entry.Id == MechanicIds.Fates))
                return new("fates-recommendations", "Choose AutoAugury Recommendations", settings.ClickRecommendedFates,
                    settings.TransientState.RuntimeCache.AutoAuguryPluginAvailable,
                    "Follow AutoAugury's recommended Fates while the click key is active. Requires AutoAugury to be enabled and running.");
            return null;
        }

        private void DrawDependentAction(string groupId, DependentAction? child, bool enabled, bool moveToClick)
        {
            if (child == null || enabled == moveToClick)
                return;
            ImGui.Indent();
            ImGui.BeginDisabled(!child.Available);
            if (SettingsUiRenderHelpers.DrawTransferListRow($"{groupId}_{(moveToClick ? DontClickMechanicsListId : ClickMechanicsListId)}",
                child.Id, child.Label, moveToClick,
                moveToClick ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor, child.Tooltip,
                moveToClick ? ImGui.GetStyle().IndentSpacing : 0f))
                child.Node.Value = moveToClick;
            ImGui.EndDisabled();
            if (!child.Available)
                ImGui.TextDisabled("Requires AutoAugury to be enabled and running. You can download it via PluginUpdater.");
            ImGui.Unindent();
        }

        private static List<MechanicToggleTableEntry> CollectMechanicGroupEntries(
            IReadOnlyList<MechanicToggleTableEntry> entries,
            string groupId)
        {
            List<MechanicToggleTableEntry> groupedEntries = [];

            for (int i = 0; i < entries.Count; i++)
            {
                MechanicToggleTableEntry entry = entries[i];
                if (!string.Equals(entry.GroupId, groupId, StringComparison.OrdinalIgnoreCase))
                    continue;

                groupedEntries.Add(entry);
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

        private void ResetMechanicsTableDefaults()
        {
            foreach (MechanicToggleTableEntry entry in GetVisibleEntries())
                entry.Node.Value = entry.DefaultEnabled;
            if (HostGame.IsPoE2)
                _settings.SimulacrumEscalationChoice.Value = 2;
        }

        private static bool HasMechanicEntrySubmenu(string entryId)
            => string.Equals(entryId, MechanicIds.Items, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entryId, MechanicIds.Essences, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entryId, MechanicIds.Strongboxes, StringComparison.OrdinalIgnoreCase);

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
            if (rowId != MechanicIds.Essences || _essenceHelperRows)
                return (0.5f, 0.5f);

            if (string.Equals(listId, ClickMechanicsListId, StringComparison.Ordinal))
                return (ExpandedColumnWeight, CollapsedColumnWeight);

            if (string.Equals(listId, DontClickMechanicsListId, StringComparison.Ordinal))
                return (CollapsedColumnWeight, ExpandedColumnWeight);

            return (0.5f, 0.5f);
        }

        private bool IsExpandedMechanicTableRow(string listId, string rowId)
            => string.Equals(_settings.UiState.ExpandedMechanicsTableRowId, SettingsUiRenderHelpers.BuildExpandedRowKey(listId, rowId), StringComparison.Ordinal)
                || (IsSharedExpandedRow(rowId) && _settings.UiState.ExpandedMechanicsTableRowId.EndsWith(":" + rowId, StringComparison.Ordinal));

        private bool IsSharedExpandedRow(string rowId)
            => HasMechanicEntrySubmenu(rowId) || IsMechanicGroup(rowId);

        private void ToggleExpandedMechanicTableRow(string listId, string rowId)
        {
            if (IsSharedExpandedRow(rowId) && IsExpandedMechanicTableRow(listId, rowId))
            {
                _settings.UiState.ExpandedMechanicsTableRowId = string.Empty;
                _sharedLayoutAnchorRowId = null;
                return;
            }
            _settings.UiState.ExpandedMechanicsTableRowId = SettingsUiRenderHelpers.ToggleExpandedRowKey(_settings.UiState.ExpandedMechanicsTableRowId, listId, rowId);
        }

    }
}
