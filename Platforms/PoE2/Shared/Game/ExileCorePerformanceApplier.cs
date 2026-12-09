namespace ClickIt.Shared.Game
{
    internal readonly record struct RecommendedSettingChange(string Name, string CurrentText, string NewText);
    internal enum PerformanceApplyStatus { Idle, Pending, Applied, Failed }

    // These are the PoE1 starting recommendations for the settings also exposed by PoE2.
    // ExileAPI owns persistence; changes are only applied when the user selects Apply.
    internal static class ExileCorePerformanceApplier
    {
        private const int RecommendedTargetFps = 70;
        private static Func<ExileCore2.GameController?>? s_gameControllerProvider;
        private static bool s_suppressSetupUntilReload;
        private static int s_applyPending;
        private static readonly Lock s_applyLock = new();
        private static PerformanceApplyStatus s_applyStatus;

        internal static void SetGameControllerProvider(Func<ExileCore2.GameController?>? provider)
        {
            s_gameControllerProvider = provider;
            if (provider == null)
                lock (s_applyLock)
                {
                    s_applyPending = 0;
                    s_applyStatus = PerformanceApplyStatus.Idle;
                }
        }

        internal static void SetSuppressSetupUntilReload(bool value)
            => s_suppressSetupUntilReload = value;

        internal static bool SuppressSetupUntilReload => s_suppressSetupUntilReload;

        internal static PerformanceApplyStatus ApplyStatus
        {
            get { lock (s_applyLock) return s_applyStatus; }
        }

        internal static List<RecommendedSettingChange>? GetRecommendedChanges()
        {
            try
            {
                ExileCore2.CorePerformanceSettings? performance = s_gameControllerProvider?.Invoke()?.Settings?.CoreSettings?.PerformanceSettings;
                return performance == null ? null : GetRecommendedChanges(performance);
            }
            catch
            {
                return null;
            }
        }

        internal static List<RecommendedSettingChange> GetRecommendedChanges(ExileCore2.CorePerformanceSettings performance)
        {
            List<RecommendedSettingChange> changes = [];
            AddIntChange(changes, "Target FPS", performance.TargetFps.Value);
            AddIntChange(changes, "Entities Fps", performance.EntitiesFps.Value);
            if (!performance.ParseServerEntities.Value)
                changes.Add(new("Parse Server Entities", "OFF", "ON"));
            return changes;
        }

        // The panel runs during rendering. Defer host-node writes to the lifecycle tick.
        internal static bool TryQueueRecommended()
        {
            if (GetRecommendedChanges() == null)
            {
                lock (s_applyLock)
                    s_applyStatus = PerformanceApplyStatus.Failed;
                return false;
            }
            lock (s_applyLock)
            {
                s_applyPending = 1;
                s_applyStatus = PerformanceApplyStatus.Pending;
            }
            return true;
        }

        internal static bool ApplyPending()
        {
            lock (s_applyLock)
            {
                if (s_applyPending == 0)
                    return false;
                s_applyPending = 0;
            }
            bool applied = TryApplyRecommended();
            lock (s_applyLock)
                if (s_applyStatus == PerformanceApplyStatus.Pending && s_applyPending == 0)
                    s_applyStatus = applied ? PerformanceApplyStatus.Applied : PerformanceApplyStatus.Failed;
            return applied;
        }

        private static bool TryApplyRecommended()
        {
            try
            {
                ExileCore2.CorePerformanceSettings? performance = s_gameControllerProvider?.Invoke()?.Settings?.CoreSettings?.PerformanceSettings;
                if (performance == null)
                    return false;
                ApplyRecommended(performance);
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static void ApplyRecommended(ExileCore2.CorePerformanceSettings performance)
        {
            performance.TargetFps.Value = RecommendedTargetFps;
            performance.EntitiesFps.Value = RecommendedTargetFps;
            performance.ParseServerEntities.Value = true;
        }

        private static void AddIntChange(List<RecommendedSettingChange> changes, string name, int current)
        {
            if (current != RecommendedTargetFps)
                changes.Add(new(name, current.ToString(), RecommendedTargetFps.ToString()));
        }
    }
}
