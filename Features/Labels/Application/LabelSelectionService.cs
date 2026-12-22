namespace ClickIt.Features.Labels.Application
{
    internal delegate bool LabelCandidateBuilder(
        LabelOnGround label,
        ClickSettings clickSettings,
        out Entity? item,
        out string? mechanicId,
        out LabelCandidateRejectReason rejectReason);

    internal readonly record struct LabelSelectionServiceDependencies(
        GameController? GameController,
        Func<IReadOnlyList<LabelOnGround>?, ClickSettings> CreateClickSettings,
        Func<bool> ShouldCaptureLabelDebug,
        Action<LabelDebugEvent> PublishLabelDebugStage,
        LabelCandidateBuilder TryBuildLabelCandidate,
        Func<LabelOnGround?, string?> GetMechanicIdForLabelCore)
    {
        public Func<RectangleF>? GetViewport { get; init; }
        public Func<PricingEligibilityVersion>? GetPricingEligibilityVersion { get; init; }
    }

    internal sealed class LabelSelectionService(LabelSelectionServiceDependencies dependencies) : ILabelSelectionService
    {
        private readonly LabelSelectionServiceDependencies _dependencies = dependencies;
        private PricingEligibilityVersion _pricingEligibilityVersion;

        // Selection cache (single-threaded click coroutine): the full label scan only re-runs when the label-list reference changes, a new range is queried, or the cached result goes stale. A null result must not be pinned for the life of a stable label set because screen position, clickability, and lock state can change without the label-list reference changing.
        private IReadOnlyList<LabelOnGround>? _selectionCacheLabelsRef;
        private readonly Dictionary<(int Start, int MaxCount), (LabelOnGround? Selected, long AtMs)> _selectionCacheByRange = new();
        private const long SelectionCacheWindowMs = 250;
        private const long EmptySelectionCacheWindowMs = 50;

        // Per-label build cache: each candidate build costs ~13 DLR reads on the obfuscated game types, so static mechanic resolution is cached on the label ADDRESS (stable across snapshots even when wrapper instances differ). Distance and label geometry are re-read fresh on every scan; the interaction path re-validates the chosen label before clicking.
        private readonly record struct CachedLabelScanEntry(
            LabelCandidateBuildResult Candidate,
            float Distance,
            RectangleF Rect,
            bool HasRect);
        private readonly Dictionary<long, (LabelCandidateBuildResult Result, long AtMs)> _buildCache = [];
        private const long BuildCacheWindowMs = 1000;
        private long _lastBuildCachePruneMs = -BuildCacheWindowMs;

        // Per-label rect cache: the on-screen rect element-tree walk is the dominant per-label DLR cost of the scan, but a label's rect only changes as the player moves, so a short window cuts the walk to ~once per window. The interaction path re-reads the chosen label's rect fresh before clicking, so a briefly stale ranking rect is safe.
        private readonly record struct CachedLabelRectEntry(RectangleF Rect, bool HasRect);
        private readonly Dictionary<long, CachedLabelRectEntry> _rectCache = [];
        private long _rectCacheWindowStartMs;
        private const long RectCacheWindowMs = 50;
        private ClickSettings _activeClickSettings;

        private struct ScanTiming
        {
            public double RectMs;
            public double BuildMs;
        }

        private readonly record struct CandidateTiming(LabelOnGround Label, LabelCandidateBuildResult Candidate, double RectMs, double BuildMs, double TotalMs);

        internal void PrepareForFirstUse()
        {
            RuntimeMethodPreparation.Prepare((Func<IReadOnlyList<LabelOnGround>?, int, int, Func<LabelOnGround, LabelCandidateBuildResult, bool>?, LabelOnGround?>)GetNextLabelToClick);
            RuntimeMethodPreparation.Prepare((Func<LabelOnGround, ClickSettings, LabelCandidateBuildResult>)BuildFreshCandidate);
            RuntimeMethodPreparation.Prepare(_dependencies.TryBuildLabelCandidate);
        }

        internal void WarmCandidateReads(IReadOnlyList<LabelOnGround>? labels)
        {
            int count = SystemMath.Min(labels?.Count ?? 0, 3);
            if (count == 0 || labels == null)
                return;

            ClickSettings settings = _dependencies.CreateClickSettings(labels);
            // Exercise the actual host reads without populating selection or eligibility caches.
            for (int i = 0; i < count; i++)
            {
                LabelOnGround? label = labels[i];
                if (label == null)
                    continue;
                _ = LabelGeometry.TryGetLabelRect(label, out _);
                _ = BuildFreshCandidate(label, settings);
            }
        }

        public LabelOnGround? GetNextLabelToClick(
            IReadOnlyList<LabelOnGround>? allLabels,
            int startIndex,
            int maxCount,
            Func<LabelOnGround, LabelCandidateBuildResult, bool>? isAcceptable)
        {
            long now = Environment.TickCount64;
            PricingEligibilityVersion pricingVersion = _dependencies.GetPricingEligibilityVersion?.Invoke() ?? default;
            if (pricingVersion != _pricingEligibilityVersion)
            {
                _pricingEligibilityVersion = pricingVersion;
                _buildCache.Clear();
                _selectionCacheByRange.Clear();
            }
            PruneExpiredBuildCacheEntries(now);

            if (ReferenceEquals(allLabels, _selectionCacheLabelsRef))
            {
                if (_selectionCacheByRange.TryGetValue((startIndex, maxCount), out (LabelOnGround? Selected, long AtMs) cached)
                    && now - cached.AtMs >= 0
                    && now - cached.AtMs < (cached.Selected == null ? EmptySelectionCacheWindowMs : SelectionCacheWindowMs))
                {
                    // Revalidate a cached selection with its current mechanic and point. The predicate includes screen geometry and blocked UI areas, so a default candidate cannot safely answer it.
                    if (cached.Selected == null)
                        return cached.Selected;

                    ClickSettings cachedClickSettings = _dependencies.CreateClickSettings(allLabels);
                    _activeClickSettings = cachedClickSettings;
                    CachedLabelScanEntry cachedEntry = GetOrBuildScanEntry(cached.Selected, cachedClickSettings, GetWindowArea(), false, out _);
                    if (MechanicIds.GetFallbackTier(cachedEntry.Candidate.MechanicId) > 0)
                        _buildCache.Clear();
                    else if (cachedEntry.Candidate.Success
                        && (!cachedClickSettings.ClickDistanceEnabled
                            || cachedEntry.Distance <= cachedClickSettings.ClickDistance))
                    {
                        bool stillEligible = _dependencies.TryBuildLabelCandidate(cached.Selected, cachedClickSettings,
                            out Entity? item, out string? mechanicId, out _);
                        if (stillEligible && mechanicId == cachedEntry.Candidate.MechanicId
                            && (isAcceptable == null || isAcceptable(cached.Selected, BuildResult(true, item, mechanicId, LabelCandidateRejectReason.None))))
                            return cached.Selected;
                        _buildCache.Remove(cached.Selected.Address);
                    }
                }
            }
            else
            {
                _selectionCacheLabelsRef = allLabels;
                _selectionCacheByRange.Clear();
            }

            LabelOnGround? selected = SelectCore(allLabels, startIndex, maxCount, isAcceptable);
            _selectionCacheByRange[(startIndex, maxCount)] = (selected, now);

            return selected;
        }

        public LabelOnGround? GetNextLabelToClickUncached(
            IReadOnlyList<LabelOnGround>? allLabels,
            Func<LabelOnGround, LabelCandidateBuildResult, bool> isAcceptable)
        {
            PruneExpiredBuildCacheEntries(Environment.TickCount64);
            return SelectCore(allLabels, 0, allLabels?.Count ?? 0, isAcceptable);
        }

        private LabelOnGround? SelectCore(
            IReadOnlyList<LabelOnGround>? allLabels,
            int startIndex,
            int maxCount,
            Func<LabelOnGround, LabelCandidateBuildResult, bool>? isAcceptable)
        {
            bool captureDebug = _dependencies.ShouldCaptureLabelDebug();

            if (allLabels == null || allLabels.Count == 0)
            {
                if (captureDebug)
                    PublishSelectionLifecycleDebug("NoLabels", allLabels, 0, 0, "GetNextLabelToClick received an empty label collection");
                return null;
            }

            int start = SystemMath.Max(0, startIndex);
            int end = SystemMath.Min(allLabels.Count, startIndex + SystemMath.Max(0, maxCount));
            ClickSettings clickSettings = _dependencies.CreateClickSettings(allLabels);
            _activeClickSettings = clickSettings;

            if (captureDebug)
            {
                PublishSelectionLifecycleDebug("SelectionRequested", allLabels, start, end,
                    $"start={startIndex} maxCount={maxCount}");
            }

            LabelOnGround? selected = SelectNextLabelByPriority(allLabels, start, end, clickSettings, isAcceptable);
            if (captureDebug)
            {
                if (selected == null)
                {
                    PublishSelectionLifecycleDebug("SelectionReturnedNone", allLabels, start, end, "No label selected");
                }
                else
                {
                    // Report the candidate that was just selected instead of running the
                    // classification and inventory checks again on the click path.
                    _buildCache.TryGetValue(selected.Address, out var selectedEntry);
                    Entity? selectedItem = selectedEntry.Result.Item;
                    string? selectedMechanic = selectedEntry.Result.MechanicId;

                    _dependencies.PublishLabelDebugStage(new LabelDebugEvent("SelectionReturned", start, end, allLabels.Count)
                    {
                        ConsideredCandidates = 0,
                        NullOrDistanceRejected = 0,
                        UntargetableRejected = 0,
                        NoMechanicRejected = 0,
                        IgnoredByDistanceCandidates = 0,
                        SelectedMechanicId = selectedMechanic,
                        SelectedEntityPath = selectedEntry.Result.EntityPath,
                        SelectedDistance = selectedItem != null ? ReadDistance(selectedItem) : 0f,
                        Notes = "Selected label returned to click service"
                    });
                }
            }

            return selected;
        }

        private void PublishSelectionLifecycleDebug(string stage, IReadOnlyList<LabelOnGround>? allLabels, int start, int end, string notes)
        {
            _dependencies.PublishLabelDebugStage(new LabelDebugEvent(stage, start, end, allLabels?.Count ?? 0)
            {
                ConsideredCandidates = 0,
                NullOrDistanceRejected = 0,
                UntargetableRejected = 0,
                NoMechanicRejected = 0,
                IgnoredByDistanceCandidates = 0,
                SelectedMechanicId = string.Empty,
                SelectedEntityPath = string.Empty,
                SelectedDistance = 0f,
                Notes = notes
            });
        }

        private static LabelCandidateBuildResult BuildResult(bool success, Entity? item, string? mechanicId, LabelCandidateRejectReason rejectReason)
        {
            string? entityPath = success && item != null && DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath) ? resolvedPath : null;
            return new LabelCandidateBuildResult(success, item, mechanicId, entityPath, rejectReason);
        }

        private LabelCandidateBuildResult BuildFreshCandidate(LabelOnGround label, ClickSettings settings)
        {
            bool success = _dependencies.TryBuildLabelCandidate(label, settings, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason);
            return BuildResult(success, item, mechanicId, success ? LabelCandidateRejectReason.None : rejectReason);
        }

        private CachedLabelScanEntry GetOrBuildScanEntry(LabelOnGround label, ClickSettings clickSettings, RectangleF windowArea, bool captureTiming, out ScanTiming timing)
        {
            timing = default;
            long address = label.Address;
            long now = Environment.TickCount64;
            long rectStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
            bool hasRect = TryGetCachedLabelRect(label, out RectangleF rect);
            if (captureTiming)
                timing.RectMs = Stopwatch.GetElapsedTime(rectStart).TotalMilliseconds;
            if ((_dependencies.GameController != null || _dependencies.GetViewport != null)
                && (windowArea.Width <= 0 || windowArea.Height <= 0 || !hasRect || !LabelGeometry.IsRectOnScreen(rect, windowArea)))
            {
                return new CachedLabelScanEntry(
                    new LabelCandidateBuildResult(false, null, null, null, LabelCandidateRejectReason.NotVisible),
                    float.MaxValue,
                    rect,
                    hasRect);
            }

            long buildStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
            // Per-entry TTL: only rebuild entries that have expired, preventing a burst of rebuilds when a global window expires on a dense field.
            if (_buildCache.TryGetValue(address, out (LabelCandidateBuildResult Result, long AtMs) cached)
                && now - cached.AtMs < BuildCacheWindowMs)
            {
                LabelCandidateBuildResult candidate = cached.Result;
                // Mutable/transient per-tick state (targetable/hidden/strongbox lock, item streaming) must not be pinned by the build cache: re-read fresh so an unlock, targetable change, or item read failure advances the scan immediately.
                if (!candidate.Success
                    && (candidate.RejectReason == LabelCandidateRejectReason.Untargetable
                        || candidate.RejectReason == LabelCandidateRejectReason.LockedChest
                        || candidate.RejectReason == LabelCandidateRejectReason.NullItem))
                {
                    candidate = BuildFreshCandidate(label, clickSettings);
                    _buildCache[address] = (candidate, now);
                }

                Entity? buildItem = candidate.Item;
                if (captureTiming)
                    timing.BuildMs = Stopwatch.GetElapsedTime(buildStart).TotalMilliseconds;
                return new CachedLabelScanEntry(candidate, candidate.Success ? ReadDistance(buildItem) : float.MaxValue, rect, hasRect);
            }

            // Cache miss or expired: build fresh.
            LabelCandidateBuildResult freshCandidate = BuildFreshCandidate(label, clickSettings);
            _buildCache[address] = (freshCandidate, now);

            // A NullItem rejection is usually a transient item read failure and must not pin the label as unclickable for the rest of the window.
            if (!freshCandidate.Success && freshCandidate.RejectReason == LabelCandidateRejectReason.NullItem)
            {
                freshCandidate = BuildFreshCandidate(label, clickSettings);
                _buildCache[address] = (freshCandidate, now);
            }

            // Mutable per-tick state (targetable/hidden/strongbox lock) must not be pinned by the build cache.
            if (!freshCandidate.Success
                && (freshCandidate.RejectReason == LabelCandidateRejectReason.Untargetable
                    || freshCandidate.RejectReason == LabelCandidateRejectReason.LockedChest))
            {
                freshCandidate = BuildFreshCandidate(label, clickSettings);
                _buildCache[address] = (freshCandidate, now);
            }

            Entity? buildItem2 = freshCandidate.Item;
            if (captureTiming)
                timing.BuildMs = Stopwatch.GetElapsedTime(buildStart).TotalMilliseconds;
            return new CachedLabelScanEntry(freshCandidate, freshCandidate.Success ? ReadDistance(buildItem2) : float.MaxValue, rect, hasRect);
        }

        // Expired candidates can retain remote entity wrappers even when a scan finds no targets.
        private void PruneExpiredBuildCacheEntries(long now)
        {
            if (_buildCache.Count == 0 || now - _lastBuildCachePruneMs < BuildCacheWindowMs)
                return;

            _lastBuildCachePruneMs = now;
            foreach (var entry in _buildCache)
            {
                if (now - entry.Value.AtMs >= BuildCacheWindowMs)
                    _buildCache.Remove(entry.Key);
            }
        }

        private RectangleF GetWindowArea()
        {
            try
            {
                return _dependencies.GetViewport?.Invoke()
                    ?? GameWindowRectResolver.Resolve(_dependencies.GameController);
            }
            catch
            {
                return default;
            }
        }

        private static float ReadDistance(Entity? item)
            => item != null && DynamicAccess.TryReadFloat(item, DynamicAccessProfiles.DistancePlayer, out float distance)
                ? distance
                : float.MaxValue;

        public bool IsWithinConfiguredClickDistance(Entity? item)
        {
            return !_activeClickSettings.ClickDistanceEnabled
                || ReadDistance(item) <= _activeClickSettings.ClickDistance;
        }

        private bool TryGetCachedLabelRect(LabelOnGround label, out RectangleF rect)
        {
            long address = label.Address;
            long now = Environment.TickCount64;
            if (now - _rectCacheWindowStartMs >= RectCacheWindowMs)
            {
                _rectCache.Clear();
                _rectCacheWindowStartMs = now;
            }

            if (_rectCache.TryGetValue(address, out CachedLabelRectEntry cached))
            {
                rect = cached.Rect;
                return cached.HasRect;
            }

            bool hasRect = LabelGeometry.TryGetLabelRect(label, out rect);
            _rectCache[address] = new CachedLabelRectEntry(rect, hasRect);
            return hasRect;
        }

        // Cursor + window rect are stable within a single scan; resolving them once per scan instead of per label avoids a GetCursorPos syscall per scanned label.
        private readonly record struct CursorRankContext(Vector2 Absolute, Vector2 Client, bool HasWindow);

        private CursorRankContext ResolveCursorRankContext(out RectangleF windowArea)
        {
            windowArea = GetWindowArea();
            if (!(windowArea.Width > 0 && windowArea.Height > 0))
                return default;

            try
            {
                Vector2 windowTopLeft = new(windowArea.X, windowArea.Y);
                SystemDrawingPoint cursor = Mouse.GetCursorPosition();
                Vector2 cursorAbsolute = new(cursor.X, cursor.Y);
                return new CursorRankContext(cursorAbsolute, cursorAbsolute - windowTopLeft, true);
            }
            catch
            {
                return default;
            }
        }

        private float ComputeCursorDistance(RectangleF rect, bool hasRect, in CursorRankContext context)
        {
            if (!hasRect || !context.HasWindow)
                return float.MaxValue;

            Vector2 center = rect.Center;
            float absDx = context.Absolute.X - center.X;
            float absDy = context.Absolute.Y - center.Y;
            float absoluteDistanceSq = (absDx * absDx) + (absDy * absDy);

            float clientDx = context.Client.X - center.X;
            float clientDy = context.Client.Y - center.Y;
            float clientDistanceSq = (clientDx * clientDx) + (clientDy * clientDy);

            return SystemMath.Min(absoluteDistanceSq, clientDistanceSq);
        }

        private LabelOnGround? SelectNextLabelByPriority(
            IReadOnlyList<LabelOnGround> allLabels,
            int startIndex,
            int endExclusive,
            ClickSettings clickSettings,
            Func<LabelOnGround, LabelCandidateBuildResult, bool>? isAcceptable)
        {
            int start = SystemMath.Max(0, startIndex);
            int end = SystemMath.Min(allLabels.Count, endExclusive);
            // One GetOrBuildScanEntry per label (candidate + rank together) halves the per-label live DLR reads (distance + label rect) that dominate the LabelScan stage.
            CursorRankContext cursorContext = ResolveCursorRankContext(out RectangleF windowArea);
            bool captureTiming = _dependencies.ShouldCaptureLabelDebug();
            long selectionStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
            List<CandidateTiming>? timings = captureTiming ? new List<CandidateTiming>(8) : null;
            double acceptableMs = 0;
            LabelSelectionResult selection = LabelSelectionEngine.SelectNextLabelByPriority(
                allLabels,
                start,
                end,
                clickSettings,
                label =>
                {
                    long candidateStart = captureTiming ? Stopwatch.GetTimestamp() : 0;
                    CachedLabelScanEntry entry = GetOrBuildScanEntry(label, clickSettings, windowArea, captureTiming, out ScanTiming timing);
                    if (timings != null)
                    {
                        CandidateTiming sample = new(label, entry.Candidate, timing.RectMs, timing.BuildMs, Stopwatch.GetElapsedTime(candidateStart).TotalMilliseconds);
                        if (timings.Count < 8)
                            timings.Add(sample);
                        else
                        {
                            int fastest = 0;
                            for (int i = 1; i < timings.Count; i++)
                                if (timings[i].TotalMs < timings[fastest].TotalMs)
                                    fastest = i;
                            if (sample.TotalMs > timings[fastest].TotalMs)
                                timings[fastest] = sample;
                        }
                    }
                    return new LabelScanEntry(
                        entry.Candidate,
                        new LabelRankInput(entry.Distance, ComputeCursorDistance(entry.Rect, entry.HasRect, cursorContext)));
                },
                isAcceptable == null || !captureTiming ? isAcceptable : (label, candidate) =>
                {
                    long startAcceptable = Stopwatch.GetTimestamp();
                    try { return isAcceptable(label, candidate); }
                    finally { acceptableMs += Stopwatch.GetElapsedTime(startAcceptable).TotalMilliseconds; }
                });

            double selectionMs = captureTiming ? Stopwatch.GetElapsedTime(selectionStart).TotalMilliseconds : 0;
            if (timings != null && selectionMs >= 20)
            {
                StringBuilder details = new();
                details.Append($"total={selectionMs:0.00}ms acceptable={acceptableMs:0.00}ms sampled={timings.Count}/{end - start}");
                foreach (CandidateTiming sample in timings)
                {
                    Entity? item = sample.Candidate.Item;
                    string path = sample.Candidate.EntityPath
                        ?? (item != null && DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath) ? resolvedPath : "not read");
                    details.Append($" | label=0x{sample.Label.Address:X} path={path} result={(sample.Candidate.Success ? "eligible" : sample.Candidate.RejectReason.ToString())} rect={sample.RectMs:0.00}ms build={sample.BuildMs:0.00}ms total={sample.TotalMs:0.00}ms");
                }
                _dependencies.PublishLabelDebugStage(new LabelDebugEvent("SelectionTiming", start, end, allLabels.Count) { Notes = details.ToString() });
            }

            LabelOnGround? selected = selection.SelectedCandidate;
            if (_dependencies.ShouldCaptureLabelDebug())
            {
                LabelCandidateBuildResult selectedResult = default;
                if (selected != null && _buildCache.TryGetValue(selected.Address, out var selectedEntry))
                    selectedResult = selectedEntry.Result;
                Entity? selectedEntity = selectedResult.Item;
                string? selectedMechanicId = selectedEntity != null
                    ? selection.SelectedMechanicId
                    : string.Empty;

                _dependencies.PublishLabelDebugStage(new LabelDebugEvent(
                    selected == null ? "SelectionScanNone" : "SelectionScanSelected",
                    start,
                    end,
                    allLabels.Count)
                {
                    ConsideredCandidates = selection.Stats.ConsideredCandidates,
                    NullOrDistanceRejected = selection.Stats.NullOrDistanceRejected,
                    UntargetableRejected = selection.Stats.UntargetableRejected,
                    NoMechanicRejected = selection.Stats.NoMechanicRejected,
                    IgnoredByDistanceCandidates = selection.Stats.IgnoredByDistanceCandidates,
                    SelectedMechanicId = selectedMechanicId,
                    SelectedEntityPath = selectedResult.EntityPath,
                    SelectedDistance = selectedEntity != null ? ReadDistance(selectedEntity) : 0f,
                    Notes = $"c:{selection.Stats.ConsideredCandidates} nd:{selection.Stats.NullOrDistanceRejected} u:{selection.Stats.UntargetableRejected} nm:{selection.Stats.NoMechanicRejected} ig:{selection.Stats.IgnoredByDistanceCandidates}"
                });
            }

            return selected;
        }
    }
}
