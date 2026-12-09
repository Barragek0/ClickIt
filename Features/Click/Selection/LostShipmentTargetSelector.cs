namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct LostShipmentTargetSelectorDependencies(
        ClickItSettings Settings,
        GameController GameController,
        Action<string> DebugLog,
        Func<Vector2, bool> IsInsideWindowInEitherSpace,
        Func<Vector2, string, bool> IsClickableInEitherSpace);

    internal sealed class LostShipmentTargetSelector(LostShipmentTargetSelectorDependencies dependencies)
    {
        private readonly LostShipmentTargetSelectorDependencies _dependencies = dependencies;

        internal LostShipmentCandidate? ResolveNextLostShipmentCandidate(IReadOnlyList<LabelOnGround>? labelsOverride = null)
        {
            if (HostGame.IsPoE2 || !_dependencies.Settings.ClickLostShipmentCrates.Value)
                return null;

            try
            {
                LostShipmentCandidate? best = null;
                RectangleF windowArea = GameWindowRectResolver.Resolve(_dependencies.GameController);
                Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
                Vector2 cursorAbsolute = ManualCursorSelectionMath.GetCursorAbsolutePosition();

                if (labelsOverride != null)
                {
                    ScanLabelsForBestCandidate(labelsOverride, ref best, cursorAbsolute, windowTopLeft);
                    return best;
                }

                // Fast path: walk the EntityEventHub retained set (one path read per event) instead of scanning every ground label.
                EntityEventHub.Instance.EnsureSubscribed(_dependencies.GameController);
                List<Entity> tracked = EntityEventHub.Instance.LostShipment.Snapshot();
                if (tracked.Count > 0)
                {
                    for (int i = 0; i < tracked.Count; i++)
                    {
                        if (!TryCreateLostShipmentCandidateFromEntity(tracked[i], windowTopLeft, out LostShipmentCandidate candidate))
                            continue;

                        _ = MechanicCandidateResolver.TryPromoteClickableCandidate(
                            ref best,
                            candidate,
                            cursorAbsolute,
                            windowTopLeft,
                            static value => value.Distance,
                            static value => value.ClickPosition);
                    }
                    return best;
                }

                // Fallback: full label scan (renderName-only entities, test controllers without a live entity cache).
                IList<LabelOnGround>? labels = _dependencies.GameController?.Game?.IngameState?.IngameUi?.ItemsOnGroundLabels;
                if (labels == null || labels.Count == 0)
                    return null;

                ScanLabelsForBestCandidate(labels, ref best, cursorAbsolute, windowTopLeft);
                return best;
            }
            catch (Exception ex)
            {
                _dependencies.DebugLog($"[ResolveNextLostShipmentCandidate] Failed to scan hidden labels: {ex.Message}");
                return null;
            }
        }

        private void ScanLabelsForBestCandidate(
            IEnumerable<LabelOnGround> labels,
            ref LostShipmentCandidate? best,
            Vector2 cursorAbsolute,
            Vector2 windowTopLeft)
        {
            foreach (LabelOnGround label in labels)
            {
                if (!TryCreateLostShipmentCandidate(label, windowTopLeft, out LostShipmentCandidate candidate))
                    continue;

                _ = MechanicCandidateResolver.TryPromoteClickableCandidate(
                    ref best,
                    candidate,
                    cursorAbsolute,
                    windowTopLeft,
                    static value => value.Distance,
                    static value => value.ClickPosition);
            }
        }

        private bool TryCreateLostShipmentCandidateFromEntity(Entity entity, Vector2 windowTopLeft, out LostShipmentCandidate candidate)
        {
            candidate = default;

            if (entity == null)
                return false;

            bool isValid = DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool resolvedIsValid) && resolvedIsValid;
            float distance = DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float resolvedDistance)
                ? resolvedDistance
                : float.MaxValue;
            bool isOpened = DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsOpened, out bool resolvedIsOpened) && resolvedIsOpened;

            if (VisibleMechanicSelectionPolicy.ShouldSkipLostShipmentEntity(isValid, isOpened))
                return false;
            if (_dependencies.Settings.ClickDistanceEnabled.Value && distance > _dependencies.Settings.ClickDistance.Value)
                return false;

            string path = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;

            if (!TryResolveLostShipmentClickPosition(entity, path, windowTopLeft, out Vector2 clickPos))
                return false;

            candidate = new LostShipmentCandidate(entity, clickPos, distance);
            return true;
        }

        private bool TryCreateLostShipmentCandidate(LabelOnGround? label, Vector2 windowTopLeft, out LostShipmentCandidate candidate)
        {
            candidate = default;

            DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity);
            if (label == null || entity == null)
                return false;

            bool isValid = DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool resolvedIsValid) && resolvedIsValid;
            float distance = DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float resolvedDistance)
                ? resolvedDistance
                : float.MaxValue;
            bool isOpened = DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsOpened, out bool resolvedIsOpened) && resolvedIsOpened;

            if (VisibleMechanicSelectionPolicy.ShouldSkipLostShipmentEntity(isValid, isOpened))
                return false;
            if (_dependencies.Settings.ClickDistanceEnabled.Value && distance > _dependencies.Settings.ClickDistance.Value)
                return false;

            string path = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            string renderName = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.RenderName, out string resolvedRenderName)
                ? resolvedRenderName
                : string.Empty;
            if (!VisibleMechanicSelectionPolicy.IsLostShipmentEntity(path, renderName))
                return false;

            if (!TryResolveLostShipmentClickPosition(entity, path, windowTopLeft, out Vector2 clickPos))
                return false;

            candidate = new LostShipmentCandidate(entity, clickPos, distance);
            return true;
        }

        private bool TryResolveLostShipmentClickPosition(Entity entity, string path, Vector2 windowTopLeft, out Vector2 clickPos)
        {
            return VisibleMechanicClickablePointResolver.TryResolveEntityClickablePoint(
                _dependencies.GameController,
                entity,
                path,
                windowTopLeft,
                _dependencies.IsInsideWindowInEitherSpace,
                _dependencies.IsClickableInEitherSpace,
                out clickPos,
                out _,
                out _);
        }
    }
}
