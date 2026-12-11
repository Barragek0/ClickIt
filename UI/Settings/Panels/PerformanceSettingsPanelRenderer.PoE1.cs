namespace ClickIt.UI.Settings.Panels
{
    internal sealed partial class PerformanceSettingsPanelRenderer
    {
        private const string FpsExplanation = "Target FPS is 70 because ExileAPI runs a few frames below the value you set, so 70 keeps you at a steady 60 - values above 70 can cause ExileAPI to freeze temporarily in some situations when using this plugin.";
        private const string ParseServerExplanation = "Parse Server Entities reads the server's entity stream so ClickIt can see and target things the game has not loaded in yet - keep it ON.";

        private static void DrawFallbackRows()
        {
            ImGui.Indent();
            DrawSettingRow("Coroutine Multi Threading", "ON");
            DrawSettingRow("Parse Entities in Multi Thread", "ON");
            DrawSettingRow("Threads count", ExileCorePerformanceApplier.ResolveRecommendedThreadCount().ToString());
            DrawSettingRow("Target FPS", "70");
            DrawFpsExplanation();
            DrawSettingRow("Target Parallel Coroutine FPS", "70");
            DrawSettingRow("Entities Fps", "70");
            DrawSettingRow("Parse Server Entities", "ON");
            DrawParseServerExplanation();
            ImGui.Unindent();
        }

        private static bool IsFpsSetting(string name)
            => name is "Target FPS" or "Target Parallel Coroutine FPS" or "Entities Fps";

        private void ApplyRecommended()
        {
            bool applied = ExileCorePerformanceApplier.TryApplyRecommended();
            if (applied)
                s_forceShowSetup = false;
            _applyResult = applied ? "" : "Could not apply the settings automatically; please set them manually in the ExileAPI menu.";
        }

        private void DrawApplyResult()
        {
            if (string.IsNullOrEmpty(_applyResult))
                return;

            ImGui.TextColored(HighlightTextColor, _applyResult);
        }
    }
}
