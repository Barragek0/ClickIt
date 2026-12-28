namespace ClickIt.Features.Click
{
    public sealed partial class ClickAutomationPort
    {
        internal ClickAutomationSupport ClickAutomationSupport { get; }

        internal LockedInteractionDispatcher LockedInteractionDispatcher { get; }

        private IInteractionExecutionRuntime InteractionExecutionRuntime => field ??= new InteractionExecutionRuntime(new InteractionExecutionRuntimeDependencies(
            ClickAutomationSupport.EnsureCursorInsideGameWindowForClick,
            point => ForceRefreshPointIsInClickableArea(point, string.Empty),
            ClickAutomationSupport.DebugLog,
            (clickPos, element, controller, forceHover, allowInactive, avoidMove, interval, canDispatchClick, finalDispatchCheck) =>
                LockedInteractionDispatcher.PerformClick(clickPos, element, controller, forceHover, allowInactive, avoidMove, interval,
                    canDispatchClick: canDispatchClick, finalDispatchCheck: finalDispatchCheck),
            LockedInteractionDispatcher.PerformHoldClick,
            _performanceMonitor.RecordClickInterval,
            LockedInteractionDispatcher.PerformGuardedClick));

        private AltarAutomationService? AltarAutomation
        {
            get
            {
                if (_altarService is not { } altarService || _altarChoiceEvaluator is not { } altarChoiceEvaluator
                    || _weightCalculator is not { } weightCalculator)
                    return null;

                return field ??= new(new AltarAutomationServiceDependencies(
                    _settings,
                    _gameController,
                    altarService.GetAltarComponentsReadOnly,
                    altarService.RemoveAltarComponentsByElement,
                    weightCalculator.CalculateAltarWeights,
                    (altar, weights, topModsRect, bottomModsRect, topModsTopLeft) => altarChoiceEvaluator.DetermineChoiceElement(altar, weights, topModsRect, bottomModsRect, altarService.DebugInfo.AddDebugStage),
                    ClickAutomationSupport.IsClickableInEitherSpace,
                    ClickAutomationSupport.EnsureCursorInsideGameWindowForClick,
                    InteractionExecutionRuntime.Execute,
                    ClickAutomationSupport.DebugLog,
                    _errorHandler.LogError,
                    LockedInteractionDispatcher.ElementLock,
                    altarService.DebugInfo.AddDebugStage));
            }
        }

        private ClickDebugPublicationService ClickDebugPublisher => field ??= new(new ClickDebugPublicationServiceDependencies(
            _gameController,
            ClickAutomationSupport.ShouldCaptureClickDebug,
            ClickAutomationSupport.PublishClickSnapshot,
            ClickAutomationSupport.IsClickableInEitherSpace,
            ClickAutomationSupport.IsInsideWindowInEitherSpace));

        private GroundLabelEntityAddressProvider GroundLabelEntityAddresses => field ??= new(
            () => _gameController.Game?.IngameState?.IngameUi?.ItemsOnGroundLabels,
            () => _gameController.Game?.IngameState?.IngameUi?.ItemsOnGroundLabelsVisible);

        private VisibleLabelSnapshotProvider VisibleLabelSnapshots => field ??= new(_cachedLabels, _getVisibleLabels,
            () => _gameController.Game?.IngameState?.IngameUi?.ItemsOnGroundLabels);

        private PathfindingLabelSuppressionEvaluator PathfindingLabelSuppression => field ??= new(new PathfindingLabelSuppressionEvaluatorDependencies(
            _settings,
            _runtimeState));

        private UltimatumAutomationService? UltimatumAutomation => field ??= new(new UltimatumAutomationServiceDependencies(
            _settings,
            _gameController,
            _cachedLabels,
            ClickAutomationSupport.EnsureCursorInsideGameWindowForClick,
            ClickAutomationSupport.IsClickableInEitherSpace,
            ClickAutomationSupport.DebugLog,
            (clickPos, clickElement, allowWhenPaused, allowWhenHotkeyInactive) => LockedInteractionDispatcher.PerformClick(clickPos, clickElement, _gameController, allowWhenPaused: allowWhenPaused, allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                canDispatchClick: () => (allowWhenPaused && !HostGame.IsPoE2 ? _settings.IsOtherUltimatumClickEnabled() : _settings.IsInitialUltimatumClickEnabled())
                    && (!allowWhenHotkeyInactive || allowWhenPaused || CanDispatchManualInput()),
                finalDispatchCheck: IsUltimatumWaveChestClearForDispatch),
            _performanceMonitor.RecordClickInterval,
            ClickAutomationSupport.ShouldCaptureUltimatumDebug,
            ClickAutomationSupport.PublishUltimatumEvent,
            LockedInteractionDispatcher.ElementLock,
            _inputHandler.TryDispatchInput,
            () => _settings.ClickUltimatumWaveRewardChest.Value
                && LabelSelectionScan.HasVisibleUltimatumWaveRewardChest(GetLabelsForRegularSelection())));

        private bool IsUltimatumWaveChestClearForDispatch()
        {
            if (!HostGame.IsPoE2 || !_settings.ClickUltimatumWaveRewardChest.Value)
                return true;
            try
            {
                IList<LabelOnGround>? labels = _gameController.Game?.IngameState?.IngameUi?.ItemsOnGroundLabels;
                return labels != null && LabelSelectionScan.TryGetVisibleUltimatumWaveRewardChest(labels.ToArray(), out bool found) && !found;
            }
            catch
            {
                return false;
            }
        }

        private ClickLabelInteractionService LabelInteraction => field ??= new(new ClickLabelInteractionServiceDependencies(
            _settings,
            _gameController,
            _labelInteractionPort,
            (label, windowTopLeft, allLabels, isClickableArea) =>
                (_labelClickPointResolver.TryCalculateClickPosition(label, windowTopLeft, allLabels, isClickableArea, out Vector2 clickPos), clickPos),
            ClickAutomationSupport.IsClickableInEitherSpace,
            ClickAutomationSupport.IsInsideWindowInEitherSpace,
            InteractionExecutionRuntime.Execute,
            _groundItemsVisible,
            ClickAutomationSupport.DebugLog,
            () => HostUi.GetDelveChart(_gameController),
            BlightChestDebug,
            message => _errorHandler.LogError(message),
            HarvestUpgrade,
            ClickAutomationSupport.CraftingLog,
            _inventory,
            IsClientPointClickable: PointIsInClickableArea,
            CanStartSimulacrumRound: label => ChestLootSettlement.CanStartSimulacrumRound(
                label, Environment.TickCount64, out _, refreshDrops: true),
            IsInputAvailable: () => _inputHandler.IsInputAvailable,
            DispatchInput: _inputHandler.TryDispatchInput,
            CanDispatchManualInput: CanDispatchManualInput,
            IsLabelVisibleFresh: GroundLabelEntityAddresses.IsVisibleLabelFresh,
            GetAreaRevision: static () => EntityEventHub.Instance.AreaRevision,
            RecordSimulacrumChoice: (label, entity, area) => ChestLootSettlement.RecordSimulacrumChoice(label, entity, area),
            IsCompletedSimulacrumChoice: label => ChestLootSettlement.IsCompletedSimulacrumChoice(label),
            EssenceHelper: EssenceHelper));

        private ChestLootSettlementTracker ChestLootSettlement => field ??= new(new ChestLootSettlementTrackerDependencies(
            _settings,
            _chestLootSettlementState,
            GroundLabelEntityAddresses,
            ClickDebugPublisher,
            LabelInteraction,
            BlightChestSuppression,
            VisibleLabelSnapshots.GetCachedLabels,
            static () => EntityEventHub.Instance.AreaRevision,
            static () => EntityEventHub.Instance.HasSeenSimulacrumStarter,
            static () => EntityEventHub.Instance.LastSimulacrumDropAt,
            (area, id, address) => (_labelInteractionPort as LabelFilterPort)?.ForgetOpenedChest(area, id, address),
            IsEscalationLabelOnScreen: label =>
            {
                try
                {
                    if (DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool labelVisible) && !labelVisible)
                        return false;
                    if (DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawElement)
                        && rawElement is Element element
                        && DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsValid, out bool elementValid) && !elementValid)
                        return false;
                    RectangleF window = GameWindowRectResolver.Resolve(_gameController);
                    return window.Width > 0 && window.Height > 0 && LabelGeometry.TryGetLabelRect(label, out RectangleF rect)
                        ? LabelGeometry.IsRectOnScreen(rect, window) : null;
                }
                catch { return null; }
            }));

        private OffscreenStickyTargetHandler OffscreenStickyTargets => field ??= new(new OffscreenStickyTargetHandlerDependencies(
            _gameController,
            _shrineService,
            _runtimeState,
            LabelInteraction,
            ChestLootSettlement,
            ClickAutomationSupport.IsClickableInEitherSpace,
            PathfindingLabelSuppression,
            _labelInteractionPort,
            ClickAutomationSupport.HoldDebugTelemetryAfterSuccessfulInteraction,
            (label, mechanicId, windowTopLeft) => SpecialLabelInteraction.TryHandle(label, mechanicId, windowTopLeft)));

        private OnscreenMechanicPathingBlocker OnscreenMechanicPathingBlocker => field ??= new(new OnscreenMechanicPathingBlockerDependencies(
            _settings,
            AltarAutomation,
            VisibleMechanics,
            ClickDebugPublisher,
            IsEssenceWaiting: () => EssenceHelper.IsWaiting));

        private OffscreenTraversalTargetResolver OffscreenTraversalTargets => field ??= new(new OffscreenTraversalTargetResolverDependencies(
            _settings,
            _gameController,
            _mechanicPriorityContextProvider,
            LabelInteraction,
            _labelInteractionPort,
            VisibleLabelSnapshots,
            ClickAutomationSupport.IsClickableInEitherSpace,
            PathfindingLabelSuppression,
            DebugLog: ClickAutomationSupport.DebugLog,
            IsLabelFullyOverlapped: _labelClickPointResolver.IsLabelFullyOverlapped,
            ShouldApproachAltar: AltarAutomation is { } altarAutomation ? altarAutomation.ShouldApproachAltar : static _ => false,
            IsBlightLabelRegionClickable: region => IsBlightMenuRegionClickable?.Invoke(region) == true));

        private OffscreenPathingCoordinator? _offscreenPathing;
        private OffscreenPathingCoordinator OffscreenPathing => _offscreenPathing ??= new(new OffscreenPathingCoordinatorDependencies(
            _settings,
            _gameController,
            _pathfindingService,
            OnscreenMechanicPathingBlocker,
            OffscreenTraversalTargets,
            OffscreenStickyTargets,
            MovementSkills,
            LabelInteraction,
            ClickAutomationSupport.DebugLog,
            ClickAutomationSupport.HoldDebugTelemetryAfterSuccessfulInteraction,
            ClickDebugPublisher,
            PointIsInClickableArea,
            _clickSuccessAnchor,
            IsBlightBuildOrUpgradeIconAt,
            IsBlightActive: () => IsBlightEncounterActive?.Invoke() == true,
            IsSafeBlightWalkHover: (point, hover, drift) => !IsBlightTowerUiAt(point, hover, drift),
            IsBlightMenuRegionClickable: region => IsBlightMenuRegionClickable?.Invoke(region) == true,
            GetDelveLabels: () => AreaClassification.IsAzuriteMine(_gameController) ? VisibleLabelSnapshots.GetCachedLabels() : null,
            GetSimulacrumLabels: VisibleLabelSnapshots.GetCachedLabels,
            CanApproachSimulacrum: refresh => ChestLootSettlement.CanApproachSimulacrum(
                  Environment.TickCount64, out _, refreshDrops: refresh),
              InputHandler: _inputHandler,
              IsAutomaticInputActive: _isAutomaticInputActive));

        private ClickRuntimeEngine RegularClick => field ??= new(new ClickRuntimeEngineDependencies(
            Telemetry: new ClickTelemetryDependencies(
                ClickDebugPublisher,
                ClickAutomationSupport.ShouldCaptureClickDebug,
                ClickAutomationSupport.HoldDebugTelemetryAfterSuccessfulInteraction,
                ClickAutomationSupport.DebugLog,
                breakdown => _performanceMonitor.RecordClickAllocation(breakdown),
                (index, bytes, ms) => _performanceMonitor.RecordBreakdownStage(ProcessingSection.Click, index, bytes, ms)),
            Policy: new ClickPolicyDependencies(_settings, _inputHandler, PointIsInClickableArea, _clickSuccessAnchor),
            Selection: new ClickSelectionDependencies(
                TickContextFactory, _labelInteractionPort, VisibleMechanics, LabelSelectionScan,
                SpecialLabelInteraction, LabelInteraction, ChestLootSettlement,
                HostGame.IsPoE2 ? TryHandleRankedExpedition : null),
            Pathing: new ClickPathingDependencies(_pathfindingService, PathfindingLabelSuppression, OffscreenPathing),
            Mechanics: new ClickMechanicDependencies(
                AltarAutomation, TryProgressBlightBuilding, GetBlightPathfindTarget, IsBlightEncounterActive)));

        private MovementSkillCoordinator MovementSkills => field ??= new(new MovementSkillCoordinatorDependencies(
            _settings,
            _gameController,
            _runtimeState,
            _performanceMonitor,
            () => OffscreenPathing.GetRemainingOffscreenPathNodeCount(),
            ClickAutomationSupport.EnsureCursorInsideGameWindowForClick,
            PointIsInClickableArea,
            ClickAutomationSupport.DebugLog,
            IsInputAvailable: () => _inputHandler.IsInputAvailable,
            DispatchInput: _inputHandler.TryDispatchInput,
            IsAutomaticInputActive: _isAutomaticInputActive,
            CanDispatchMovementInput: () => _inputHandler.CanClick(_gameController, isRitualActive: EntityHelpers.IsRitualActive(_gameController))));

        private ClickTickContextFactory TickContextFactory => field ??= new(new ClickTickContextFactoryDependencies(
            getWindowRectangle: () => GameWindowRectResolver.Resolve(_gameController),
            getCursorAbsolutePosition: ManualCursorSelectionMath.GetCursorAbsolutePosition,
            tryHandleUltimatumPanelUi: TryHandleUltimatumPanelUi,
            debugLog: ClickAutomationSupport.DebugLog,
            movementSkills: MovementSkills,
            chestLootSettlement: ChestLootSettlement,
            getLabelsForRegularSelection: GetLabelsForRegularSelection,
            visibleMechanics: VisibleMechanics,
            mechanicPriorityContextProvider: _mechanicPriorityContextProvider,
            groundItemsVisible: _groundItemsVisible,
            clickDebugPublisher: ClickDebugPublisher,
            tryHandleExpedition: HostGame.IsPoE2 ? TryHandleExpeditionUi : null));

        private SpecialLabelInteractionHandler SpecialLabelInteraction => field ??= new(new SpecialLabelInteractionHandlerDependencies(
            _settings,
            AltarAutomation,
            LabelInteraction,
            UltimatumAutomation,
            ClickAutomationSupport.DebugLog));

        private ManualCursorLabelInteractionHandler ManualCursorLabelInteraction => field ??= new(new ManualCursorLabelInteractionHandlerDependencies(
            _settings,
            AltarAutomation,
            LabelInteraction,
            ChestLootSettlement,
            PathfindingLabelSuppression,
            _pathfindingService,
            UltimatumAutomation,
            HasOffscreenLoot: () =>
            {
                if (!_settings.WalkTowardOffscreenLabels.Value)
                    return false;
                Entity? target = OffscreenTraversalTargets.ResolveHigherPriorityWalkTarget(new HashSet<long>(),
                    MechanicIds.GetFallbackTier(MechanicIds.Simulacrum), out var cachedItem, MechanicIds.Items);
                return target != null || cachedItem != null || OffscreenTraversalTargets.HasPendingRetainedLabelSweep;
            }));

        private LabelSelectionScanEngine LabelSelectionScan => field ??= new(new LabelSelectionScanEngineDependencies(
            _gameController,
            _labelInteractionPort,
            _labelSelectionService,
            _labelClickPointResolver,
            PathfindingLabelSuppression.ShouldSuppressLeverClick,
            UltimatumLabelMath.ShouldSuppressInactiveUltimatumLabel,
            BlightChestSuppression,
            LabelInteraction,
            _mechanicPriorityContextProvider,
            ClickDebugPublisher,
            ClickAutomationSupport.DebugLog)
        {
            IsEssenceClickingEnabled = () => _settings.ClickEssences.Value || EssenceService.HasCorruptionSelection(_settings),
            IsStrongboxClickingEnabled = () => _settings.GetStrongboxClickMetadataIdentifiers().Count > 0,
            ShouldSuppressLockedStrongboxClick = LockedStrongboxLabelSuppression.ShouldSuppress,
            IsClientPointClickable = PointIsInClickableArea,
            HasActiveUltimatumSelector = () => UltimatumAutomation?.TryGetOptionPreview(out _) == true,
            IsWithinClickDistance = entity => ClickSafetyPolicy.IsWithinSearchRadius(_settings, entity)
        });

        private Func<LabelOnGround, string?, bool> BlightChestSuppression => field ??= HostGame.IsPoE2
            ? static (_, _) => false
            : new BlightChestTransitionSuppression(
                () => AreaUiSnapshotReader.TryReadCurrentAreaHash(_gameController, out long areaHash) ? areaHash : null).ShouldSuppressBlightChestClick;

        private ManualCursorLabelSelector ManualCursorLabels => field ??= new(new ManualCursorLabelSelectorDependencies(
            _gameController,
            _labelInteractionPort,
            PathfindingLabelSuppression,
            _labelClickPointResolver,
            LabelInteraction.IsRepeatLabelVisible));

        private ManualCursorVisibleMechanicSelector ManualCursorVisibleMechanics => field ??= new(new ManualCursorVisibleMechanicSelectorDependencies(
            _gameController,
            VisibleMechanics,
            LabelInteraction));

        private LostShipmentTargetSelector? LostShipmentTargets => HostGame.IsPoE2 ? null : field ??= new(new LostShipmentTargetSelectorDependencies(
            _settings,
            _gameController,
            ClickAutomationSupport.DebugLog,
            ClickAutomationSupport.IsInsideWindowInEitherSpace,
            ClickAutomationSupport.IsClickableInEitherSpace));

        private SettlersOreTargetSelector? SettlersOreTargets => HostGame.IsPoE2 ? null : field ??= new(new SettlersOreTargetSelectorDependencies(
            _settings,
            _gameController,
            ClickDebugPublisher,
            ClickAutomationSupport.DebugLog,
            ClickAutomationSupport.IsInsideWindowInEitherSpace,
            ClickAutomationSupport.IsClickableInEitherSpace,
            GroundLabelEntityAddresses));

        private VisibleMechanicCoordinator VisibleMechanics => field ??= new(new VisibleMechanicCoordinatorDependencies(
            _settings,
            _gameController,
            _shrineService,
            LostShipmentTargets,
            SettlersOreTargets,
            PointIsInClickableArea,
            LabelInteraction,
            OffscreenStickyTargets,
            _pathfindingService,
            ClickAutomationSupport.DebugLog,
            ClickAutomationSupport.HoldDebugTelemetryAfterSuccessfulInteraction,
            ClickDebugPublisher,
            IsClientPointClickable: ForceRefreshPointIsInClickableArea));
    }
}
