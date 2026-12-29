namespace ClickIt.Features.Click.Core
{
    internal sealed class InteractionExecutionEngine(ClickRuntimeEngineDependencies dependencies)
    {
        private readonly ClickRuntimeEngineDependencies _dependencies = dependencies;

        private ClickStageMeasurement Measure(int stage)
            => new(_dependencies.Telemetry.RecordBreakdownStage, stage);

        public ExecutionResult Execute(ClickTickContext context, ClickCandidates candidates, DecisionResult decision, bool activeEssence = false)
        {
            long movementRevision = _dependencies.Pathing.OffscreenPathing.KeyboardMovementRevision;
            try
            {
                // Ordered decision chain (mechanics → blight → label → walk).
                using (Measure(PerformanceMonitor.ClickBlightActionStageIndex))
                    if (TryHandleBlightBlocking(context))
                        return StopExecution();

                if (activeEssence)
                    return ExecuteVisibleRemainder(context, candidates);

                if (!context.IsPostChestLootSettleBlocking && _dependencies.Selection.TryRankedExpedition?.Invoke(context, candidates) == true)
                    return StopExecution();

                var settings = _dependencies.Policy.Settings;
                if (settings.WalkTowardOffscreenLabels.Value
                    && settings.PrioritizeOnscreenClickableMechanicsOverPathfinding?.Value != true
                    && (candidates.NextLabel != null || candidates.SettlersOre.HasValue || candidates.LostShipment.HasValue
                        || context.NextShrine != null)
                    && !candidates.CursedCurrency.HasValue)
                {
                    using var traversal = Measure(PerformanceMonitor.ClickTraversalStageIndex);
                    if (_dependencies.Pathing.OffscreenPathing.TryHandleRankedWalkTarget(context, candidates))
                        return StopExecution();
                }

                using (Measure(PerformanceMonitor.ClickMechanicActionStageIndex))
                    if (TryExecuteMechanicSelections(context, candidates, decision, hiddenFallback: !decision.GroundItemsVisible))
                        return StopExecution();

                using (Measure(PerformanceMonitor.ClickBlightActionStageIndex))
                    if (TryProgressBlightBuilding(context))
                        return StopExecution();

                return decision.GroundItemsVisible
                    ? ExecuteVisibleRemainder(context, candidates)
                    : ExecuteHiddenRemainder(context, candidates);
            }
            finally
            {
                _dependencies.Pathing.OffscreenPathing.StopKeyboardMovementIfUnchanged(movementRevision);
            }
        }

        private bool TryWalkTowardOffscreenTarget(Entity? target = null, bool walkingToBlightTower = false, RectangleF? blightRegion = null)
        {
            using var timing = Measure(PerformanceMonitor.ClickTraversalStageIndex);
            return _dependencies.Pathing.OffscreenPathing.TryWalkTowardOffscreenTarget(target, walkingToBlightTower, blightRegion);
        }

        private bool TryHandleStickyOffscreenTarget(ClickTickContext context)
        {
            using var timing = Measure(PerformanceMonitor.ClickTraversalStageIndex);
            return _dependencies.Pathing.OffscreenPathing.TryHandleStickyOffscreenTarget(context.WindowTopLeft, context.AllLabels);
        }

        private bool TryHandleBlightBlocking(ClickTickContext context)
        {
            if (!_dependencies.Policy.Settings.BlightBlockOtherInteractions.Value
                || _dependencies.Mechanics.TryProgressBlightBuilding == null
                || (_dependencies.Mechanics.IsBlightEncounterActive?.Invoke() != true))
                return false;

            if (!TryProgressBlightBuilding(context))
            {
                Entity? blightTarget = _dependencies.Mechanics.GetBlightPathfindTarget?.Invoke();
                if (blightTarget != null)
                    WalkTowardEntity(blightTarget, MechanicIds.Blight);
            }
            return true;
        }

        private bool IsBlockedByPostChestLootSettlement(ClickTickContext context, string? mechanicId, Entity? entity)
        {
            if (!context.IsPostChestLootSettleBlocking)
                return false;

            if (_dependencies.Selection.ChestLootSettlement.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(mechanicId, entity, out string bypassDecision))
                return false;

            if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                    "PostChestLootSettleBlocked",
                    $"{context.ChestLootSettleReason} | nearby-bypass:{bypassDecision}",
                    mechanicId);
            return true;
        }

        private bool TryExecuteSettlersHidden(ClickTickContext context, SettlersOreCandidate candidate)
        {
            return TryExecuteSettlers(context, candidate, hiddenFallback: true);
        }

        private bool TryExecuteSettlersVisible(ClickTickContext context, SettlersOreCandidate candidate)
            => TryExecuteSettlers(context, candidate, hiddenFallback: false);

        private bool TryExecuteSettlers(ClickTickContext context, SettlersOreCandidate candidate, bool hiddenFallback)
        {
            bool clicked = !IsBlockedByPostChestLootSettlement(context, candidate.MechanicId, candidate.Entity)
                && _dependencies.Selection.VisibleMechanics.TryClickSettlersOre(candidate);
            if (!hiddenFallback)
                return clicked;

            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                clicked ? "HiddenSettlersFallback" : "HiddenSettlersFallbackSkipped",
                clicked ? "Using hidden settlers candidate" : "Hidden settlers candidate was not targetable/valid at click time",
                candidate.MechanicId);
            return clicked;
        }

        private bool TryExecuteLostShipment(ClickTickContext context, LostShipmentCandidate candidate)
        {
            if (IsBlockedByPostChestLootSettlement(context, MechanicIds.LostShipment, candidate.Entity))
                return false;

            return _dependencies.Selection.VisibleMechanics.TryClickLostShipmentInteraction(candidate);
        }

        private bool TryExecuteCursedCurrency(ClickTickContext context, CursedCurrencyCandidate candidate)
        {
            if (IsBlockedByPostChestLootSettlement(context, MechanicIds.UltimatumCursedCurrency, candidate.Entity))
                return false;

            return _dependencies.Selection.VisibleMechanics.TryClickCursedCurrency(candidate);
        }

        private bool TryExecuteShrine(ClickTickContext context)
        {
            if (context.NextShrine == null)
                return false;
            if (IsBlockedByPostChestLootSettlement(context, MechanicIds.Shrines, context.NextShrine))
                return false;

            return _dependencies.Selection.VisibleMechanics.TryClickShrineInteraction(context.NextShrine);
        }

        private static ExecutionResult StopExecution()
        {
            return new ExecutionResult(false);
        }

        private bool TryExecuteMechanicSelections(ClickTickContext context, ClickCandidates candidates, DecisionResult decision, bool hiddenFallback)
        {
            bool fallback = MechanicIds.GetFallbackTier(candidates.NextLabelMechanicId) > 0;
            if (decision.TryCursedCurrency && candidates.CursedCurrency is { } cursedCurrency)
            {
                bool clicked = TryExecuteCursedCurrency(context, cursedCurrency);
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                    clicked ? "UltimatumCursedCurrencyClicked" : "UltimatumCursedCurrencyClickRetry",
                    clicked ? "Cursed Currency was clicked" : "Cursed Currency remained the selected target; retrying next tick",
                    MechanicIds.UltimatumCursedCurrency);
                // A stale click point must not let an unrelated action or traversal steal this encounter's tick.
                return true;
            }

            if ((decision.TrySettlers || fallback) && candidates.SettlersOre.HasValue)
            {
                bool clicked = hiddenFallback
                    ? TryExecuteSettlersHidden(context, candidates.SettlersOre.Value)
                    : TryExecuteSettlersVisible(context, candidates.SettlersOre.Value);
                if (clicked)
                    return true;
            }

            if ((decision.TryLostShipment || fallback) && candidates.LostShipment.HasValue)
                if (TryExecuteLostShipment(context, candidates.LostShipment.Value))
                    return true;


            if ((decision.TryShrine || fallback) && context.NextShrine != null)
                if (TryExecuteShrine(context))
                    return true;


            return false;
        }

        private bool WalkTowardEntity(Entity entity, string? mechanicId)
        {
            bool blight = mechanicId == MechanicIds.Blight;
            if (blight ? !_dependencies.Policy.Settings.BlightPathfindToBuild.Value
                : !_dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value)
                return false;

            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                "WalkTowardEntity", $"Pathfinding toward entity", mechanicId ?? string.Empty);
            return TryWalkTowardOffscreenTarget(entity, walkingToBlightTower: blight);
        }

        // Unified click-vs-walk decision for a selected label, shared by the visible and hidden ground-item paths: click the label in place when its click point resolves into a clickable area; otherwise pathfind toward its entity. When it resolves clickable, the client-space click point is also returned so the caller does not resolve it a second time.
        private bool TryPathfindToLabelInsteadOfClick(
            ClickTickContext context,
            LabelOnGround label,
            string? mechanicId,
            Entity? entity,
            out bool hasClickableClickPos,
            out Vector2 clientClickPos,
            out bool settleBlocked)
        {
            hasClickableClickPos = false;
            clientClickPos = default;
            settleBlocked = false;

            if (!_dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value || entity == null)
                return false;

            // During the post-chest-loot-settle wait a label is only clicked or walked when it is within the nearby-mechanics bypass distance; a farther target consumes the tick waiting for drops to settle instead of pathfinding off-screen.
            if (IsBlockedByPostChestLootSettlement(context, mechanicId, entity))
            {
                settleBlocked = true;
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                    "PostChestLootSettleBlocked", context.ChestLootSettleReason, mechanicId);
                return true;
            }
            if (mechanicId is MechanicIds.AltarsEaterOfWorlds or MechanicIds.AltarsSearingExarch
                    && _dependencies.Mechanics.AltarAutomation?.ShouldApproachAltar(entity) == true)
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                    "WalkTowardAltar", "Altar choice controls are not clickable; pathfinding toward the altar", mechanicId);
                TryWalkTowardOffscreenTarget(entity);
                return true;
            }

            using (Measure(PerformanceMonitor.ClickResolveStageIndex))
            {
                (bool resolved, Vector2 clickPos) = _dependencies.Selection.LabelInteraction.TryResolveLabelClickPositionResult(
                    label, mechanicId, default, context.AllLabels);
                if (resolved && _dependencies.Policy.PointIsInClickableArea(clickPos, mechanicId ?? string.Empty))
                {
                    hasClickableClickPos = true;
                    clientClickPos = clickPos;
                    return false;
                }
            }

            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                "WalkTowardLabel", "Label not clickable in place; pathfinding toward entity", mechanicId);
            return TryWalkTowardOffscreenTarget(entity);
        }

        private bool TryPublishPostChestLootSettleBlock(ClickTickContext context)
        {
            if (!context.IsPostChestLootSettleBlocking)
                return false;

            string chestLootSettleReason = context.ChestLootSettleReason;
            _dependencies.Telemetry.DebugLog($"[ProcessRegularClick] Skipping click attempt while {chestLootSettleReason}.");
            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("PostChestLootSettleBlocked", chestLootSettleReason, null);
            return true;
        }

        private ExecutionResult ExecuteHiddenRemainder(ClickTickContext context, ClickCandidates candidates)
        {
            if (candidates.NextLabel != null)
            {
                _dependencies.Telemetry.DebugLog("[ExecuteHidden] NextLabel exists, checking clickability");
                if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("HiddenLabelCheck",
                        $"label has entity={DynamicAccess.TryGetLabelItemOnGround(candidates.NextLabel, out _)} mechanic={candidates.NextLabelMechanicId}", candidates.NextLabelMechanicId);
                DynamicAccess.TryGetLabelItemOnGround(candidates.NextLabel, out Entity? labelEntity);
                if (!IsWithinSearchRadius(labelEntity, candidates.NextLabelMechanicId))
                    return StopExecution();
                if (labelEntity != null && MechanicIds.GetFallbackTier(candidates.NextLabelMechanicId) == 0
                    && TryPathfindToLabelInsteadOfClick(context, candidates.NextLabel, candidates.NextLabelMechanicId, labelEntity,
                    out _, out _, out _))
                    return StopExecution();
            }
            else
            {
                _dependencies.Telemetry.DebugLog("[ExecuteHidden] No NextLabel in candidates");
                if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("HiddenLabelNull",
                        $"labelsInContext={context.AllLabels?.Count ?? 0} settlers={candidates.SettlersOre.HasValue} lostShipment={candidates.LostShipment.HasValue}", null);
            }

            // Hidden item labels may be approached during the nearby bypass, but the
            // item cannot be clicked until ground-item labels are visible again.
            if (TryPublishPostChestLootSettleBlock(context))
                return StopExecution();

            if (_dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value)
            {
                _dependencies.Telemetry.DebugLog($"[ExecuteHidden] Calling TryWalkTowardOffscreenTarget (no target)");
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("HiddenFallbackWalk",
                    "Calling TryWalkTowardOffscreenTarget with no preferred target", null);
                TryWalkTowardOffscreenTarget();
            }
            else
            {
                _dependencies.Telemetry.DebugLog($"[ExecuteHidden] WalkTowardOffscreenLabels is OFF");
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("HiddenWalkDisabled",
                    "WalkTowardOffscreenLabels setting is OFF", null);
            }

            _dependencies.Telemetry.DebugLog("[ProcessRegularClick] Ground items not visible, breaking");
            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("GroundItemsHiddenExit", "No clickable hidden fallback selected", null);
            return StopExecution();
        }

        private ExecutionResult ExecuteVisibleRemainder(ClickTickContext context, ClickCandidates candidates)
        {
            if (candidates.NextLabel == null)
                return HandleNoVisibleLabel(context);

            string? fallbackId = candidates.NextLabelMechanicId;
            if (MechanicIds.GetFallbackTier(fallbackId) > 0 && fallbackId != null)
            {
                bool enabled = fallbackId switch
                {
                    MechanicIds.Simulacrum => _dependencies.Policy.Settings.ClickSimulacrum.Value,
                    MechanicIds.DelveCrawler => _dependencies.Policy.Settings.ClickDelveCrawler.Value,
                    MechanicIds.IceCavesFossil => _dependencies.Policy.Settings.ClickDelveSpawners.Value,
                    _ => _dependencies.Policy.Settings.ClickFates.Value
                };
                if (!enabled || _dependencies.Selection.LabelInteractionPort.GetMechanicIdForLabel(candidates.NextLabel) != fallbackId)
                    return StopExecution();
                if (TryResolveVisibleFallbackCompetitor(context, candidates, fallbackId, out ClickCandidates competitor, out Entity? competitorEntity, out Vector2 competitorPoint))
                    return HandleVisibleLabel(context, competitor, competitorEntity, hasClickableClickPos: true, clientClickPos: competitorPoint);
                if (TryPublishPostChestLootSettleBlock(context))
                    return StopExecution();
                using (Measure(PerformanceMonitor.ClickTraversalStageIndex))
                    if (_dependencies.Pathing.OffscreenPathing.TryHandleHigherPriorityWalkTarget(fallbackId))
                        return StopExecution();
                if (fallbackId == MechanicIds.Simulacrum
                    && !_dependencies.Selection.ChestLootSettlement.CanStartSimulacrumRound(
                        candidates.NextLabel, Environment.TickCount64, out string settlementReason))
                {
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                        "SimulacrumDropsSettling", settlementReason, fallbackId);
                    return StopExecution();
                }
            }

            // Unified clickability check: if the selected label's click position is not in a clickable area, pathfind toward its entity instead of attempting a click that would fail.
            DynamicAccess.TryGetLabelItemOnGround(candidates.NextLabel, out Entity? nextLabelItem);
            if (!IsWithinSearchRadius(nextLabelItem, candidates.NextLabelMechanicId))
            {
                if (fallbackId == MechanicIds.Simulacrum && nextLabelItem != null
                    && _dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value)
                    WalkTowardEntity(nextLabelItem, fallbackId);
                return StopExecution();
            }
            if (TryPathfindToLabelInsteadOfClick(context, candidates.NextLabel, candidates.NextLabelMechanicId, nextLabelItem,
                out bool hasClickableClickPos, out Vector2 clientClickPos, out _))
                return StopExecution();

            return HandleVisibleLabel(context, candidates, nextLabelItem, hasClickableClickPos, clientClickPos);
        }

        private bool TryResolveVisibleFallbackCompetitor(
            ClickTickContext context, ClickCandidates candidates, string fallbackId, out ClickCandidates competitor,
            out Entity? competitorEntity, out Vector2 clientPoint)
        {
            competitor = default;
            competitorEntity = null;
            clientPoint = default;
            if (context.AllLabels is not { } labels)
                return false;

            // A traversal search excludes click-ready labels, so recheck the live labels first.
            bool? encounterComplete = null;
            for (int i = 0; i < labels.Count; i++)
            {
                LabelOnGround label = labels[i];
                if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity) || entity == null
                    || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) || !valid
                    || !DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                    || !ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Policy.Settings, entity)
                    || (_dependencies.Selection.LabelInteraction.IsLockedDelveChest(entity)
                        && !(encounterComplete ??= MechanicClassifier.HasVisibleDelveCompletionLabel(labels))))
                    continue;

                bool isChest = MechanicIds.IsDelveRewardChestPath(path);
                if (isChest && !MechanicClassifier.IsUnopenedTargetableChest(entity))
                    continue;
                bool isGroundAzurite = fallbackId == MechanicIds.DelveCrawler && MechanicIds.IsDelveAzuriteShardPath(path);
                if (isGroundAzurite)
                {
                    if (!_dependencies.Policy.Settings.ClickAzuriteOnGround.Value)
                        continue;
                    bool hasForce = MechanicClassifier.TryReadGroundAzuriteForce(entity, out int force);
                    if (!hasForce || force != 0)
                    {
                        if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
                            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("GroundAzuriteSkipped",
                                hasForce ? $"Magnetic.Force={force}" : "Magnetic.Force unavailable", MechanicIds.DelveAzuriteOnGround);
                        continue;
                    }
                }
                bool isWorldItem = !isGroundAzurite
                    && DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Type, out object? rawType)
                    && rawType is EntityType.WorldItem;
                bool isFatesCard = MechanicIds.IsFatesCardPath(path);
                if (!isChest && !isWorldItem && !isFatesCard && !isGroundAzurite && fallbackId != MechanicIds.IceCavesFossil)
                    continue;

                string? mechanicId = _dependencies.Selection.LabelInteractionPort.GetMechanicIdForLabel(label);
                if (string.IsNullOrWhiteSpace(mechanicId)
                    || (isGroundAzurite && mechanicId != MechanicIds.DelveAzuriteOnGround)
                    || (isWorldItem && mechanicId != MechanicIds.Items)
                    || (!isChest && !isWorldItem && !isGroundAzurite && (mechanicId != (isFatesCard ? MechanicIds.Fates : MechanicIds.Essences)
                        || !DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsTargetable, out bool targetable) || !targetable))
                    || !_dependencies.Selection.LabelInteraction.CanSelectLabel(label, mechanicId)
                    || IsBlockedByPostChestLootSettlement(context, mechanicId, entity))
                    continue;
                (bool resolved, Vector2 point) = _dependencies.Selection.LabelInteraction
                    .TryResolveLabelClickPositionResult(label, mechanicId, context.WindowTopLeft, labels);
                if (!resolved)
                    continue;

                competitor = candidates with { NextLabel = label, NextLabelMechanicId = mechanicId };
                competitorEntity = entity;
                clientPoint = point - context.WindowTopLeft;
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("FallbackDeferred", path, mechanicId);
                return true;
            }
            return false;
        }

        private bool IsWithinSearchRadius(Entity? entity, string? mechanicId)
        {
            if (ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Policy.Settings, entity))
                return true;

            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                "SearchRadiusBlocked", "Selected target is outside the enabled search radius", mechanicId);
            return false;
        }

        private bool TryProgressBlightBuilding(ClickTickContext context)
        {
            if (_dependencies.Mechanics.TryProgressBlightBuilding == null)
                return false;

            BlightBuildAction action = _dependencies.Mechanics.TryProgressBlightBuilding();
            Vector2 clickPos = action.ClickPosition;

            switch (action.Kind)
            {
                case BlightBuildActionKind.ClickPosition:
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                        "BlightBuildClick", $"{action.DebugMessage} ({clickPos.X:0.0},{clickPos.Y:0.0})", MechanicIds.Blight);
                    if (action.IsMenuClick)
                    {
                        bool clicked = action.ValidateHover != null && _dependencies.Selection.LabelInteraction
                            .PerformMechanicClick(clickPos + context.WindowTopLeft,
                                validateSettledHover: action.ValidateHover, clientClickPosition: clickPos);
                        if (!clicked)
                        {
                            action.OnRejected?.Invoke();
                            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                                "BlightMenuClickRejected", "The planned tower control did not pass pre-click validation.", MechanicIds.Blight);
                        }
                    }
                    else
                        _dependencies.Pathing.OffscreenPathing.TryBlightGroundClick(clickPos, IntervalKind.Click);
                    return true;

                case BlightBuildActionKind.WalkToTarget:
                    {
                        _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                            "BlightBuildWalk", action.DebugMessage ?? "Walking toward foundation", MechanicIds.Blight);
                        Entity? walkTarget = _dependencies.Mechanics.GetBlightPathfindTarget?.Invoke();
                        if (walkTarget != null)
                        {
                            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                                "BlightBuildWalk", "walkTarget found, calling WalkTowardEntity", MechanicIds.Blight);
                            TryWalkTowardOffscreenTarget(
                                walkTarget, walkingToBlightTower: true, blightRegion: action.WalkRegion);
                        }
                        else
                        {
                            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                                "BlightBuildWalk", "walkTarget=null - GetPathfindingTargetEntity returned null (entity on screen or no target)", MechanicIds.Blight);
                        }
                        // The walk was already performed; report handled so the caller's fallback does not issue a second redundant walk click on the same target.
                        return true;
                    }

                case BlightBuildActionKind.WalkToPosition:
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                        "BlightBuildWalk", action.DebugMessage ?? "Walking toward foundation position", MechanicIds.Blight);
                    using (Measure(PerformanceMonitor.ClickTraversalStageIndex))
                        _dependencies.Pathing.OffscreenPathing.TryWalkTowardGridPosition(action.GridPosition, action.WalkRegion);
                    return true;

                case BlightBuildActionKind.Complete:
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                        "BlightBuildComplete", action.DebugMessage ?? "Build step completed", MechanicIds.Blight);
                    return true;

                case BlightBuildActionKind.Error:
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(
                        "BlightBuildError", action.DebugMessage ?? "Unknown error", MechanicIds.Blight);
                    return false;

                case BlightBuildActionKind.None:
                default:
                    return false;
            }
        }

        private ExecutionResult HandleNoVisibleLabel(ClickTickContext context)
        {
            if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("HandleNoVisibleLabel",
                    $"labelsInContext={context.AllLabels?.Count ?? 0} walkSetting={_dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value} {ClickLabelSelectionMath.DescribeCursorPosition()}", null);

            if (TryPublishPostChestLootSettleBlock(context))
                return StopExecution();

            _dependencies.Selection.LabelInteractionPort.LogSelectionDiagnostics(context.AllLabels, 0, context.AllLabels?.Count ?? 0);
            if (_dependencies.Telemetry.ShouldCaptureClickDebug())
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("NoLabelCandidate", _dependencies.Selection.LabelInteraction.BuildNoLabelDebugSummary(context.AllLabels), null);


            if (_dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value
                && TryHandleStickyOffscreenTarget(context))
                return StopExecution();


            if (_dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value)
            {
                // Pickup-to-next-pathfinding latency: how long after the last successful click the walk path was reached (the delay the user sees between picking up an item and walking to the next).
                long now = Environment.TickCount64;
                long lastClickAtMs = _dependencies.Policy.ClickSuccessAnchor?.Value ?? 0;
                if (lastClickAtMs > 0 && now - lastClickAtMs < 5000)
                {
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("PickupToWalkLatency",
                        $"{now - lastClickAtMs}ms since last successful click | labels={context.AllLabels?.Count ?? 0}", null);
                }
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("VisibleFallbackWalk",
                    $"Calling TryWalkTowardOffscreenTarget (no target) with {context.AllLabels?.Count ?? 0} labels in context", null);
                TryWalkTowardOffscreenTarget();
            }
            else
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("VisibleWalkDisabled",
                    "WalkTowardOffscreenLabels is OFF in HandleNoVisibleLabel", null);
            }

            Entity? blightTarget = _dependencies.Mechanics.GetBlightPathfindTarget?.Invoke();
            if (_dependencies.Policy.Settings.BlightPathfindToBuild.Value && blightTarget != null)
                WalkTowardEntity(blightTarget, MechanicIds.Blight);

            _dependencies.Telemetry.DebugLog("[ProcessRegularClick] No label to click found, breaking");
            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("NoLabelExit", "No label click attempted", null);
            return StopExecution();
        }

        private ExecutionResult HandleVisibleLabel(ClickTickContext context, ClickCandidates candidates, Entity? nextLabelItem, bool hasClickableClickPos, Vector2 clientClickPos)
        {
            LabelOnGround nextLabel = candidates.NextLabel!;

            // A locked strongbox (the strongbox overlay's red frame) cannot be opened, so it is never clicked even if a stale selection cache ranked it; fall through to the no-visible-label path so the plugin still walks toward other targets.
            if (nextLabelItem != null
                && (_dependencies.Selection.LabelInteraction.IsLockedStrongbox(nextLabelItem, context.AllLabels)
                    || (_dependencies.Selection.LabelInteraction.IsLockedDelveChest(nextLabelItem)
                        && !MechanicClassifier.HasVisibleDelveCompletionLabel(context.AllLabels))))
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("LockedChestSkipped",
                    $"Chest is locked - not clickable | {ClickLabelSelectionMath.DescribeLabel(nextLabel)} {ClickLabelSelectionMath.DescribeCursorPosition()}", candidates.NextLabelMechanicId);
                return HandleNoVisibleLabel(context);
            }

            if (IsBlockedByPostChestLootSettlement(context, candidates.NextLabelMechanicId, nextLabelItem))
            {
                string chestLootSettleReason = context.ChestLootSettleReason;
                _dependencies.Telemetry.DebugLog($"[ProcessRegularClick] Skipping click attempt while {chestLootSettleReason}.");
                return StopExecution();
            }

            if (nextLabelItem != null && candidates.NextLabelMechanicId is { } mechanicId)
                _dependencies.Selection.LabelInteractionPort.ObserveTraversalLabel(nextLabel, nextLabelItem, mechanicId);

            bool upgradeHandled;
            bool upgradeNeedsApproach;
            bool specialHandled = false;
            using (Measure(PerformanceMonitor.ClickSpecialLabelStageIndex))
            {
                upgradeHandled = _dependencies.Selection.LabelInteraction.TryHandleLabelUpgrade(nextLabel, candidates.NextLabelMechanicId, context.WindowTopLeft, out _, out upgradeNeedsApproach);
                if (!upgradeHandled)
                    specialHandled = _dependencies.Selection.SpecialLabelInteraction.TryHandle(nextLabel, candidates.NextLabelMechanicId, context.WindowTopLeft);
            }
            if (upgradeHandled)
            {
                if (upgradeNeedsApproach && nextLabelItem != null)
                {
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("WalkTowardCraftingTarget", "Currency controls are blocked. Approaching the target.", candidates.NextLabelMechanicId);
                    WalkTowardEntity(nextLabelItem, candidates.NextLabelMechanicId);
                }
                return StopExecution();
            }
            if (specialHandled)
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("SpecialLabelHandled", "Special label handling consumed click tick", candidates.NextLabelMechanicId);
                return StopExecution();
            }

            // Reuse the client-space click point already resolved by the click-vs-walk check (adding the window top-left) instead of resolving the label a second time.
            bool resolved = true;
            Vector2 clickPos = clientClickPos + context.WindowTopLeft;
            if (!hasClickableClickPos)
            {
                using var timing = Measure(PerformanceMonitor.ClickResolveStageIndex);
                (resolved, clickPos) = _dependencies.Selection.LabelInteraction.TryResolveLabelClickPositionResult(
                    nextLabel, candidates.NextLabelMechanicId, context.WindowTopLeft, context.AllLabels);
            }
            if (!resolved)
                return HandleVisibleLabelResolveFailure(context, candidates, nextLabelItem);

            if (_dependencies.Policy.Settings.PathAroundTerrainBlockedLabels.Value
                && nextLabelItem != null && (candidates.NextLabelMechanicId == MechanicIds.Items || nextLabelItem.Type == EntityType.Chest)
                && _dependencies.Pathing.OffscreenPathing.TryHandleTerrainBlockedLabel(nextLabelItem))
                return StopExecution();

            ClickDebugSnapshot? clickDebug = null;
            if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
            {
                using var timing = Measure(PerformanceMonitor.ClickDebugStageIndex);
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("ClickPointResolved", $"Resolved click point ({clickPos.X:0.0},{clickPos.Y:0.0})", candidates.NextLabelMechanicId);
                clickDebug = _dependencies.Telemetry.ClickDebugPublisher.CaptureLabelClickDebug(
                    "LabelCandidate", candidates.NextLabelMechanicId, nextLabel, clickPos, true,
                    $"Label candidate selected (mechanic: {candidates.NextLabelMechanicId ?? "none"})");
                if (clickDebug != null)
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickDebugSnapshot(clickDebug);
            }

            bool clicked;
            using (Measure(PerformanceMonitor.ClickInputStageIndex))
                clicked = _dependencies.Selection.LabelInteraction.PerformResolvedLabelInteraction(
                    clickPos, nextLabel, candidates.NextLabelMechanicId, clientClickPosition: clickPos - context.WindowTopLeft,
                    allLabels: context.AllLabels);

            if (_dependencies.Telemetry.ClickDebugPublisher.ShouldCaptureClickDebug())
            {
                string stage = clicked ? "ClickExecuted" : "ClickRejected";
                string notes = clicked ? "Input click executed" : "Input click rejected";
                // The label can disappear during dispatch. Reuse the details captured for this attempt.
                if (clickDebug != null)
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickDebugSnapshot(clickDebug with
                    {
                        Stage = stage,
                        Notes = notes,
                        TimestampMs = Environment.TickCount64
                    });
                else
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage(stage, notes, candidates.NextLabelMechanicId);
            }

            if (clicked)
            {
                using var timing = Measure(PerformanceMonitor.ClickAftermathStageIndex);
                _dependencies.Policy.ClickSuccessAnchor?.Mark();
                string mechanicDisplay = string.IsNullOrWhiteSpace(candidates.NextLabelMechanicId)
                    ? "visible-label-click"
                    : candidates.NextLabelMechanicId;
                SuccessfulInteractionAftermathApplier.Apply(
                    new SuccessfulInteractionAftermath(
                        Reason: $"Successful automated click: {mechanicDisplay}",
                        ShouldClearStickyTarget: _dependencies.Pathing.OffscreenPathing.IsStickyTarget(nextLabelItem),
                        ShouldClearPath: _dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value,
                        PendingChestMechanicId: candidates.NextLabelMechanicId,
                        PendingChestLabel: nextLabel,
                        ShouldRecordLeverClick: true),
                    _dependencies.Telemetry.HoldDebugTelemetryAfterSuccess,
                        clearStickyTarget: _dependencies.Pathing.OffscreenPathing.ClearStickyOffscreenTarget,
                        clearPath: _dependencies.Pathing.PathfindingService.ClearLatestPath,
                        markPendingChestOpenConfirmation: _dependencies.Selection.ChestLootSettlement.MarkPendingChestOpenConfirmation,
                        recordLeverClick: _dependencies.Pathing.PathfindingLabelSuppression.RecordLeverClick);
            }

            return new ExecutionResult(clicked);
        }

        private ExecutionResult HandleVisibleLabelResolveFailure(ClickTickContext context, ClickCandidates candidates, Entity? nextLabelItem)
        {
            _dependencies.Telemetry.DebugLog("[ProcessRegularClick] Skipping label: no clickable point inside label bounds.");
            _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("ClickPointResolveFailed", "TryCalculateClickPosition returned false", candidates.NextLabelMechanicId);

            if (candidates.SettlersOre.HasValue
                && OffscreenPathingMath.ShouldFallbackToSettlersEntityClickAfterLabelResolveFailure(candidates.NextLabelMechanicId, candidates.SettlersOre.Value.MechanicId))
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("SettlersEntityFallbackAttempt", "Label unresolved; attempting settlers entity click", candidates.SettlersOre.Value.MechanicId);
                if (!IsBlockedByPostChestLootSettlement(context, candidates.SettlersOre.Value.MechanicId, candidates.SettlersOre.Value.Entity)
                    && _dependencies.Selection.VisibleMechanics.TryClickSettlersOre(candidates.SettlersOre.Value))
                {
                    _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("SettlersEntityFallbackSuccess", "Settlers entity click succeeded after label resolve failure", candidates.SettlersOre.Value.MechanicId);
                    return StopExecution();
                }
            }

            bool shouldContinueEntityPathing = OffscreenPathingMath.ShouldPathfindToEntityAfterClickPointResolveFailure(
                _dependencies.Policy.Settings.WalkTowardOffscreenLabels.Value,
                nextLabelItem != null,
                candidates.NextLabelMechanicId);
            if (shouldContinueEntityPathing && nextLabelItem != null)
            {
                _dependencies.Telemetry.ClickDebugPublisher.PublishClickFlowDebugStage("EntityPathingFallback", "Label visible but unresolved click point; continuing pathing", candidates.NextLabelMechanicId);
                WalkTowardEntity(nextLabelItem, candidates.NextLabelMechanicId);
            }

            return StopExecution();
        }

    }
}
