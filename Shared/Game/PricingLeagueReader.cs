namespace ClickIt.Shared.Game;

internal static class PricingLeagueReader
{
    public static bool TryRead(GameController? controller, out string league)
    {
        league = string.Empty;
        try
        {
            return controller?.Player?.Address is > 0 && TryReadData(controller.IngameState?.Data, out league);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NullReferenceException or AccessViolationException)
        {
            return false;
        }
    }

    internal static bool TryReadData(object? data, out string league)
    {
        league = string.Empty;
        return DynamicAccess.TryGetDynamicValue(data, DynamicAccessProfiles.ServerData, out object? serverData)
            && DynamicAccess.TryReadString(serverData, DynamicAccessProfiles.League, out league)
            && league.Length <= 128 && !league.Any(char.IsControl) && !string.IsNullOrWhiteSpace(league);
    }
}
