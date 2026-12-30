
namespace ClickIt.Features.Click
{
    internal readonly record struct ClickAutomationPortDependencies(
        ClickItSettings Settings,
        GameController GameController,
        ErrorHandler ErrorHandler,
        AltarService? AltarService,
        WeightCalculator? WeightCalculator,
        AltarChoiceEvaluator? AltarChoiceEvaluator,
        Func<Vector2, string, bool> PointIsInClickableArea,
        Func<Vector2, string, bool> ForceRefreshPointIsInClickableArea,
        InputHandler InputHandler,
        ILabelInteractionPort LabelInteractionPort,
        ILabelSelectionService LabelSelectionService,
        ShrineService ShrineService,
        PathfindingService PathfindingService,
        Func<bool> GroundItemsVisible,
        TimeCache<List<LabelOnGround>> CachedLabels,
        PerformanceMonitor PerformanceMonitor,
        Action<string, int>? FreezeDebugTelemetrySnapshot,
        PluginManager? PluginManager = null,
        InventoryInteractionPolicy? Inventory = null,
        Func<bool>? IsAutomaticInputActive = null,
        Func<IList<LabelOnGround>?>? GetVisibleLabels = null);

    public sealed partial class ClickAutomationPort
    {
        // Keep the constructor eager only for the small set of always-on host dependencies; heavier mechanic/runtime owners stay lazy.
        internal static void ClearThreadLocalStorageForCurrentThread()
        {
            SkillBarBindingResolver.ClearThreadSkillBarEntriesBuffer();
        }

        private readonly ClickItSettings _settings;
        private readonly GameController _gameController;
        private readonly ErrorHandler _errorHandler;
        private readonly AltarService? _altarService;
        private readonly WeightCalculator? _weightCalculator;
        private readonly AltarChoiceEvaluator? _altarChoiceEvaluator;
        private readonly InputHandler _inputHandler;
        private readonly ILabelInteractionPort _labelInteractionPort;
        private readonly ILabelSelectionService _labelSelectionService;
        private readonly LabelClickPointResolver _labelClickPointResolver;
        private readonly ShrineService _shrineService;
        private readonly PathfindingService _pathfindingService;
        private readonly Func<bool> _groundItemsVisible;
        private readonly TimeCache<List<LabelOnGround>> _cachedLabels;
        private readonly Func<IList<LabelOnGround>?>? _getVisibleLabels;
        private readonly PerformanceMonitor _performanceMonitor;
        private readonly InventoryInteractionPolicy? _inventory;
        private readonly Func<bool>? _isAutomaticInputActive;
        private readonly InteractionExecutor _interactionExecutor;
        private readonly ChestLootSettlementState _chestLootSettlementState = new();
        private readonly ClickRuntimeState _runtimeState = new();
        private readonly MechanicPriorityContextProvider _mechanicPriorityContextProvider;
        private readonly AutoAuguryFatesClickService? _autoAuguryFatesClickService;

        internal Func<BlightBuildAction>? TryProgressBlightBuilding { get; set; }
        internal Func<Entity?>? GetBlightPathfindTarget { get; set; }
        internal Func<bool>? IsBlightEncounterActive { get; set; }
        internal Func<RectangleF, bool>? IsBlightMenuRegionClickable { get; set; }
        internal ElementTreeInspector? BlightChestDebug { get; set; }
        internal HarvestEncounterUpgrade? HarvestUpgrade { get; init; }

        internal Func<Vector2, string, bool> PointIsInClickableArea { get; }
        internal Func<Vector2, string, bool> ForceRefreshPointIsInClickableArea { get; }

        private bool CanDispatchManualInput()
            => _settings.Enable.Value && _settings.ClickOnManualUiHoverOnly.Value && !_settings.LazyMode.Value
                && !_inputHandler.IsClickHotkeyActiveForCurrentInputState()
                && _inputHandler.CanClickWithoutInputState(_gameController)
                && !EntityHelpers.IsRitualActive(_gameController);

        private readonly ClickSuccessAnchor _clickSuccessAnchor = new();



        internal ClickAutomationPort(ClickAutomationPortDependencies dependencies)
        {
            ClickItSettings settings = _settings = dependencies.Settings ?? throw new ArgumentNullException(nameof(dependencies.Settings));
            _gameController = dependencies.GameController ?? throw new ArgumentNullException(nameof(dependencies.GameController));
            ErrorHandler errorHandler = _errorHandler = dependencies.ErrorHandler ?? throw new ArgumentNullException(nameof(dependencies.ErrorHandler));
            _altarService = HostGame.IsPoE2 ? dependencies.AltarService
                : dependencies.AltarService ?? throw new ArgumentNullException(nameof(dependencies.AltarService));
            _weightCalculator = HostGame.IsPoE2 ? dependencies.WeightCalculator
                : dependencies.WeightCalculator ?? throw new ArgumentNullException(nameof(dependencies.WeightCalculator));
            _altarChoiceEvaluator = HostGame.IsPoE2 ? dependencies.AltarChoiceEvaluator
                : dependencies.AltarChoiceEvaluator ?? throw new ArgumentNullException(nameof(dependencies.AltarChoiceEvaluator));
            Func<Vector2, string, bool> pointIsInClickableArea = PointIsInClickableArea = dependencies.PointIsInClickableArea ?? throw new ArgumentNullException(nameof(dependencies.PointIsInClickableArea));
            ForceRefreshPointIsInClickableArea = dependencies.ForceRefreshPointIsInClickableArea ?? throw new ArgumentNullException(nameof(dependencies.ForceRefreshPointIsInClickableArea));
            InputHandler inputHandler = _inputHandler = dependencies.InputHandler ?? throw new ArgumentNullException(nameof(dependencies.InputHandler));
            _labelInteractionPort = dependencies.LabelInteractionPort ?? throw new ArgumentNullException(nameof(dependencies.LabelInteractionPort));
            _labelSelectionService = dependencies.LabelSelectionService ?? throw new ArgumentNullException(nameof(dependencies.LabelSelectionService));
            _labelClickPointResolver = new LabelClickPointResolver(settings);
            _shrineService = dependencies.ShrineService ?? throw new ArgumentNullException(nameof(dependencies.ShrineService));
            _pathfindingService = dependencies.PathfindingService ?? throw new ArgumentNullException(nameof(dependencies.PathfindingService));
            _groundItemsVisible = dependencies.GroundItemsVisible ?? throw new ArgumentNullException(nameof(dependencies.GroundItemsVisible));
            _cachedLabels = dependencies.CachedLabels;
            _getVisibleLabels = dependencies.GetVisibleLabels;
            PerformanceMonitor performanceMonitor = _performanceMonitor = dependencies.PerformanceMonitor ?? throw new ArgumentNullException(nameof(dependencies.PerformanceMonitor));
            Action<string, int>? freezeDebugTelemetrySnapshot = dependencies.FreezeDebugTelemetrySnapshot;
            _inventory = dependencies.Inventory;
            _isAutomaticInputActive = dependencies.IsAutomaticInputActive;
            ClickAutomationSupport = new ClickAutomationSupport(new ClickAutomationSupportDependencies(
                Settings: settings,
                TelemetryStore: new ClickTelemetryStore(settings),
                GetWindowRectangle: () => GameWindowRectResolver.Resolve(_gameController),
                GetCursorPosition: static () =>
                {
                    SystemDrawingPoint cursor = Mouse.GetCursorPosition();
                    return new Vector2(cursor.X, cursor.Y);
                },
                PointIsInClickableArea: pointIsInClickableArea,
                LogMessage: message => errorHandler.LogMessage(message),
                FreezeDebugTelemetrySnapshot: freezeDebugTelemetrySnapshot));
            _interactionExecutor = new InteractionExecutor(settings, performanceMonitor, inputHandler.IsClickHotkeyActiveForCurrentInputState, GameWindowRectResolver.Resolve, errorHandler, () => inputHandler.IsInputAvailable, inputHandler.TryDispatchInput,
                (notes, timestamp) => ClickAutomationSupport.PublishClickSnapshot(ClickDebugSnapshot.Empty with
                {
                    HasData = true,
                    Stage = "InputSent",
                    Notes = notes,
                    TimestampMs = Environment.TickCount64,
                    MonotonicTimestamp = timestamp
                }), ClickAutomationSupport.ShouldCaptureClickDebug);
            _inputHandler.IsPortalScrollWaiting = IsPortalScrollWaiting;
            LockedInteractionDispatcher = new LockedInteractionDispatcher(_interactionExecutor, InputHandler.IsPOEActive, IsPortalScrollWaiting,
                () => inputHandler.IsInputAvailable && settings.Enable.Value, _isAutomaticInputActive,
                (controller, allowPaused) => controller != null && (allowPaused
                    ? inputHandler.CanClickForUltimatum(controller, restricted: false, EntityHelpers.IsRitualActive(controller), allowWhenPaused: true)
                    : inputHandler.CanClick(controller, isRitualActive: EntityHelpers.IsRitualActive(controller))),
                CanDispatchManualInput,
                controller =>
                {
                    if (controller == null) return (false, "game controller is unavailable");
                    bool allowed = inputHandler.CanClickForRitualWindow(controller, restricted: false, out string? reason);
                    return (allowed, reason);
                });
            _mechanicPriorityContextProvider = new MechanicPriorityContextProvider(settings, new MechanicPrioritySnapshotService());
            EssenceHelper = new EssenceHelperBridge(settings, () => _gameController.PluginBridge,
                () => EssenceHelperBridge.IsPluginEnabled(dependencies.PluginManager), GetActiveClickDelayMs, ClickAutomationSupport.CraftingLog,
                showsHiddenEssences: () => EssenceHelperBridge.ShowsHiddenEssences(dependencies.PluginManager));
            _autoAuguryFatesClickService = HostGame.IsPoE2 ? null : new AutoAuguryFatesClickService(settings, dependencies.PluginManager,
                _gameController, ClickAutomationSupport.IsClickableInEitherSpace,
                (position, validateSettledHover, controlClick, allowWhenPaused) =>
                {
                    if (!inputHandler.IsInputAvailable || !ClickAutomationSupport.EnsureCursorInsideGameWindowForClick("[AutoAugury] Cursor outside game window")
                        || Keyboard.IsHostKeyDown(Keys.ControlKey))
                        return false;
                    bool controlPressed = false;
                    try
                    {
                        if (controlClick && !Mouse.DisableNativeInput)
                        {
                            controlPressed = inputHandler.TryDispatchInput(() => Keyboard.KeyDown(Keys.LControlKey));
                            if (!controlPressed)
                                return false;
                        }
                        return LockedInteractionDispatcher.PerformClick(
                            position, null, _gameController, validateSettledHover: validateSettledHover, allowWhenPaused: allowWhenPaused);
                    }
                    finally
                    {
                        if (controlPressed)
                            Keyboard.KeyUp(Keys.LControlKey);
                    }
                },
                performanceMonitor.RecordClickInterval, ClickAutomationSupport.DebugLog);
        }

        internal void StopKeyboardMovement()
            => _offscreenPathing?.StopKeyboardMovement();

        internal void CancelOffscreenPathingState()
        {
            _offscreenPathing?.CancelTraversalState();
        }

        internal void CancelPostChestLootSettlementState(bool preservePendingConfirmation = false)
        {
            ChestLootSettlement.CancelPostChestLootSettlementState(preservePendingConfirmation);
        }

        internal void ObservePostChestLootSettlement()
        {
            if (_chestLootSettlementState.PendingOpenConfirmationActive)
                ChestLootSettlement.TryHandlePendingChestOpenConfirmation(default, GetLabelsForRegularSelection(), observeOnly: true);
            if (_chestLootSettlementState.IsWatcherActive)
                ChestLootSettlement.IsPostChestLootSettlementBlocking(Environment.TickCount64, out _);
        }

        internal void ObserveEncounterProgress()
        {
            ChestLootSettlement.ObserveSimulacrumRound(Environment.TickCount64);
            ObserveExpeditionDetonation();
        }

        partial void ObserveExpeditionDetonation();

        internal bool TryClickManualUiHoverLabel(IReadOnlyList<LabelOnGround>? allLabels)
        {
            if (_gameController.Window == null)
                return false;

            RectangleF windowArea = GameWindowRectResolver.Resolve(_gameController);
            Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
            SystemDrawingPoint cursor = Mouse.GetCursorPosition();
            Vector2 cursorAbsolute = new(cursor.X, cursor.Y);

            bool RetryHoveredChest(LabelOnGround pending, string? pendingMechanic)
                => ManualCursorLabels.TryResolveCandidate(allLabels, cursorAbsolute, windowTopLeft, out LabelOnGround? hovered, out string? currentMechanic)
                    && ReferenceEquals(pending, hovered)
                    && string.Equals(pendingMechanic, currentMechanic, StringComparison.OrdinalIgnoreCase)
                    && ManualCursorLabelInteraction.TryClickCandidate(hovered, currentMechanic, cursorAbsolute, windowTopLeft, allLabels);
            if (ChestLootSettlement.TryHandlePendingChestOpenConfirmation(windowTopLeft, allLabels, RetryHoveredChest))
                return false;
            bool settlementBlocking = ChestLootSettlement.IsPostChestLootSettlementBlocking(Environment.TickCount64, out _);

            bool AllowCandidate(string? id, Entity? entity)
                => !settlementBlocking || ChestLootSettlement.ShouldAllowMechanicInteractionDuringPostChestLootSettlement(id, entity, out _);

            if (!settlementBlocking && AltarAutomation?.TryClickManualCursorPreferredAltarOption(cursorAbsolute, windowTopLeft) == true)
                return true;

            if (ManualCursorLabels.TryResolveCandidate(allLabels, cursorAbsolute, windowTopLeft, out LabelOnGround? hoveredLabel, out string? mechanicId))
            {
                DynamicAccess.TryGetLabelItemOnGround(hoveredLabel, out Entity? hoveredItem);
                return AllowCandidate(mechanicId, hoveredItem)
                    && ManualCursorLabelInteraction.TryClickCandidate(hoveredLabel, mechanicId, cursorAbsolute, windowTopLeft, allLabels);
            }

            return ManualCursorVisibleMechanics.TryClick(cursorAbsolute, windowTopLeft, AllowCandidate);
        }

        internal IEnumerator ProcessRegularClick()
        {
            if (_autoAuguryFatesClickService?.TryHandlePanel() == true)
                yield break;

            yield return RegularClick.Run();
        }

        private bool TryHandleExpeditionUi()
        {
#if CLICKIT_POE2
            return TryHandleExpeditionRemnant(allowNew: false, default, default);
#else
            return false;
#endif
        }

        private bool TryHandleRankedExpedition(ClickTickContext context, ClickCandidates candidates)
        {
#if CLICKIT_POE2
            ObserveExpeditionBlasts();
            UpdateExpeditionCommitment();
            return TryConfirmExpeditionPlacement() || TryPlaceExpeditionExplosive(context, candidates)
                || TryDetonateExpedition(context, candidates) || TryHandleExpeditionRemnant(allowNew: true, context, candidates)
                || _expeditionCommitted.HasValue && !ExpeditionRemnantAutomationPolicy.YieldsToExpeditionLabel(candidates.NextLabelMechanicId);
#else
            return false;
#endif
        }

        internal void PrepareForFirstUse()
        {
            RuntimeMethodPreparation.Prepare(
                (Func<IReadOnlyList<LabelOnGround>?, Func<Entity?, string?, bool>?, (LabelOnGround?, string?)>)LabelSelectionScan.ResolveNextLabelCandidate);
            if (_labelSelectionService is LabelSelectionService selection)
                selection.PrepareForFirstUse();
            if (_labelInteractionPort is LabelFilterPort filter)
                filter.PrepareInventoryForFirstUse();
            _mechanicPriorityContextProvider.Refresh();

            if (_gameController.InGame != true)
                return;

            EntityEventHub.Instance.EnsureSubscribed(_gameController);
            if (_labelInteractionPort is LabelFilterPort labelFilter)
                labelFilter.WarmInventoryForFirstUse();
            if (!HostGame.IsPoE2 && _settings.IsOtherUltimatumClickEnabled())
                _ = UltimatumPanelUiQuery.TryGetVisiblePanel(_gameController, false, static _ => { }, out _);
            if (_labelSelectionService is LabelSelectionService liveSelection)
                liveSelection.WarmCandidateReads(GetLabelsForRegularSelection());
        }

        internal bool TryHandlePausedUiInteractions()
        {
            if (!GameInputSafety.IsPaused(_gameController))
                return false;
            if (!HostGame.IsPoE2 && UltimatumPanelUiQuery.TryGetVisiblePanelObject(_gameController, false, _ => { }, out _))
            {
                TryHandleUltimatumWindow();
                return true;
            }
            if (_autoAuguryFatesClickService?.TryHandlePanel() == true)
                return true;

            RectangleF window;
            try
            {
                window = GameWindowRectResolver.Resolve(_gameController);
            }
            catch { return false; }

            return UltimatumAutomation?.TryHandlePanelUi(new Vector2(window.X, window.Y)) == true;
        }

        internal bool TryHandleUltimatumWindow()
        {
            if (HostGame.IsPoE2)
                return false;
            RectangleF window = GameWindowRectResolver.Resolve(_gameController);
            return UltimatumAutomation?.TryHandlePanelUi(new Vector2(window.X, window.Y)) == true;
        }

        internal bool TryProbeUltimatumHoverDuringClick(bool allowWhenPaused, Func<bool> canClick)
        {
            if (MovementSkills.TryGetMovementSkillPostCastBlockState(Environment.TickCount64, out _))
                return false;

            if (!HostGame.IsPoE2 || !_settings.ClickUltimatumWaveRewardChest.Value)
                return UltimatumAutomation?.TryProbeHoverDuringClick(allowWhenPaused, canClick) == true;

            long lastChestCheck = long.MinValue;
            bool chestAvailable = false;
            bool CanProbe()
            {
                if (!canClick())
                    return false;
                long now = Environment.TickCount64;
                if (lastChestCheck == long.MinValue || now - lastChestCheck >= 50)
                {
                    chestAvailable = LabelSelectionScan.HasVisibleUltimatumWaveRewardChest(GetLabelsForRegularSelection());
                    lastChestCheck = now;
                }
                return !chestAvailable;
            }

            return UltimatumAutomation?.TryProbeHoverDuringClick(allowWhenPaused, CanProbe) == true;
        }

        internal EssenceHelperBridge EssenceHelper { get; }

        internal void UpdateEssenceHelperBridge() => EssenceHelper?.Update();

        private int GetActiveClickDelayMs()
            => _settings.LazyMode.Value && !PluginClickRuntimeStateEvaluator.ResolveLazyModeDisableActive(_settings, _inputHandler)
                ? _settings.LazyModeClickLimiting.Value : _settings.ClickFrequencyTarget.Value;

        internal bool IsAutoAuguryPluginAvailable()
            => _autoAuguryFatesClickService?.IsPluginAvailable == true;

        internal bool TryGetUltimatumOptionPreview(out List<UltimatumPanelOptionPreview> previews)
        {
            if (UltimatumAutomation is { } automation)
                return automation.TryGetOptionPreview(out previews);

            previews = [];
            return false;
        }

        internal string? GetEssenceCurrencyWarning()
            => LabelInteraction.GetVaalOrbWarning();

        internal string? GetStrongboxCurrencyWarning() => LabelInteraction.GetStrongboxCurrencyWarning();

        internal void RefreshUltimatumPreview()
            => UltimatumAutomation?.RefreshUltimatumPreview();

        private bool TryHandleUltimatumPanelUi(Vector2 windowTopLeft)
            => UltimatumAutomation?.TryHandlePanelUi(windowTopLeft) == true;

        private IReadOnlyList<LabelOnGround>? GetLabelsForRegularSelection()
            => VisibleLabelSnapshots.GetCachedLabels();

        private bool IsBlightBuildOrUpgradeIconAt(Vector2 screenPos)
            => IsBlightTowerUiAt(screenPos, null, 0f);

        internal bool IsBlightTowerUiAt(Vector2 screenPos, Element? hover, float predictedDrift)
        {
            IReadOnlyList<LabelOnGround>? labels = GetLabelsForRegularSelection();
            if (labels == null)
                return true;

            float padding = BlightIconBoxPadding + predictedDrift;
            for (int i = 0; i < labels.Count; i++)
            {
                LabelOnGround? label = labels[i];
                if (label == null || !BlightEntityCache.IsBlightFoundationOrTowerLabel(label))
                    continue;

                Element? element = BlightEntityCache.ResolveLabelElement(label);
                if (element == null)
                    continue;
                if (BlightMenuInteractions.IsHoverInside(hover, element))
                    return true;

                for (int childIndex = 2; childIndex <= 3; childIndex++)
                {
                    Element? control = BlightMenuInteractions.GetMenuChildElement(element, childIndex);
                    if (control?.IsVisible == true && IsNearBlightControl(control, screenPos, padding))
                        return true;
                }
                if (BlightMenuInteractions.GetVisibleMenuChildren(element, 3) is { } slots)
                    foreach (Element slot in slots)
                        if (IsNearBlightControl(slot, screenPos, padding))
                            return true;
            }

            return false;
        }

        private static bool IsNearBlightControl(Element control, Vector2 point, float padding)
        {
            RectangleF rect = control.GetClientRect();
            return rect.Width > 0 && rect.Height > 0 && PointInRect(
                new RectangleF(rect.X - padding, rect.Y - padding,
                    rect.Width + (padding * 2f), rect.Height + (padding * 2f)), point);
        }

        // Padding around a blight build/upgrade icon that makes it an unclickable box — a click that lands in or near the icon is treated as an accidental icon click.
        private const float BlightIconBoxPadding = 30f;

        private static bool PointInRect(RectangleF rect, Vector2 point)
            => point.X >= rect.X && point.X <= rect.X + rect.Width
               && point.Y >= rect.Y && point.Y <= rect.Y + rect.Height;
    }
}
