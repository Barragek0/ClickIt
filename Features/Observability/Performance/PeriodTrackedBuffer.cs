namespace ClickIt.Features.Observability.Performance
{
    // Per-value processing buffer: rolling ms sample + inter-run period tracked under a lock (label-scan processing can be recorded from any coroutine that touches cached labels, unlike render sections which are render-thread only).
    internal sealed class PeriodTrackedBuffer
    {
        private readonly RollingSampleBuffer _samples = new();
        private readonly ExpiringSampleBuffer _periods = new();
        private readonly object _lock = new();
        private long _lastTimestamp;
        private bool _hasPrevious;

        internal void Record(double ms)
        {
            lock (_lock)
            {
                long now = Stopwatch.GetTimestamp();
                if (_hasPrevious)
                    _periods.Record((now - _lastTimestamp) * 1000.0 / Stopwatch.Frequency);
                _lastTimestamp = now;
                _hasPrevious = true;
                _samples.Record(ms);
            }
        }

        internal (double LastMs, double AverageMs, double MaxMs, long SampleCount, double AveragePeriodMs) Stats
        {
            get
            {
                lock (_lock)
                {
                    (double last, double avg, double max, long count) = _samples.Stats;
                    return (last, avg, max, count, _periods.Stats.Average);
                }
            }
        }
    }
}
