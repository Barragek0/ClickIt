namespace ClickIt.Shared.Game
{
    internal readonly record struct RecommendedSettingChange(string Name, string CurrentText, string NewText);

    internal static partial class ExileCorePerformanceApplier
    {
        private const int RecommendedTargetFps = 70;
        private static bool s_suppressSetupUntilReload;

        // A reset from the debug panel takes effect only after the host reloads.
        internal static void SetSuppressSetupUntilReload(bool value)
            => s_suppressSetupUntilReload = value;

        internal static bool SuppressSetupUntilReload => s_suppressSetupUntilReload;
    }
}
