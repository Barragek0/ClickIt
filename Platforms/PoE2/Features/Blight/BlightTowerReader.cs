namespace ClickIt.Features.Blight;

internal static class BlightTowerReader
{
    // ExileAPI2 does not expose the PoE1 BlightTower component.
    internal static bool TryGetTowerId(Entity entity, out string towerId)
    {
        towerId = string.Empty;
        return false;
    }
}
