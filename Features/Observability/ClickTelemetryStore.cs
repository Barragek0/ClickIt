namespace ClickIt.Features.Observability
{
    internal sealed class ClickTelemetryStore
    {
        private const int ClickDebugTrailCapacity = 100;
        private const int RecentClickDispatchCapacity = 20;
        private const int RuntimeDebugLogTrailCapacity = 80;
        private const int UltimatumDebugTrailCapacity = 80;
        private readonly ClickItSettings _settings;
        private readonly DebugSnapshotChannel<ClickDebugSnapshot, ClickDebugSnapshot> _clickDebugChannel;
        private readonly DebugSnapshotChannel<RuntimeDebugLogSnapshot, string> _runtimeDebugLogChannel;
        private readonly DebugSnapshotChannel<RuntimeDebugLogSnapshot, string> _craftingLogChannel;
        private readonly DebugSnapshotChannel<RuntimeDebugLogSnapshot, string> _expeditionLogChannel;
        private readonly DebugSnapshotChannel<RuntimeDebugLogSnapshot, string> _ritualLogChannel;
        private readonly DebugSnapshotChannel<RuntimeDebugLogSnapshot, string> _ritualDecisionChannel;
        private readonly DebugSnapshotChannel<UltimatumDebugSnapshot, UltimatumDebugEvent> _ultimatumDebugChannel;
        private readonly Lock _attemptLock = new();
        private readonly Queue<ClickDebugSnapshot[]> _recentAttempts = new();
        private readonly Queue<ClickDebugSnapshot> _recentDispatches = new();
        private List<ClickDebugSnapshot>? _activeAttempt;
        private ClickDebugSnapshot? _lastExpeditionPlacement;
        private ClickDebugSnapshot? _lastExpeditionDetonation;

        public ClickTelemetryStore(ClickItSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _clickDebugChannel = new DebugSnapshotChannel<ClickDebugSnapshot, ClickDebugSnapshot>(
                ClickDebugSnapshot.Empty,
                ClickDebugTrailCapacity,
                static (snapshot, sequence) => snapshot with { Sequence = sequence },
                static snapshot => $"{snapshot.Sequence:00000} [{snapshot.TimestampMs} ms] {snapshot.Stage} | {snapshot.Notes}",
                static snapshot => snapshot,
                dedupKeyExtractor: static snapshot => snapshot.Stage is "TickStart" or "LabelSource" or "FindLabelMatch"
                    or "VisibleLabelFound" or "ClickPointResolved" or "LabelCandidate" or "ClickExecuted" or "ClickRejected"
                    ? $"{snapshot.Stage} | {snapshot.Notes} | {snapshot.TimestampMs}"
                    : $"{snapshot.Stage} | {snapshot.Notes}");

            _runtimeDebugLogChannel = CreateLogChannel(RuntimeDebugLogTrailCapacity);
            _craftingLogChannel = CreateLogChannel(120, preserveOrder: true);
            _expeditionLogChannel = CreateLogChannel(80);
            _ritualLogChannel = CreateLogChannel(80);
            _ritualDecisionChannel = CreateLogChannel(1024, preserveOrder: true);

            _ultimatumDebugChannel = new DebugSnapshotChannel<UltimatumDebugSnapshot, UltimatumDebugEvent>(
                UltimatumDebugSnapshot.Empty,
                UltimatumDebugTrailCapacity,
                static (snapshot, sequence) => snapshot with { Sequence = sequence },
                static snapshot =>
                    $"{snapshot.Sequence:00000} {snapshot.Stage} [{snapshot.Source}] GG={snapshot.IsGruelingGauntletActive} Action={snapshot.Action} "
                    + $"Sat={snapshot.HasSaturatedChoice}/{snapshot.SaturatedModifier} Reward={snapshot.ShouldTakeReward} Cands={snapshot.CandidateCount} "
                    + $"Clicks C/Q/R={snapshot.ClickedChoice}/{snapshot.ClickedConfirm}/{snapshot.ClickedTakeRewards} | {snapshot.Notes}",
                BuildUltimatumSnapshotFromEvent);
        }

        public ClickDebugSnapshot GetLatestClickDebug() => _clickDebugChannel.GetLatest();

        public IReadOnlyList<string> GetLatestClickDebugTrail()
        {
            List<string> result = new(_clickDebugChannel.GetTrail());
            lock (_attemptLock)
            {
                foreach (ClickDebugSnapshot[] attempt in _recentAttempts)
                    AppendAttempt(result, attempt);
                if (_activeAttempt is { Count: > 0 })
                    AppendAttempt(result, _activeAttempt);
                if (_recentDispatches.Count != 0)
                {
                    result.Add("Recent click dispatches:");
                    foreach (ClickDebugSnapshot entry in _recentDispatches)
                        result.Add($"  [{entry.TimestampMs} ms] {entry.Stage} | {entry.Notes}");
                }
                if (_lastExpeditionPlacement is { } placement)
                    result.Add($"Last Expedition placement decision [{placement.TimestampMs} ms] {placement.Notes}");
                if (_lastExpeditionDetonation is { } detonation)
                    result.Add($"Last Expedition detonation decision [{detonation.TimestampMs} ms] {detonation.Notes}");
            }
            return result;
        }

        private static void AppendAttempt(List<string> result, IReadOnlyList<ClickDebugSnapshot> attempt)
        {
            long start = attempt[0].MonotonicTimestamp;
            result.Add("Preserved activation attempt (milliseconds since input observed):");
            foreach (ClickDebugSnapshot entry in attempt)
            {
                double elapsed = start != 0 && entry.MonotonicTimestamp != 0
                    ? (entry.MonotonicTimestamp - start) * 1000.0 / Stopwatch.Frequency : 0;
                result.Add($"  +{elapsed:0.000} ms {entry.Stage} | {entry.Notes}");
            }
        }

        public RuntimeDebugLogSnapshot GetLatestRuntimeDebugLog() => _runtimeDebugLogChannel.GetLatest();

        public IReadOnlyList<string> GetLatestRuntimeDebugLogTrail() => _runtimeDebugLogChannel.GetTrail();
        internal IReadOnlyList<string> GetCraftingTrail() => _craftingLogChannel.GetTrail();
        internal IReadOnlyList<string> GetExpeditionTrail() => _expeditionLogChannel.GetTrail();
        internal IReadOnlyList<string> GetRitualTrail() => _ritualLogChannel.GetTrail();
        internal IReadOnlyList<string> GetRitualDecisions() => _ritualDecisionChannel.GetTrail();
        internal void PublishCraftingLog(string message) => _craftingLogChannel.PublishEvent(message);

        private static DebugSnapshotChannel<RuntimeDebugLogSnapshot, string> CreateLogChannel(int capacity, bool preserveOrder = false)
            => new(RuntimeDebugLogSnapshot.Empty, capacity,
                static (snapshot, sequence) => snapshot with { Sequence = sequence },
                preserveOrder ? static snapshot => $"{snapshot.Sequence:00000} [{snapshot.TimestampMs} ms] {snapshot.Message}"
                    : static snapshot => $"{snapshot.Sequence:00000} {snapshot.Message}",
                static message => new RuntimeDebugLogSnapshot(true, message, 0, Environment.TickCount64),
                dedupKeyExtractor: preserveOrder ? null : static snapshot => snapshot.Message);

        public UltimatumDebugSnapshot GetLatestUltimatumDebug() => _ultimatumDebugChannel.GetLatest();

        public IReadOnlyList<string> GetLatestUltimatumDebugTrail() => _ultimatumDebugChannel.GetTrail();

        public void PublishClickSnapshot(ClickDebugSnapshot snapshot)
        {
            if (snapshot.MonotonicTimestamp == 0)
                snapshot = snapshot with { MonotonicTimestamp = Stopwatch.GetTimestamp() };
            lock (_attemptLock)
            {
                if (snapshot.Stage == "ClickInputActive")
                {
                    PreserveActiveAttempt();
                    _activeAttempt = [];
                }
                if (_activeAttempt != null && _activeAttempt.Count < 64)
                    _activeAttempt.Add(snapshot);
                else if (_activeAttempt != null && snapshot.Stage == "InputSent")
                    _activeAttempt[^1] = snapshot;
                if (snapshot.Stage == "InputSent")
                    PreserveActiveAttempt();
                if (snapshot.Stage == "ExpeditionPlacement")
                    _lastExpeditionPlacement = snapshot;
                else if (snapshot.Stage == "ExpeditionDetonation")
                    _lastExpeditionDetonation = snapshot;
                if (snapshot.Stage is "InputSent" or "PostChestReclick" or "ExpeditionPlacementConfirmation")
                {
                    if (_recentDispatches.Count == RecentClickDispatchCapacity)
                        _recentDispatches.Dequeue();
                    _recentDispatches.Enqueue(snapshot);
                }
            }
            _clickDebugChannel.PublishSnapshot(snapshot);
        }

        private void PreserveActiveAttempt()
        {
            if (_activeAttempt is not { Count: > 0 })
                return;
            _recentAttempts.Enqueue(_activeAttempt.ToArray());
            while (_recentAttempts.Count > 5)
                _recentAttempts.Dequeue();
            _activeAttempt = null;
        }

        public void PublishUltimatumSnapshot(UltimatumDebugSnapshot snapshot) => _ultimatumDebugChannel.PublishSnapshot(snapshot);

        public void PublishUltimatumEvent(UltimatumDebugEvent debugEvent) => _ultimatumDebugChannel.PublishEvent(debugEvent);

        public void PublishRuntimeLog(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            _runtimeDebugLogChannel.PublishEvent(message);
            if (message.StartsWith("[Expedition", StringComparison.Ordinal)) _expeditionLogChannel.PublishEvent(message);
            if (message.StartsWith("[Ritual]", StringComparison.Ordinal)) _ritualLogChannel.PublishEvent(message);
            if (message.StartsWith("[Ritual decision]", StringComparison.Ordinal)) _ritualDecisionChannel.PublishEvent(message);
        }

        private UltimatumDebugSnapshot BuildUltimatumSnapshotFromEvent(UltimatumDebugEvent debugEvent)
        {
            return new UltimatumDebugSnapshot(
                HasData: true,
                Stage: debugEvent.Stage,
                Source: debugEvent.Source,
                IsInitialUltimatumEnabled: _settings.IsInitialUltimatumClickEnabled(),
                IsOtherUltimatumEnabled: _settings.IsOtherUltimatumClickEnabled(),
                IsPanelVisible: debugEvent.IsPanelVisible,
                IsGruelingGauntletActive: debugEvent.IsGruelingGauntletActive,
                HasSaturatedChoice: debugEvent.HasSaturatedChoice,
                SaturatedModifier: debugEvent.SaturatedModifier ?? string.Empty,
                ShouldTakeReward: debugEvent.ShouldTakeReward,
                Action: debugEvent.Action ?? string.Empty,
                CandidateCount: debugEvent.CandidateCount,
                SaturatedCandidateCount: debugEvent.SaturatedCandidateCount,
                BestModifier: debugEvent.BestModifier ?? string.Empty,
                BestPriority: debugEvent.BestPriority,
                ClickedChoice: debugEvent.ClickedChoice,
                ClickedConfirm: debugEvent.ClickedConfirm,
                ClickedTakeRewards: debugEvent.ClickedTakeRewards,
                Notes: debugEvent.Notes ?? string.Empty,
                Sequence: 0,
                TimestampMs: Environment.TickCount64);
        }
    }
}
