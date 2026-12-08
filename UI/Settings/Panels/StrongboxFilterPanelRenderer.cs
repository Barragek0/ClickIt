namespace ClickIt.UI.Settings.Panels
{
    internal sealed class StrongboxFilterPanelRenderer(ClickItSettings settings)
    {
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string> s_getId = static entry => entry.Id;
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string> s_getDisplayName = static entry => entry.DisplayName;
        private static readonly Func<ClickItSettings.StrongboxFilterEntry, string, bool> s_matchesSearch = static (entry, filter) => MatchesStrongboxSearch(entry, filter);
        private static readonly ClickItSettings.StrongboxFilterEntry[] s_poe2Entries =
            [.. ClickItSettings.StrongboxTableEntries.Where(static entry => MechanicSettingsVisibility.IsStrongboxTypeVisible(entry.Id, isPoE2: true))];

        private readonly ClickItSettings _settings = settings;

        public void DrawPanel()
        {
            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(_settings);

            SettingsUiRenderHelpers.DrawSearchBar("##StrongboxSearch", "Clear##StrongboxSearchClear", ref _settings.UiState.StrongboxSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##StrongboxResetDefaults"))
                MechanicSettingsVisibility.ResetVisibleStrongboxTypes(_settings);


            ImGui.Spacing();

            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "StrongboxFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawStrongboxFilterList("Click##Strongbox", _settings.StrongboxClickIds, moveToClick: false, textColor: SettingsUiPalette.WhitelistTextColor),
                drawRight: () => DrawStrongboxFilterList("DontClick##Strongbox", _settings.StrongboxDontClickIds, moveToClick: true, textColor: SettingsUiPalette.BlacklistTextColor));
        }

        private void DrawStrongboxFilterList(string id, HashSet<string> sourceSet, bool moveToClick, Vector4 textColor)
        {
            HashSet<string> targetSet = moveToClick ? _settings.StrongboxClickIds : _settings.StrongboxDontClickIds;
            SettingsUiRenderHelpers.DrawSimpleTransferList(
                id,
                MechanicSettingsVisibility.IsPoE2
                    ? s_poe2Entries
                    : ClickItSettings.StrongboxTableEntries,
                sourceSet,
                targetSet,
                _settings.UiState.StrongboxSearchFilter,
                moveToClick,
                textColor,
                s_getId,
                s_getDisplayName,
                s_matchesSearch);
        }

        private static bool MatchesStrongboxSearch(ClickItSettings.StrongboxFilterEntry entry, string filter)
        {
            return SettingsUiRenderHelpers.MatchesSearch(
                filter,
                entry.MetadataIdentifiers.Prepend(entry.DisplayName));
        }
    }
}
