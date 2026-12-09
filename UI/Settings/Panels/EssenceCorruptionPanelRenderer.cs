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
            (HashSet<string> corrupt, HashSet<string> dontCorrupt) = GetEssenceSelectionSnapshot();

            if (HostGame.IsPoE2)
                SettingsUiRenderHelpers.DrawInstructionText("Don't Corrupt protects the whole encounter. Corrupt ALL overrides the table.");

            SettingsUiRenderHelpers.DrawSearchBar("##EssenceSearch", "Clear##EssenceSearchClear", ref _settings.UiState.EssenceSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##EssenceResetDefaults"))
            {
                SettingsDefaultsService.ResetEssenceCorruptionDefaults(_settings);
                (corrupt, dontCorrupt) = GetEssenceSelectionSnapshot();
            }


            ImGui.Spacing();

            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "EssenceCorruptionLists",
                leftHeader: "Corrupt",
                rightHeader: "Don't Corrupt",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: () => DrawEssenceCorruptionList("Corrupt##Essence", corrupt, dontCorrupt, moveToCorrupt: false, textColor: SettingsUiPalette.WhitelistTextColor),
                drawRight: () => DrawEssenceCorruptionList("DontCorrupt##Essence", dontCorrupt, corrupt, moveToCorrupt: true, textColor: SettingsUiPalette.BlacklistTextColor));
        }

        private (HashSet<string> Corrupt, HashSet<string> DontCorrupt) GetEssenceSelectionSnapshot()
        {
            lock (_settings.EssenceFilterSync)
            {
                SettingsDefaultsService.EnsureEssenceCorruptionFiltersInitialized(_settings);
                return (new HashSet<string>(_settings.EssenceCorruptNames, StringComparer.OrdinalIgnoreCase),
                    new HashSet<string>(_settings.EssenceDontCorruptNames, StringComparer.OrdinalIgnoreCase));
            }
        }

        private void DrawEssenceCorruptionList(string id, HashSet<string> sourceSet, HashSet<string> targetSet, bool moveToCorrupt, Vector4 textColor)
        {
            SettingsUiRenderHelpers.DrawSimpleTransferList(
                id,
                ClickItSettings.GetEssenceTableNames(HostGame.IsPoE2),
                sourceSet,
                targetSet,
                _settings.UiState.EssenceSearchFilter,
                moveToCorrupt,
                textColor,
                s_getId,
                s_getDisplayName,
                s_matchesSearch,
                name => MoveEssence(name, moveToCorrupt));
        }

        private void MoveEssence(string name, bool moveToCorrupt)
        {
            lock (_settings.EssenceFilterSync)
            {
                HashSet<string> source = moveToCorrupt ? _settings.EssenceDontCorruptNames : _settings.EssenceCorruptNames;
                HashSet<string> target = moveToCorrupt ? _settings.EssenceCorruptNames : _settings.EssenceDontCorruptNames;
                SettingsUiRenderHelpers.MoveTransferListEntry(source, target, name);
            }
        }
    }
}
