namespace ClickIt.Features.Labels.Application
{
    internal readonly record struct NearbyMonsterCandidate(
        bool IsValid,
        EntityType Type,
        float DistancePlayer,
        MonsterRarity Rarity,
        bool IsAlive,
        bool IsHostile);

    internal readonly record struct LockedChestCandidate(
        bool IsOnScreen,
        string Path,
        bool IsLocked,
        bool IsStrongbox);

    internal readonly record struct NearbyMonsterRestrictionSettings(
        int NormalThreshold,
        int NormalDistance,
        int MagicThreshold,
        int MagicDistance,
        int RareThreshold,
        int RareDistance,
        int UniqueThreshold,
        int UniqueDistance,
        bool NormalEnabled,
        bool MagicEnabled,
        bool RareEnabled,
        bool UniqueEnabled,
        int MaxRelevantDistance,
        int Signature)
    {
        internal bool HasEnabledRestrictions
            => NormalEnabled || MagicEnabled || RareEnabled || UniqueEnabled;
    }

    internal readonly record struct NearbyMonsterCounts(
        int Normal,
        int Magic,
        int Rare,
        int Unique);

    internal readonly record struct NearbyMonsterThresholdState(
        string Label,
        int Count,
        int Threshold,
        int Distance,
        bool Triggered);

    internal readonly record struct LazyModeRestrictionResult(
        bool Blocked,
        string? Reason)
    {
        internal string EffectiveReason
            => string.IsNullOrWhiteSpace(Reason)
                ? "Nearby monster threshold reached"
                : Reason;
    }

    public sealed class LazyModeBlockerService
    {
        internal const int NearbyMonsterRestrictionCacheDurationMs = 50;
        private const int LazyModeRestrictionLogThrottleMs = 500;

        private readonly ClickItSettings _settings;
        private readonly GameController? _gameController;
        private readonly Action<string> _logRestriction;
        private readonly Func<long> _nowProvider;
        private readonly Func<IReadOnlyList<LabelOnGround>?, bool>? _isLabelSnapshotUnavailable;
        private readonly TimedValueCache<int, LazyModeRestrictionResult> _cachedNearbyMonsterRestrictionCacheState
            = new(
                NearbyMonsterRestrictionCacheDurationMs,
                settings: new TimedValueCacheSettings(RequireNonNegativeAge: true));
        private long _lastLazyModeRestrictionLogTimestampMs = long.MinValue;
        private volatile string _lastLazyModeRestrictionLogReason = string.Empty;
        // Locked-chest checks use current screen rectangles because the shared label set can stay stable while labels move with the camera.
        private const long LockedChestScanCacheWindowMs = 200;
        private readonly TimedValueCache<IReadOnlyList<LabelOnGround>, LazyModeRestrictionResult> _lockedChestRestrictionCache
            = new(LockedChestScanCacheWindowMs);
        private volatile string? _lastRestrictionReason;

        public LazyModeBlockerService(
            ClickItSettings settings,
            GameController? gameController,
            Action<string> logRestriction,
            Func<long>? nowProvider = null,
            Func<IReadOnlyList<LabelOnGround>?, bool>? isLabelSnapshotUnavailable = null)
        {
            _settings = settings;
            _gameController = gameController;
            _logRestriction = logRestriction;
            _nowProvider = nowProvider ?? (static () => Environment.TickCount64);
            _isLabelSnapshotUnavailable = isLabelSnapshotUnavailable;
            RestrictedItemsLookup = HasRestrictedItemsOnScreen;
        }

        internal Func<IReadOnlyList<LabelOnGround>?, bool> RestrictedItemsLookup { get; }

        public string? LastRestrictionReason
            => _lastRestrictionReason;

        public bool HasRestrictedItemsOnScreen(IReadOnlyList<LabelOnGround>? allLabels)
        {
            LazyModeRestrictionResult restriction = ResolveRestriction(allLabels);
            _lastRestrictionReason = restriction.Blocked
                ? restriction.EffectiveReason
                : null;
            if (!restriction.Blocked)
                return false;

            TryLogLazyModeRestriction(restriction.EffectiveReason);
            return true;
        }

        private void TryLogLazyModeRestriction(string reason)
        {
            long now = _nowProvider();
            if (now - Volatile.Read(ref _lastLazyModeRestrictionLogTimestampMs) < LazyModeRestrictionLogThrottleMs
                && string.Equals(_lastLazyModeRestrictionLogReason, reason, StringComparison.Ordinal))
            {
                return;
            }

            Volatile.Write(ref _lastLazyModeRestrictionLogTimestampMs, now);
            _lastLazyModeRestrictionLogReason = reason;
            _logRestriction(reason);
        }

        private LazyModeRestrictionResult ResolveRestriction(IReadOnlyList<LabelOnGround>? allLabels)
        {
            LazyModeRestrictionResult nearbyMonsterRestriction = ResolveNearbyMonsterRestriction();
            if (nearbyMonsterRestriction.Blocked)
                return nearbyMonsterRestriction;

            return ResolveLockedChestRestriction(allLabels);
        }

        private LazyModeRestrictionResult ResolveLockedChestRestriction(IReadOnlyList<LabelOnGround>? allLabels)
        {
            if (allLabels == null || _isLabelSnapshotUnavailable?.Invoke(allLabels) == true)
                return new LazyModeRestrictionResult(true, "Ground labels are unavailable");
            // The label set is stable while labels move with the camera, so this check is time-gated and re-reads screen rectangles on its short cadence.
            long nowMs = _nowProvider();
            if (_lockedChestRestrictionCache.TryGetValue(allLabels, nowMs, out LazyModeRestrictionResult cached))
                return cached;

            RectangleF windowArea;
            try
            {
                windowArea = GameWindowRectResolver.Resolve(_gameController);
            }
            catch
            {
                windowArea = default;
            }
            string? reason = TryFindLockedChestRestrictionReason(allLabels, windowArea);
            LazyModeRestrictionResult restriction = reason == null
                ? default
                : new LazyModeRestrictionResult(true, reason);
            _lockedChestRestrictionCache.SetValue(allLabels, nowMs, restriction);
            return restriction;
        }

        private LazyModeRestrictionResult ResolveNearbyMonsterRestriction()
        {
            NearbyMonsterRestrictionSettings restrictionSettings = BuildNearbyMonsterRestrictionSettings(
                _settings.LazyModeNormalMonsterBlockCount,
                _settings.LazyModeNormalMonsterBlockDistance,
                _settings.LazyModeMagicMonsterBlockCount,
                _settings.LazyModeMagicMonsterBlockDistance,
                _settings.LazyModeRareMonsterBlockCount,
                _settings.LazyModeRareMonsterBlockDistance,
                _settings.LazyModeUniqueMonsterBlockCount,
                _settings.LazyModeUniqueMonsterBlockDistance);
            if (!restrictionSettings.HasEnabledRestrictions)
                return default;

            long nowMs = _nowProvider();
            if (TryGetCachedNearbyMonsterRestriction(nowMs, restrictionSettings.Signature, out LazyModeRestrictionResult cachedRestriction))
                return cachedRestriction;

            try
            {
                List<Entity>? entities = _gameController?.EntityListWrapper?.OnlyValidEntities;
                if (entities == null)
                    return new LazyModeRestrictionResult(true, "Nearby monsters are unavailable");

                LazyModeRestrictionResult restriction = EvaluateNearbyMonsterRestrictionResult(entities, restrictionSettings);
                CacheNearbyMonsterRestriction(nowMs, restrictionSettings.Signature, restriction);
                return restriction;
            }
            catch
            {
                return new LazyModeRestrictionResult(true, "Nearby monsters are unavailable");
            }
        }

        private bool TryGetCachedNearbyMonsterRestriction(
            long nowMs,
            int settingsSignature,
            out LazyModeRestrictionResult restriction)
        {
            return _cachedNearbyMonsterRestrictionCacheState.TryGetValue(settingsSignature, nowMs, out restriction);
        }

        private void CacheNearbyMonsterRestriction(long nowMs, int settingsSignature, LazyModeRestrictionResult restriction)
        {
            _cachedNearbyMonsterRestrictionCacheState.SetValue(settingsSignature, nowMs, restriction);
        }

        internal static string? TryFindLockedChestRestrictionReason(
            IReadOnlyList<LabelOnGround> labels,
            RectangleF windowArea)
        {
            bool? delveEncounterComplete = null;
            foreach (LabelOnGround label in labels)
            {
                DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item);
                if (item == null)
                    continue;

                string path = DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                    ? resolvedPath
                    : string.Empty;
                if (path.Length == 0 || MechanicIds.IsTangledFossilInitiatorPath(path))
                    continue;

                if (DynamicAccess.TryGetComponent<Chest>(item, out object? chest)
                    && DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsLocked, out bool locked) && locked
                    && DynamicAccess.TryReadBool(chest, static value => value.IsStrongbox, out bool strongbox) && !strongbox
                    && (!(windowArea.Width > 0 && windowArea.Height > 0)
                        || LabelGeometry.TryGetLabelRectOnScreen(label, windowArea, out _)))
                {
                    if (path.Contains("Delve", StringComparison.OrdinalIgnoreCase)
                        && (delveEncounterComplete ??= MechanicClassifier.HasVisibleDelveCompletionLabel(labels)))
                        continue;

                    return $"Locked chest detected ({path})";
                }
            }

            return null;
        }

        internal static string? TryFindLockedChestRestrictionReason(
            IEnumerable<LockedChestCandidate> candidates)
        {
            foreach (LockedChestCandidate candidate in candidates)
            {
                if (!candidate.IsOnScreen)
                    continue;

                if (string.IsNullOrEmpty(candidate.Path))
                    continue;

                if (candidate.IsLocked && !candidate.IsStrongbox)
                    return $"Locked chest detected ({candidate.Path})";
            }

            return null;
        }

        internal static (bool Blocked, string? Reason) EvaluateNearbyMonsterRestriction(
            IEnumerable<Entity?> entities,
            int normalThreshold,
            int normalDistance,
            int magicThreshold,
            int magicDistance,
            int rareThreshold,
            int rareDistance,
            int uniqueThreshold,
            int uniqueDistance)
        {
            NearbyMonsterRestrictionSettings restrictionSettings = BuildNearbyMonsterRestrictionSettings(
                normalThreshold,
                normalDistance,
                magicThreshold,
                magicDistance,
                rareThreshold,
                rareDistance,
                uniqueThreshold,
                uniqueDistance);
            return EvaluateNearbyMonsterRestriction(entities, restrictionSettings);
        }

        internal static (bool Blocked, string? Reason) EvaluateNearbyMonsterRestriction(
            IEnumerable<Entity?> entities,
            NearbyMonsterRestrictionSettings restrictionSettings)
        {
            if (!restrictionSettings.HasEnabledRestrictions)
                return (false, null);

            return ToLegacyRestrictionResult(EvaluateNearbyMonsterRestrictionResult(entities, restrictionSettings));
        }

        internal static (bool Blocked, string? Reason) EvaluateNearbyMonsterRestriction(
            IEnumerable<NearbyMonsterCandidate> candidates,
            int normalThreshold,
            int normalDistance,
            int magicThreshold,
            int magicDistance,
            int rareThreshold,
            int rareDistance,
            int uniqueThreshold,
            int uniqueDistance)
        {
            NearbyMonsterRestrictionSettings restrictionSettings = BuildNearbyMonsterRestrictionSettings(
                normalThreshold,
                normalDistance,
                magicThreshold,
                magicDistance,
                rareThreshold,
                rareDistance,
                uniqueThreshold,
                uniqueDistance);
            return EvaluateNearbyMonsterRestriction(candidates, restrictionSettings);
        }

        internal static (bool Blocked, string? Reason) EvaluateNearbyMonsterRestriction(
            IEnumerable<NearbyMonsterCandidate> candidates,
            NearbyMonsterRestrictionSettings restrictionSettings)
        {
            if (!restrictionSettings.HasEnabledRestrictions)
                return (false, null);

            return ToLegacyRestrictionResult(EvaluateNearbyMonsterRestrictionResult(candidates, restrictionSettings));
        }

        private static LazyModeRestrictionResult EvaluateNearbyMonsterRestrictionResult(
            IEnumerable<Entity?> entities,
            NearbyMonsterRestrictionSettings restrictionSettings)
        {
#if CLICKIT_POE2
            NearbyMonsterCounts counts = CountNearbyMonsters(entities, restrictionSettings, static entity => !IsSealedInMonolith(entity));
#else
            NearbyMonsterCounts counts = CountNearbyMonsters(entities, restrictionSettings);
#endif
            return FinalizeNearbyMonsterRestriction(restrictionSettings, counts);
        }

#if CLICKIT_POE2
        /// <summary>
        /// An essence monster still sealed in its monolith cannot act, so it is treated as hidden. The stat drops to 0 on
        /// the same entity once it is released. Unreadable stats keep the monster counted.
        /// </summary>
        private static bool IsSealedInMonolith(Entity entity)
        {
            try { return IsSealedInMonolith(entity.Stats); }
            catch { return false; }
        }

        internal static bool IsSealedInMonolith(IReadOnlyDictionary<GameStat, int>? stats)
            => stats != null && stats.TryGetValue(GameStat.MonsterInsideMonolith, out int inside) && inside != 0;
#endif

        private static LazyModeRestrictionResult EvaluateNearbyMonsterRestrictionResult(
            IEnumerable<NearbyMonsterCandidate> candidates,
            NearbyMonsterRestrictionSettings restrictionSettings)
        {
            NearbyMonsterCounts counts = CountNearbyMonsters(candidates, restrictionSettings);
            return FinalizeNearbyMonsterRestriction(restrictionSettings, counts);
        }

        internal static NearbyMonsterRestrictionSettings BuildNearbyMonsterRestrictionSettings(
            int normalThreshold,
            int normalDistance,
            int magicThreshold,
            int magicDistance,
            int rareThreshold,
            int rareDistance,
            int uniqueThreshold,
            int uniqueDistance)
        {
            bool normalEnabled = normalThreshold > 0;
            bool magicEnabled = magicThreshold > 0;
            bool rareEnabled = rareThreshold > 0;
            bool uniqueEnabled = uniqueThreshold > 0;

            return new NearbyMonsterRestrictionSettings(
                normalThreshold,
                normalDistance,
                magicThreshold,
                magicDistance,
                rareThreshold,
                rareDistance,
                uniqueThreshold,
                uniqueDistance,
                normalEnabled,
                magicEnabled,
                rareEnabled,
                uniqueEnabled,
                GetMaxRelevantNearbyMonsterDistance(
                    normalEnabled,
                    normalDistance,
                    magicEnabled,
                    magicDistance,
                    rareEnabled,
                    rareDistance,
                    uniqueEnabled,
                    uniqueDistance),
                HashCode.Combine(
                    normalThreshold,
                    normalDistance,
                    magicThreshold,
                    magicDistance,
                    rareThreshold,
                    rareDistance,
                    uniqueThreshold,
                    uniqueDistance));
        }

        internal static NearbyMonsterCounts CountNearbyMonsters(
            IEnumerable<Entity?> entities,
            NearbyMonsterRestrictionSettings restrictionSettings,
            Func<Entity, bool>? include = null)
        {
            NearbyMonsterCounts counts = default;

            foreach (Entity? entity in entities)
            {
                if (entity == null || !entity.IsValid || entity.Type != EntityType.Monster)
                    continue;

                float distance = entity.DistancePlayer;
                if (IsNearbyDistance(distance, restrictionSettings)
                    && TryGetNearbyMonsterBucket(entity.Rarity, distance, restrictionSettings, out NearbyMonsterThresholdBucket bucket)
                    && entity.IsAlive && entity.IsHostile
                    && include?.Invoke(entity) != false)
                    CountNearbyMonster(bucket, ref counts);
            }

            return counts;
        }

        internal static NearbyMonsterCounts CountNearbyMonsters(
            IEnumerable<NearbyMonsterCandidate> candidates,
            NearbyMonsterRestrictionSettings restrictionSettings)
        {
            NearbyMonsterCounts counts = default;

            foreach (NearbyMonsterCandidate candidate in candidates)
                if (candidate.IsValid && candidate.Type == EntityType.Monster && candidate.IsAlive && candidate.IsHostile
                    && IsNearbyDistance(candidate.DistancePlayer, restrictionSettings)
                    && TryGetNearbyMonsterBucket(candidate.Rarity, candidate.DistancePlayer, restrictionSettings, out NearbyMonsterThresholdBucket bucket))
                    CountNearbyMonster(bucket, ref counts);

            return counts;
        }

        private static void CountNearbyMonster(NearbyMonsterThresholdBucket bucket, ref NearbyMonsterCounts counts)
        {
            switch (bucket)
            {
                case NearbyMonsterThresholdBucket.Normal:
                    counts = counts with { Normal = counts.Normal + 1 };
                    break;
                case NearbyMonsterThresholdBucket.Magic:
                    counts = counts with { Magic = counts.Magic + 1 };
                    break;
                case NearbyMonsterThresholdBucket.Rare:
                    counts = counts with { Rare = counts.Rare + 1 };
                    break;
                case NearbyMonsterThresholdBucket.Unique:
                    counts = counts with { Unique = counts.Unique + 1 };
                    break;
                case NearbyMonsterThresholdBucket.None:
                    break;
                default:
                    break;
            }
        }

        private static bool IsNearbyDistance(float distance, NearbyMonsterRestrictionSettings rules)
            => distance >= 0f && distance <= rules.MaxRelevantDistance;

        private static bool TryGetNearbyMonsterBucket(
            MonsterRarity rarity,
            float distancePlayer,
            NearbyMonsterRestrictionSettings restrictionSettings,
            out NearbyMonsterThresholdBucket bucket)
        {
            switch (rarity)
            {
                case MonsterRarity.White when restrictionSettings.NormalEnabled && distancePlayer <= restrictionSettings.NormalDistance:
                    bucket = NearbyMonsterThresholdBucket.Normal;
                    return true;
                case MonsterRarity.Magic when restrictionSettings.MagicEnabled && distancePlayer <= restrictionSettings.MagicDistance:
                    bucket = NearbyMonsterThresholdBucket.Magic;
                    return true;
                case MonsterRarity.Rare when restrictionSettings.RareEnabled && distancePlayer <= restrictionSettings.RareDistance:
                    bucket = NearbyMonsterThresholdBucket.Rare;
                    return true;
                case MonsterRarity.Unique when restrictionSettings.UniqueEnabled && distancePlayer <= restrictionSettings.UniqueDistance:
                    bucket = NearbyMonsterThresholdBucket.Unique;
                    return true;
                case MonsterRarity.White:
                case MonsterRarity.Magic:
                case MonsterRarity.Rare:
                case MonsterRarity.Unique:
                case MonsterRarity.Error:
                default:
                    bucket = NearbyMonsterThresholdBucket.None;
                    return false;
            }
        }

        private static int GetMaxRelevantNearbyMonsterDistance(
            bool normalEnabled,
            int normalDistance,
            bool magicEnabled,
            int magicDistance,
            bool rareEnabled,
            int rareDistance,
            bool uniqueEnabled,
            int uniqueDistance)
        {
            int maxDistance = 0;
            if (normalEnabled)
                maxDistance = SystemMath.Max(maxDistance, normalDistance);
            if (magicEnabled)
                maxDistance = SystemMath.Max(maxDistance, magicDistance);
            if (rareEnabled)
                maxDistance = SystemMath.Max(maxDistance, rareDistance);
            if (uniqueEnabled)
                maxDistance = SystemMath.Max(maxDistance, uniqueDistance);
            return maxDistance;
        }

        public static bool ShouldBlockLazyModeForNearbyMonsters(
            int nearbyNormalCount,
            int normalThreshold,
            int nearbyMagicCount,
            int magicThreshold,
            int nearbyRareCount,
            int rareThreshold,
            int nearbyUniqueCount,
            int uniqueThreshold)
        {
            bool normalTriggered = normalThreshold > 0 && nearbyNormalCount >= normalThreshold;
            bool magicTriggered = magicThreshold > 0 && nearbyMagicCount >= magicThreshold;
            bool rareTriggered = rareThreshold > 0 && nearbyRareCount >= rareThreshold;
            bool uniqueTriggered = uniqueThreshold > 0 && nearbyUniqueCount >= uniqueThreshold;
            return normalTriggered || magicTriggered || rareTriggered || uniqueTriggered;
        }

        private static LazyModeRestrictionResult FinalizeNearbyMonsterRestriction(
            NearbyMonsterRestrictionSettings restrictionSettings,
            NearbyMonsterCounts counts)
        {
            NearbyMonsterThresholdState normalState = BuildThresholdState(
                "Normal",
                counts.Normal,
                restrictionSettings.NormalThreshold,
                restrictionSettings.NormalDistance);
            NearbyMonsterThresholdState magicState = BuildThresholdState(
                "Magic",
                counts.Magic,
                restrictionSettings.MagicThreshold,
                restrictionSettings.MagicDistance);
            NearbyMonsterThresholdState rareState = BuildThresholdState(
                "Rare",
                counts.Rare,
                restrictionSettings.RareThreshold,
                restrictionSettings.RareDistance);
            NearbyMonsterThresholdState uniqueState = BuildThresholdState(
                "Unique",
                counts.Unique,
                restrictionSettings.UniqueThreshold,
                restrictionSettings.UniqueDistance);

            bool blocked = normalState.Triggered || magicState.Triggered || rareState.Triggered || uniqueState.Triggered;
            if (!blocked)
                return default;

            return new LazyModeRestrictionResult(
                true,
                BuildNearbyMonsterBlockReason(normalState, magicState, rareState, uniqueState));
        }

        private static (bool Blocked, string? Reason) ToLegacyRestrictionResult(LazyModeRestrictionResult restriction)
            => (restriction.Blocked, restriction.Reason);

        private static NearbyMonsterThresholdState BuildThresholdState(
            string label,
            int count,
            int threshold,
            int distance)
        {
            return new NearbyMonsterThresholdState(
                label,
                count,
                threshold,
                distance,
                threshold > 0 && count >= threshold);
        }

        public static string BuildNearbyMonsterBlockReason(
            int nearbyNormalCount,
            int normalThreshold,
            int normalDistance,
            bool normalTriggered,
            int nearbyMagicCount,
            int magicThreshold,
            int magicDistance,
            bool magicTriggered,
            int nearbyRareCount,
            int rareThreshold,
            int rareDistance,
            bool rareTriggered,
            int nearbyUniqueCount,
            int uniqueThreshold,
            int uniqueDistance,
            bool uniqueTriggered)
        {
            return BuildNearbyMonsterBlockReason(
                new NearbyMonsterThresholdState("Normal", nearbyNormalCount, normalThreshold, normalDistance, normalTriggered),
                new NearbyMonsterThresholdState("Magic", nearbyMagicCount, magicThreshold, magicDistance, magicTriggered),
                new NearbyMonsterThresholdState("Rare", nearbyRareCount, rareThreshold, rareDistance, rareTriggered),
                new NearbyMonsterThresholdState("Unique", nearbyUniqueCount, uniqueThreshold, uniqueDistance, uniqueTriggered));
        }

        private static string BuildNearbyMonsterBlockReason(
            NearbyMonsterThresholdState normalState,
            NearbyMonsterThresholdState magicState,
            NearbyMonsterThresholdState rareState,
            NearbyMonsterThresholdState uniqueState)
        {
            List<string> segments = [];

            AppendTriggeredThresholdSegment(segments, normalState);
            AppendTriggeredThresholdSegment(segments, magicState);
            AppendTriggeredThresholdSegment(segments, rareState);
            AppendTriggeredThresholdSegment(segments, uniqueState);

            return segments.Count == 0
                ? "Nearby monster threshold reached"
                : string.Join(", ", segments);
        }

        private static void AppendTriggeredThresholdSegment(
            List<string> segments,
            NearbyMonsterThresholdState state)
        {
            if (!state.Triggered)
                return;

            segments.Add($"{state.Label} {state.Count}/{state.Threshold} within {state.Distance}");
        }

        private enum NearbyMonsterThresholdBucket
        {
            Normal,
            Magic,
            Rare,
            Unique,
            None,
        }
    }
}
