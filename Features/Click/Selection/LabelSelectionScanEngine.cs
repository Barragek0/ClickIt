namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct LabelSelectionScanEngineDependencies(
        GameController GameController,
        ILabelInteractionPort LabelInteractionPort,
        ILabelSelectionService LabelSelectionService,
        LabelClickPointResolver LabelClickPointResolver,
        Func<LabelOnGround, string?, bool> ShouldSuppressLeverClick,
        Func<LabelOnGround, string?, bool> ShouldSuppressInactiveUltimatumLabel,
        Func<LabelOnGround, string?, bool> ShouldSuppressBlightChestClick,
        ClickLabelInteractionService LabelInteraction,
        MechanicPriorityContextProvider MechanicPriorityContextProvider,
        ClickDebugPublicationService ClickDebugPublisher,
        Action<string> DebugLog)
    {
        // When essence clicking is disabled the UI-hover essence preference is dead work (it walks the whole label element tree), so it is skipped entirely.
        public Func<bool> IsEssenceClickingEnabled { get; init; } = static () => true;

        // Same skip for strongboxes: the UI-hover strongbox preference only runs when strongbox clicking is enabled, so stacked strongbox labels are never re-targeted when it is off.
        public Func<bool> IsStrongboxClickingEnabled { get; init; } = static () => true;

        // A freshly-opened strongbox is locked (red frame) and cannot be clicked, but the selection caches can still rank it for up to a second. Skipping it here advances the scan to the next clickable label instead of stalling on the locked box at click time.
        public Func<LabelOnGround, string?, bool?, bool> ShouldSuppressLockedStrongboxClick { get; init; } = static (_, _, _) => false;

        // The hovered element read by the essence/strongbox UI-hover preferences. Production reads the game's UIHoverElement; tests inject a probe so the preference path is exercised.
        public Func<Element?>? GetUiHoverElement { get; init; }

        public Func<LabelOnGround, string?, IReadOnlyList<LabelOnGround>?, bool>? CanResolveClickablePoint { get; init; }

        public Func<RectangleF>? GetViewport { get; init; }

        public Func<Vector2, string, bool> IsClientPointClickable { get; init; } = static (_, _) => false;

        public Func<bool> HasActiveUltimatumSelector { get; init; } = static () => false;

        public Func<Entity?, bool> IsWithinClickDistance { get; init; } = static _ => true;
    }

    internal sealed class LabelSelectionScanEngine(LabelSelectionScanEngineDependencies dependencies)
    {
        private readonly LabelSelectionScanEngineDependencies _dependencies = dependencies;
        private long _lastOverlapDetailsMs = -500;

        internal bool ShouldPreferShrineOverLabel(LabelOnGround? label, Entity? shrine)
        {
            if (shrine == null)
                return false;
            if (label == null)
                return true;

            string? labelMechanicId = _dependencies.LabelInteractionPort.GetMechanicIdForLabel(label);
            if (string.IsNullOrWhiteSpace(labelMechanicId))
                return true;
            if (MechanicIds.GetFallbackTier(labelMechanicId) > 0)
                return true;

            _dependencies.MechanicPriorityContextProvider.Refresh();
            MechanicPriorityContext mechanicPriorityContext = _dependencies.MechanicPriorityContextProvider.CreateContext();

            float labelDistance = label.ItemOnGround?.DistancePlayer ?? float.MaxValue;
            float shrineDistance = shrine.DistancePlayer;
            RectangleF windowArea = GameWindowRectResolver.Resolve(_dependencies.GameController);
            Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
            Vector2 cursorAbsolute = ManualCursorSelectionMath.GetCursorAbsolutePosition();
            return CandidateRankingEngine.ShouldPreferShrineOverLabel(
                new MechanicCandidateSignal(
                    MechanicIds.Shrines,
                    shrineDistance,
                    _dependencies.LabelInteraction.TryGetCursorDistanceSquaredToEntity(shrine, cursorAbsolute, windowTopLeft)),
                new MechanicCandidateSignal(
                    labelMechanicId,
                    labelDistance,
                    ManualCursorSelectionMath.TryGetCursorDistanceSquaredToLabel(label, cursorAbsolute, windowTopLeft)),
                mechanicPriorityContext);
        }

        private enum UiHoverTargetKind
        {
            Essence,
            Strongbox,
        }

        internal (LabelOnGround? Label, string? MechanicId) ResolveNextLabelCandidate(
            IReadOnlyList<LabelOnGround>? allLabels,
            Func<Entity?, string?, bool>? additionalEligibility = null)
        {
            if (HostGame.IsPoE2 && _dependencies.HasActiveUltimatumSelector())
            {
                LabelOnGround? rewardChest = FindEligibleUltimatumWaveRewardChest(allLabels, additionalEligibility);
                if (rewardChest != null && _dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(rewardChest, allLabels) == MechanicIds.UltimatumWaveRewardChest)
                    return (rewardChest, MechanicIds.UltimatumWaveRewardChest);
            }

            LabelOnGround? nextLabel = FindNextLabelToClick(allLabels, additionalEligibility);
            if (HostGame.IsPoE2 && nextLabel != null && UltimatumLabelMath.IsUltimatumLabel(nextLabel))
            {
                LabelOnGround? rewardChest = FindEligibleUltimatumWaveRewardChest(allLabels, additionalEligibility);
                if (rewardChest != null && _dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(rewardChest, allLabels) == MechanicIds.UltimatumWaveRewardChest)
                    return (rewardChest, MechanicIds.UltimatumWaveRewardChest);
            }
            Element? uiHover = ResolveUiHoverElement();
            nextLabel = PreferUiHoverLabel(nextLabel, allLabels, UiHoverTargetKind.Essence, ClickLabelSelectionMath.IsEssenceLabel, uiHover, additionalEligibility);
            nextLabel = PreferUiHoverLabel(nextLabel, allLabels, UiHoverTargetKind.Strongbox, ClickLabelSelectionMath.IsStrongboxLabel, uiHover, additionalEligibility);
            // The cached scan's mechanic is not a live resolution of the final hover-adjusted label.
            return (nextLabel, nextLabel != null ? _dependencies.LabelInteractionPort.GetMechanicIdForLabel(nextLabel) : null);
        }

        internal LabelOnGround? FindActiveEssence(IReadOnlyList<LabelOnGround>? labels, long id)
            => FindNextLabelToClick(labels, (entity, mechanic) => mechanic == MechanicIds.Essences && HasEntityId(entity, id), useUncachedSelection: true);

        internal bool IsActiveEssenceVisible(IReadOnlyList<LabelOnGround>? labels, long id)
            => labels != null && labels.AsValueEnumerable().Any(label => DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                && HasEntityId(entity, id) && DynamicAccess.TryReadBool(entity, DynamicAccessProfiles.IsValid, out bool valid) && valid
                && _dependencies.LabelInteraction.IsRepeatLabelVisible(label)
                && _dependencies.IsWithinClickDistance(entity)
                && _dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(label, labels) == MechanicIds.Essences);

        private static bool HasEntityId(Entity? entity, long id)
        {
            try { return entity?.Id == id; }
            catch { return false; }
        }

        internal LabelOnGround? FindEligibleUltimatumWaveRewardChest(
            IReadOnlyList<LabelOnGround>? allLabels, Func<Entity?, string?, bool>? additionalEligibility = null)
        {
            if (!ContainsUltimatumWaveRewardLabel(allLabels))
                return null;
            return FindNextLabelToClick(allLabels, (entity, mechanicId) =>
                string.Equals(mechanicId, MechanicIds.UltimatumWaveRewardChest, StringComparison.OrdinalIgnoreCase)
                && _dependencies.IsWithinClickDistance(entity)
                && (additionalEligibility == null || additionalEligibility(entity, mechanicId)), useUncachedSelection: true);
        }

        internal bool HasVisibleUltimatumWaveRewardChest(IReadOnlyList<LabelOnGround>? allLabels)
        {
            if (!ContainsUltimatumWaveRewardLabel(allLabels))
                return false;

            RectangleF window;
            try { window = _dependencies.GetViewport?.Invoke() ?? GameWindowRectResolver.Resolve(_dependencies.GameController); }
            catch { return false; }
            if (window.Width <= 0 || window.Height <= 0)
                return false;

            return _dependencies.LabelSelectionService.GetNextLabelToClickUncached(allLabels,
                (label, candidate) => string.Equals(candidate.MechanicId, MechanicIds.UltimatumWaveRewardChest, StringComparison.OrdinalIgnoreCase)
                    && _dependencies.IsWithinClickDistance(candidate.Item)
                    && _dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(label, allLabels) == MechanicIds.UltimatumWaveRewardChest
                    && LabelGeometry.TryGetLabelRectOnScreen(label, window, out _)) != null;
        }

        internal bool TryGetVisibleUltimatumWaveRewardChest(IReadOnlyList<LabelOnGround> allLabels, out bool found)
        {
            found = false;
            bool hasChest = false;
            for (int i = 0; i < allLabels.Count; i++)
            {
                LabelOnGround? label = allLabels[i];
                if (label == null || !DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.ItemOnGround, out object? rawItem))
                    return false;
                if (rawItem == null)
                    continue;
                if (rawItem is not Entity item || !DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path))
                    return false;
                if (!path.Contains(MechanicIds.UltimatumWaveRewardChestPath, StringComparison.OrdinalIgnoreCase))
                    continue;
                hasChest = true;
                if (!LabelGeometry.TryGetLabelRect(label, out _))
                    return false;
            }

            if (!hasChest)
                return true;
            RectangleF window;
            try { window = _dependencies.GetViewport?.Invoke() ?? GameWindowRectResolver.Resolve(_dependencies.GameController); }
            catch { return false; }
            if (window.Width <= 0 || window.Height <= 0)
                return false;
            found = _dependencies.LabelSelectionService.GetNextLabelToClickUncached(allLabels,
                (label, candidate) => string.Equals(candidate.MechanicId, MechanicIds.UltimatumWaveRewardChest, StringComparison.OrdinalIgnoreCase)
                    && _dependencies.IsWithinClickDistance(candidate.Item)
                    && _dependencies.LabelInteractionPort.GetMechanicIdForLabelInContext(label, allLabels) == MechanicIds.UltimatumWaveRewardChest
                    && LabelGeometry.TryGetLabelRectOnScreen(label, window, out _)) != null;
            return true;
        }

        private static bool ContainsUltimatumWaveRewardLabel(IReadOnlyList<LabelOnGround>? allLabels)
        {
            if (allLabels == null)
                return false;

            for (int i = 0; i < allLabels.Count; i++)
            {
                LabelOnGround? label = allLabels[i];
                if (label != null && UltimatumLabelMath.TryGetLabelItemPath(label, out string path)
                    && path.Contains(MechanicIds.UltimatumWaveRewardChestPath, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private LabelOnGround? PreferUiHoverLabel(
            LabelOnGround? nextLabel,
            IReadOnlyList<LabelOnGround>? allLabels,
            UiHoverTargetKind kind,
            Func<LabelOnGround, bool> isTargetKind,
            Element? uiHover,
            Func<Entity?, string?, bool>? additionalEligibility)
        {
            bool isEnabled = kind == UiHoverTargetKind.Essence
                ? _dependencies.IsEssenceClickingEnabled()
                : _dependencies.IsStrongboxClickingEnabled();
            if (allLabels == null || !isEnabled)
                return nextLabel;

            if (uiHover == null)
                return nextLabel;

            LabelOnGround? hovered = ClickLabelSelectionMath.FindLabelByAddress(allLabels, uiHover.Address);
            if (hovered == null)
                return nextLabel;

            bool hoveredIsTarget = isTargetKind(hovered);
            bool nextIsTarget = nextLabel != null && isTargetKind(nextLabel);
            bool hoveredHasOverlappingTarget = hoveredIsTarget && HasOverlappingLabel(hovered, allLabels, isTargetKind);
            bool hoveredDiffersFromNext = !ReferenceEquals(hovered, nextLabel);

            if (ManualCursorSelectionMath.ShouldPreferHoveredLabel(hoveredIsTarget, hoveredHasOverlappingTarget, nextIsTarget, hoveredDiffersFromNext))
            {
                // The preference must not re-target a label the scan itself would suppress (locked strongbox, fully overlapped, lever/ultimatum/blight): the click path would reject it and the tick would fall through to walking instead of clicking the ranked label.
                if (IsHoveredLabelSuppressed(hovered, allLabels))
                    return nextLabel;

                string? hoveredMechanicId = _dependencies.LabelInteractionPort.GetMechanicIdForLabel(hovered);
                if (string.IsNullOrWhiteSpace(hoveredMechanicId)
                    || !DynamicAccess.TryGetLabelItemOnGround(hovered, out Entity? hoveredItem)
                    || !_dependencies.LabelSelectionService.IsWithinConfiguredClickDistance(hoveredItem)
                    || !_dependencies.LabelInteraction.CanSelectLabel(hovered, hoveredMechanicId)
                    || (additionalEligibility != null && !additionalEligibility(hoveredItem, hoveredMechanicId))
                    || !CanResolveClickableLabelPoint(hovered, hoveredMechanicId, allLabels))
                    return nextLabel;

                _dependencies.DebugLog(kind == UiHoverTargetKind.Essence
                    ? "[ProcessRegularClick] UIHover-first: switching target to UIHover label"
                    : "[ProcessRegularClick] UIHover-first: switching target to UIHover strongbox");
                return hovered;
            }

            return nextLabel;
        }

        private static bool HasOverlappingLabel(
            LabelOnGround hoveredTarget,
            IReadOnlyList<LabelOnGround> allLabels,
            Func<LabelOnGround, bool> isTargetKind)
        {
            if (!LabelGeometry.TryGetLabelRect(hoveredTarget, out RectangleF hoveredRect))
                return false;

            for (int i = 0; i < allLabels.Count; i++)
            {
                LabelOnGround? candidate = allLabels[i];
                if (candidate == null || ReferenceEquals(candidate, hoveredTarget) || !isTargetKind(candidate))
                    continue;

                if (!LabelGeometry.TryGetLabelRect(candidate, out RectangleF candidateRect))
                    continue;

                if (hoveredRect.Intersects(candidateRect))
                    return true;
            }

            return false;
        }

        // The hovered element drives the essence/strongbox preferences; production reads the game's UIHoverElement, tests inject a probe so the preference path is exercised.
        private Element? ResolveUiHoverElement()
        {
            if (_dependencies.GetUiHoverElement != null)
                return _dependencies.GetUiHoverElement();

            try
            {
                return _dependencies.GameController?.IngameState?.UIHoverElement;
            }
            catch
            {
                return null;
            }
        }

        // A hovered label must never override the ranked next label when the scan itself would have suppressed it (lever/ultimatum/blight/overlap/locked) - the UI-hover preference must not re-target a label the click path would immediately reject.
        private bool IsHoveredLabelSuppressed(LabelOnGround hovered, IReadOnlyList<LabelOnGround> allLabels)
        {
            if (ClickLabelSelectionMath.IsLabelSuppressionTriad(
                    _dependencies.ShouldSuppressLeverClick(hovered, null),
                    _dependencies.ShouldSuppressInactiveUltimatumLabel(hovered, null),
                    _dependencies.LabelClickPointResolver.IsLabelFullyOverlapped(hovered, allLabels)))
                return true;
            if (_dependencies.ShouldSuppressBlightChestClick(hovered, null))
                return true;
            if (_dependencies.ShouldSuppressLockedStrongboxClick(hovered, null,
                MechanicClassifier.GetDelveStrongboxEncounterActive(_dependencies.GameController, allLabels)))
                return true;
            return false;
        }

        private string DescribeHoverAddress()
        {
            Element? uiHover = ResolveUiHoverElement();
            return uiHover != null ? $"0x{uiHover.Address:X}" : "none";
        }

        private LabelOnGround? FindNextLabelToClick(
            IReadOnlyList<LabelOnGround>? allLabels,
            Func<Entity?, string?, bool>? additionalEligibility,
            bool useUncachedSelection = false)
        {
            if (allLabels == null || allLabels.Count == 0)
                return null;

            const int start = 0;
            int endExclusive = SystemMath.Max(0, allLabels.Count);
            int examined = 0;
            int leverSuppressed = 0;
            int ultimatumSuppressed = 0;
            int overlappedSuppressed = 0;
            int blightChestTransitionSuppressed = 0;
            int lockedStrongboxSuppressed = 0;
            int notClickableNow = 0;
            bool? delveEncounterActive = MechanicClassifier.GetDelveStrongboxEncounterActive(_dependencies.GameController, allLabels);

            // Apply suppression INLINE in the selection's single pass so dense fields stay O(n) instead of O(suppressed x n).
            bool IsAcceptable(LabelOnGround label, LabelCandidateBuildResult result)
            {
                examined++;
                if (useUncachedSelection && additionalEligibility != null && !additionalEligibility(result.Item, result.MechanicId))
                    return false;

                bool captureTiming = _dependencies.ClickDebugPublisher.ShouldCaptureClickDebug();
                long timingStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
                string? entityPath = result.EntityPath;
                bool suppressLever = _dependencies.ShouldSuppressLeverClick(label, entityPath);
                bool suppressUltimatum = _dependencies.ShouldSuppressInactiveUltimatumLabel(label, entityPath);
                double preliminaryMs = captureTiming ? Stopwatch.GetElapsedTime(timingStart).TotalMilliseconds : 0;
                long overlapStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
                long now = Environment.TickCount64;
                bool captureOverlap = now - _lastOverlapDetailsMs >= 500
                    && _dependencies.ClickDebugPublisher.ShouldCaptureClickDebug();
                bool fullyOverlapped = _dependencies.LabelClickPointResolver.IsLabelFullyOverlapped(label, allLabels, captureOverlap, out string? overlapDetails);
                double overlapMs = captureTiming ? Stopwatch.GetElapsedTime(overlapStart).TotalMilliseconds : 0;
                if (overlapDetails != null)
                {
                    _lastOverlapDetailsMs = now;
                    string message = $"{overlapDetails} hover={DescribeHoverAddress()} {ClickLabelSelectionMath.DescribeCursorPosition()}";
                    _dependencies.DebugLog($"[LabelOverlap] {message}");
                    _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("LabelOverlap", message, result.MechanicId);
                }
                bool suppressBlightChestTransition = _dependencies.ShouldSuppressBlightChestClick(label, entityPath);
                bool suppressLockedStrongbox = _dependencies.ShouldSuppressLockedStrongboxClick(label, entityPath, delveEncounterActive);

                if (suppressLever)
                    leverSuppressed++;
                if (suppressUltimatum)
                    ultimatumSuppressed++;
                if (fullyOverlapped)
                    overlappedSuppressed++;
                if (suppressBlightChestTransition)
                    blightChestTransitionSuppressed++;
                if (suppressLockedStrongbox)
                    lockedStrongboxSuppressed++;

                if (suppressLever || suppressUltimatum || fullyOverlapped || suppressBlightChestTransition || suppressLockedStrongbox)
                {
                    if (fullyOverlapped)
                        _dependencies.DebugLog("[ProcessRegularClick] Skipping fully-overlapped label");
                    if (suppressLockedStrongbox)
                        _dependencies.DebugLog("[ProcessRegularClick] Skipping locked strongbox label");
                    return false;
                }

                if (!useUncachedSelection && additionalEligibility != null && !additionalEligibility(result.Item, result.MechanicId))
                    return false;

                long canSelectStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
                bool canSelect = _dependencies.LabelInteraction.CanSelectLabel(label, result.MechanicId);
                double canSelectMs = captureTiming ? Stopwatch.GetElapsedTime(canSelectStart).TotalMilliseconds : 0;
                long pointStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
                bool canResolve = canSelect && CanResolveClickableLabelPoint(label, result.MechanicId, allLabels);
                double pointMs = captureTiming ? Stopwatch.GetElapsedTime(pointStart).TotalMilliseconds : 0;
                double totalMs = captureTiming ? Stopwatch.GetElapsedTime(timingStart).TotalMilliseconds : 0;
                if (captureTiming && totalMs >= 20)
                    _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("LabelAcceptTiming",
                        $"path={entityPath ?? "unavailable"} total={totalMs:0.00}ms preliminary={preliminaryMs:0.00}ms overlap={overlapMs:0.00}ms canSelect={canSelectMs:0.00}ms point={pointMs:0.00}ms allowed={canSelect && canResolve}", result.MechanicId);

                if (!canSelect || !canResolve)
                {
                    notClickableNow++;
                    return false;
                }

                return true;
            }

            LabelOnGround? label = useUncachedSelection
                ? _dependencies.LabelSelectionService.GetNextLabelToClickUncached(allLabels, IsAcceptable)
                : _dependencies.LabelSelectionService.GetNextLabelToClick(allLabels, start, endExclusive - start, IsAcceptable);

            if (label != null)
            {
                if (_dependencies.ClickDebugPublisher.ShouldCaptureClickDebug())
                    _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("FindLabelMatch",
                        $"range:{start}-{endExclusive} examined:{examined} {ClickLabelSelectionMath.DescribeLabel(label)} {ClickLabelSelectionMath.DescribeCursorPosition()} hover={DescribeHoverAddress()}");
                return label;
            }

            if (examined > 0)
            {
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("FindLabelExhausted", $"range:{start}-{endExclusive} examined:{examined}");
                _dependencies.DebugLog($"[LabelSelectDiag] exhausted range:{start}-{endExclusive} examined:{examined} lv:{leverSuppressed} ul:{ultimatumSuppressed} ov:{overlappedSuppressed} bt:{blightChestTransitionSuppressed} ls:{lockedStrongboxSuppressed} nc:{notClickableNow}");
            }
            else if (_dependencies.ClickDebugPublisher.ShouldCaptureClickDebug())
            {
                string noLabelSummary = _dependencies.LabelInteraction.BuildLabelRangeRejectionDebugSummary(allLabels, start, endExclusive, examined);
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage("FindLabelNull", noLabelSummary);
            }

            return null;
        }

        private bool CanResolveClickableLabelPoint(
            LabelOnGround label,
            string? mechanicId,
            IReadOnlyList<LabelOnGround> allLabels)
        {
            if (_dependencies.CanResolveClickablePoint != null)
                return _dependencies.CanResolveClickablePoint(label, mechanicId, allLabels);

            try
            {
                RectangleF windowArea = _dependencies.GetViewport?.Invoke()
                    ?? GameWindowRectResolver.Resolve(_dependencies.GameController);
                if (!(windowArea.Width > 0 && windowArea.Height > 0))
                    return false;

                // The resolver probes client coordinates. Do not reinterpret a blocked probe as a point in another space.
                return _dependencies.LabelClickPointResolver.TryCalculateClickPosition(
                    label,
                    default,
                    allLabels,
                    point => point.X >= 0 && point.X < windowArea.Width
                        && point.Y >= 0 && point.Y < windowArea.Height
                        && _dependencies.IsClientPointClickable(point, mechanicId ?? string.Empty),
                    out _);
            }
            catch
            {
                return false;
            }
        }
    }
}
