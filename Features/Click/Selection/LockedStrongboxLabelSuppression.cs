namespace ClickIt.Features.Click.Selection
{
    // Fresh lock-state check for the label scan: the selection caches can serve a stale "clickable" result for a freshly-locked strongbox, and the scan must skip it to reach the next label.
    internal static class LockedStrongboxLabelSuppression
    {
        internal static bool ShouldSuppress(LabelOnGround? label, string? entityPath = null, bool? delveEncounterActive = null)
        {
            // Read via DynamicAccess (like TryGetLabelItemOnGround) so the fresh lock-state check works on any label wrapper, not just live game labels.
            if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) || item is null)
                return false;

            if (entityPath != null)
            {
                string name = HostGame.IsPoE2 && DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string renderName)
                    ? renderName : string.Empty;
                if (!MechanicClassifier.IsStrongboxIdentity(entityPath, name))
                    return false;
            }

            return MechanicClassifier.IsLockedStrongbox(item, delveEncounterActive);
        }
    }
}
