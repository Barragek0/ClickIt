namespace ClickIt.Features.Click.Application
{
    internal readonly record struct ClickLabelInteractionServiceDependencies(
        ClickItSettings Settings,
        GameController GameController,
        ILabelInteractionPort LabelInteractionPort,
        Func<LabelOnGround, Vector2, IReadOnlyList<LabelOnGround>?, Func<Vector2, bool>?, (bool Success, Vector2 ClickPos)> TryResolveClickPosition,
        Func<Vector2, string, bool> IsClickableInEitherSpace,
        Func<Vector2, bool> IsInsideWindowInEitherSpace,
        Func<InteractionExecutionRequest, bool> ExecuteInteraction,
        Func<bool> GroundItemsVisible,
        Action<Func<string>> DebugLog,
        Func<object?> GetDelveChart,
        ElementTreeInspector? BlightChestDebug = null,
        Action<string>? LogError = null,
        HarvestEncounterUpgrade? HarvestUpgrade = null,
        Action<Func<string>>? CraftingLog = null,
        InventoryInteractionPolicy? Inventory = null,
        Func<Vector2, string, bool>? IsClientPointClickable = null,
        Func<LabelOnGround, bool>? CanStartSimulacrumRound = null,
        Func<bool>? IsInputAvailable = null,
        Func<Action, bool>? DispatchInput = null,
        Func<bool>? CanDispatchManualInput = null,
        Func<LabelOnGround, bool>? IsLabelVisibleFresh = null,
        Func<int>? GetAreaRevision = null,
        Action<long, long, int>? RecordSimulacrumChoice = null,
        Func<LabelOnGround, bool>? IsCompletedSimulacrumChoice = null,
        EssenceHelperBridge? EssenceHelper = null);

    internal sealed class ClickLabelInteractionService(ClickLabelInteractionServiceDependencies dependencies)
    {
        private readonly StrongboxRolling? _strongboxRolling = HostGame.IsPoE2 && dependencies.Inventory is { } inventory
            ? new(dependencies.Settings, inventory) : null;

        internal string? GetStrongboxCurrencyWarning() => _strongboxRolling?.GetWarning();

        private readonly RecrystallisationDetector _recrystallisationDetector = new();
        private readonly HashSet<long> _essenceFirstCorruptionLabels = [];
        private readonly HashSet<long> _essenceSecondCorruptionLabels = [];
        private readonly Dictionary<long, int> _essenceFirstCorruptionAttempts = [];
        private readonly Dictionary<long, long> _essenceFirstCorruptionDeadlines = [];
        private readonly Lock _essenceCorruptionLock = new();
        private long? _essenceAreaHash;
        private long _activeNativeEssenceId, _nativeCraftSince, _nativeCraftAt;
        private int _nativeCraftArea;

        /// <summary>
        /// How long a sent corruption is given to show on the label before it is taken to have failed. The Vaal Orb
        /// click is not instant, so waiting a few ticks is expected; waiting forever is not, because the essence stays
        /// the mechanic's best candidate and every tick would be spent here with nothing clicked.
        /// </summary>
        private const int CorruptionSettleMs = 1500;

        /// <summary>How many times one essence's first corruption is sent before this owner gives up on it.</summary>
        private const int MostFirstCorruptionAttempts = 3;

        /// <summary>How long the missing-Vaal-Orbs warning stays on screen after the last corruption attempt.</summary>
        private const int VaalOrbWarningHoldMs = 3_000;
        private const long BlightChestDebugCaptureIntervalMs = 500;
        private readonly ClickLabelInteractionServiceDependencies _dependencies = dependencies;
        private readonly Lock _repeatLabelLock = new();
        private readonly Dictionary<(long Label, long Entity), long> _recentLabelClicks = [];
        private int _repeatLabelAreaRevision = int.MinValue;
        private const long RepeatLabelWindowMs = 2000;

        internal bool IsRepeatLabelVisible(LabelOnGround? label)
        {
            if (label == null || _dependencies.IsLabelVisibleFresh == null)
                return true;
            if (!TryGetLabelIdentity(label, out var identity))
                return false;
            bool repeated;
            lock (_repeatLabelLock)
            {
                ResetRepeatLabelsForArea();
                long now = Environment.TickCount64;
                repeated = _recentLabelClicks.TryGetValue(identity, out long at) && now >= at && now - at < RepeatLabelWindowMs;
            }
            return !repeated || _dependencies.IsLabelVisibleFresh(label);
        }

        private void RecordLabelClick((long Label, long Entity)? identity, string? mechanicId, int areaRevision)
        {
            if (identity.HasValue && mechanicId == MechanicIds.SimulacrumEscalation)
                _dependencies.RecordSimulacrumChoice?.Invoke(identity.Value.Label, identity.Value.Entity, areaRevision);
            if (!identity.HasValue || _dependencies.IsLabelVisibleFresh == null)
                return;
            lock (_repeatLabelLock)
            {
                ResetRepeatLabelsForArea();
                long now = Environment.TickCount64;
                if (_recentLabelClicks.Count >= 64)
                    _recentLabelClicks.Clear();
                _recentLabelClicks[identity.Value] = now;
            }
        }

        private void ResetRepeatLabelsForArea()
        {
            int area = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            if (area == _repeatLabelAreaRevision)
                return;
            _recentLabelClicks.Clear();
            _repeatLabelAreaRevision = area;
        }

        private static bool TryGetLabelIdentity(LabelOnGround label, out (long Label, long Entity) identity,
            bool requireValidEntity = false, bool rejectOpenedChest = false)
        {
            identity = default;
            try
            {
                if (label.Address == 0 || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                    || !DynamicAccess.TryReadEntityAddress(item, out long address) || address == 0
                    || (requireValidEntity && (!DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) || !valid)))
                    return false;
                if (rejectOpenedChest && DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? type)
                    && type is EntityType.Chest && MechanicClassifier.IsChestOpened(item))
                    return false;
                identity = (label.Address, address);
                return true;
            }
            catch { return false; }
        }
        private bool DispatchInput(Action input, Func<bool>? authorization = null)
        {
            if (_dependencies.DispatchInput != null)
            {
                if (authorization == null)
                    return _dependencies.DispatchInput(input);
                bool sent = false;
                return _dependencies.DispatchInput(() =>
                {
                    if (authorization?.Invoke() == false)
                        return;
                    input();
                    sent = true;
                }) && sent;
            }
            if (_dependencies.IsInputAvailable?.Invoke() == false || authorization?.Invoke() == false)
                return false;
            input();
            return true;
        }
        private long _lastBlightChestDebugCaptureTimestampMs;
        private long _lastActionRowDebugTimestampMs;
        private long _vaalOrbWarningUntil;

        internal void LogLabelAction(Func<string> message) => _dependencies.CraftingLog?.Invoke(message);

        /// <summary>
        /// The warning to draw over the player while essences cannot be corrupted for want of Vaal Orbs, or null.
        ///
        /// This mirrors the harvest currency warning: corruption is requested, the orb cannot be found in the inventory,
        /// and the player is told rather than left wondering why nothing is being clicked.
        /// </summary>
        internal string? GetVaalOrbWarning()
            => EssenceHelperBridge.IsEnabled(_dependencies.Settings) ? _dependencies.EssenceHelper?.GetWarning()
                : Environment.TickCount64 < Volatile.Read(ref _vaalOrbWarningUntil)
                && EssenceService.HasCorruptionSelection(_dependencies.Settings)
                ? "No Vaal Orbs to corrupt essences"
                : null;

        private void RaiseVaalOrbWarning()
            => Volatile.Write(ref _vaalOrbWarningUntil, Environment.TickCount64 + VaalOrbWarningHoldMs);

        /// <summary>
        /// Whether the inventory holds at least one Vaal Orb. An unreadable inventory remains unknown, while a
        /// readable empty slot collection confirms that no orb is present.
        /// </summary>
        private bool HasVaalOrb()
        {
            if (_dependencies.Inventory is not { } inventory)
                return true;

            IReadOnlyList<Entity> items;
            try
            {
                items = inventory.ReadCurrentInventoryItems(_dependencies.GameController);
            }
            catch
            {
                return true;
            }

            if (items.Count == 0)
                return !inventory.IsInventoryDefinitelyEmpty(_dependencies.GameController);

            for (int i = 0; i < items.Count; i++)
            {
                if (DynamicAccess.TryReadString(items[i], DynamicAccessProfiles.Path, out string path)
                    && path.EndsWith(VaalOrbMetadataSuffix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private const string VaalOrbMetadataSuffix = "/Currency/CurrencyCorrupt";

        internal bool ExecuteInteraction(
            Vector2 clickPos,
            Element? expectedElement,
            GameController? controller,
            bool useHoldClick,
            bool forceUiHoverVerification = false,
            bool allowWhenHotkeyInactive = false,
            bool avoidCursorMove = false,
            string? outsideWindowLogMessage = null,
            IntervalKind interval = IntervalKind.Click,
            Func<Element?, bool>? validateSettledHover = null,
            Vector2? clientClickPosition = null,
            Func<bool>? canDispatchClick = null,
            Func<bool>? finalDispatchCheck = null,
            bool pollHoverImmediately = false)
        {
            return _dependencies.ExecuteInteraction(new InteractionExecutionRequest(
                ClickPosition: clickPos,
                ExpectedElement: expectedElement,
                Controller: controller,
                UseHoldClick: useHoldClick,
                ForceUiHoverVerification: forceUiHoverVerification,
                AllowWhenHotkeyInactive: allowWhenHotkeyInactive,
                AvoidCursorMove: avoidCursorMove,
                OutsideWindowLogMessage: outsideWindowLogMessage
                    ?? (useHoldClick
                        ? "[PerformLabelHoldClick] Skipping hold click - cursor outside PoE window"
                        : "[PerformLabelClick] Skipping label click - cursor outside PoE window"),
                Interval: interval,
                ValidateSettledHover: validateSettledHover,
                ClientClickPosition: clientClickPosition,
                CanDispatchClick: canDispatchClick,
                FinalDispatchCheck: finalDispatchCheck,
                PollHoverImmediately: pollHoverImmediately));
        }

        internal float? TryGetCursorDistanceSquaredToEntity(Entity? entity, Vector2 cursorAbsolute, Vector2 windowTopLeft)
        {
            if (!DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool isValid) || !isValid)
                return null;

            try
            {
                if (!TryProjectEntityAbsolutePosition(entity, windowTopLeft, out Vector2 worldScreenAbsolute))
                    return null;

                return ManualCursorSelectionMath.GetManualCursorDistanceSquaredInEitherSpace(cursorAbsolute, worldScreenAbsolute, windowTopLeft);
            }
            catch
            {
                return null;
            }
        }

        internal bool TryCorruptEssence(LabelOnGround label, string? mechanicId, Vector2 windowTopLeft, bool allowWhenHotkeyInactive = false)
        {
            if (!string.Equals(mechanicId, MechanicIds.Essences, StringComparison.OrdinalIgnoreCase)
                || !EssenceService.HasCorruptionSelection(_dependencies.Settings))
                return false;

            lock (_essenceCorruptionLock)
            {
                if (EssenceHelperBridge.IsEnabled(_dependencies.Settings))
                    return _dependencies.EssenceHelper?.TryHandle(label, (orb, canStillClick, beforeDispatch) =>
                        TryClickLabelAction(label, windowTopLeft, orb, rowIndex: LabelActionButtons.EssenceAlternateRowIndex,
                            alternateRowIndex: LabelActionButtons.DefaultRowIndex, allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                            canStillClick: canStillClick, beforeDispatch: beforeDispatch) == LabelActionResult.Clicked) != false;

                return TryCorruptEssenceLocked(label, windowTopLeft, allowWhenHotkeyInactive);
            }
        }

        internal (long Id, EssenceHelperBridge.Step Step) ActiveEssenceCraft()
        {
            if (EssenceHelperBridge.IsEnabled(_dependencies.Settings))
            {
                lock (_essenceCorruptionLock) _activeNativeEssenceId = 0;
                return _dependencies.EssenceHelper?.ActiveCraft() ?? default;
            }
            lock (_essenceCorruptionLock)
            {
                if (_activeNativeEssenceId == 0) return default;
                long now = Environment.TickCount64;
                if (!EssenceService.HasCorruptionSelection(_dependencies.Settings)
                    || _nativeCraftArea != (_dependencies.GetAreaRevision?.Invoke() ?? 0))
                    _activeNativeEssenceId = 0;
                else
                {
                    if (now - _nativeCraftAt > 1000) _nativeCraftSince = now;
                    _nativeCraftAt = now;
                    if (now - _nativeCraftSince >= EssenceHelperBridge.MostHoldMs) _activeNativeEssenceId = 0;
                }
                return (_activeNativeEssenceId, EssenceHelperBridge.Step.Corrupt);
            }
        }

        internal void ReleaseActiveEssenceCraft(long id)
        {
            _dependencies.EssenceHelper?.ReleaseActiveCraft(id);
            lock (_essenceCorruptionLock)
                if (_activeNativeEssenceId == id) _activeNativeEssenceId = 0;
        }

        private void RememberNativeEssenceCraft(long id)
            => (_activeNativeEssenceId, _nativeCraftArea, _nativeCraftSince, _nativeCraftAt)
                = (id, _dependencies.GetAreaRevision?.Invoke() ?? 0, Environment.TickCount64, Environment.TickCount64);

        internal bool HasClickableGroundLoot(IReadOnlyList<LabelOnGround>? labels, Vector2 windowTopLeft)
        {
            if (labels == null)
                return false;
            for (int i = 0; i < labels.Count; i++)
            {
                LabelOnGround label = labels[i];
                if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                    && ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Settings, item)
                    && DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? type)
                    && type is EntityType.WorldItem
                    && _dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(label, labels) == MechanicIds.Items
                    && TryResolveLabelClickPosition(label, MechanicIds.Items, windowTopLeft, labels, out _))
                    return true;
            }

            return false;
        }

        internal bool CanSelectLabel(LabelOnGround label, string? mechanicId)
        {
            if (mechanicId == MechanicIds.SimulacrumEscalation
                && _dependencies.IsCompletedSimulacrumChoice?.Invoke(label) == true)
                return false;
            if (!IsRepeatLabelVisible(label))
                return false;

            if (mechanicId == MechanicIds.ExpeditionShatterRemnants)
                return LabelClickPointResolver.TryGetExpeditionActionElement(label, out _);

            if (mechanicId == MechanicIds.Fates)
                return DynamicAccess.TryGetLabelItemOnGround(label, out Entity? card)
                    && DynamicAccess.TryReadBool(card, DynamicAccessProfiles.IsTargetable, out bool targetable) && targetable;

            if (mechanicId == MechanicIds.Harvest && !_dependencies.Settings.ClickHarvest.Value)
                return _dependencies.Settings.HarvestBossSeeds.Value
                    && MechanicClassifier.IsHarvestBossSeedPath(ResolveLabelItemPath(label, explicitPath: null));

            if (mechanicId == MechanicIds.Essences && EssenceHelperBridge.IsEnabled(_dependencies.Settings))
                return _dependencies.EssenceHelper?.CanSelect(label, () => LabelGeometry.TryGetLabelRect(label, out RectangleF rect)
                    && _dependencies.IsInsideWindowInEitherSpace(rect.Center)) == true;

            if (mechanicId != MechanicIds.Essences
                || (_dependencies.Settings.ClickEssences.Value && !IsEssenceOpeningBlocked(label, mechanicId)))
                return true;

            if (!EssenceService.HasCorruptionSelection(_dependencies.Settings))
                return false;

            lock (_essenceCorruptionLock)
            {
                bool sameArea = AreaUiSnapshotReader.TryReadCurrentAreaHash(_dependencies.GameController, out long areaHash)
                    && _essenceAreaHash == areaHash;
                DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity);
                long id;
                try { id = entity?.Id ?? 0; }
                catch { return false; }
                if (id <= 0)
                    return false;
                if (sameArea && _essenceSecondCorruptionLabels.Contains(id))
                    return false;

                if (sameArea && _essenceFirstCorruptionLabels.Contains(id))
                {
                    if (!TryReadLabelCorrupted(label, out bool corrupted))
                        return true;
                    if (corrupted)
                        return IsRecrystallisationActive() && ShouldCorruptEssenceSecondTime(label);
                    if (IsCorruptionSettling(id))
                        return true;
                }

                if ((!sameArea || HasFirstCorruptionAttemptsLeft(id)) && CanStillCorruptFirstTime(label))
                {
                    if (HasVaalOrb())
                        return true;
                    RaiseVaalOrbWarning();
                }

                return false;
            }
        }

        internal bool IsEssenceOpeningBlocked(LabelOnGround label, string? mechanicId)
        {
            if (HostGame.IsPoE2 || !string.Equals(mechanicId, MechanicIds.Essences, StringComparison.OrdinalIgnoreCase))
                return false;

            EntityEventHub hub = EntityEventHub.Instance;
            hub.EnsureSubscribed(_dependencies.GameController);
            if (hub.IceCaveFossils.Count == 0
                || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? essence)
                || !TryGetGridPosition(essence, out NumericsVector2 essencePosition))
                return false;

            const float radius = 200f;
            foreach (Entity fossil in hub.IceCaveFossils.Snapshot())
            {
                if (TryGetGridPosition(fossil, out NumericsVector2 fossilPosition)
                    && NumericsVector2.DistanceSquared(essencePosition, fossilPosition) <= radius * radius)
                    return true;
            }

            return false;
        }

        private static bool TryGetGridPosition(Entity? entity, out NumericsVector2 position)
        {
            position = default;
            if (!DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) || !valid
                || !DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.GridPosNum, out object? raw)
                || raw is not NumericsVector2 grid || !float.IsFinite(grid.X) || !float.IsFinite(grid.Y))
                return false;

            position = grid;
            return true;
        }

        private bool TryCorruptEssenceLocked(LabelOnGround label, Vector2 windowTopLeft, bool allowWhenHotkeyInactive)
        {
            if (!AreaUiSnapshotReader.TryReadCurrentAreaHash(_dependencies.GameController, out long areaHash))
                return true;
            if (_essenceAreaHash != areaHash)
            {
                _essenceFirstCorruptionLabels.Clear();
                _essenceSecondCorruptionLabels.Clear();
                _essenceFirstCorruptionAttempts.Clear();
                _essenceFirstCorruptionDeadlines.Clear();
                _essenceAreaHash = areaHash;
            }

            long id;
            try { id = label.ItemOnGround?.Id ?? 0; }
            catch { id = 0; }
            if (id <= 0)
                return true;

            if (_essenceSecondCorruptionLabels.Contains(id))
                return false;

            if (_essenceFirstCorruptionLabels.Contains(id))
            {
                // An unreadable label cannot establish whether the previous corruption succeeded.
                if (!TryReadLabelCorrupted(label, out bool corrupted))
                    return true;

                if (!corrupted)
                {
                    // The corruption was sent but the label does not read "Corrupted" yet. The Vaal Orb click takes a
                    // moment to land, so hold the tick while it settles; after that the click is taken to have failed
                    // and retried a bounded number of times. Without this bound the essence stays the mechanic's best
                    // candidate and every tick is spent here with nothing clicked.
                    if (IsCorruptionSettling(id))
                        return true;

                    return TryFirstCorruption(id);
                }

                bool priceVeto = false;
                if (IsRecrystallisationActive() && ShouldCorruptEssenceSecondTime(label, out priceVeto))
                {
                    if (TryClickVaalOrb(label, windowTopLeft, () => IsRecrystallisationActive() && ShouldCorruptEssenceSecondTime(label), allowWhenHotkeyInactive))
                    {
                        _essenceSecondCorruptionLabels.Add(id);
                        RememberNativeEssenceCraft(id);
                    }
                    return true;
                }

                if (!priceVeto)
                    _essenceSecondCorruptionLabels.Add(id);
                return false;
            }

            return TryFirstCorruption(id);

            bool TryFirstCorruption(long essenceId)
            {
                if (!CanStillCorruptFirstTime(label) || !HasFirstCorruptionAttemptsLeft(essenceId))
                    return false;

                if (!HasVaalOrb())
                {
                    RaiseVaalOrbWarning();
                    return false;
                }

                if (!TryClickVaalOrb(label, windowTopLeft, () => CanStillCorruptFirstTime(label), allowWhenHotkeyInactive))
                    return true;

                _essenceFirstCorruptionAttempts[essenceId] =
                    _essenceFirstCorruptionAttempts.GetValueOrDefault(essenceId) + 1;
                _essenceFirstCorruptionDeadlines[essenceId] = Environment.TickCount64 + CorruptionSettleMs;
                _essenceFirstCorruptionLabels.Add(essenceId);
                RememberNativeEssenceCraft(essenceId);
                return true;
            }
        }

        private bool IsCorruptionSettling(long id)
            => _essenceFirstCorruptionDeadlines.TryGetValue(id, out long deadline)
                && Environment.TickCount64 < deadline;

        private bool HasFirstCorruptionAttemptsLeft(long id)
            => _essenceFirstCorruptionAttempts.GetValueOrDefault(id) < MostFirstCorruptionAttempts;

        private bool CanStillCorruptFirstTime(LabelOnGround label)
            => _dependencies.LabelInteractionPort.ShouldCorruptEssence(label);

        /// <summary>
        /// Whether the label reads "Corrupted". False when the label element could not be read, so an unreadable
        /// boundary never grants another restriction-free click.
        /// </summary>
        private static bool TryReadLabelCorrupted(LabelOnGround label, out bool corrupted)
        {
            corrupted = false;
            if (!DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawLabel)
                || rawLabel is not Element element)
                return false;

            corrupted = LabelElementSearch.ElementContainsAnyStrings(element, ["Corrupted"]);
            return true;
        }

        private bool TryClickVaalOrb(LabelOnGround label, Vector2 windowTopLeft, Func<bool> canStillClick, bool allowWhenHotkeyInactive)
            => TryClickLabelAction(label, windowTopLeft, LabelActionButtons.VaalOrb, alternateRowIndex: LabelActionButtons.EssenceAlternateRowIndex,
                allowWhenHotkeyInactive: allowWhenHotkeyInactive, canStillClick: canStillClick) == LabelActionResult.Clicked;

        private bool ShouldCorruptEssenceSecondTime(LabelOnGround label)
            => ShouldCorruptEssenceSecondTime(label, out _);

        private bool ShouldCorruptEssenceSecondTime(LabelOnGround label, out bool priceVeto)
        {
            priceVeto = false;
            if (!LabelElementSearch.TryGetLabelAdapter(label, out IElementAdapter? adapter) || adapter == null)
                return false;

            return EssenceService.MeetsCorruptionRules(_dependencies.Settings, adapter, allowAlreadyCorrupted: true, out priceVeto);
        }

        private bool IsRecrystallisationActive()
        {
            object? ingameData = null;
            if (DynamicAccess.TryGetDynamicValue(_dependencies.GameController, DynamicAccessProfiles.IngameState, out object? state))
                DynamicAccess.TryGetDynamicValue(state, DynamicAccessProfiles.Data, out ingameData);
            return _recrystallisationDetector.IsActive(ingameData);
        }

        internal enum LabelActionResult { Clicked, NoMatch, Unavailable, Blocked, Rejected, TargetBlocked }

        // Currency icons can identify the button before its tooltip populates.
        internal LabelActionResult TryClickLabelAction(LabelOnGround label, Vector2 windowTopLeft, string tooltipName,
            int rowIndex = LabelActionButtons.DefaultRowIndex, int? alternateRowIndex = null,
            bool allowWhenHotkeyInactive = false, Func<bool>? canStillClick = null, bool strongbox = false,
            bool verifiedIconsOnly = false, string? previousCurrencyTitle = null, Action? beforeDispatch = null,
            int? previousButtonIndex = null, bool? previousButtonNested = null, string? iconTexture = null,
            Action<(int Row, int Index, bool Nested)>? actionClicked = null)
        {
            Func<bool>? labelStillVisible = CreateFinalLabelDispatchCheck(label);
            bool CanContinue() => canStillClick?.Invoke() != false
                && (!allowWhenHotkeyInactive || _dependencies.CanDispatchManualInput?.Invoke() != false);
            object? root = LabelActionButtons.ReadVisibleLabelRoot(label);
            string path = ResolveLabelItemPath(label, explicitPath: null);
            bool useTexture = HostGame.IsPoE2 ? strongbox || rowIndex == LabelActionButtons.EssenceAlternateRowIndex
                || alternateRowIndex == LabelActionButtons.EssenceAlternateRowIndex : !strongbox;
            string? texture = useTexture ? iconTexture ?? LabelActionButtons.KnownCurrencyIcon(tooltipName) : null;
            long searchDeadline = Environment.TickCount64 + 1_000;
            LabelActionResult result = TryLayouts(rowIndex);
            if (result is not (LabelActionResult.Clicked or LabelActionResult.Rejected or LabelActionResult.TargetBlocked)
                && alternateRowIndex is { } alternate)
                result = PreferResult(result, TryLayouts(alternate));

            if (result != LabelActionResult.Clicked)
            {
                long now = Environment.TickCount64;
                if (_dependencies.Settings.DebugMode.Value && now - _lastActionRowDebugTimestampMs >= 500)
                {
                    _lastActionRowDebugTimestampMs = now;
                    LogLabelAction(() => $"[Label action] '{tooltipName}' search: {result}. {LabelActionButtons.DescribeRow(root, rowIndex)}");
                }
            }
            return result;

            static LabelActionResult PreferResult(LabelActionResult first, LabelActionResult second)
                => second is LabelActionResult.Clicked or LabelActionResult.Rejected or LabelActionResult.Blocked or LabelActionResult.TargetBlocked
                    || first == LabelActionResult.NoMatch
                    ? second : first;

            LabelActionResult TryLayouts(int row)
            {
                bool flatFirst = strongbox && row == rowIndex && previousButtonNested == false;
                var first = TryRow(row, nested: !flatFirst);
                return strongbox && (first is LabelActionResult.Unavailable or LabelActionResult.Blocked
                        || flatFirst && first == LabelActionResult.NoMatch)
                    ? PreferResult(first, TryRow(row, nested: flatFirst)) : first;
            }

            LabelActionResult TryRow(int row, bool nested)
            {
                int count = LabelActionButtons.CountButtons(root, row, nested);
                int iconIndex = LabelActionButtons.FindButtonByIcon(root, row, count, texture, nested, requireVisible: !HostGame.IsPoE2);
                int preferred = iconIndex;
                if (preferred < 0 && strongbox && count > 0)
                    LabelActionButtons.FindButton(root, row, tooltipName, out preferred, nested);
                if (verifiedIconsOnly && preferred < 0)
                    return LabelActionResult.Unavailable;
                bool unreadable = false, sawTitle = false;
                bool blocked = false;
                for (int i = 0; i < (verifiedIconsOnly ? 1 : count); i++)
                {
                    if (Environment.TickCount64 >= searchDeadline || !CanContinue())
                        return LabelActionResult.Unavailable;

                    int index = LabelActionButtons.SearchIndex(i, count, preferred,
                        row == rowIndex && nested == previousButtonNested ? previousButtonIndex : null);
                    bool byIcon = index == iconIndex;
                    bool allowHiddenIcon = byIcon && HostGame.IsPoE2;
                    if ((allowHiddenIcon ? LabelActionButtons.ReadButtonElement(root, row, index, nested)
                            : LabelActionButtons.ReadVisibleButton(root, row, index, nested)) is not Element { Address: not 0 } button)
                    {
                        if (index == preferred)
                            return LabelActionResult.Rejected;
                        continue;
                    }

                    if (strongbox && !byIcon && LabelActionButtons.ShouldSkipStrongboxButton(button, tooltipName, previousCurrencyTitle))
                    {
                        sawTitle = true;
                        continue;
                    }

                    if (!TryGetActionButtonBounds(button, out RectangleF rect))
                    {
                        if (index == preferred)
                            return LabelActionResult.Rejected;
                        unreadable = true;
                        continue;
                    }

                    Vector2 preferredPoint = rect.Center;
                    if (strongbox && Mouse.TryGetCursorPosition(out SystemDrawingPoint cursorPosition))
                    {
                        Vector2 cursorPoint = new Vector2(cursorPosition.X, cursorPosition.Y) - windowTopLeft;
                        if (cursorPoint.X > rect.Left + 2 && cursorPoint.X < rect.Right - 2
                            && cursorPoint.Y > rect.Top + 2 && cursorPoint.Y < rect.Bottom - 2)
                        {
                            try
                            {
                                if (LabelActionButtons.IsHoverOnButton(_dependencies.GameController.IngameState?.UIHoverElement, button.Address))
                                    preferredPoint = cursorPoint;
                            }
                            catch { /* A stale hover must use the normal centered path. */ }
                        }
                    }
                    if (!LabelClickPointSearch.TryResolveVisibleClickablePoint(rect, preferredPoint, [],
                        candidate => _dependencies.IsInsideWindowInEitherSpace(candidate + windowTopLeft)
                            && _dependencies.IsClickableInEitherSpace(candidate + windowTopLeft, path), out Vector2 clientPoint))
                    {
                        if (index == preferred)
                            return LabelActionResult.TargetBlocked;
                        blocked = true;
                        continue;
                    }
                    Vector2 point = clientPoint + windowTopLeft;

                    long address = button.Address;
                    string? observedTitle = null;
                    string outcome = "input rejected before hover check";
                    bool hoverValidated = false;
                    bool sent = ExecuteInteraction(point, button, _dependencies.GameController, useHoldClick: false,
                        allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                        pollHoverImmediately: strongbox || byIcon,
                        canDispatchClick: CanContinue,
                        finalDispatchCheck: () =>
                        {
                            if (labelStillVisible?.Invoke() == false
                                || (allowHiddenIcon ? LabelActionButtons.ReadButtonElement(LabelActionButtons.ReadVisibleLabelRoot(label), row, index, nested)
                                    : LabelActionButtons.ReadVisibleButton(LabelActionButtons.ReadVisibleLabelRoot(label), row, index, nested)) is not Element liveButton
                                || liveButton.Address != address || !TryGetActionButtonBounds(liveButton, out RectangleF bounds)
                                || (byIcon ? !LabelActionButtons.MatchesActionIcon(liveButton, texture, tooltipName)
                                    : strongbox && !LabelActionButtons.MatchesTitle(LabelActionButtons.ReadTitle(liveButton), tooltipName))
                                || byIcon && !LabelActionButtons.IsHoverOnButton(_dependencies.GameController.IngameState?.UIHoverElement, address)
                                || !LabelClickPointSearch.IsPointInsideRect(clientPoint, bounds)) return false;
                            beforeDispatch?.Invoke();
                            return true;
                        },
                        validateSettledHover: hover =>
                        {
                            // Poll immediately for strongboxes while retaining the full time for hover and tooltip to settle.
                            long deadline = Environment.TickCount64 + ((strongbox || byIcon) && !hoverValidated && !_dependencies.Settings.LazyMode.Value ? 180 : 120);
                            bool retriedHover = false;
                            while (true)
                            {
                                if (GameInputSafety.ShouldBlockInput(_dependencies.GameController, _dependencies.Settings))
                                {
                                    outcome = "game is paused";
                                    return false;
                                }

                                var state = _dependencies.GameController.IngameState;
                                if (state == null || _dependencies.GameController.Window?.IsForeground() != true)
                                {
                                    outcome = "game state unavailable or window lost focus";
                                    return false;
                                }
                                if (!LabelActionButtons.IsHoverOnButton(hover, address))
                                {
                                    outcome = "hover did not reach the icon";
                                    if (Environment.TickCount64 >= deadline)
                                        return false;
                                    ClickPipelineTiming.Sleep(10);
                                    hover = state.UIHoverElement;
                                    continue;
                                }
                                if ((allowHiddenIcon ? LabelActionButtons.ReadButtonElement(LabelActionButtons.ReadVisibleLabelRoot(label), row, index, nested)
                                        : LabelActionButtons.ReadVisibleButton(LabelActionButtons.ReadVisibleLabelRoot(label), row, index, nested))
                                        is not Element current || current.Address != address)
                                {
                                    outcome = "icon changed during hover";
                                    return false;
                                }
                                if (!TryGetActionButtonBounds(current, out RectangleF currentRect)
                                    || !LabelClickPointSearch.IsPointInsideRect(clientPoint, currentRect))
                                {
                                    outcome = "icon bounds changed during hover";
                                    return false;
                                }

                                if (byIcon && !LabelActionButtons.MatchesIcon(current, texture))
                                {
                                    outcome = "icon texture changed during hover";
                                    return false;
                                }
                                observedTitle = !byIcon || LabelActionButtons.NeedsCurrencyTitle(tooltipName) ? LabelActionButtons.ReadTitle(current) : null;
                                if (byIcon && !LabelActionButtons.NeedsCurrencyTitle(tooltipName) || LabelActionButtons.MatchesTitle(observedTitle, tooltipName))
                                {
                                    outcome = byIcon ? "matching icon, input guard rejected" : "matching title, input guard rejected";
                                    SystemDrawingPoint cursor = Mouse.GetCursorPosition();
                                    hoverValidated = LabelClickPointSearch.IsPointInsideRect(new Vector2(cursor.X, cursor.Y) - windowTopLeft, currentRect)
                                        && _dependencies.IsClickableInEitherSpace(point, path)
                                        && CanContinue();
                                    return hoverValidated;
                                }
                                if (observedTitle != null && (previousCurrencyTitle == null
                                    || !LabelActionButtons.MatchesTitle(observedTitle, previousCurrencyTitle) || Environment.TickCount64 >= deadline))
                                {
                                    outcome = "different currency";
                                    return false;
                                }
                                if (Environment.TickCount64 >= deadline)
                                {
                                    SystemDrawingPoint cursor = strongbox ? default : Mouse.GetCursorPosition();
                                    if (!strongbox && !retriedHover && !Mouse.DisableNativeInput && Environment.TickCount64 + 200 < searchDeadline
                                        && !GameInputSafety.ShouldBlockInput(_dependencies.GameController, _dependencies.Settings)
                                        && LabelClickPointSearch.IsPointInsideRect(new Vector2(cursor.X, cursor.Y) - windowTopLeft, currentRect)
                                        && CanContinue()
                                        && TryFindTooltipResetPoint(currentRect, windowTopLeft, _dependencies.IsInsideWindowInEitherSpace, out Vector2 resetPoint))
                                    {
                                        retriedHover = true;
                                        if (_dependencies.IsInputAvailable?.Invoke() == false || GameInputSafety.ShouldBlockInput(_dependencies.GameController, _dependencies.Settings))
                                        {
                                            outcome = "game is paused";
                                            return false;
                                        }
                                        if (!DispatchInput(() => Input.SetCursorPos(new NumericsVector2(resetPoint.X, resetPoint.Y)), CanContinue))
                                            return false;
                                        ClickPipelineTiming.Sleep(40);
                                        SystemDrawingPoint movedCursor = Mouse.GetCursorPosition();
                                        if (_dependencies.GameController.Window?.IsForeground() != true || !CanContinue()
                                            || SystemMath.Abs(movedCursor.X - resetPoint.X) > 2f || SystemMath.Abs(movedCursor.Y - resetPoint.Y) > 2f
                                            || LabelActionButtons.ReadVisibleButton(LabelActionButtons.ReadVisibleLabelRoot(label), row, index, nested)
                                                is not Element refreshed || refreshed.Address != address
                                            || !TryGetActionButtonBounds(refreshed, out RectangleF refreshedRect)
                                            || !LabelClickPointSearch.IsPointInsideRect(point - windowTopLeft, refreshedRect))
                                        {
                                            outcome = "icon or interaction changed during tooltip retry";
                                            return false;
                                        }
                                        if (_dependencies.IsInputAvailable?.Invoke() == false || GameInputSafety.ShouldBlockInput(_dependencies.GameController, _dependencies.Settings))
                                        {
                                            outcome = "game is paused";
                                            return false;
                                        }
                                        if (!DispatchInput(() => Input.SetCursorPos(new NumericsVector2(point.X, point.Y)), CanContinue))
                                            return false;
                                        ClickPipelineTiming.Sleep(60);
                                        deadline = Environment.TickCount64 + 120;
                                        hover = state.UIHoverElement;
                                        continue;
                                    }
                                    outcome = "tooltip did not populate before timeout";
                                    return false;
                                }

                                ClickPipelineTiming.Sleep(10);
                                hover = state.UIHoverElement;
                            }
                        });
                    LogLabelAction(() => $"[Label action] Row {row} button {index} at ({point.X:0},{point.Y:0}): expected '{tooltipName}', read '{(byIcon ? $"icon {texture}" : observedTitle ?? "<unreadable>")}' ({(sent ? "sent" : outcome)})");
                    if (sent)
                    {
                        actionClicked?.Invoke((row, index, nested));
                        return LabelActionResult.Clicked;
                    }

                    // An expected button that failed validation must not be replaced
                    // with a different action.
                    if (LabelActionButtons.MatchesTitle(observedTitle, tooltipName) || index == preferred && observedTitle == null)
                        return LabelActionResult.Rejected;
                    sawTitle |= observedTitle != null;
                    unreadable |= observedTitle == null;
                }

                if (strongbox && preferred < 0 && (blocked || unreadable)
                    && LabelActionButtons.FindButton(LabelActionButtons.ReadVisibleLabelRoot(label), row, tooltipName, out _, nested) != null)
                    return LabelActionResult.Rejected;
                return blocked ? LabelActionResult.Blocked : unreadable || !sawTitle ? LabelActionResult.Unavailable : LabelActionResult.NoMatch;
            }
        }

        internal static bool TryFindTooltipResetPoint(RectangleF rect, Vector2 windowTopLeft,
            Func<Vector2, bool> insideWindow, out Vector2 point)
        {
            Vector2[] candidates =
            [
                new(rect.Left - 12f, rect.Center.Y), new(rect.Right + 12f, rect.Center.Y),
                new(rect.Center.X, rect.Top - 12f), new(rect.Center.X, rect.Bottom + 12f)
            ];
            foreach (Vector2 candidate in candidates)
            {
                Vector2 absolute = candidate + windowTopLeft;
                if (insideWindow(absolute))
                {
                    point = absolute;
                    return true;
                }
            }
            point = default;
            return false;
        }

        private static bool TryGetActionButtonBounds(Element button, out RectangleF rect)
        {
            try
            {
                rect = button.GetClientRect();
                return rect.Width > 0 && rect.Height > 0 && float.IsFinite(rect.Center.X) && float.IsFinite(rect.Center.Y);
            }
            catch
            {
                rect = default;
                return false;
            }
        }

        internal bool TryHandleLabelUpgrade(LabelOnGround label, string? mechanicId, Vector2 windowTopLeft,
            out bool readyToOpenUpgradedLabel, out bool needsApproach, bool allowWhenHotkeyInactive = false)
        {
            readyToOpenUpgradedLabel = false;
            needsApproach = false;
            if (mechanicId == MechanicIds.Strongboxes && _strongboxRolling is { } rolling)
                return rolling.TryHandle(label, windowTopLeft, _dependencies.GameController, this, allowWhenHotkeyInactive,
                    out readyToOpenUpgradedLabel, out needsApproach);
            return string.Equals(mechanicId, MechanicIds.Harvest, StringComparison.OrdinalIgnoreCase)
                && _dependencies.HarvestUpgrade?.TryHandle(label, windowTopLeft, _dependencies.GameController,
                    this, allowWhenHotkeyInactive, out readyToOpenUpgradedLabel, out needsApproach) == true;
        }

        internal bool PerformLabelClick(
            Vector2 clickPos,
            Element? expectedElement,
            GameController? controller,
            bool forceUiHoverVerification = false,
            bool allowWhenHotkeyInactive = false,
            bool avoidCursorMove = false)
            => ExecuteInteraction(clickPos, expectedElement, controller, false, forceUiHoverVerification, allowWhenHotkeyInactive, avoidCursorMove);

        internal bool IsTrackedLabelStillEligible(LabelOnGround? label, string? mechanicId, IReadOnlyList<LabelOnGround>? allLabels)
            => CreateLabelDispatchCheck(label, mechanicId, allLabels)?.Invoke() == true;

        internal bool PerformTrackedLabelClick(Vector2 clickPos, LabelOnGround? label, bool forceUiHoverVerification,
            string? mechanicId, IReadOnlyList<LabelOnGround>? allLabels, Vector2? clientClickPosition = null)
        {
            if (label == null)
                return false;

            (long Label, long Entity)? identity = TryGetLabelIdentity(label, out var key) ? key : null;
            int areaRevision = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            CaptureBlightChestDebug(label, mechanicId: null, reason: "reclick", requireChestMechanic: false);
            Element? expectedElement = DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawLabel)
                ? rawLabel as Element : null;
            bool clicked = ExecuteInteraction(
                clickPos,
                expectedElement,
                _dependencies.GameController,
                useHoldClick: false,
                forceUiHoverVerification: forceUiHoverVerification,
                clientClickPosition: clientClickPosition,
                canDispatchClick: CombineDispatchChecks(CreateLabelDispatchCheck(label, mechanicId, allLabels),
                    CreateLabelHoverIdentityCheck(label, expectedElement, forceUiHoverVerification)),
                finalDispatchCheck: CreateFinalLabelDispatchCheck(label, clientClickPosition, mechanicId: mechanicId));
            if (clicked) RecordLabelClick(identity, mechanicId, areaRevision);
            return clicked;
        }

        internal bool PerformMechanicClick(Vector2 clickPos, IntervalKind interval = IntervalKind.Click, Func<Element?, bool>? validateSettledHover = null, Vector2? clientClickPosition = null, Func<bool>? canDispatchClick = null)
            => ExecuteInteraction(clickPos, null, _dependencies.GameController, false,
                interval: interval, validateSettledHover: validateSettledHover, clientClickPosition: clientClickPosition, canDispatchClick: canDispatchClick);

        internal bool PerformMechanicInteraction(Vector2 clickPos, bool useHoldClick, Vector2? clientClickPosition = null, Func<bool>? canDispatchClick = null)
            => ExecuteInteraction(clickPos, null, _dependencies.GameController, useHoldClick, clientClickPosition: clientClickPosition,
                canDispatchClick: canDispatchClick);

        internal bool PerformManualCursorInteraction(Vector2 clickPos, bool useHoldClick, Vector2? clientClickPosition = null,
            LabelOnGround? label = null, string? mechanicId = null, IReadOnlyList<LabelOnGround>? allLabels = null,
            Func<bool>? canDispatchClick = null)
        {
            (long Label, long Entity)? identity = label != null && TryGetLabelIdentity(label, out var key) ? key : null;
            int areaRevision = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            Func<bool>? expeditionCheck = CreateExpeditionActionCheck(label, mechanicId, clientClickPosition);
            Element? expectedElement = mechanicId == MechanicIds.Items && _dependencies.IsLabelVisibleFresh != null
                && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawLabel)
                ? rawLabel as Element : null;
            bool clicked = ExecuteInteraction(clickPos, expectedElement, _dependencies.GameController, useHoldClick,
                forceUiHoverVerification: expectedElement != null && OffscreenPathingMath.ShouldForceUiHoverVerificationForLabel(label), allowWhenHotkeyInactive: true,
                avoidCursorMove: true, clientClickPosition: clientClickPosition,
                canDispatchClick: CombineDispatchChecks(expeditionCheck, CombineDispatchChecks(CreateLabelDispatchCheck(label, mechanicId, allLabels), canDispatchClick)),
                finalDispatchCheck: CombineDispatchChecks(CreateFinalLabelDispatchCheck(label, expeditionCheck == null ? clientClickPosition : null,
                    allowGroundProjection: true, mechanicId: mechanicId), expeditionCheck));
            if (clicked) RecordLabelClick(identity, mechanicId, areaRevision);
            return clicked;
        }

        private static Func<bool>? CombineDispatchChecks(Func<bool>? first, Func<bool>? second)
            => first == null ? second : second == null ? first : () => first() && second();

        internal bool PerformResolvedLabelInteraction(Vector2 clickPos, LabelOnGround label, string? mechanicId,
            bool allowWhenHotkeyInactive = false, Vector2? clientClickPosition = null, IReadOnlyList<LabelOnGround>? allLabels = null)
        {
            if (IsEssenceOpeningBlocked(label, mechanicId))
                return false;

            (long Label, long Entity)? identity = TryGetLabelIdentity(label, out var key) ? key : null;
            int areaRevision = _dependencies.GetAreaRevision?.Invoke() ?? 0;

            CaptureBlightChestDebug(label, mechanicId, "click", requireChestMechanic: true);
            bool expedition = mechanicId == MechanicIds.ExpeditionShatterRemnants;
            Element? expectedElement = expedition
                ? (LabelClickPointResolver.TryGetExpeditionActionElement(label, out Element? action) ? action : null)
                : DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawLabel)
                ? rawLabel as Element : null;
            if (expedition && expectedElement == null)
                return false;
            Func<bool>? expeditionCheck = CreateExpeditionActionCheck(label, mechanicId, clientClickPosition, expectedElement);
            bool forceHoverVerification = OffscreenPathingMath.ShouldForceUiHoverVerificationForLabel(label);
            bool clicked = ExecuteInteraction(
                clickPos,
                expectedElement,
                _dependencies.GameController,
                SettlersMechanicPolicy.RequiresHoldClick(mechanicId),
                forceUiHoverVerification: forceHoverVerification,
                allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                clientClickPosition: clientClickPosition,
                canDispatchClick: CombineDispatchChecks(expeditionCheck, CombineDispatchChecks(
                    allowWhenHotkeyInactive ? () => _dependencies.CanDispatchManualInput?.Invoke() != false : null,
                    CombineDispatchChecks(CreateLabelDispatchCheck(label, mechanicId, allLabels),
                        expedition ? null : CreateLabelHoverIdentityCheck(label, expectedElement, forceHoverVerification)))),
                finalDispatchCheck: CombineDispatchChecks(CreateFinalLabelDispatchCheck(label, expedition ? null : clientClickPosition,
                    mechanicId: mechanicId), expeditionCheck));
            if (mechanicId == MechanicIds.Strongboxes)
                LogLabelAction(() => $"[Strongbox] opening click {(clicked ? "sent" : "rejected")} at ({clickPos.X:0},{clickPos.Y:0}).");
            if (clicked) RecordLabelClick(identity, mechanicId, areaRevision);
            return clicked;
        }

        private Func<bool>? CreateFinalLabelDispatchCheck(LabelOnGround? label, Vector2? clientPoint = null, bool allowGroundProjection = false,
            string? mechanicId = null)
        {
            if (label == null || _dependencies.IsLabelVisibleFresh == null)
                return null;

            if (!TryGetLabelIdentity(label, out var expectedIdentity)
                || !TryReadVisibleLabelRect(label, out long expectedElement, out RectangleF initialRect))
                return static () => false;

            int area = _dependencies.GetAreaRevision?.Invoke() ?? 0;
            bool mayUseProjection = allowGroundProjection && clientPoint is { } point
                && !LabelClickPointSearch.IsPointInsideRect(point, initialRect);

            return () => (_dependencies.GetAreaRevision?.Invoke() ?? 0) == area
                && _dependencies.IsLabelVisibleFresh(label)
                && TryReadVisibleLabelRect(label, out long element, out RectangleF currentRect) && element == expectedElement
                && (!clientPoint.HasValue || LabelClickPointSearch.IsPointInsideRect(clientPoint.Value, currentRect)
                    || (mayUseProjection && IsNearManualGroundProjection(label, clientPoint.Value)))
                && TryGetLabelIdentity(label, out var currentIdentity, requireValidEntity: true, rejectOpenedChest: mechanicId != MechanicIds.Items)
                && currentIdentity == expectedIdentity
                && (_dependencies.GetAreaRevision?.Invoke() ?? 0) == area;
        }

        private static bool TryReadVisibleLabelRect(LabelOnGround label, out long elementAddress, out RectangleF rect)
        {
            elementAddress = 0;
            rect = default;
            try
            {
                return DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? value)
                    && value is Element element && (elementAddress = element.Address) != 0
                    && DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsValid, out bool valid) && valid
                    && DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsVisible, out bool visible) && visible
                    && LabelGeometry.TryGetElementRect(element, out rect);
            }
            catch { return false; }
        }

        private bool IsNearManualGroundProjection(LabelOnGround label, Vector2 clientPoint)
            => DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                && DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.Type, out object? type)
                && type is EntityType entityType && entityType != EntityType.WorldItem
                && EntityScreenProjection.TryProjectEntityScreen(_dependencies.GameController, entity, out Vector2 projected)
                && Vector2.DistanceSquared(projected, clientPoint) <= ManualCursorSelectionMath.GroundProjectionSnapDistancePx * ManualCursorSelectionMath.GroundProjectionSnapDistancePx;

        private Func<bool>? CreateExpeditionActionCheck(LabelOnGround? label, string? mechanicId, Vector2? clientPoint, Element? expected = null)
        {
            if (mechanicId != MechanicIds.ExpeditionShatterRemnants)
                return null;
            return () =>
            {
                try
                {
                    return _dependencies.Settings.ClickExpeditionShatterRemnants.Value
                        && clientPoint.HasValue
                        && LabelClickPointResolver.TryGetExpeditionActionElement(label, out Element? action)
                        && (expected == null || (action!.Address != 0 && action.Address == expected.Address))
                        && LabelGeometry.TryGetElementRect(action, out RectangleF rect)
                        && LabelClickPointSearch.IsPointInsideRect(clientPoint.Value, rect);
                }
                catch { return false; }
            };
        }

        private Func<bool> CreateLabelHoverIdentityCheck(LabelOnGround? label, Element? expectedElement, bool forceVerification)
        {
            long expectedAddress;
            try
            {
                expectedAddress = expectedElement?.Address ?? 0;
            }
            catch
            {
                expectedAddress = 0;
            }
            return () =>
            {
                if (!forceVerification && !_dependencies.Settings.LazyMode.Value
                    && !_dependencies.Settings.VerifyUIHoverWhenNotLazy.Value)
                    return true;
                try
                {
                    return expectedAddress != 0
                        && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? current)
                        && current is Element currentElement && currentElement.Address == expectedAddress;
                }
                catch
                {
                    return false;
                }
            };
        }

        internal bool IsLockedStrongbox(Entity item, IReadOnlyList<LabelOnGround>? allLabels)
            => MechanicClassifier.IsLockedStrongbox(item,
                MechanicClassifier.GetDelveStrongboxEncounterActive(_dependencies.GameController, allLabels));

        internal bool IsLockedDelveChest(Entity item)
            => MechanicClassifier.IsLockedDelveChest(item, AreaClassification.IsAzuriteMine(_dependencies.GameController));

        private Func<bool>? CreateLabelDispatchCheck(LabelOnGround? label, string? mechanicId, IReadOnlyList<LabelOnGround>? allLabels)
        {
            Func<bool>? specialCheck = CreateSpecialLabelDispatchCheck(label, mechanicId, allLabels);
            if (label != null)
                specialCheck = CombineDispatchChecks(() =>
                    DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                    && DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) && valid,
                    specialCheck);
            if (label == null || string.IsNullOrWhiteSpace(mechanicId)
                || mechanicId == MechanicIds.DelveAzuriteOnGround
                || (mechanicId == MechanicIds.Items && MechanicIds.IsDelveAzuriteShardPath(ResolveLabelItemPath(label, explicitPath: null))))
                return specialCheck;

            return () =>
            {
                try
                {
                    return specialCheck?.Invoke() != false
                        && string.Equals(_dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(label, allLabels), mechanicId, StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return false;
                }
            };
        }

        private Func<bool>? CreateSpecialLabelDispatchCheck(LabelOnGround? label, string? mechanicId, IReadOnlyList<LabelOnGround>? allLabels)
        {
            if (label != null && (mechanicId == MechanicIds.DelveCrawler
                || MechanicIds.IsDelveCrawlerPath(ResolveLabelItemPath(label, explicitPath: null))))
                return IsDelveChartClosed;
            if (label != null && (mechanicId == MechanicIds.Simulacrum
                || MechanicIds.IsSimulacrumPath(ResolveLabelItemPath(label, explicitPath: null))))
                return () => _dependencies.CanStartSimulacrumRound?.Invoke(label) == true;
            if (label != null && mechanicId == MechanicIds.Essences)
                return () => EssenceHelperBridge.IsEnabled(_dependencies.Settings)
                    ? _dependencies.EssenceHelper?.CanStillTake(label, EssenceHelperBridge.Step.Open) == true
                    : _dependencies.Settings.ClickEssences.Value && !IsEssenceOpeningBlocked(label, mechanicId);
            if (label != null && mechanicId == MechanicIds.Harvest)
            {
                bool bossSeed = MechanicClassifier.IsHarvestBossSeedPath(ResolveLabelItemPath(label, explicitPath: null));
                return () => bossSeed ? _dependencies.Settings.HarvestBossSeeds.Value : _dependencies.Settings.ClickHarvest.Value;
            }
            if (label != null && mechanicId == MechanicIds.Betrayal)
            {
                bool sculpture = ResolveLabelItemPath(label, explicitPath: null).Contains(
                    MechanicIds.BetrayalCorpseSculpturePath, StringComparison.OrdinalIgnoreCase);
                return () => sculpture ? _dependencies.Settings.ClickBetrayalCorpseSculpture.Value : _dependencies.Settings.ClickBetrayal.Value;
            }
            if (label != null && mechanicId == MechanicIds.Blight)
                return () => _dependencies.Settings.ClickBlightPump.Value;

            if (label != null && AreaClassification.IsAzuriteMine(_dependencies.GameController)
                && (mechanicId == MechanicIds.Strongboxes
                    || ResolveLabelItemPath(label, explicitPath: null).Contains("strongbox", StringComparison.OrdinalIgnoreCase)))
            {
                return () => DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) && item != null
                    && DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) && valid
                    && MechanicClassifier.GetDelveStrongboxEncounterActive(_dependencies.GameController, allLabels) == true
                    && !MechanicClassifier.IsStrongboxBlocked(item, delveEncounterActive: true);
            }
            return CreateGroundAzuriteDispatchCheck(label, mechanicId);
        }

        private bool IsDelveChartClosed()
        {
            try
            {
                return IsDelveChartConfirmedClosed(_dependencies.GetDelveChart());
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsDelveChartConfirmedClosed(object? chart)
            => DynamicAccess.TryReadBool(chart, DynamicAccessProfiles.IsValid, out bool valid) && valid
                && DynamicAccess.TryReadBool(chart, DynamicAccessProfiles.IsVisible, out bool visible) && !visible;

        private Func<bool>? CreateGroundAzuriteDispatchCheck(LabelOnGround? label, string? mechanicId)
        {
            // A cached label can lose its mechanic ID when force changes between selection and click.
            if (label == null || (mechanicId != MechanicIds.DelveAzuriteOnGround
                && ((!string.IsNullOrWhiteSpace(mechanicId) && mechanicId != MechanicIds.Items)
                    || !MechanicIds.IsDelveAzuriteShardPath(ResolveLabelItemPath(label, explicitPath: null)))))
                return null;

            NumericsVector3? initialPosition = null;
            return () =>
            {
                if (_dependencies.Settings.ClickAzuriteOnGround?.Value != true
                    || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item))
                    return false;

                if (!MechanicClassifier.TryReadGroundAzuriteForce(item, out int force))
                {
                    _dependencies.DebugLog(static () => "[GroundAzurite] Click skipped: Magnetic.Force unavailable.");
                    return false;
                }
                if (force != 0)
                {
                    _dependencies.DebugLog(() => $"[GroundAzurite] Click skipped: Magnetic.Force={force}.");
                    return false;
                }

                // World X/Y can still be changing when the reported force has dropped to zero.
                if (DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.PosNum, out object? rawPosition)
                    && rawPosition is NumericsVector3 position
                    && float.IsFinite(position.X) && float.IsFinite(position.Y))
                {
                    if (initialPosition is { } previous && (previous.X != position.X || previous.Y != position.Y))
                    {
                        _dependencies.DebugLog(static () => "[GroundAzurite] Click skipped: shard moved while Magnetic.Force=0.");
                        return false;
                    }
                    initialPosition ??= position;
                }
                return true;
            };
        }

        private void CaptureBlightChestDebug(LabelOnGround? label, string? mechanicId, string reason, bool requireChestMechanic)
        {
            ElementTreeInspector? inspector = _dependencies.BlightChestDebug;
            if (inspector == null)
                return;

            if (requireChestMechanic
                && !BlightChestDebug.IsBlightChestMechanic(mechanicId)
                && !string.Equals(mechanicId, MechanicIds.LeagueChests, StringComparison.OrdinalIgnoreCase))
                return;

            DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity);
            if (entity == null)
                return;

            string path = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            if (!BlightChestDebug.IsBlightChestPath(path))
                return;

            string detail = mechanicId == null ? path : $"{path} ({mechanicId})";

            // The ElementTree capture walks the whole chest tree (hundreds of nodes, memory reads, string snapshots) - rate-limit it so rapid chest clicks/reclicks don't hammer the GC.
            long now = Environment.TickCount64;
            if (now - _lastBlightChestDebugCaptureTimestampMs < BlightChestDebugCaptureIntervalMs)
                return;
            _lastBlightChestDebugCaptureTimestampMs = now;

            // Debug-only capture over the obfuscated game assembly: a failure here must never abort the click, so the capture is fail-closed at its own boundary (swallowed + logged) while the interaction proceeds.
            try
            {
                inspector.Capture(label, entity, reason, detail);
            }
            catch (Exception ex)
            {
                _dependencies.DebugLog(() => $"[BlightChestDebug] Capture failed: {ex.Message}");
                _dependencies.LogError?.Invoke($"[BlightChestDebug] Capture failed: {ex}");
            }
        }

        internal bool TryResolveLabelClickPosition(
            LabelOnGround label,
            string? mechanicId,
            Vector2 windowTopLeft,
            IReadOnlyList<LabelOnGround>? allLabels,
            out Vector2 clickPos,
            string? explicitPath = null)
        {
            DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item);
            string path = ResolveLabelItemPath(label, explicitPath);

            (bool clickResolvable, Vector2 resolvedClickPos) = _dependencies.TryResolveClickPosition(
                label,
                windowTopLeft,
                allLabels,
                point => (_dependencies.IsClientPointClickable ?? _dependencies.IsClickableInEitherSpace)(point, path));
            if (clickResolvable)
            {
                clickPos = resolvedClickPos;
                return true;
            }

            if (!LabelClickPointResolutionPolicy.ShouldRetryWithoutClickableArea(mechanicId))
            {
                clickPos = default;
                return false;
            }

            if (!LabelClickPointResolutionPolicy.ShouldAllowSettlersRelaxedFallback(
                item != null,
                IsItemWorldProjectionInWindow(item, windowTopLeft)))
            {
                clickPos = default;
                return false;
            }

            (clickResolvable, resolvedClickPos) = _dependencies.TryResolveClickPosition(
                label,
                windowTopLeft,
                allLabels,
                null);
            clickPos = resolvedClickPos;
            return clickResolvable;
        }

        internal (bool Success, Vector2 ClickPos) TryResolveLabelClickPositionResult(
            LabelOnGround label,
            string? mechanicId,
            Vector2 windowTopLeft,
            IReadOnlyList<LabelOnGround>? allLabels)
        {
            bool success = TryResolveLabelClickPosition(label, mechanicId, windowTopLeft, allLabels, out Vector2 clickPos);
            return (success, clickPos);
        }

        internal (bool Success, Vector2 ClickPos) TryResolveLabelClickPositionResult(
            LabelOnGround label,
            string? mechanicId,
            Vector2 windowTopLeft,
            IReadOnlyList<LabelOnGround>? allLabels,
            string? explicitPath)
        {
            bool success = TryResolveLabelClickPosition(label, mechanicId, windowTopLeft, allLabels, out Vector2 clickPos, explicitPath);
            return (success, clickPos);
        }

        internal string BuildNoLabelDebugSummary(IReadOnlyList<LabelOnGround>? allLabels)
        {
            int labelCount = allLabels?.Count ?? 0;
            string sourceSummary = BuildLabelSourceDebugSummary(allLabels);
            if (labelCount <= 0)
                return $"{sourceSummary} | selection:r:0-0 t:0";

            SelectionDebugSummary summary = _dependencies.LabelInteractionPort.GetSelectionDebugSummary(allLabels, 0, labelCount);
            return $"{sourceSummary} | {summary.ToShortString()}";
        }

        internal string BuildLabelRangeRejectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int start, int endExclusive, int examined)
        {
            int maxCount = SystemMath.Max(0, endExclusive - start);
            SelectionDebugSummary summary = _dependencies.LabelInteractionPort.GetSelectionDebugSummary(allLabels, start, maxCount);
            return $"range:{start}-{endExclusive} ex:{examined} | {summary.ToShortString()}";
        }

        internal string BuildLabelSourceDebugSummary(IReadOnlyList<LabelOnGround>? cachedLabelSnapshot)
        {
            int cachedCount = cachedLabelSnapshot?.Count ?? 0;
            int visibleCount;
            try
            {
                visibleCount = _dependencies.GameController?.Game?.IngameState?.IngameUi?.ItemsOnGroundLabelsVisible?.Count ?? 0;
            }
            catch
            {
                visibleCount = 0;
            }

            bool groundVisible = _dependencies.GroundItemsVisible();
            return $"visible:{visibleCount} cached:{cachedCount} groundVisible:{groundVisible}";
        }

        private bool IsItemWorldProjectionInWindow(Entity? item, Vector2 windowTopLeft)
        {
            if (!TryProjectEntityAbsolutePosition(item, windowTopLeft, out Vector2 worldScreenAbsolute))
                return false;

            return _dependencies.IsInsideWindowInEitherSpace(worldScreenAbsolute);
        }

        private static string ResolveLabelItemPath(LabelOnGround? label, string? explicitPath)
        {
            if (!string.IsNullOrWhiteSpace(explicitPath))
                return explicitPath;

            DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item);
            return DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path)
                ? path
                : string.Empty;
        }

        private bool TryProjectEntityAbsolutePosition(Entity? entity, Vector2 windowTopLeft, out Vector2 absolutePosition)
        {
            if (!EntityScreenProjection.TryProjectEntityScreen(_dependencies.GameController, entity, out Vector2 screenPosition))
            {
                absolutePosition = default;
                return false;
            }

            absolutePosition = new(screenPosition.X + windowTopLeft.X, screenPosition.Y + windowTopLeft.Y);
            return true;
        }
    }
}
