namespace ClickIt.Features.Click.Application;

internal struct LabelCraftingMovementGuard
{
    private const int PlayerStationaryDurationMs = 120;
    private const int PlayerStationaryMaxSampleGapMs = 250;
    private const float PlayerStillThreshold = 0.05f;
    private PlayerStationaryObservation _observation;

    internal readonly record struct PlayerStationaryObservation(NumericsVector2? Anchor, long Since, long LastSampleAt);

    internal NumericsVector2? ReadStationaryPosition(GameController gameController)
    {
        long now = Environment.TickCount64;
        NumericsVector2? position = ReadPlayerGridPos(gameController);
        _observation = ObservePlayerPosition(_observation, position, now);
        return IsPlayerStationary(_observation, now) ? position : null;
    }

    internal static NumericsVector2? ReadPlayerGridPos(GameController? gameController)
    {
        try
        {
            if (gameController?.Player == null)
                return null;

            NumericsVector2 position = gameController.Player.GetClickItGridPosition();
            return float.IsFinite(position.X) && float.IsFinite(position.Y) ? position : null;
        }
        catch
        {
            return null;
        }
    }

    internal static PlayerStationaryObservation ObservePlayerPosition(PlayerStationaryObservation previous, NumericsVector2? current, long now)
    {
        if (current is not { } position || previous.Anchor is not { } anchor || now < previous.LastSampleAt
            || now - previous.LastSampleAt > PlayerStationaryMaxSampleGapMs || !IsPlayerStillAt(position, anchor))
            return current is { } next ? new PlayerStationaryObservation(next, now, now) : default;

        return previous with { LastSampleAt = now };
    }

    internal static bool IsPlayerStationary(PlayerStationaryObservation observation, long now)
        => observation.Anchor != null && now >= observation.Since && now - observation.Since >= PlayerStationaryDurationMs
            && now >= observation.LastSampleAt && now - observation.LastSampleAt <= PlayerStationaryMaxSampleGapMs;

    // The camera moves crafting icons with the player. An unreadable position also blocks dispatch.
    internal static bool IsPlayerStillAt(NumericsVector2? current, NumericsVector2? baseline)
        => current is { } now && baseline is { } then
            && MathF.Abs(now.X - then.X) <= PlayerStillThreshold && MathF.Abs(now.Y - then.Y) <= PlayerStillThreshold;
}
