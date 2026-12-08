namespace ClickIt.Shared.Input
{
    internal static class GameInputSafety
    {
        internal static bool ShouldBlockInput(bool isPaused, bool allowWhenPaused)
            => isPaused && !allowWhenPaused;

        internal static bool ShouldBlockInput(GameController? gameController, ClickItSettings? settings, bool allowWhenPaused = false)
#if CLICKIT_POE2
            => !TryReadHostPauseState(gameController, out bool paused)
                || (paused && !allowWhenPaused && settings?.AllowMouseInputWhilePaused?.Value != true);
#else
            => !allowWhenPaused && settings?.AllowMouseInputWhilePaused?.Value != true && IsPaused(gameController);
#endif

        internal static bool IsPaused(GameController? gameController)
        {
#if CLICKIT_POE2
            return !TryReadHostPauseState(gameController, out bool paused) || paused;
#else
            if (gameController == null
                || !DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.GameControllerIngameState, out object? ingameState)
                || ingameState == null)
                return false;

            if (!DynamicAccess.TryGetDynamicValue(ingameState, DynamicAccessProfiles.Data, out object? ingameData)
                || ingameData == null)
                return true;

            return !TryReadPausedState(ingameData, out bool isPaused) || isPaused;
#endif
        }

#if CLICKIT_POE2
        private static bool TryReadHostPauseState(GameController? gameController, out bool paused)
        {
            paused = false;
            return gameController != null
                && DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.GameControllerIngameState, out object? ingameState)
                && ingameState != null
                && DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.Game, out object? game)
                && TryReadEscapeState(game, out paused);
        }
#endif

        internal static bool TryReadPausedState(object? ingameData, out bool isPaused)
            => DynamicAccess.TryReadBool(ingameData, DynamicAccessProfiles.IngameDataIsPaused, out isPaused);

        internal static bool TryReadEscapeState(object? game, out bool isEscapeState)
            => DynamicAccess.TryReadBool(game, DynamicAccessProfiles.IsEscapeState, out isEscapeState);
    }
}
