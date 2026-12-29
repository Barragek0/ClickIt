namespace ClickIt.Features.Click.Core
{
    internal readonly record struct MovementSkillPostCastBlockState(bool IsBlocking, string Reason);

    internal readonly record struct ChestLootSettlementBlockState(bool IsBlocking, string Reason);

    internal sealed class ClickTickContextFactoryDependencies(
        Func<RectangleF> getWindowRectangle,
        Func<Vector2> getCursorAbsolutePosition,
        Func<Vector2, bool> tryHandleUltimatumPanelUi,
        Action<string> debugLog,
        MovementSkillCoordinator movementSkills,
        ChestLootSettlementTracker chestLootSettlement,
        Func<IReadOnlyList<LabelOnGround>?> getLabelsForRegularSelection,
        IVisibleMechanicQueryPort visibleMechanics,
        MechanicPriorityContextProvider mechanicPriorityContextProvider,
        Func<bool> groundItemsVisible,
        ClickDebugPublicationService clickDebugPublisher,
        Func<bool>? tryHandleExpedition = null)
    {
        public Func<RectangleF> GetWindowRectangle { get; } = getWindowRectangle;
        public Func<Vector2> GetCursorAbsolutePosition { get; } = getCursorAbsolutePosition;
        public Func<Vector2, bool> TryHandleUltimatumPanelUi { get; } = tryHandleUltimatumPanelUi;
        public Action<string> DebugLog { get; } = debugLog;
        public MovementSkillCoordinator MovementSkills { get; } = movementSkills;
        public ChestLootSettlementTracker ChestLootSettlement { get; } = chestLootSettlement;
        public Func<IReadOnlyList<LabelOnGround>?> GetLabelsForRegularSelection { get; } = getLabelsForRegularSelection;
        public IVisibleMechanicQueryPort VisibleMechanics { get; } = visibleMechanics;
        public MechanicPriorityContextProvider MechanicPriorityContextProvider { get; } = mechanicPriorityContextProvider;
        public Func<bool> GroundItemsVisible { get; } = groundItemsVisible;
        public ClickDebugPublicationService ClickDebugPublisher { get; } = clickDebugPublisher;
        public Func<bool>? TryHandleExpedition { get; } = tryHandleExpedition;
    }

    internal sealed class ClickTickContextFactory(ClickTickContextFactoryDependencies dependencies)
    {
        private readonly ClickTickContextFactoryDependencies _dependencies = dependencies;
        public bool TryCreateRegularClickContext(out ClickTickContext context, bool prioritizeEssence = false)
        {
            bool captureTiming = _dependencies.ClickDebugPublisher.ShouldCaptureClickDebug();
            long started = captureTiming ? Stopwatch.GetTimestamp() : 0;
            RectangleF windowArea = _dependencies.GetWindowRectangle();
            Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
            Vector2 cursorAbsolute = _dependencies.GetCursorAbsolutePosition();
            long windowDone = captureTiming ? Stopwatch.GetTimestamp() : 0;

            try
            {
                if (!prioritizeEssence && _dependencies.TryHandleUltimatumPanelUi(windowTopLeft))
                {
                    context = default;
                    return false;
                }
            }
            catch (Exception ex)
            {
                _dependencies.DebugLog($"[ProcessRegularClick] Ultimatum UI handler failed, continuing regular click path: {ex.Message}");
            }
            long ultimatumDone = captureTiming ? Stopwatch.GetTimestamp() : 0;

            long now = Environment.TickCount64;
            MovementSkillPostCastBlockState movementSkillBlockState = CreateMovementSkillPostCastBlockState(now);
            if (movementSkillBlockState.IsBlocking)
            {
                _dependencies.DebugLog($"[ProcessRegularClick] Skipping click attempt while movement skill is still executing ({movementSkillBlockState.Reason}).");
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("MovementBlocked", movementSkillBlockState.Reason, null);
                context = default;
                return false;
            }

            ChestLootSettlementBlockState chestLootSettlementBlockState = CreateChestLootSettlementBlockState(now);
            long gatesDone = captureTiming ? Stopwatch.GetTimestamp() : 0;
            IReadOnlyList<LabelOnGround>? allLabels = _dependencies.GetLabelsForRegularSelection();
            long labelsDone = captureTiming ? Stopwatch.GetTimestamp() : 0;
            if (!prioritizeEssence && _dependencies.ChestLootSettlement.TryHandlePendingChestOpenConfirmation(windowTopLeft, allLabels))
            {
                context = default;
                return false;
            }
            if (!prioritizeEssence && !chestLootSettlementBlockState.IsBlocking && _dependencies.TryHandleExpedition?.Invoke() == true)
            {
                context = default;
                return false;
            }
            long chestDone = captureTiming ? Stopwatch.GetTimestamp() : 0;

            Entity? nextShrine = _dependencies.VisibleMechanics.ResolveNextShrineCandidate();
            _dependencies.MechanicPriorityContextProvider.Refresh();
            MechanicPriorityContext mechanicPriorityContext = _dependencies.MechanicPriorityContextProvider.CreateContext();
            long mechanicsDone = captureTiming ? Stopwatch.GetTimestamp() : 0;

            context = new ClickTickContext(
                windowTopLeft,
                cursorAbsolute,
                chestLootSettlementBlockState.IsBlocking,
                chestLootSettlementBlockState.Reason,
                allLabels,
                nextShrine,
                mechanicPriorityContext,
                _dependencies.GroundItemsVisible());

            if (captureTiming && Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 10)
            {
                double Ms(long from, long to) => (to - from) * 1000.0 / Stopwatch.Frequency;
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("ContextTiming",
                    $"window={Ms(started, windowDone):0.000}ms ultimatum={Ms(windowDone, ultimatumDone):0.000}ms gates={Ms(ultimatumDone, gatesDone):0.000}ms labels={Ms(gatesDone, labelsDone):0.000}ms chest={Ms(labelsDone, chestDone):0.000}ms mechanics={Ms(chestDone, mechanicsDone):0.000}ms remaining={Stopwatch.GetElapsedTime(mechanicsDone).TotalMilliseconds:0.000}ms");
            }

            return true;
        }

        private MovementSkillPostCastBlockState CreateMovementSkillPostCastBlockState(long now)
        {
            return _dependencies.MovementSkills.TryGetMovementSkillPostCastBlockState(now, out string reason)
                ? new MovementSkillPostCastBlockState(true, reason)
                : new MovementSkillPostCastBlockState(false, string.Empty);
        }

        private ChestLootSettlementBlockState CreateChestLootSettlementBlockState(long now)
        {
            bool isBlocking = _dependencies.ChestLootSettlement.IsPostChestLootSettlementBlocking(now, out string reason);
            return new ChestLootSettlementBlockState(isBlocking, reason);
        }
    }
}
