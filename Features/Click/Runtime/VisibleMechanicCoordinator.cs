namespace ClickIt.Features.Click.Runtime
{
    internal readonly record struct VisibleMechanicSelectionSnapshot(
        LostShipmentCandidate? LostShipment,
        SettlersOreCandidate? Settlers,
        CursedCurrencyCandidate? CursedCurrency = null)
    {
        internal bool HasLostShipment
            => LostShipment.HasValue;

        internal bool HasSettlers
            => Settlers.HasValue;

        internal bool HasCursedCurrency
            => CursedCurrency.HasValue;
    }

    internal readonly record struct VisibleMechanicAvailabilitySnapshot(
        bool HasLostShipment,
        bool HasSettlers,
        bool HasCursedCurrency = false);

    internal interface IVisibleMechanicQueryPort
    {
        Entity? ResolveNextShrineCandidate();
        Entity? ResolveShrineNearCursor(Vector2 cursorAbsolute, Vector2 windowTopLeft) => ResolveNextShrineCandidate();
        bool HasClickableShrine();

        VisibleMechanicSelectionSnapshot GetVisibleMechanicSelectionSnapshotForLabels(IReadOnlyList<LabelOnGround>? labelsOverride)
        {
            ResolveVisibleMechanicCandidates(out LostShipmentCandidate? lostShipment, out SettlersOreCandidate? settlers, labelsOverride);
            return new VisibleMechanicSelectionSnapshot(lostShipment, settlers, ResolveNextCursedCurrencyCandidate());
        }

        CursedCurrencyCandidate? ResolveNextCursedCurrencyCandidate() => null;

        VisibleMechanicSelectionSnapshot GetVisibleMechanicSelectionSnapshot()
        {
            return GetVisibleMechanicSelectionSnapshotForLabels(labelsOverride: null);
        }

        VisibleMechanicSelectionSnapshot GetHiddenFallbackSelectionSnapshot()
        {
            ResolveHiddenFallbackCandidates(out LostShipmentCandidate? lostShipment, out SettlersOreCandidate? settlers);
            return new VisibleMechanicSelectionSnapshot(lostShipment, settlers, ResolveNextCursedCurrencyCandidate());
        }

        VisibleMechanicAvailabilitySnapshot GetVisibleMechanicAvailabilitySnapshot()
        {
            VisibleMechanicSelectionSnapshot snapshot = GetVisibleMechanicSelectionSnapshot();
            return new VisibleMechanicAvailabilitySnapshot(snapshot.HasLostShipment, snapshot.HasSettlers, snapshot.HasCursedCurrency);
        }

        void ResolveVisibleMechanicCandidates(
            out LostShipmentCandidate? lostShipmentCandidate,
            out SettlersOreCandidate? settlersOreCandidate,
            IReadOnlyList<LabelOnGround>? labelsOverride = null);
        void ResolveHiddenFallbackCandidates(out LostShipmentCandidate? lostShipmentCandidate, out SettlersOreCandidate? settlersOreCandidate);
    }

    internal interface IVisibleMechanicInteractionPort
    {
        bool TryClickSettlersOre(SettlersOreCandidate candidate);
        bool TryClickLostShipmentInteraction(LostShipmentCandidate candidate);
        bool TryClickCursedCurrency(CursedCurrencyCandidate candidate) => false;
        bool CanClickCursedCurrency(Entity? entity, Vector2 expectedPosition, float tolerancePx) => false;
        bool TryClickShrineInteraction(Entity shrine);

        void HandleSuccessfulMechanicEntityClick(Entity? entity);
        void HandleSuccessfulShrineClick(Entity? shrine);
    }

    internal interface IVisibleMechanicRuntimePort : IVisibleMechanicQueryPort, IVisibleMechanicInteractionPort
    {
    }

    internal readonly record struct VisibleMechanicCoordinatorDependencies(
        ClickItSettings Settings,
        GameController GameController,
        ShrineService ShrineService,
        LostShipmentTargetSelector? LostShipmentTargets,
        SettlersOreTargetSelector? SettlersOreTargets,
        Func<Vector2, string, bool> PointIsInClickableArea,
        ClickLabelInteractionService LabelInteraction,
        OffscreenStickyTargetHandler StickyTargets,
        PathfindingService PathfindingService,
        Action<string> DebugLog,
        Action<string> HoldDebugTelemetryAfterSuccess,
        ClickDebugPublicationService ClickDebugPublisher,
        Func<Vector2, string, bool>? IsClientPointClickable = null);

    internal sealed class VisibleMechanicCoordinator(VisibleMechanicCoordinatorDependencies dependencies) : IVisibleMechanicRuntimePort
    {
        private const int HiddenFallbackCandidateCacheWindowMs = 150;
        private const int VisibleMechanicCandidateCacheWindowMs = 250;

        private readonly record struct SettlersClickPlan(Entity? Entity, bool UseHoldClick, bool CaptureClickDebug);

        private readonly VisibleMechanicCacheState cacheState = new();
        private readonly VisibleMechanicCoordinatorDependencies _dependencies = dependencies;
        private CursedCurrencyTargetSelector? CursedCurrencyTargets => HostGame.IsPoE2 ? null : field ??= new(new CursedCurrencyTargetSelectorDependencies(
            _dependencies.Settings,
            _dependencies.GameController,
            _dependencies.DebugLog,
            _dependencies.PointIsInClickableArea,
            _dependencies.IsClientPointClickable));

        public Entity? ResolveNextShrineCandidate()
        {
            if (!_dependencies.Settings.ClickShrines.Value)
                return null;

            RectangleF windowArea = GameWindowRectResolver.Resolve(_dependencies.GameController);
            Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
            Vector2 cursorAbsolute = ManualCursorSelectionMath.GetCursorAbsolutePosition();
            return _dependencies.ShrineService.GetNearestClickableShrine(
                isInClickableArea: pos => _dependencies.PointIsInClickableArea(pos, MechanicIds.Shrines),
                cursorDistanceResolver: shrine =>
                {
                    if (!TryProjectEntityScreenAbsolute(shrine, windowTopLeft, out Vector2 shrineScreenAbsolute))
                        return float.MaxValue;

                    return ManualCursorSelectionMath.GetManualCursorDistanceSquaredInEitherSpace(cursorAbsolute, shrineScreenAbsolute, windowTopLeft);
                },
                isDistanceEligible: distance => !_dependencies.Settings.ClickDistanceEnabled.Value
                    || distance <= _dependencies.Settings.ClickDistance.Value);
        }

        public bool HasClickableShrine()
            => ResolveNextShrineCandidate() != null;

        public Entity? ResolveShrineNearCursor(Vector2 cursorAbsolute, Vector2 windowTopLeft)
        {
            if (!_dependencies.Settings.ClickShrines.Value)
                return null;
            return _dependencies.ShrineService.GetNearestClickableShrine(
                isInClickableArea: pos => _dependencies.PointIsInClickableArea(pos, MechanicIds.Shrines),
                cursorDistanceResolver: shrine => TryProjectEntityScreenAbsolute(shrine, windowTopLeft, out Vector2 position)
                    ? ManualCursorSelectionMath.GetManualCursorDistanceSquaredInEitherSpace(cursorAbsolute, position, windowTopLeft)
                    : float.MaxValue,
                isDistanceEligible: distance => !_dependencies.Settings.ClickDistanceEnabled.Value
                    || distance <= _dependencies.Settings.ClickDistance.Value,
                prioritizeCursor: true);
        }

        public CursedCurrencyCandidate? ResolveNextCursedCurrencyCandidate()
            => CursedCurrencyTargets?.ResolveNextCandidate();

        public bool TryClickCursedCurrency(CursedCurrencyCandidate candidate)
        {
            if (CursedCurrencyTargets is not { } targets || !targets.TryRefreshCandidate(candidate.Entity, out CursedCurrencyCandidate refreshed))
                return false;

            return TryClickDirectMechanic(refreshed.ClickPosition,
                onSuccess: () => TryHandleSuccessfulMechanicAftermath(refreshed.Entity, invalidateShrineCache: false),
                clientPosition: ToClientClickPosition(refreshed.ClickPosition),
                canDispatchClick: () => targets.IsCurrentTargetAtPosition(
                    refreshed.Entity, refreshed.ClickPosition, tolerancePx: 2f));
        }

        public bool CanClickCursedCurrency(Entity? entity, Vector2 expectedPosition, float tolerancePx)
            => CursedCurrencyTargets?.IsCurrentTargetAtPosition(entity, expectedPosition, tolerancePx) == true;

        public void ResolveVisibleMechanicCandidates(
            out LostShipmentCandidate? lostShipmentCandidate,
            out SettlersOreCandidate? settlersOreCandidate,
            IReadOnlyList<LabelOnGround>? labelsOverride = null)
        {
            WriteSelectionSnapshot(
                ResolveSelectionSnapshot(labelsOverride, useHiddenFallbackCache: false),
                out lostShipmentCandidate,
                out settlersOreCandidate);
        }

        public void ResolveHiddenFallbackCandidates(out LostShipmentCandidate? lostShipmentCandidate, out SettlersOreCandidate? settlersOreCandidate)
        {
            WriteSelectionSnapshot(
                ResolveSelectionSnapshot(labelsOverride: null, useHiddenFallbackCache: true),
                out lostShipmentCandidate,
                out settlersOreCandidate);
        }

        public bool TryClickShrineInteraction(Entity shrine)
        {
            if (!_dependencies.Settings.ClickShrines.Value || !IsWithinSearchRadius(shrine))
                return false;

            if (!TryProjectEntityScreenRaw(shrine, out Vector2 shrineClickPos))
                return false;

            RectangleF window = GameWindowRectResolver.Resolve(_dependencies.GameController);
            if (window.Width <= 0 || window.Height <= 0)
                return false;

            return TryClickDirectMechanic(shrineClickPos + new Vector2(window.X, window.Y),
                onSuccess: () => TryHandleSuccessfulMechanicAftermath(shrine, invalidateShrineCache: true),
                clientPosition: shrineClickPos, canDispatchClick: () => _dependencies.Settings.ClickShrines.Value
                    && ShrineService.IsClickableShrineCandidate(shrine));
        }

        public bool TryClickLostShipmentInteraction(LostShipmentCandidate candidate)
        {
            if (!_dependencies.Settings.ClickLostShipmentCrates.Value || !IsWithinSearchRadius(candidate.Entity))
                return false;

            _dependencies.DebugLog("[ProcessRegularClick] Clicking Lost Shipment candidate via ItemOnGround position.");
            return TryClickDirectMechanic(candidate.ClickPosition,
                onSuccess: () => TryHandleSuccessfulMechanicAftermath(candidate.Entity, invalidateShrineCache: false),
                clientPosition: ToClientClickPosition(candidate.ClickPosition), canDispatchClick: () => _dependencies.Settings.ClickLostShipmentCrates.Value);
        }

        public bool TryClickSettlersOre(SettlersOreCandidate candidate)
        {
            if (!SettlersMechanicPolicy.IsEnabled(SettlersClickFlags.From(_dependencies.Settings), candidate.MechanicId)
                || !IsWithinSearchRadius(candidate.Entity))
                return false;

            if (!TryBuildSettlersClickPlan(candidate, out SettlersClickPlan plan))
                return false;

            if (!TryExecuteSettlersClick(candidate, plan))
                return false;

            TryHandleSuccessfulMechanicAftermath(plan.Entity, invalidateShrineCache: false);

            return true;
        }

        private void PublishSettlersCandidateDebug(string stage, SettlersOreCandidate candidate, string notes)
        {
            _dependencies.ClickDebugPublisher.PublishSettlersClickDebugSnapshot(
                stage: stage,
                mechanicId: candidate.MechanicId,
                entityPath: candidate.EntityPath,
                distance: candidate.Distance,
                worldScreenRaw: candidate.WorldScreenRaw,
                worldScreenAbsolute: candidate.WorldScreenAbsolute,
                resolvedClickPoint: candidate.ClickPosition,
                resolved: true,
                notes: notes);
        }

        private bool TryBuildSettlersClickPlan(
            SettlersOreCandidate candidate,
            out SettlersClickPlan plan)
        {
            Entity? entity = candidate.Entity;
            plan = default;

            if (!IsSettlersCandidateTargetable(candidate, entity))
                return false;

            _dependencies.DebugLog($"[ProcessRegularClick] Clicking settlers ore candidate ({candidate.MechanicId}) via entity position.");
            bool captureClickDebug = _dependencies.ClickDebugPublisher.ShouldCaptureClickDebug();
            if (captureClickDebug)
                PublishSettlersCandidateDebug("ClickAttempt", candidate, "Attempting settlers click");

            plan = new SettlersClickPlan(
                Entity: entity,
                UseHoldClick: SettlersMechanicPolicy.RequiresHoldClick(candidate.MechanicId),
                CaptureClickDebug: captureClickDebug);

            return true;
        }

        private bool TryExecuteSettlersClick(SettlersOreCandidate candidate, SettlersClickPlan plan)
        {
            bool clicked = _dependencies.LabelInteraction.PerformMechanicInteraction(
                candidate.ClickPosition,
                plan.UseHoldClick,
                clientClickPosition: ToClientClickPosition(candidate.ClickPosition),
                canDispatchClick: () => SettlersMechanicPolicy.IsEnabled(SettlersClickFlags.From(_dependencies.Settings), candidate.MechanicId));

            if (!clicked)
                return false;

            if (plan.CaptureClickDebug)
                PublishSettlersCandidateDebug("ClickSuccess", candidate, "Settlers click completed");

            return true;
        }

        private bool TryClickDirectMechanic(Vector2 clickPosition, Action onSuccess, Vector2? clientPosition = null, Func<bool>? canDispatchClick = null)
        {
            if (!_dependencies.LabelInteraction.PerformMechanicClick(clickPosition, clientClickPosition: clientPosition, canDispatchClick: canDispatchClick))
                return false;

            onSuccess();
            return true;
        }

        private bool IsSettlersCandidateTargetable(SettlersOreCandidate candidate, Entity? entity)
        {
            if (entity == null)
                return true;

            if (DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool isTargetable) && isTargetable)
                return true;

            _dependencies.DebugLog($"[ProcessRegularClick] Skipping settlers ore candidate ({candidate.MechanicId}) because entity is not targetable.");
            return false;
        }

        private int GetVisibleMechanicLabelCount(IReadOnlyList<LabelOnGround>? labelsOverride)
            => labelsOverride?.Count
                ?? _dependencies.GameController?.Game?.IngameState?.IngameUi?.ItemsOnGroundLabels?.Count
                ?? 0;

        private VisibleMechanicSelectionSnapshot ResolveSelectionSnapshot(
            IReadOnlyList<LabelOnGround>? labelsOverride,
            bool useHiddenFallbackCache)
        {
            int labelCount = GetVisibleMechanicLabelCount(labelsOverride);
            long now = Environment.TickCount64;

            if (TryResolveCachedCandidates(now, labelCount, useHiddenFallbackCache, out LostShipmentCandidate? cachedLostShipment, out SettlersOreCandidate? cachedSettlers))
                return new VisibleMechanicSelectionSnapshot(cachedLostShipment, cachedSettlers);

            return ResolveFreshSelectionSnapshot(now, labelCount, labelsOverride, useHiddenFallbackCache);
        }

        private VisibleMechanicSelectionSnapshot ResolveFreshSelectionSnapshot(
            long now,
            int labelCount,
            IReadOnlyList<LabelOnGround>? labelsOverride,
            bool useHiddenFallbackCache)
        {
            LostShipmentCandidate? lostShipmentCandidate = ResolveLostShipmentCandidate(useHiddenFallbackCache, labelsOverride);
            SettlersOreCandidate? settlersOreCandidate = _dependencies.SettlersOreTargets?.ResolveNextSettlersOreCandidate();

            if (useHiddenFallbackCache)
                cacheState.StoreHiddenFallbackCandidates(now, labelCount, lostShipmentCandidate, settlersOreCandidate);
            else
                cacheState.StoreVisibleCandidates(now, labelCount, lostShipmentCandidate, settlersOreCandidate);

            return new VisibleMechanicSelectionSnapshot(lostShipmentCandidate, settlersOreCandidate);
        }

        private static void WriteSelectionSnapshot(
            VisibleMechanicSelectionSnapshot snapshot,
            out LostShipmentCandidate? lostShipmentCandidate,
            out SettlersOreCandidate? settlersOreCandidate)
        {
            lostShipmentCandidate = snapshot.LostShipment;
            settlersOreCandidate = snapshot.Settlers;
        }

        private bool TryResolveCachedCandidates(
            long now,
            int labelCount,
            bool useHiddenFallbackCache,
            out LostShipmentCandidate? lostShipmentCandidate,
            out SettlersOreCandidate? settlersOreCandidate)
        {
            if (useHiddenFallbackCache)
            {
                bool found = cacheState.TryGetHiddenFallbackCandidates(
                    now,
                    labelCount,
                    HiddenFallbackCandidateCacheWindowMs,
                    out lostShipmentCandidate,
                    out settlersOreCandidate);
                if (found)
                {
                    if (lostShipmentCandidate.HasValue && !IsWithinSearchRadius(lostShipmentCandidate.Value.Entity))
                        lostShipmentCandidate = null;
                    if (settlersOreCandidate.HasValue && !IsWithinSearchRadius(settlersOreCandidate.Value.Entity))
                        settlersOreCandidate = null;
                }
                return found;
            }

            return cacheState.TryGetVisibleCandidates(
                now,
                labelCount,
                VisibleMechanicCandidateCacheWindowMs,
                IsLostShipmentCandidateUsable,
                IsSettlersCandidateUsable,
                out lostShipmentCandidate,
                out settlersOreCandidate);
        }

        private LostShipmentCandidate? ResolveLostShipmentCandidate(bool useHiddenFallbackCache, IReadOnlyList<LabelOnGround>? labelsOverride)
            => useHiddenFallbackCache
                ? _dependencies.LostShipmentTargets?.ResolveNextLostShipmentCandidate()
                : _dependencies.LostShipmentTargets?.ResolveNextLostShipmentCandidate(labelsOverride);

        public void HandleSuccessfulMechanicEntityClick(Entity? entity)
        {
            TryHandleSuccessfulMechanicAftermath(entity, invalidateShrineCache: false);
        }

        public void HandleSuccessfulShrineClick(Entity? shrine)
        {
            TryHandleSuccessfulMechanicAftermath(shrine, invalidateShrineCache: true);
        }

        private bool TryHandleSuccessfulMechanicAftermath(Entity? entity, bool invalidateShrineCache)
        {
            if (entity == null)
                return false;

            HandleSuccessfulMechanicAftermath(
                DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string entityPath)
                    ? entityPath
                    : string.Empty,
                _dependencies.StickyTargets.IsStickyTarget(entity),
                invalidateShrineCache);
            return true;
        }

        private void HandleSuccessfulMechanicAftermath(
            string? entityPath,
            bool isStickyTarget,
            bool invalidateShrineCache)
        {
            ApplySuccessfulMechanicAftermath(new SuccessfulInteractionAftermath(
                Reason: BuildSuccessfulMechanicClickReason(entityPath),
                ShouldClearStickyTarget: isStickyTarget,
                ShouldClearPath: _dependencies.Settings.WalkTowardOffscreenLabels.Value,
                ShouldInvalidateShrineCache: invalidateShrineCache));
        }

        private static string BuildSuccessfulMechanicClickReason(string? entityPath)
        {
            string resolvedEntityPath = entityPath ?? string.Empty;
            return string.IsNullOrWhiteSpace(resolvedEntityPath)
                ? "Successful mechanic click"
                : $"Successful mechanic click: {resolvedEntityPath}";
        }

        private void ApplySuccessfulMechanicAftermath(SuccessfulInteractionAftermath aftermath)
            => SuccessfulInteractionAftermathApplier.Apply(
                aftermath,
                _dependencies.HoldDebugTelemetryAfterSuccess,
                clearStickyTarget: _dependencies.StickyTargets.ClearStickyOffscreenTarget,
                clearPath: _dependencies.PathfindingService.ClearLatestPath,
                invalidateShrineCache: () => _dependencies.ShrineService.InvalidateCache());

        private bool IsLostShipmentCandidateUsable(LostShipmentCandidate? candidate)
        {
            if (!candidate.HasValue)
                return true;

            Entity entity = candidate.Value.Entity;
            return entity != null
                && IsWithinSearchRadius(entity)
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool isValid)
                && isValid
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsOpened, out bool isOpened)
                && !isOpened;
        }

        private bool IsSettlersCandidateUsable(SettlersOreCandidate? candidate)
        {
            if (!candidate.HasValue)
                return true;

            Entity entity = candidate.Value.Entity;
            return entity != null
                && IsWithinSearchRadius(entity)
                && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool isValid)
                && isValid;
        }

        private bool IsWithinSearchRadius(Entity? entity)
            => ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Settings, entity);

        private Vector2 ToClientClickPosition(Vector2 desktopPoint)
        {
            RectangleF window = GameWindowRectResolver.Resolve(_dependencies.GameController);
            return CoordinateSpace.ToClient(desktopPoint, new Vector2(window.X, window.Y));
        }

        private bool TryProjectEntityScreenRaw(Entity entity, out Vector2 screenPosition)
            => EntityScreenProjection.TryProjectEntityScreen(_dependencies.GameController, entity, out screenPosition);

        private bool TryProjectEntityScreenAbsolute(Entity entity, Vector2 windowTopLeft, out Vector2 absolutePosition)
        {
            absolutePosition = default;
            if (!EntityScreenProjection.TryProjectEntityScreen(_dependencies.GameController, entity, out Vector2 screenPosition))
                return false;

            absolutePosition = new(screenPosition.X + windowTopLeft.X, screenPosition.Y + windowTopLeft.Y);
            return true;
        }

    }
}
