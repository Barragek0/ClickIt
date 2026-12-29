namespace ClickIt.Features.Click.Runtime
{
    internal readonly record struct ChestLootSettlementTrackerDependencies(
        ClickItSettings Settings,
        ChestLootSettlementState State,
        GroundLabelEntityAddressProvider GroundLabelEntityAddresses,
        ClickDebugPublicationService ClickDebugPublisher,
        ClickLabelInteractionService LabelInteraction,
        Func<LabelOnGround, string?, bool>? ShouldSuppressBlightChestClick = null,
        Func<IReadOnlyList<LabelOnGround>?>? GetSimulacrumLabels = null,
        Func<int>? GetAreaRevision = null,
        Func<bool>? HasSeenSimulacrumStarter = null,
        Func<long>? GetLastSimulacrumDropAt = null,
        Action<int, long, long>? ForgetOpenedChest = null,
        Func<LabelOnGround, bool?>? IsEscalationLabelOnScreen = null);

    internal readonly struct ChestLootSettlementTiming(int initialDelayMs, int pollIntervalMs, int quietWindowMs)
    {
        public int InitialDelayMs { get; } = initialDelayMs;
        public int PollIntervalMs { get; } = pollIntervalMs;
        public int QuietWindowMs { get; } = quietWindowMs;
    }

    internal readonly struct ChestLootSettlementTimingOptions(ChestLootSettlementTiming shared)
    {
        public ChestLootSettlementTiming Shared { get; } = shared;
    }

    internal sealed class ChestLootSettlementTracker(ChestLootSettlementTrackerDependencies dependencies)
    {
        private const int MaxUnreadableChestSampleMs = 2_000;
        private const int MaxUnavailableChestConfirmationMs = 2_000;
        private readonly ChestLootSettlementTrackerDependencies _dependencies = dependencies;
        private readonly Func<LabelOnGround, string?, bool> _shouldSuppressBlightChestClick = dependencies.ShouldSuppressBlightChestClick ?? (static (_, _) => false);

        private readonly HashSet<long> _simulacrumGroundItems = [];
        private readonly Lock _simulacrumLock = new();
        private readonly HashSet<(long Label, long Entity)> _clickedSimulacrumChoices = [];
        private readonly HashSet<(long Label, long Entity)> _completedSimulacrumChoices = [];
        private int _choiceAreaRevision = int.MinValue;
        private long _nextChoiceObservation;
        private long _simulacrumNextPoll;
        private long _simulacrumQuietUntil;
        private long? _simulacrumFirstStarterObservedAt;
        private bool _simulacrumHasBaseline;
        private bool _simulacrumPollSucceeded;
        private int _simulacrumAreaRevision;

        internal void RecordSimulacrumChoice(long labelAddress, long entityAddress, int areaRevision)
        {
            lock (_simulacrumLock)
            {
                int currentArea = _dependencies.GetAreaRevision?.Invoke() ?? 0;
                if (areaRevision != currentArea || labelAddress == 0 || entityAddress == 0)
                    return;
                if (_choiceAreaRevision != currentArea)
                {
                    _clickedSimulacrumChoices.Clear();
                    _completedSimulacrumChoices.Clear();
                    _choiceAreaRevision = currentArea;
                }
                _clickedSimulacrumChoices.Add((labelAddress, entityAddress));
            }
        }

        internal bool IsCompletedSimulacrumChoice(LabelOnGround label)
        {
            if (!_simulacrumLock.TryEnter())
                return true;
            try { return IsCompletedSimulacrumChoiceCore(label); }
            finally { _simulacrumLock.Exit(); }
        }

        private bool IsCompletedSimulacrumChoiceCore(LabelOnGround label)
        {
            if (_choiceAreaRevision != (_dependencies.GetAreaRevision?.Invoke() ?? 0)
                || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                || !DynamicAccess.TryReadEntityAddress(entity, out long entityAddress))
                return false;

            var identity = (label.Address, entityAddress);
            if (_completedSimulacrumChoices.Contains(identity))
                return true;
            if (!_clickedSimulacrumChoices.Contains(identity)
                || _dependencies.IsEscalationLabelOnScreen?.Invoke(label) != false)
                return false;

            _clickedSimulacrumChoices.Remove(identity);
            _completedSimulacrumChoices.Add(identity);
            return true;
        }

        internal void ObserveSimulacrumRound(long now)
        {
            if (!_simulacrumLock.TryEnter())
                return;
            try { ObserveSimulacrumRoundCore(now); }
            finally { _simulacrumLock.Exit(); }
        }

        private void ObserveSimulacrumRoundCore(long now)
        {
            ClickItSettings settings = _dependencies.Settings;
            int areaRevision = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            if (_choiceAreaRevision != areaRevision)
            {
                _clickedSimulacrumChoices.Clear();
                _completedSimulacrumChoices.Clear();
                _choiceAreaRevision = areaRevision;
                _nextChoiceObservation = 0;
            }
            if (_clickedSimulacrumChoices.Count > 0 && now >= _nextChoiceObservation)
            {
                _nextChoiceObservation = now + 100;
                IReadOnlyList<LabelOnGround>? choiceLabels = _dependencies.GetSimulacrumLabels?.Invoke();
                if (choiceLabels != null)
                {
                    var pending = new HashSet<(long Label, long Entity)>(_clickedSimulacrumChoices);
                    var pendingLabels = new HashSet<long>(pending.Select(static identity => identity.Label));
                    foreach (LabelOnGround label in choiceLabels)
                    {
                        if (!pendingLabels.Contains(label.Address))
                            continue;
                        if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                            || !DynamicAccess.TryReadEntityAddress(entity, out long entityAddress))
                        {
                            pending.RemoveWhere(identity => identity.Label == label.Address);
                            continue;
                        }
                        var identity = (label.Address, entityAddress);
                        if (pending.Remove(identity))
                            IsCompletedSimulacrumChoiceCore(label);
                    }
                    foreach (var identity in pending)
                    {
                        _clickedSimulacrumChoices.Remove(identity);
                        _completedSimulacrumChoices.Add(identity);
                    }
                }
            }
            bool enabled = settings.ClickSimulacrum.Value && settings.WaitForSimulacrumDropsToSettle.Value;
            if (areaRevision != _simulacrumAreaRevision || (!enabled && (_simulacrumNextPoll != 0 || _simulacrumFirstStarterObservedAt != null)))
            {
                _simulacrumAreaRevision = areaRevision;
                _simulacrumNextPoll = 0;
                _simulacrumQuietUntil = 0;
                _simulacrumFirstStarterObservedAt = null;
                _simulacrumHasBaseline = false;
                _simulacrumPollSucceeded = false;
                _simulacrumGroundItems.Clear();
            }

            if (!enabled || now < _simulacrumNextPoll)
                return;

            if (!_simulacrumHasBaseline)
            {
                if (_dependencies.HasSeenSimulacrumStarter?.Invoke() != true
                    && FindSimulacrumStarterAddress(_dependencies.GetSimulacrumLabels?.Invoke()) == 0)
                    return;
                _simulacrumFirstStarterObservedAt ??= now;
                if (now - _simulacrumFirstStarterObservedAt.Value < SystemMath.Max(0, settings.SimulacrumInitialDelayMs.Value))
                    return;
            }

            _simulacrumNextPoll = now + settings.SimulacrumPollIntervalMs.Value;
            if (_simulacrumHasBaseline || _dependencies.HasSeenSimulacrumStarter?.Invoke() == true
                || FindSimulacrumStarterAddress(_dependencies.GetSimulacrumLabels?.Invoke()) != 0)
                ObserveSimulacrumDrops(now);
        }

        private void ObserveSimulacrumDrops(long now)
        {
            bool wasUnreadable = _simulacrumHasBaseline && !_simulacrumPollSucceeded;
            _simulacrumPollSucceeded = _dependencies.GroundLabelEntityAddresses
                .TryObserveNewWorldItems(_simulacrumGroundItems, out bool foundNew);
            if (!_simulacrumPollSucceeded)
                return;

            _simulacrumHasBaseline = true;
            if (foundNew || wasUnreadable)
            {
                ClickItSettings settings = _dependencies.Settings;
                _simulacrumQuietUntil = now + settings.SimulacrumQuietWindowMs.Value;
            }
        }

        internal bool CanStartSimulacrumRound(LabelOnGround label, long now)
            => CanStartSimulacrumRound(label, now, out _);

        internal bool CanStartSimulacrumRound(LabelOnGround label, long now, out string reason, bool refreshDrops = false)
        {
            if (!TryReadSimulacrumStarterAddress(label, out _))
            {
                reason = "Simulacrum round starter is unavailable";
                return false;
            }

            return CanApproachSimulacrum(now, out reason, refreshDrops);
        }

        internal bool CanApproachSimulacrum(long now, out string reason, bool refreshDrops = false)
        {
            if (!_simulacrumLock.TryEnter())
            {
                reason = "Waiting for the Simulacrum drop observation";
                return false;
            }
            try { return CanApproachSimulacrumCore(now, out reason, refreshDrops); }
            finally { _simulacrumLock.Exit(); }
        }

        private bool CanApproachSimulacrumCore(long now, out string reason, bool refreshDrops)
        {
            reason = string.Empty;
            ClickItSettings settings = _dependencies.Settings;
            if (!settings.ClickSimulacrum.Value)
            {
                reason = "Simulacrum clicking is disabled";
                return false;
            }
            if (HostGame.IsPoE2 && settings.SimulacrumEscalationChoice.Value != 0)
            {
                int currentArea = _dependencies.GetAreaRevision?.Invoke() ?? 0;
                if (_choiceAreaRevision != currentArea)
                {
                    _clickedSimulacrumChoices.Clear();
                    _completedSimulacrumChoices.Clear();
                    _choiceAreaRevision = currentArea;
                }
                IReadOnlyList<LabelOnGround>? labels = _dependencies.GetSimulacrumLabels?.Invoke();
                if (labels == null)
                {
                    reason = "Waiting for Simulacrum escalation labels";
                    return false;
                }
                foreach (LabelOnGround label in labels)
                {
                    if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                        && DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                        && MechanicIds.GetSimulacrumEscalationChoice(path) == settings.SimulacrumEscalationChoice.Value)
                    {
                        if (IsCompletedSimulacrumChoiceCore(label))
                            continue;
                        reason = "Waiting for the Simulacrum escalation choice";
                        return false;
                    }
                }
            }
            if (!settings.WaitForSimulacrumDropsToSettle.Value)
                return true;

            if ((_dependencies.GetAreaRevision?.Invoke() ?? 0) != _simulacrumAreaRevision
                || !_simulacrumHasBaseline)
            {
                reason = "Waiting for the first Simulacrum drop observation";
                return false;
            }

            // Check again at dispatch even if the previous poll saw nothing new.
            if (refreshDrops && now >= _simulacrumQuietUntil)
                ObserveSimulacrumDrops(now);

            if (!_simulacrumPollSucceeded || now > _simulacrumNextPoll + settings.SimulacrumPollIntervalMs.Value)
            {
                reason = "Waiting for a readable Simulacrum drop sample";
                return false;
            }
            long lastEntityDrop = _dependencies.GetLastSimulacrumDropAt?.Invoke() ?? 0;
            int waitMs = settings.SimulacrumQuietWindowMs.Value;
            if (now < _simulacrumQuietUntil || (lastEntityDrop > 0 && now - lastEntityDrop < waitMs))
            {
                reason = "Waiting for the Simulacrum drop quiet window";
                return false;
            }
            return true;
        }

        private static long FindSimulacrumStarterAddress(IReadOnlyList<LabelOnGround>? labels)
        {
            if (labels == null)
                return 0;
            for (int i = 0; i < labels.Count; i++)
            {
                if (TryReadSimulacrumStarterAddress(labels[i], out long address))
                    return address;
            }
            return 0;
        }

        private static bool TryReadSimulacrumStarterAddress(LabelOnGround label, out long address)
        {
            address = 0;
            return DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                && DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                && MechanicIds.IsSimulacrumPath(path)
                && DynamicAccess.TryReadEntityAddress(entity, out address) && address != 0;
        }

        public void StartPostChestLootSettlementWatch(string? mechanicId)
        {
            ClickItSettings settings = _dependencies.Settings;
            ChestLootSettlementState state = _dependencies.State;

            if (!ChestLootSettlementMath.ShouldWaitForChestLootSettlement(
                mechanicId,
                settings.PauseAfterOpeningBasicChests?.Value == true))
            {
                if (settings.PauseAfterOpeningBasicChests?.Value != true)
                {
                    ClearPendingChestOpenConfirmation();
                    ClearPostChestLootSettlementWatch();
                }
                return;
            }

            ChestLootSettlementTiming timing = ChestLootSettlementMath.ResolvePostChestLootSettlementTimingSettings(
                mechanicId,
                ResolvePostChestLootSettlementTimingOptions());

            long now = Environment.TickCount64;
            bool hadSourceGrid = state.SourceGridValid;
            Vector2 sourceGrid = state.SourceGrid;
            ClearPendingChestOpenConfirmation();
            ClearPostChestLootSettlementWatch();
            state.IsWatcherActive = true;
            state.WatchAreaRevision = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            state.InitialDelayUntilTimestampMs = now + timing.InitialDelayMs;
            state.NextPollTimestampMs = state.InitialDelayUntilTimestampMs;
            state.LastNewItemTimestampMs = state.InitialDelayUntilTimestampMs;
            state.PollIntervalMs = timing.PollIntervalMs;
            state.QuietWindowMs = timing.QuietWindowMs;
            state.SourceGridValid = hadSourceGrid;
            state.SourceGrid = sourceGrid;
            if (TryCollectChestDropAddresses(out HashSet<long> baseline))
                ChestLootSettlementMath.SeedKnownGroundItemAddresses(state.KnownGroundItemAddresses, baseline);
            else
                state.UnreadableSampleSinceTimestampMs = now;
        }

        public bool TryHandlePendingChestOpenConfirmation(Vector2 windowTopLeft, IReadOnlyList<LabelOnGround>? allLabels,
            Func<LabelOnGround, string?, bool>? manualRetry = null, bool observeOnly = false)
        {
            ChestLootSettlementState state = _dependencies.State;

            if (!state.PendingOpenConfirmationActive)
                return false;

            if (state.PendingOpenAreaRevision != (_dependencies.GetAreaRevision?.Invoke() ?? 0))
            {
                ClearPendingChestOpenConfirmation();
                return false;
            }

            bool waitForLoot = _dependencies.Settings.PauseAfterOpeningBasicChests?.Value == true;

            if (allLabels == null)
                return WaitForChestConfirmationRecovery(state);

            LabelOnGround? pendingChestLabel = ChestLootSettlementMath.FindPendingChestLabel(allLabels, state.PendingOpenItemAddress, state.PendingOpenLabelAddress);
            bool chestLabelVisible = pendingChestLabel != null;
            if (ChestLootSettlementMath.ShouldStartChestLootSettlementAfterClick(state.PendingOpenConfirmationActive, chestLabelVisible))
                return ConfirmChestLabelDisappeared(state);

            if (!ChestLootSettlementMath.ShouldContinueChestOpenRetries(state.PendingOpenConfirmationActive, chestLabelVisible) || pendingChestLabel == null)
                return false;

            DynamicAccess.TryGetLabelItemOnGround(pendingChestLabel, out Entity? pendingItem);
            if (state.PendingOpenItemAddress != 0 && DynamicAccess.TryReadEntityAddress(pendingItem, out long itemAddress)
                && itemAddress == state.PendingOpenItemAddress && MechanicClassifier.IsChestOpened(pendingItem))
                return BeginConfirmedChestLootSettlement(state, "Chest component reports opened");

            if (!waitForLoot)
                return WaitForChestConfirmationRecovery(state);

            // The cached label can outlive its entry in the live collection. Confirm
            // disappearance before entering the retry loop, or bound unreadable recovery.
            if (!_dependencies.LabelInteraction.IsRepeatLabelVisible(pendingChestLabel))
                return ConfirmChestLabelDisappeared(state);

            if (observeOnly)
                return WaitForChestConfirmationRecovery(state);

            if (!_dependencies.LabelInteraction.IsTrackedLabelStillEligible(
                    pendingChestLabel, state.PendingOpenOriginalMechanicId, allLabels))
            {
                ClearPendingChestOpenConfirmation();
                return false;
            }

            if (pendingItem != null && MechanicClassifier.IsLockedDelveChest(pendingItem)
                && !MechanicClassifier.HasVisibleDelveCompletionLabel(allLabels))
            {
                ClearPendingChestOpenConfirmation();
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("PostChestReclickLocked", "Delve chest is locked and encounter completion is unconfirmed", state.PendingOpenMechanicId);
                return false;
            }

            if (_shouldSuppressBlightChestClick(pendingChestLabel, null))
            {
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage(
                    "PostChestReclickBlightSuppressed", "Pending chest is a transitioning blight cyst - skipping reclick", state.PendingOpenMechanicId);
                return false;
            }

            // Automatic Expedition retries compete with live loot and other labels in the normal ranker.
            if (manualRetry == null && HostGame.IsPoE2 && MechanicIds.IsExpeditionChest(state.PendingOpenOriginalMechanicId))
                return false;

            if (manualRetry != null)
            {
                if (manualRetry(pendingChestLabel, state.PendingOpenOriginalMechanicId))
                    return true;
                return WaitForChestConfirmationRecovery(state);
            }

            (bool resolvedClickPos, Vector2 clickPos) = _dependencies.LabelInteraction.TryResolveLabelClickPositionResult(
                pendingChestLabel,
                state.PendingOpenMechanicId,
                windowTopLeft,
                allLabels);
            if (!resolvedClickPos)
            {
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("PostChestReclickResolveFailed", "Pending chest label visible but click point could not be resolved", state.PendingOpenMechanicId);
                return true;
            }

            bool clicked = _dependencies.LabelInteraction.PerformTrackedLabelClick(
                clickPos,
                pendingChestLabel,
                OffscreenPathingMath.ShouldForceUiHoverVerificationForLabel(pendingChestLabel),
                state.PendingOpenOriginalMechanicId,
                allLabels,
                clientClickPosition: clickPos - windowTopLeft);
            _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage(
                clicked ? "PostChestReclick" : "PostChestReclickRejected",
                clicked ? $"Chest retry sent for {state.PendingOpenOriginalMechanicId} entity=0x{state.PendingOpenItemAddress:X} element=0x{state.PendingOpenLabelAddress:X}"
                    : "Chest label still visible; chest reclick was rejected",
                state.PendingOpenMechanicId);
            return true;
        }

        private bool ConfirmChestLabelDisappeared(ChestLootSettlementState state)
        {
            if (!_dependencies.GroundLabelEntityAddresses.TryCollectFresh(out HashSet<long> currentAddresses, visibleOnly: true)
                    || (state.PendingOpenItemAddress != 0 && currentAddresses.Contains(state.PendingOpenItemAddress))
                    || (state.PendingOpenItemAddress == 0 && currentAddresses.Count > 0))
                return WaitForChestConfirmationRecovery(state);
            return BeginConfirmedChestLootSettlement(state, "Chest label disappeared");
        }

        private bool BeginConfirmedChestLootSettlement(ChestLootSettlementState state, string reason)
        {
            if (state.PendingOpenItemId > 0 && state.PendingOpenItemAddress != 0)
                _dependencies.ForgetOpenedChest?.Invoke(state.PendingOpenAreaRevision, state.PendingOpenItemId, state.PendingOpenItemAddress);
            if (_dependencies.Settings.PauseAfterOpeningBasicChests?.Value != true)
            {
                ClearPendingChestOpenConfirmation();
                return false;
            }
            _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("PostChestOpenDetected", $"{reason}; starting loot settle watch", state.PendingOpenMechanicId);
            StartPostChestLootSettlementWatch(state.PendingOpenMechanicId);
            return state.IsWatcherActive;
        }

        private bool WaitForChestConfirmationRecovery(ChestLootSettlementState state)
        {
            if (state.PendingOpenStartedAtMs > 0
                && Environment.TickCount64 - state.PendingOpenStartedAtMs < MaxUnavailableChestConfirmationMs)
                return _dependencies.Settings.PauseAfterOpeningBasicChests?.Value == true;
            ClearPendingChestOpenConfirmation();
            return false;
        }

        public void MarkPendingChestOpenConfirmation(string? mechanicId, LabelOnGround? chestLabel)
        {
            ChestLootSettlementState state = _dependencies.State;
            if (mechanicId == MechanicIds.Simulacrum)
                return;

            DynamicAccess.TryGetLabelItemOnGround(chestLabel, out Entity? chestItem);

            string? resolvedMechanicId = ChestLootSettlementMath.ResolveChestLootSettlementMechanicIdForOpenedLabel(
                mechanicId,
                DynamicAccess.TryReadString(chestItem, DynamicAccessProfiles.Path, out string path)
                    ? path
                    : null,
                DynamicAccess.TryReadString(chestItem, DynamicAccessProfiles.RenderName, out string renderName)
                    ? renderName
                    : null);

            if (!ChestLootSettlementMath.ShouldWaitForChestLootSettlement(
                resolvedMechanicId,
                waitAfterOpeningChests: true))
            {
                return;
            }

            ClearPendingChestOpenConfirmation();
            state.PendingOpenConfirmationActive = true;
            state.PendingOpenMechanicId = resolvedMechanicId;
            state.PendingOpenOriginalMechanicId = mechanicId;
            state.PendingOpenAreaRevision = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            try { state.PendingOpenItemId = chestItem?.Id ?? 0; }
            catch { state.PendingOpenItemId = 0; }
            state.PendingOpenItemAddress = DynamicAccess.TryGetDynamicValue(chestItem, DynamicAccessProfiles.Address, out object? rawAddress) && rawAddress is long address
                ? address
                : 0;
            state.PendingOpenLabelAddress = DynamicAccess.TryGetDynamicValue(chestLabel, DynamicAccessProfiles.Label, out object? rawLabel)
                && DynamicAccess.TryGetDynamicValue(rawLabel, DynamicAccessProfiles.Address, out object? rawLabelAddress)
                && rawLabelAddress is long labelAddress
                    ? labelAddress
                    : 0;
            if (state.PendingOpenItemAddress == 0 && state.PendingOpenLabelAddress == 0)
            {
                ClearPendingChestOpenConfirmation();
                return;
            }
            state.PendingOpenStartedAtMs = Environment.TickCount64;
            state.SourceGridValid = ChestLootSettlementMath.TryGetEntityGridPosition(chestItem, out state.SourceGrid);
        }

        public void ClearPendingChestOpenConfirmation()
        {
            ChestLootSettlementState state = _dependencies.State;
            state.PendingOpenConfirmationActive = false;
            state.PendingOpenMechanicId = null;
            state.PendingOpenOriginalMechanicId = null;
            state.PendingOpenItemAddress = 0;
            state.PendingOpenItemId = 0;
            state.PendingOpenAreaRevision = 0;
            state.PendingOpenLabelAddress = 0;
            state.PendingOpenStartedAtMs = 0;
        }

        internal void CancelPostChestLootSettlementState(bool preservePendingConfirmation)
        {
            bool preserveSource = preservePendingConfirmation && _dependencies.State.PendingOpenConfirmationActive;
            bool sourceValid = _dependencies.State.SourceGridValid;
            Vector2 sourceGrid = _dependencies.State.SourceGrid;
            if (!preservePendingConfirmation)
                ClearPendingChestOpenConfirmation();
            ClearPostChestLootSettlementWatch();
            if (preserveSource)
            {
                _dependencies.State.SourceGridValid = sourceValid;
                _dependencies.State.SourceGrid = sourceGrid;
            }
        }

        public bool IsPostChestLootSettlementBlocking(long now, out string reason)
        {
            ChestLootSettlementState state = _dependencies.State;

            reason = string.Empty;
            if (!state.IsWatcherActive)
                return false;

            if (_dependencies.GetAreaRevision != null && state.WatchAreaRevision != _dependencies.GetAreaRevision())
            {
                ClearPostChestLootSettlementWatch();
                return false;
            }

            if (_dependencies.Settings.PauseAfterOpeningBasicChests?.Value != true)
            {
                ClearPendingChestOpenConfirmation();
                ClearPostChestLootSettlementWatch();
                return false;
            }

            if (now < state.InitialDelayUntilTimestampMs)
            {
                long initialDelayRemainingMs = state.InitialDelayUntilTimestampMs - now;
                reason = $"waiting {initialDelayRemainingMs}ms before monitoring chest drops";
                return true;
            }

            bool quietWindowElapsed = ChestLootSettlementMath.IsChestLootSettlementQuietPeriodElapsed(
                now, state.LastNewItemTimestampMs, state.QuietWindowMs, out _);
            if (now >= state.NextPollTimestampMs || quietWindowElapsed)
            {
                if (!TryCollectChestDropAddresses(out HashSet<long> sample))
                {
                    if (state.UnreadableSampleSinceTimestampMs == 0)
                        state.UnreadableSampleSinceTimestampMs = now;
                    if (now - state.UnreadableSampleSinceTimestampMs >= MaxUnreadableChestSampleMs)
                    {
                        ClearPostChestLootSettlementWatch();
                        return false;
                    }
                    state.LastNewItemTimestampMs = now;
                    state.NextPollTimestampMs = now + SystemMath.Max(1, state.PollIntervalMs);
                    reason = "waiting for a readable chest loot sample";
                    return true;
                }
                if (state.UnreadableSampleSinceTimestampMs != 0)
                {
                    state.UnreadableSampleSinceTimestampMs = 0;
                    state.LastNewItemTimestampMs = now;
                }
                bool hasNewGroundItems = ChestLootSettlementMath.MergeNewGroundItemAddresses(state.KnownGroundItemAddresses, sample);
                if (hasNewGroundItems)
                {
                    state.LastNewItemTimestampMs = now;
                }

                state.NextPollTimestampMs = now + SystemMath.Max(1, state.PollIntervalMs);
            }

            if (ChestLootSettlementMath.IsChestLootSettlementQuietPeriodElapsed(
                now,
                state.LastNewItemTimestampMs,
                state.QuietWindowMs,
                out long quietWindowRemainingMs))
            {
                ClearPostChestLootSettlementWatch();
                return false;
            }

            reason = $"waiting for chest loot to settle ({quietWindowRemainingMs}ms quiet window remaining)";
            return true;
        }

        private bool TryCollectChestDropAddresses(out HashSet<long> addresses)
            => HostGame.IsPoE2
                ? _dependencies.GroundLabelEntityAddresses.TryCollectFreshWorldItems(out addresses)
                : _dependencies.GroundLabelEntityAddresses.TryCollectFresh(out addresses);

        public void ClearPostChestLootSettlementWatch()
        {
            ChestLootSettlementState state = _dependencies.State;
            state.IsWatcherActive = false;
            state.WatchAreaRevision = 0;
            state.InitialDelayUntilTimestampMs = 0;
            state.NextPollTimestampMs = 0;
            state.LastNewItemTimestampMs = 0;
            state.UnreadableSampleSinceTimestampMs = 0;
            state.PollIntervalMs = 0;
            state.QuietWindowMs = 0;
            state.SourceGridValid = false;
            state.SourceGrid = default;
            state.KnownGroundItemAddresses.Clear();
        }

        // Thin runtime wrapper so the internal overload stays testable without ExileCore grid state.
        public bool ShouldAllowMechanicInteractionDuringPostChestLootSettlement(string? mechanicId, Entity? entity, out string decision)
        {
            bool hasCandidateGrid = ChestLootSettlementMath.TryGetEntityGridPosition(entity, out Vector2 entityGridPos);
            return ShouldAllowMechanicInteractionDuringPostChestLootSettlement(mechanicId, hasCandidateGrid, entityGridPos, out decision);
        }

        internal bool ShouldAllowMechanicInteractionDuringPostChestLootSettlement(string? mechanicId, bool hasCandidateGrid, Vector2 entityGridPos, out string decision)
        {
            ClickItSettings settings = _dependencies.Settings;
            ChestLootSettlementState state = _dependencies.State;

            if (!state.IsWatcherActive)
            {
                decision = "watcher-inactive";
                return false;
            }
            if (settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle?.Value != true)
            {
                decision = "setting-disabled";
                return false;
            }
            if (!state.SourceGridValid)
            {
                decision = "source-grid-unavailable";
                return false;
            }
            if (!ChestLootSettlementMath.IsMechanicEligibleForNearbyChestLootSettlementBypass(mechanicId))
            {
                decision = "mechanic-not-eligible";
                return false;
            }
            if (!hasCandidateGrid)
            {
                decision = "candidate-grid-unavailable";
                return false;
            }

            int maxDistance = SystemMath.Max(0, settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance?.Value ?? 10);
            float distanceSq = CoordinateSpace.DistanceSquared(state.SourceGrid, entityGridPos);
            float distance = MathF.Sqrt(distanceSq);
            bool allowed = ChestLootSettlementMath.IsWithinNearbyChestLootSettlementBypassDistance(state.SourceGrid, entityGridPos, maxDistance);
            decision = $"{(allowed ? "allowed" : "blocked")}; mechanic:{mechanicId ?? "unknown"}; dist:{distance:0.0}; max:{maxDistance}; source:({state.SourceGrid.X:0.0},{state.SourceGrid.Y:0.0}); candidate:({entityGridPos.X:0.0},{entityGridPos.Y:0.0})";
            return allowed;
        }

        private ChestLootSettlementTimingOptions ResolvePostChestLootSettlementTimingOptions()
            => new(
                new ChestLootSettlementTiming(
                    _dependencies.Settings.PauseAfterOpeningBasicChestsInitialDelayMs?.Value ?? ChestLootSettlementMath.DefaultInitialDelayMs,
                    _dependencies.Settings.PauseAfterOpeningBasicChestsPollIntervalMs?.Value ?? ChestLootSettlementMath.DefaultPollIntervalMs,
                    _dependencies.Settings.PauseAfterOpeningBasicChestsQuietWindowMs?.Value ?? ChestLootSettlementMath.DefaultQuietWindowMs));
    }
}
