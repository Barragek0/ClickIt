namespace ClickIt.UI.Settings.Panels
{
    internal sealed class AltarSettingsPanelRenderer(ClickItSettings settings)
    {
        private readonly ClickItSettings _settings = settings;

        public void DrawAltarsPanel(bool embedded = false)
        {
            DrawExarchSection();
            DrawEaterSection();
            bool weightTablesExpanded = DrawAltarWeightingSection();
            DrawAlertSoundSection();

            if (embedded)
                _settings.UiState.MechanicsAltarWeightTablesExpanded = weightTablesExpanded;

        }

        public void DrawAltarModWeights()
        {
            DrawUpsideModsSection();
            DrawDownsideModsSection();
        }

        private void DrawExarchSection()
        {
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Show Searing Exarch Overlay##Exarch",
                _settings.HighlightExarchAltars,
                "Highlights the recommended Searing Exarch altar option. This does not affect automatic clicking.");
        }

        private void DrawEaterSection()
        {
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Show Eater of Worlds Overlay##Eater",
                _settings.HighlightEaterAltars,
                "Highlights the recommended Eater of Worlds altar option. This does not affect automatic clicking.");
        }

        private bool DrawAltarWeightingSection()
        {
            ImGui.SetNextItemOpen(_settings.UiState.AltarWeightsExpanded, ImGuiCond.Always);
            _settings.UiState.AltarWeightsExpanded = ImGui.TreeNode("Altar Weights");
            if (!_settings.UiState.AltarWeightsExpanded)
                return false;

            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 0.35f, 1f));
            ImGui.TextWrapped("Each modifier's slider value contributes to its option: upsides add value and downsides add risk. The score is upside total divided by downside total, multiplied by 100; the higher score wins. Enabled overrides are checked before scores, in this order: Valuable Upside, Dangerous Downside, Unvaluable Upside, then Minimum Weight. If both options trigger the same blocking override, choose manually. Equal final scores use the tie-break settings below.");
            ImGui.PopStyleColor();
            ImGui.Spacing();

            bool upsideExpanded = DrawUpsideModsSection();
            bool downsideExpanded = DrawDownsideModsSection();
            DrawAltarWeightOverridesSection();

            ImGui.TreePop();

            return upsideExpanded || downsideExpanded;
        }

        private void DrawAltarWeightOverridesSection()
        {
            if (!ImGui.TreeNode("Altar Weight Overrides"))
                return;

            SettingsUiRenderHelpers.DrawToggleAndRangeNodeControls(
                "Valuable Upside",
                _settings.ValuableUpside,
                "When enabled, automatically chooses the altar option with modifiers that have weights above the threshold, even if the overall weight calculation would suggest otherwise.",
                "Valuable Upside Threshold",
                _settings.ValuableUpsideThreshold,
                1,
                100,
                "Minimum weight threshold for upside modifiers to trigger the high value override. Modifiers with weights at or above this value will cause the plugin to choose that altar option.",
                rangeWidthOverride: 300f);
            SettingsUiRenderHelpers.DrawToggleAndRangeNodeControls(
                "Unvaluable Upside",
                _settings.UnvaluableUpside,
                "When enabled, automatically chooses the opposite altar option when modifiers have weights at or below the threshold, avoiding potentially undesirable choices.",
                "Unvaluable Upside Threshold",
                _settings.UnvaluableUpsideThreshold,
                1,
                100,
                "Weight threshold that triggers the low value override. When any modifier has a weight at or below this value, the plugin will choose the opposite altar option.",
                rangeWidthOverride: 300f);
            SettingsUiRenderHelpers.DrawToggleAndRangeNodeControls(
                "Dangerous Downside",
                _settings.DangerousDownside,
                "When enabled, automatically avoids altar options with dangerous downside modifiers that have weights above the threshold.",
                "Dangerous Downside Threshold",
                _settings.DangerousDownsideThreshold,
                1,
                100,
                "Maximum weight threshold for downside modifiers to trigger the dangerous override. Modifiers with weights at or above this value will cause the plugin to choose the opposite altar option.",
                rangeWidthOverride: 300f);
            SettingsUiRenderHelpers.DrawToggleAndRangeNodeControls(
                "Minimum Weight",
                _settings.MinWeightThresholdEnabled,
                "When enabled, the plugin will enforce a minimum final weight for altar options. If an option's final weight is below this value the plugin will avoid picking it (and will choose the opposite option if available).",
                "Minimum Weight Threshold",
                _settings.MinWeightThreshold,
                1,
                100,
                "Minimum final weight (1 - 100) an option must have to be considered valid. If both options are below this value, neither will be auto-chosen.",
                rangeWidthOverride: 300f);
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Choose Higher Upside when Weights Tie##AltarTieHigherUpside",
                _settings.ChooseHigherUpsideWhenAltarWeightsTie,
                "When both altar options have the same final weight, automatically choose the option with the higher upside weight.");
            if (_settings.ChooseHigherUpsideWhenAltarWeightsTie.Value)
            {
                ImGui.Indent();
                SettingsUiRenderHelpers.DrawToggleNodeControl(
                    "Choose a Random Option when Both Upsides Tie##AltarRandomTie",
                    _settings.ChooseRandomOptionWhenAltarUpsidesTie,
                    "When both final weights and upside weights tie, choose one option at random. If disabled, choose manually.");
                ImGui.Unindent();
            }

            ImGui.TreePop();
        }

        private void DrawAlertSoundSection()
        {
            bool alertSoundOpen = ImGui.TreeNode("Alert Sound");
            SettingsUiRenderHelpers.DrawInlineTooltip("Configured altar alerts are active for a faction when either its clicking or overlay setting is enabled. Alerts do not trigger for a faction when both settings are disabled.");
            if (!alertSoundOpen)
                return;

            SettingsUiRenderHelpers.DrawToggleNodeControl("Auto-Download Default Alert Sound", _settings.AutoDownloadAlertSound, "When enabled the plugin will attempt to download a default 'alert.wav' from the project's GitHub repository into your plugin config folder if the file is missing.");

            SettingsUiRenderHelpers.DrawButtonNodeControl("Open Config Directory", _settings.OpenConfigDirectory, "Open the plugin config directory where you should put 'alert.wav'");
            SettingsUiRenderHelpers.DrawButtonNodeControl("Reload Alert Sound", _settings.ReloadAlertSound, "Reloads the 'alert.wav' sound file from the config directory");

            DrawAlertSoundVolumeControl();

            ImGui.TreePop();
        }

        private void DrawAlertSoundVolumeControl()
        {
            int volume = _settings.AlertSoundVolume.Value;
            ImGui.SetNextItemWidth(300f);
            if (ImGui.SliderInt("Alert Volume", ref volume, 0, 100))
                _settings.AlertSoundVolume.Value = volume;

            ImGui.SameLine();
            bool isPlaying = _settings.UiState.IsAlertSoundTestPlaying;
            ImGui.BeginDisabled(isPlaying);
            if (ImGui.Button("Test"))
                SettingsUiRenderHelpers.TriggerButtonNode(_settings.TestAlertSound);
            ImGui.EndDisabled();

            SettingsUiRenderHelpers.DrawInlineTooltip("Volume to play alert sound at (0-100). Test plays the loaded alert sound at this volume.");
        }

        private bool DrawUpsideModsSection()
            => SettingsUiRenderHelpers.DrawAltarModSection(
                _settings,
                SettingsUiRenderHelpers.GetUpsideAltarModSectionDescriptor(),
                ref _settings.UiState.UpsideSearchFilter,
                ref _settings.UiState.AltarUpsidesExpanded,
                AltarModsConstants.UpsideMods,
                static (type, _) => SettingsUiRenderHelpers.GetAltarUpsideSectionStyle(type));

        private bool DrawDownsideModsSection()
            => SettingsUiRenderHelpers.DrawAltarModSection(
                _settings,
                SettingsUiRenderHelpers.GetDownsideAltarModSectionDescriptor(),
                ref _settings.UiState.DownsideSearchFilter,
                ref _settings.UiState.AltarDownsidesExpanded,
                AltarModsConstants.DownsideMods,
                static (_, defaultWeight) => SettingsUiRenderHelpers.GetAltarDownsideSectionStyle(defaultWeight));

    }
}
