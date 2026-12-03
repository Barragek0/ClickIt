namespace ClickIt.UI.Settings.Panels
{
    internal sealed class EssenceCorruptionPanelRenderer(ClickItSettings settings)
    {
        private static readonly Func<string, string> s_getId = static name => name;
        private static readonly Func<string, string> s_getDisplayName = static name => name;
        private static readonly Func<string, string, bool> s_matchesSearch = static (name, filter) => SettingsUiRenderHelpers.MatchesSearch(filter, name);

        private readonly ClickItSettings _settings = settings;

        public void DrawPanel()
        {
            SettingsDefaultsService.EnsureEssenceCorruptionFiltersInitialized(_settings);

            SettingsUiRenderHelpers.DrawSearchBar("##EssenceSearch", "Clear##EssenceSearchClear", ref _settings.UiState.EssenceSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##EssenceResetDefaults"))
                SettingsDefaultsService.ResetEssenceCorruptionDefaults(_settings);


            ImGui.Spacing();

            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "EssenceCorruptionLists",
                leftHeader: "Corrupt",
                rightHeader: "Don't Corrupt",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawEssenceCorruptionList("Corrupt##Essence", _settings.EssenceCorruptNames, moveToCorrupt: false, textColor: SettingsUiPalette.WhitelistTextColor),
                drawRight: () => DrawEssenceCorruptionList("DontCorrupt##Essence", _settings.EssenceDontCorruptNames, moveToCorrupt: true, textColor: SettingsUiPalette.BlacklistTextColor));
        }

        private void DrawEssenceCorruptionList(string id, HashSet<string> sourceSet, bool moveToCorrupt, Vector4 textColor)
        {
            HashSet<string> targetSet = moveToCorrupt ? _settings.EssenceCorruptNames : _settings.EssenceDontCorruptNames;
            SettingsUiRenderHelpers.DrawSimpleTransferList(
                id,
                ClickItSettings.EssenceAllTableNames,
                sourceSet,
                targetSet,
                _settings.UiState.EssenceSearchFilter,
                moveToCorrupt,
                textColor,
                s_getId,
                s_getDisplayName,
                s_matchesSearch);
        }
    }
}
