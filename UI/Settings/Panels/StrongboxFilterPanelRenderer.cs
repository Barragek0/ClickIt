namespace ClickIt.UI.Settings.Panels
{
    internal sealed class StrongboxFilterPanelRenderer(ClickItSettings settings)
    {
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string> s_getId = static entry => entry.Id;
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string> s_getDisplayName = static entry => entry.GetDisplayName(HostGame.IsPoE2);
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string, bool> s_matchesSearch = static (entry, filter) => MatchesStrongboxSearch(entry, filter);
        internal static readonly ClickItSettings.StrongboxFilterEntry[] VisibleEntries =
            ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Where(static entry => MechanicSettingsVisibility.IsStrongboxTypeVisible(entry.Id, HostGame.IsPoE2)).ToArray();

        private readonly ClickItSettings _settings = settings;
        private HashSet<string> _sharedClick = new(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _sharedDontClick = new(StringComparer.OrdinalIgnoreCase);

        public void DrawPanel()
        {
            DrawControls();
            (HashSet<string> click, HashSet<string> dontClick) = GetStrongboxSelectionSnapshot();
            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "StrongboxFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawStrongboxFilterList("Click##Strongbox", click, dontClick, moveToClick: false, textColor: SettingsUiPalette.WhitelistTextColor),
                drawRight: () => DrawStrongboxFilterList("DontClick##Strongbox", dontClick, click, moveToClick: true, textColor: SettingsUiPalette.BlacklistTextColor));
        }

        internal void DrawControls()
        {
            SettingsUiRenderHelpers.DrawSearchBar("##StrongboxSearch", "Clear##StrongboxSearchClear", ref _settings.UiState.StrongboxSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##StrongboxResetDefaults"))
            {
                SettingsDefaultsService.EnsureStrongboxFiltersInitialized(_settings);
                MechanicSettingsVisibility.ResetVisibleStrongboxTypes(_settings);
            }

            ImGui.Spacing();
        }

        internal void PrepareSharedColumns()
            => (_sharedClick, _sharedDontClick) = GetStrongboxSelectionSnapshot();

        internal string[] GetSharedSections()
            => VisibleEntries.AsValueEnumerable().Where(entry => MatchesStrongboxSearch(entry, _settings.UiState.StrongboxSearchFilter))
                .Select(static entry => entry.Section).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        internal void DrawSharedSection(string section, bool moveToClick)
        {
            HashSet<string> click = new(_sharedClick, StringComparer.OrdinalIgnoreCase);
            HashSet<string> dontClick = new(_sharedDontClick, StringComparer.OrdinalIgnoreCase);
            ClickItSettings.StrongboxFilterEntry[] entries = GetSharedSectionEntries(section);
            DrawStrongboxFilterList(moveToClick ? "DontClick##Strongbox" : "Click##Strongbox",
                moveToClick ? dontClick : click, moveToClick ? click : dontClick, moveToClick,
                moveToClick ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor,
                moveToClick ? ImGui.GetStyle().IndentSpacing : 0f, finishFrameOnMove: true, entries: entries);
        }

        internal static ClickItSettings.StrongboxFilterEntry[] GetSharedSectionEntries(string section)
            => VisibleEntries.AsValueEnumerable().Where(entry => entry.Section == section).ToArray();

        internal void DrawSharedColumn(bool moveToClick)
        {
            HashSet<string> click = new(_sharedClick, StringComparer.OrdinalIgnoreCase);
            HashSet<string> dontClick = new(_sharedDontClick, StringComparer.OrdinalIgnoreCase);
            DrawStrongboxFilterList(moveToClick ? "DontClick##Strongbox" : "Click##Strongbox",
                moveToClick ? dontClick : click, moveToClick ? click : dontClick, moveToClick,
                moveToClick ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor,
                moveToClick ? ImGui.GetStyle().IndentSpacing : 0f, finishFrameOnMove: true);
        }

        private (HashSet<string> Click, HashSet<string> DontClick) GetStrongboxSelectionSnapshot()
        {
            lock (_settings.StrongboxFilterSync)
            {
                SettingsDefaultsService.EnsureStrongboxFiltersInitialized(_settings);
                return (new HashSet<string>(_settings.StrongboxClickIds, StringComparer.OrdinalIgnoreCase),
                    new HashSet<string>(_settings.StrongboxDontClickIds, StringComparer.OrdinalIgnoreCase));
            }
        }

        private void DrawStrongboxFilterList(string id, HashSet<string> sourceSet, HashSet<string> targetSet, bool moveToClick, Vector4 textColor, float rightInset = 0f, bool finishFrameOnMove = false, ClickItSettings.StrongboxFilterEntry[]? entries = null)
        {
            SettingsUiRenderHelpers.DrawSimpleTransferList(
                id,
                entries ?? VisibleEntries,
                sourceSet,
                targetSet,
                _settings.UiState.StrongboxSearchFilter,
                moveToClick,
                textColor,
                s_getId,
                s_getDisplayName,
                s_matchesSearch,
                entryId => MoveStrongbox(entryId, moveToClick),
                rightInset,
                finishFrameOnMove);
        }

        private void MoveStrongbox(string entryId, bool moveToClick)
        {
            lock (_settings.StrongboxFilterSync)
            {
                HashSet<string> source = moveToClick ? _settings.StrongboxDontClickIds : _settings.StrongboxClickIds;
                HashSet<string> target = moveToClick ? _settings.StrongboxClickIds : _settings.StrongboxDontClickIds;
                SettingsUiRenderHelpers.MoveTransferListEntry(source, target, entryId);
            }
        }

        private static bool MatchesStrongboxSearch(ClickItSettings.StrongboxFilterEntry entry, string filter)
        {
            return SettingsUiRenderHelpers.MatchesSearch(
                filter,
                entry.GetDisplayName(HostGame.IsPoE2),
                entry.GetMetadataIdentifiers(HostGame.IsPoE2),
                entry.Section);
        }
    }
}
