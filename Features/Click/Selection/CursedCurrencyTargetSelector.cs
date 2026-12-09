namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct CursedCurrencyTargetSelectorDependencies(
        ClickItSettings Settings,
        GameController GameController,
        Action<string> DebugLog,
        Func<Vector2, string, bool> IsClickableInEitherSpace,
        Func<Vector2, string, bool>? IsClientPointClickable = null);

    internal sealed class CursedCurrencyTargetSelector(CursedCurrencyTargetSelectorDependencies dependencies)
    {
        private readonly CursedCurrencyTargetSelectorDependencies _dependencies = dependencies;

        internal CursedCurrencyCandidate? ResolveNextCandidate()
        {
            if (HostGame.IsPoE2 || !_dependencies.Settings.ClickUltimatumCursedCurrency.Value)
                return null;

            try
            {
                EntityEventHub hub = EntityEventHub.Instance;
                hub.EnsureSubscribed(_dependencies.GameController);
                List<Entity> tracked = hub.UltimatumCursedCurrency.Snapshot();
                if (tracked.Count == 0)
                    return null;

                RectangleF window = GameWindowRectResolver.Resolve(_dependencies.GameController);
                Vector2 windowTopLeft = new(window.X, window.Y);
                Vector2 cursorAbsolute = ManualCursorSelectionMath.GetCursorAbsolutePosition();
                CursedCurrencyCandidate? best = null;
                for (int i = 0; i < tracked.Count; i++)
                {
                    if (!TryCreateCandidate(tracked[i], window, windowTopLeft, out CursedCurrencyCandidate candidate))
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
            catch (Exception ex)
            {
                _dependencies.DebugLog($"[UltimatumCursedCurrency] Failed to resolve target: {ex.Message}");
                return null;
            }
        }

        internal bool TryRefreshCandidate(Entity? entity, out CursedCurrencyCandidate candidate)
        {
            candidate = default;
            if (HostGame.IsPoE2 || !_dependencies.Settings.ClickUltimatumCursedCurrency.Value || entity == null)
                return false;

            try
            {
                RectangleF window = GameWindowRectResolver.Resolve(_dependencies.GameController);
                return TryCreateCandidate(entity, window, new Vector2(window.X, window.Y), out candidate);
            }
            catch
            {
                return false;
            }
        }

        internal bool IsCurrentTargetAtPosition(Entity? entity, Vector2 expectedPosition, float tolerancePx)
        {
            if (!_dependencies.Settings.ClickUltimatumCursedCurrency.Value
                || !TryRefreshCandidate(entity, out CursedCurrencyCandidate current)
                || !float.IsFinite(tolerancePx)
                || tolerancePx < 0f
                || Vector2.DistanceSquared(current.ClickPosition, expectedPosition) > tolerancePx * tolerancePx
                || !DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path))
                return false;

            RectangleF window = GameWindowRectResolver.Resolve(_dependencies.GameController);
            return CursedCurrencyTargetPolicy.IsDispatchPointAllowed(
                expectedPosition,
                window,
                path,
                _dependencies.IsClientPointClickable ?? (static (_, _) => false));
        }

        private bool TryCreateCandidate(
            Entity? entity,
            RectangleF window,
            Vector2 windowTopLeft,
            out CursedCurrencyCandidate candidate)
        {
            candidate = default;
            if (window.Width <= 0f || window.Height <= 0f)
                return false;
            if (!TryReadEligibleEntity(entity, out string path, out float distance))
                return false;

            if (!VisibleMechanicClickablePointResolver.TryResolveEntityClickablePoint(
                    _dependencies.GameController,
                    entity!,
                    path,
                    windowTopLeft,
                    point => ClickLabelSelectionMath.IsInsideWindowInEitherSpace(point, window),
                    _dependencies.IsClickableInEitherSpace,
                    out Vector2 clickPosition,
                    out _,
                    out Vector2 worldScreenAbsolute)
                || !CursedCurrencyTargetPolicy.IsProjectedPointInWindow(worldScreenAbsolute, window))
                return false;

            candidate = new CursedCurrencyCandidate(entity!, clickPosition, distance);
            return true;
        }

        private bool TryReadEligibleEntity(Entity? entity, out string path, out float distance)
        {
            path = string.Empty;
            distance = float.MaxValue;
            if (entity == null
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool isValid)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsHidden, out bool isHidden)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool isTargetable)
                || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsOpened, out bool isOpened)
                || !DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out path)
                || !DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out distance)
                || !CursedCurrencyTargetPolicy.ShouldSelect(
                    enabled: true,
                    isValid: isValid,
                    isHidden: isHidden,
                    isTargetable: isTargetable,
                    isOpened: isOpened,
                    path: path,
                    distance: distance,
                    distanceEnabled: _dependencies.Settings.ClickDistanceEnabled.Value,
                    maxDistance: _dependencies.Settings.ClickDistance.Value))
                return false;

            return true;
        }
    }

    internal static class CursedCurrencyTargetPolicy
    {
        internal static bool IsProjectedPointInWindow(Vector2 point, RectangleF window)
            => float.IsFinite(point.X)
                && float.IsFinite(point.Y)
                && window.Width > 0f
                && window.Height > 0f
                && point.X >= window.Left
                && point.Y >= window.Top
                && point.X <= window.Right
                && point.Y <= window.Bottom;

        internal static bool IsDispatchPointAllowed(
            Vector2 screenPoint,
            RectangleF window,
            string? path,
            Func<Vector2, string, bool>? isClientPointClickable)
        {
            if (!IsProjectedPointInWindow(screenPoint, window)
                || string.IsNullOrWhiteSpace(path)
                || isClientPointClickable == null)
                return false;

            Vector2 windowTopLeft = new(window.X, window.Y);
            return isClientPointClickable(screenPoint - windowTopLeft, path);
        }

        internal static bool ShouldWalkToward(
            bool isValid,
            bool isHidden,
            bool isTargetable,
            bool isOpened,
            string? path,
            float distance)
            => isValid
                && !isHidden
                && isTargetable
                && !isOpened
                && MechanicIds.IsUltimatumCursedCurrencyPath(path)
                && float.IsFinite(distance)
                && distance >= 0f
                && distance <= OffscreenPathingMath.OffscreenPathfindingTargetSearchDistance;

        internal static bool ShouldSelect(
            bool enabled,
            bool isValid,
            bool isHidden,
            bool isTargetable,
            bool isOpened,
            string? path,
            float distance,
            bool distanceEnabled,
            float maxDistance)
            => enabled
                && isValid
                && !isHidden
                && isTargetable
                && !isOpened
                && MechanicIds.IsUltimatumCursedCurrencyPath(path)
                && float.IsFinite(distance)
                && distance >= 0f
                && (!distanceEnabled || (float.IsFinite(maxDistance) && maxDistance >= 0f && distance <= maxDistance));
    }
}
