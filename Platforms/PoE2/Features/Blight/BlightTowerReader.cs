namespace ClickIt.Features.Blight;

internal static class BlightTowerReader
{
    // Only base towers have an unambiguous type and rank in the known entity paths.
    internal static bool TryGetTowerId(Entity entity, string? path, out string towerId)
    {
        towerId = BlightHelpers.DetectBaseTowerIdFromPath(path) ?? string.Empty;
        return towerId.Length != 0;
    }
}
