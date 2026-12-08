namespace ClickIt.Features.Blight;

internal static class BlightTowerReader
{
    internal static bool TryGetTowerId(Entity entity, string? path, out string towerId)
    {
        towerId = string.Empty;
        if (!DynamicAccess.TryGetComponent(entity, out BlightTower? component) || component == null)
            return false;
        towerId = BlightHelpers.GetBlightTowerId(component);
        return true;
    }
}
