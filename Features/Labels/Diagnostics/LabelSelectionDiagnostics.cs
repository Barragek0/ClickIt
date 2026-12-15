namespace ClickIt.Features.Labels.Diagnostics
{
    internal sealed class LabelSelectionDiagnostics
    {
        private readonly DebugSnapshotChannel<LabelDebugSnapshot, LabelDebugEvent> _channel;
        private readonly Lock _slowLock = new();
        private readonly Queue<LabelDebugEvent> _slowScans = new();

        public LabelSelectionDiagnostics(int trailCapacity)
        {
            _channel = new DebugSnapshotChannel<LabelDebugSnapshot, LabelDebugEvent>(
                LabelDebugSnapshot.Empty,
                trailCapacity,
                static (snapshot, sequence) => snapshot with { Sequence = sequence },
                static snapshot => $"{snapshot.Sequence:00000} {snapshot.Stage} | {snapshot.Notes}",
                debugEvent => new LabelDebugSnapshot(
                    HasData: true,
                    Stage: debugEvent.Stage,
                    StartIndex: debugEvent.StartIndex,
                    EndExclusive: debugEvent.EndExclusive,
                    TotalLabels: debugEvent.TotalLabels,
                    ConsideredCandidates: debugEvent.ConsideredCandidates,
                    NullOrDistanceRejected: debugEvent.NullOrDistanceRejected,
                    UntargetableRejected: debugEvent.UntargetableRejected,
                    NoMechanicRejected: debugEvent.NoMechanicRejected,
                    IgnoredByDistanceCandidates: debugEvent.IgnoredByDistanceCandidates,
                    SelectedMechanicId: debugEvent.SelectedMechanicId ?? string.Empty,
                    SelectedEntityPath: debugEvent.SelectedEntityPath ?? string.Empty,
                    SelectedDistance: debugEvent.SelectedDistance,
                    Notes: debugEvent.Notes,
                    Sequence: 0,
                    TimestampMs: Environment.TickCount64));
        }

        public LabelDebugSnapshot GetLatest()
            => _channel.GetLatest();

        public IReadOnlyList<string> GetTrail()
        {
            List<string> trail = new(_channel.GetTrail());
            lock (_slowLock)
                foreach (LabelDebugEvent scan in _slowScans)
                    trail.Add($"Preserved slow selection | {scan.Notes}");
            return trail;
        }

        public void PublishEvent(LabelDebugEvent debugEvent)
        {
            if (debugEvent.Stage == "SelectionTiming")
                lock (_slowLock)
                {
                    _slowScans.Enqueue(debugEvent);
                    while (_slowScans.Count > 5)
                        _slowScans.Dequeue();
                }
            _channel.PublishEvent(debugEvent);
        }
    }
}
