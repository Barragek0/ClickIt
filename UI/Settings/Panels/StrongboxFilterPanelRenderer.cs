namespace ClickIt.UI.Settings.Panels
{
    internal sealed class StrongboxFilterPanelRenderer(ClickItSettings settings)
    {
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string> s_getId = static entry => entry.Id;
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string> s_getDisplayName = static entry => entry.GetDisplayName(HostGame.IsPoE2);
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string, bool> s_matchesSearch = static (entry, filter) => MatchesStrongboxSearch(entry, filter);
        internal static readonly ClickItSettings.StrongboxFilterEntry[] VisibleEntries =
            [.. ClickItSettings.StrongboxTableEntries.Where(static entry => MechanicSettingsVisibility.IsStrongboxTypeVisible(entry.Id, HostGame.IsPoE2))];

        private readonly ClickItSettings _settings = settings;

        public void DrawPanel()
        {
            (HashSet<string> click, HashSet<string> dontClick) = GetStrongboxSelectionSnapshot();

            SettingsUiRenderHelpers.DrawSearchBar("##StrongboxSearch", "Clear##StrongboxSearchClear", ref _settings.UiState.StrongboxSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##StrongboxResetDefaults"))
            {
                MechanicSettingsVisibility.ResetVisibleStrongboxTypes(_settings);
                (click, dontClick) = GetStrongboxSelectionSnapshot();
            }


            ImGui.Spacing();

            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "StrongboxFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawStrongboxFilterList("Click##Strongbox", click, dontClick, moveToClick: false, textColor: SettingsUiPalette.WhitelistTextColor),
                drawRight: () => DrawStrongboxFilterList("DontClick##Strongbox", dontClick, click, moveToClick: true, textColor: SettingsUiPalette.BlacklistTextColor));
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

        private void DrawStrongboxFilterList(string id, HashSet<string> sourceSet, HashSet<string> targetSet, bool moveToClick, Vector4 textColor)
        {
            SettingsUiRenderHelpers.DrawSimpleTransferList(
                id,
                VisibleEntries,
                sourceSet,
                targetSet,
                _settings.UiState.StrongboxSearchFilter,
                moveToClick,
                textColor,
                s_getId,
                s_getDisplayName,
                s_matchesSearch,
                entryId => MoveStrongbox(entryId, moveToClick));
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
                entry.GetMetadataIdentifiers(HostGame.IsPoE2).Prepend(entry.GetDisplayName(HostGame.IsPoE2)));
        }
    }
}
