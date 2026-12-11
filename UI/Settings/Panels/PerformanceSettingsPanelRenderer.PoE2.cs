namespace ClickIt.UI.Settings.Panels
{
    internal sealed partial class PerformanceSettingsPanelRenderer
    {
        private const string FpsExplanation = "These FPS values are the initial recommendations copied from the PoE1 version. Adjust them in ExileAPI if needed.";
        private const string ParseServerExplanation = "The initial recommendation enables ExileAPI's server entity parsing.";

        private static void DrawFallbackRows()
        {
            ImGui.Indent();
            DrawSettingRow("Target FPS", "70");
            DrawFpsExplanation();
            DrawSettingRow("Entities Fps", "70");
            DrawSettingRow("Parse Server Entities", "ON");
            DrawParseServerExplanation();
            ImGui.Unindent();
        }

        private static bool IsFpsSetting(string name)
            => name is "Target FPS" or "Entities Fps";

        private void ApplyRecommended()
        {
            bool queued = ExileCorePerformanceApplier.TryQueueRecommended();
            if (queued)
                s_forceShowSetup = false;
            _applyResult = queued ? "Settings queued for the next update." : "Could not queue the settings; please set them manually in the ExileAPI menu.";
        }

        private void DrawApplyResult()
        {
            string? result = ExileCorePerformanceApplier.ApplyStatus switch
            {
                PerformanceApplyStatus.Pending => "Settings queued for the next update.",
                PerformanceApplyStatus.Applied => "Recommended settings applied.",
                PerformanceApplyStatus.Failed => "Could not apply all settings. Retry or change them in the ExileAPI menu.",
                _ => _applyResult,
            };
            if (string.IsNullOrEmpty(result))
                return;

            ImGui.TextColored(HighlightTextColor, result);
        }
    }
}
