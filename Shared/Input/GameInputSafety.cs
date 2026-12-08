namespace ClickIt.Shared.Input
{
    internal static class GameInputSafety
    {
        internal static bool ShouldBlockInput(bool isPaused, bool allowWhenPaused)
            => isPaused && !allowWhenPaused;

        internal static bool ShouldBlockInput(GameController? gameController, ClickItSettings? settings, bool allowWhenPaused = false)
            => HostGame.IsPoE2
                ? !TryReadHostPauseState(gameController, out bool paused)
                    || (paused && !allowWhenPaused && settings?.AllowMouseInputWhilePaused?.Value != true)
                : !allowWhenPaused && settings?.AllowMouseInputWhilePaused?.Value != true && IsPaused(gameController);

        internal static bool IsPaused(GameController? gameController)
        {
            if (HostGame.IsPoE2)
                return !TryReadHostPauseState(gameController, out bool paused) || paused;

            if (gameController == null
                || !DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.GameControllerIngameState, out object? ingameState)
                || ingameState == null)
                return false;

            if (!DynamicAccess.TryGetDynamicValue(ingameState, DynamicAccessProfiles.Data, out object? ingameData)
                || ingameData == null)
                return true;

            return !TryReadPausedState(ingameData, out bool isPaused) || isPaused;
        }

        private static bool TryReadHostPauseState(GameController? gameController, out bool paused)
        {
            paused = false;
            return gameController != null
                && DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.GameControllerIngameState, out object? ingameState)
                && ingameState != null
                && DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.Game, out object? game)
                && TryReadEscapeState(game, out paused);
        }

        internal static bool TryReadPausedState(object? ingameData, out bool isPaused)
            => DynamicAccess.TryReadBool(ingameData, DynamicAccessProfiles.IngameDataIsPaused, out isPaused);

        internal static bool TryReadEscapeState(object? game, out bool isEscapeState)
            => DynamicAccess.TryReadBool(game, DynamicAccessProfiles.IsEscapeState, out isEscapeState);
    }
}
